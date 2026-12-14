-- Price lists drafted with an appendix are reviewed together with it and are applied only once the appendix is signed.

-- Lines may price a service added by an appendix of the same contract.
CREATE OR REPLACE FUNCTION qtkd.guard_price_list_line() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE p qtkd.price_list; ci qtkd.contract_item;
BEGIN
  SELECT * INTO p FROM qtkd.price_list WHERE price_list_id = CASE WHEN TG_OP = 'DELETE' THEN OLD.price_list_id ELSE NEW.price_list_id END FOR SHARE;
  IF TG_OP = 'UPDATE' AND (to_jsonb(NEW) - ARRAY['is_open', 'applied_from', 'applied_to'])
     IS NOT DISTINCT FROM (to_jsonb(OLD) - ARRAY['is_open', 'applied_from', 'applied_to']) THEN
    RETURN NEW; -- synchronized columns only
  END IF;
  -- Lines of an already-decided list are frozen. Only the demo seed/import sets qtkd.history_import (SET LOCAL) to load history.
  IF p.status NOT IN ('Draft', 'RevisionRequested', 'Rejected')
     AND NOT (TG_OP = 'INSERT' AND coalesce(current_setting('qtkd.history_import', true), '') = 'on') THEN
    RAISE EXCEPTION 'Price lines can only change while the price list is Draft, RevisionRequested or Rejected' USING ERRCODE = '23514';
  END IF;
  IF TG_OP IN ('UPDATE', 'DELETE') AND EXISTS (SELECT 1 FROM qtkd.payment_statement_line WHERE price_list_line_id = OLD.price_list_line_id) THEN
    RAISE EXCEPTION 'A price line used by a payment statement cannot be changed; create a new version' USING ERRCODE = '23514';
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  IF TG_OP = 'UPDATE' AND NEW.price_list_id <> OLD.price_list_id THEN
    RAISE EXCEPTION 'Price line cannot move to another price list' USING ERRCODE = '23514';
  END IF;
  SELECT * INTO ci FROM qtkd.contract_item WHERE contract_item_id = NEW.contract_item_id;
  IF NOT FOUND OR ci.service_id <> NEW.service_id OR ci.area_id IS DISTINCT FROM NEW.area_id
     OR (ci.contract_id <> p.contract_id AND NOT EXISTS (
          SELECT 1 FROM qtkd.contract a WHERE a.contract_id = ci.contract_id AND a.parent_contract_id = p.contract_id AND a.document_type = 'Appendix')) THEN
    RAISE EXCEPTION 'Price line service and area must belong to the contract' USING ERRCODE = '23514';
  END IF;
  NEW.contract_id := p.contract_id;
  NEW.is_open := p.status IN ('Draft', 'Submitted', 'UnderReview', 'RevisionRequested', 'Rejected');
  RETURN NEW;
END;
$$;

-- While its appendix is unsigned the date basis ignores the appendix; the application bounds the period by the appendix.
CREATE OR REPLACE FUNCTION qtkd.guard_price_review() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE basis record; appendix_signed boolean;
BEGIN
    IF NEW.parent_price_list_id IS NULL OR NEW.status NOT IN ('Submitted','Approved') OR NEW.status=OLD.status THEN RETURN NEW; END IF;
    PERFORM 1 FROM contract WHERE contract_id=NEW.contract_id AND status <> 'Cancelled' FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'PRICE_CONTRACT_UNAVAILABLE' USING ERRCODE='23514'; END IF;
    LOCK TABLE payment_statement, payment_statement_line IN SHARE MODE;
    appendix_signed := NEW.appendix_contract_id IS NULL OR EXISTS (
        SELECT 1 FROM contract a WHERE a.contract_id=NEW.appendix_contract_id AND a.status IN ('Signed','Active','Expired'));
    SELECT * INTO basis FROM price_date_basis(NEW.parent_price_list_id,NEW.effective_from,
        CASE WHEN appendix_signed THEN NEW.appendix_contract_id END);
    IF NOT FOUND OR NEW.effective_from < basis."Earliest" OR (appendix_signed AND NEW.effective_to > basis."ContractEnd") THEN
        RAISE EXCEPTION 'PRICE_DATE_OUTSIDE_RANGE' USING ERRCODE='23514';
    END IF;
    IF (NEW.effective_from,NEW.effective_to,NEW.parent_price_list_id,NEW.contract_id,NEW.appendix_contract_id,NEW.adjustment_reason)
       IS DISTINCT FROM (OLD.effective_from,OLD.effective_to,OLD.parent_price_list_id,OLD.contract_id,OLD.appendix_contract_id,OLD.adjustment_reason)
       OR NOT price_customer_agreed(OLD.price_list_id) THEN
        RAISE EXCEPTION 'PRICE_CONFIRMATION_REQUIRED' USING ERRCODE='23514';
    END IF;
    RETURN NEW;
END;
$$;

-- An approved list of an appendix waits for the appendix signature before it can apply.
CREATE OR REPLACE FUNCTION qtkd.price_readiness(pid uuid, business_day date) RETURNS jsonb
LANGUAGE plpgsql STABLE SET search_path = pg_catalog,qtkd AS $$
DECLARE p price_list; prior price_list; missing text[]; conflicts jsonb; hold text;
BEGIN
    SELECT * INTO STRICT p FROM price_list WHERE price_list_id=pid;
    SELECT array_agg(party ORDER BY party) INTO missing FROM (VALUES ('Accounting'),('Customer')) AS needed(party)
      WHERE NOT EXISTS (SELECT 1 FROM price_delivery_receipt d WHERE d.price_list_id=pid AND d.party=needed.party);
    IF p.status <> 'Approved' THEN hold := p.status::text;
    ELSIF p.effective_from > business_day THEN hold := 'NOT_DUE';
    ELSIF missing IS NOT NULL THEN hold := 'WAIT_DELIVERY';
    ELSIF EXISTS (SELECT 1 FROM contract WHERE contract_id=p.contract_id AND status NOT IN ('Approved','Signed','Active','Expired')) THEN
        hold := 'WAIT_CONTRACT';
    ELSIF p.appendix_contract_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM contract WHERE contract_id=p.appendix_contract_id AND status IN ('Signed','Active','Expired')) THEN
        hold := 'WAIT_APPENDIX';
    ELSIF NOT EXISTS (SELECT 1 FROM price_list_line WHERE price_list_id=pid) THEN hold := 'NO_LINES';
    ELSE
        FOR prior IN WITH RECURSIVE ancestors AS (
                SELECT a.* FROM price_list a WHERE a.price_list_id=p.parent_price_list_id
                UNION ALL SELECT a.* FROM price_list a JOIN ancestors child ON a.price_list_id=child.parent_price_list_id
            ) SELECT * FROM ancestors LOOP
            IF prior.effective_from=p.effective_from AND prior.applied_from IS NOT NULL THEN hold := 'SAME_DAY_APPLIED'; EXIT; END IF;
            IF prior.status='Approved' AND prior.effective_from < p.effective_from THEN hold := 'WAIT_PREDECESSOR'; EXIT; END IF;
        END LOOP;
        SELECT jsonb_agg(info) INTO conflicts FROM (
            SELECT DISTINCT jsonb_build_object('version',other.version_no,'priceId',other.price_list_id,
              'service',s.service_name,'area',a.area_name,'from',greatest(p.effective_from,coalesce(other.applied_from,other.effective_from)),
              'to',least(p.effective_to,coalesce(other.applied_to,other.effective_to))) AS info
            FROM price_list other JOIN price_list_line l ON l.price_list_id=other.price_list_id
            JOIN price_list_line mine ON mine.price_list_id=pid AND mine.service_id=l.service_id AND mine.area_id IS NOT DISTINCT FROM l.area_id
            JOIN service s ON s.service_id=l.service_id LEFT JOIN area a ON a.area_id=l.area_id
            WHERE other.contract_id=p.contract_id AND price_chain_root(other.price_list_id) <> price_chain_root(p.price_list_id)
              AND (other.applied_from IS NOT NULL OR other.status='Approved')
              AND coalesce(other.applied_from,other.effective_from)<=p.effective_to AND coalesce(other.applied_to,other.effective_to)>=p.effective_from
        ) pairs;
        IF conflicts IS NOT NULL THEN hold := 'SCOPE_CONFLICT'; END IF;
    END IF;
    RETURN jsonb_build_object('code',coalesce(hold,'READY'),'missing',coalesce(missing,ARRAY[]::text[]),'conflicts',coalesce(conflicts,'[]'),
        'deliveries',coalesce((SELECT jsonb_agg(jsonb_build_object('party',m.party,'channel',m.channel,'state',m.state,'at',coalesce(m.sent_at,m.created_at),
              'by',u.full_name,'recipient',m.recipient,'version',m.content_version) ORDER BY m.created_at)
              FROM mail_outbox m LEFT JOIN user_account u ON u.user_account_id=m.created_by
              WHERE m.price_list_id=pid AND m.content_version=p.version AND m.purpose='PriceListOfficial'),'[]'),
        'billingReviewPending', EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_PENDING')
            AND NOT EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_CHECKED'),
        'customerNotice',(SELECT CASE WHEN m.state='Sent' THEN 'Sent' ELSE 'Pending' END FROM mail_outbox m
          WHERE m.price_list_id=pid AND m.purpose IN ('PriceListEffective','PriceListExpired','PriceListSuperseded')
          ORDER BY m.created_at DESC LIMIT 1));
END;
$$;
