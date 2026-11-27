ALTER TABLE qtkd.mail_outbox DROP CONSTRAINT mail_outbox_channel,
  ADD CONSTRAINT mail_outbox_channel CHECK (channel IN ('Email','ExportFile','Internal') AND
    (channel='Email' OR state IN ('Sent','Cancelled') OR (channel='Internal' AND purpose='PriceListOfficial' AND state='Failed')));

ALTER TABLE qtkd.price_list ADD COLUMN recipient_contact_id uuid REFERENCES qtkd.customer_contact(contact_id) ON DELETE RESTRICT;
CREATE INDEX price_list_recipient_contact_id_idx ON qtkd.price_list(recipient_contact_id);
-- An unused Approved predecessor can be replaced before it ever has a billable interval.
ALTER TABLE qtkd.price_list DROP CONSTRAINT price_list_applied;
ALTER TABLE qtkd.price_list ADD CONSTRAINT price_list_applied CHECK (
    (applied_from IS NULL) = (applied_to IS NULL) AND (applied_to IS NULL OR applied_to >= applied_from)
    AND (status <> 'Effective' OR (applied_from IS NOT NULL AND applied_at IS NOT NULL))
    AND (applied_from IS NULL OR applied_at IS NOT NULL)
    AND (status IN ('Effective','Superseded','Expired') OR (applied_from IS NULL AND applied_at IS NULL)));

CREATE FUNCTION qtkd.price_chain_root(pid uuid) RETURNS uuid LANGUAGE sql STABLE SET search_path=pg_catalog,qtkd AS $$
  WITH RECURSIVE parents AS (SELECT price_list_id,parent_price_list_id FROM price_list WHERE price_list_id=pid
    UNION ALL SELECT p.price_list_id,p.parent_price_list_id FROM price_list p JOIN parents a ON p.price_list_id=a.parent_price_list_id)
  SELECT price_list_id FROM parents WHERE parent_price_list_id IS NULL
$$;
-- Both the UI and effectivity use successful official outbox entries for this exact content version.
CREATE VIEW qtkd.price_delivery_receipt AS
  SELECT m.price_list_id, CASE m.party WHEN 'customer' THEN 'Customer' ELSE 'Accounting' END AS party,
         m.sent_at, m.mail_outbox_id AS event_id
  FROM qtkd.mail_outbox m JOIN qtkd.price_list p ON p.price_list_id=m.price_list_id AND p.version=m.content_version
  WHERE m.purpose='PriceListOfficial' AND m.state='Sent' AND m.party IN ('customer','accounting');

CREATE FUNCTION qtkd.price_customer_agreed(pid uuid) RETURNS boolean LANGUAGE sql STABLE SET search_path=pg_catalog,qtkd AS $$
  SELECT coalesce((SELECT r.result='Agreed' AND r.recorded_at >= coalesce((SELECT max(m.sent_at) FROM mail_outbox m
      WHERE m.price_list_id=p.price_list_id AND m.content_version=p.version AND m.purpose='PriceListDraft' AND m.state='Sent'),r.recorded_at)
    FROM price_list p JOIN price_list_customer_response r ON r.price_list_id=p.price_list_id AND r.version=p.version
    WHERE p.price_list_id=pid ORDER BY r.recorded_at DESC,r.price_list_customer_response_id DESC LIMIT 1),false)
$$;
CREATE FUNCTION qtkd.price_content_key(pid uuid) RETURNS text LANGUAGE sql STABLE SET search_path=pg_catalog,qtkd AS $$
    SELECT p.version::text FROM price_list p WHERE p.price_list_id=pid
$$;
CREATE OR REPLACE FUNCTION qtkd.guard_price_list_content() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE changed boolean;
BEGIN
  IF NEW.owner_id <> OLD.owner_id OR NEW.created_by <> OLD.created_by OR NEW.price_list_code <> OLD.price_list_code
     OR NEW.contract_id <> OLD.contract_id OR NEW.version_no <> OLD.version_no
     OR NEW.parent_price_list_id IS DISTINCT FROM OLD.parent_price_list_id THEN
    RAISE EXCEPTION 'Price list identity, owner and version chain are immutable' USING ERRCODE = '23514';
  END IF;
  changed := (to_jsonb(NEW) - ARRAY['recipient_contact_id','status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason'])
    IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['recipient_contact_id','status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason']);
  IF OLD.status IN ('Cancelled', 'Superseded', 'Expired') AND NEW IS DISTINCT FROM OLD
     AND NOT (OLD.status IN ('Superseded','Expired') AND NOT changed AND NEW.status=OLD.status
       AND NEW.applied_from IS NOT DISTINCT FROM OLD.applied_from AND NEW.applied_at IS NOT DISTINCT FROM OLD.applied_at
       AND NEW.applied_to <= OLD.applied_to AND NEW.applied_to >= NEW.applied_from
       AND (to_jsonb(NEW)-'applied_to') = (to_jsonb(OLD)-'applied_to')) THEN
    RAISE EXCEPTION 'Ended price list is read-only' USING ERRCODE = '23514';
  END IF;
  IF changed AND OLD.status NOT IN ('Draft', 'RevisionRequested') THEN
    RAISE EXCEPTION 'Price list content can only change in Draft or RevisionRequested' USING ERRCODE = '23514';
  END IF;
  IF NEW.status <> OLD.status AND NOT (
    (OLD.status = 'Draft' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Submitted' AND NEW.status IN ('UnderReview', 'Draft')) OR
    (OLD.status = 'UnderReview' AND NEW.status IN ('Approved', 'RevisionRequested', 'Rejected')) OR
    (OLD.status = 'RevisionRequested' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Rejected' AND NEW.status IN ('Draft','Cancelled')) OR
    (OLD.status = 'Approved' AND NEW.status IN ('Effective', 'Superseded', 'Expired')) OR
    (OLD.status = 'Effective' AND NEW.status IN ('Superseded', 'Expired'))) THEN
    RAISE EXCEPTION 'Invalid price list status transition % -> %', OLD.status, NEW.status USING ERRCODE = '23514';
  END IF;
  IF NEW.version NOT IN (OLD.version, OLD.version + 1) THEN RAISE EXCEPTION 'Invalid version' USING ERRCODE = '23514'; END IF;
  NEW.version := OLD.version + CASE WHEN changed OR NEW.version = OLD.version + 1 THEN 1 ELSE 0 END;
  NEW.updated_at := CURRENT_TIMESTAMP;
  RETURN NEW;
END;
$$;
INSERT INTO qtkd.permission(permission_code,name) VALUES ('prices.view','Xem bảng giá'), ('prices.manage','Quản lý phiên bản bảng giá') ON CONFLICT (permission_code) DO NOTHING;
WITH grants(role,permission_code) AS (
    SELECT 'SalesStaff', unnest(ARRAY['prices.view','prices.manage']) UNION ALL
    SELECT 'SalesManager', unnest(ARRAY['prices.view','prices.manage'])
) INSERT INTO qtkd.role_permission SELECT role::qtkd.user_role,permission_code FROM grants ON CONFLICT DO NOTHING;

-- Both review and Accounting referrals use the same verified ledger and lineage.
CREATE FUNCTION qtkd.price_billed_periods(source uuid, proposed date)
RETURNS TABLE (period text, service_id uuid)
LANGUAGE plpgsql STABLE SET search_path = pg_catalog,qtkd AS $$
BEGIN
    IF coalesce(nullif(current_setting('qtkd.price_billing_source',true),''),'qtkd.payment_statement_line') <> 'qtkd.payment_statement_line' THEN
        RAISE EXCEPTION 'BILLING_SOURCE_UNAVAILABLE' USING ERRCODE='55000';
    END IF;
    RETURN QUERY WITH RECURSIVE lineage AS (
        SELECT p.* FROM price_list p WHERE p.price_list_id=source
        UNION ALL SELECT p.* FROM price_list p JOIN lineage child ON child.parent_price_list_id=p.price_list_id
    )
    SELECT DISTINCT s.billing_period::text, l.service_id
    FROM lineage p JOIN price_list_line l ON l.price_list_id=p.price_list_id
    JOIN payment_statement_line sl ON sl.price_list_line_id=l.price_list_line_id
    JOIN payment_statement s ON s.payment_statement_id=sl.payment_statement_id AND s.contract_id=p.contract_id
    WHERE s.status NOT IN ('Cancelled','Rejected')
      AND (p.price_list_id=source OR p.applied_to >= coalesce(proposed,(SELECT effective_from FROM lineage WHERE price_list_id=source)));
END;
$$;

-- Apply the same continuous, signed extension chain as ContractEffectivity.End.
CREATE FUNCTION qtkd.price_contract_end(parent uuid, business_day date)
RETURNS date LANGUAGE plpgsql STABLE SET search_path=pg_catalog,qtkd AS $$
DECLARE result date; amendment record;
BEGIN
    SELECT c.end_date INTO result FROM contract c WHERE c.contract_id=parent;
    FOR amendment IN
        SELECT d.original_end_date,d.new_contract_end_date FROM contract a
        JOIN contract_appendix_detail d USING(contract_id)
        WHERE a.parent_contract_id=parent AND a.document_type='Appendix' AND d.effective_from<=business_day
          AND d.new_contract_end_date IS NOT NULL AND (d.applicable_until IS NULL OR d.applicable_until>=d.new_contract_end_date)
          AND (a.status IN ('Signed','Active') OR EXISTS (SELECT 1 FROM signing_session ss WHERE ss.contract_id=a.contract_id AND ss.status='Succeeded')
               OR EXISTS (SELECT 1 FROM audit_log l WHERE l.entity_id=a.contract_id AND l.action='CONTRACT_EXPIRED' AND l.status_before IN ('Signed','Active')))
        ORDER BY d.original_end_date,d.new_contract_end_date
    LOOP
        IF amendment.original_end_date=result AND amendment.new_contract_end_date>result THEN result:=amendment.new_contract_end_date; END IF;
    END LOOP;
    RETURN result;
END;
$$;

CREATE FUNCTION qtkd.price_date_basis(source uuid, proposed date, appendix uuid)
RETURNS TABLE ("SourceStart" date, "ContractStart" date, "ContractEnd" date, "AppendixStart" date,
    "LastPeriod" text, "PeriodEnd" date, "Earliest" date)
LANGUAGE sql STABLE SET search_path = pg_catalog,qtkd AS $$
    WITH billing AS (
        SELECT max(period) AS period FROM price_billed_periods(source,proposed)
    ), basis AS (
        SELECT p.effective_from, c.start_date, price_contract_end(c.contract_id,(now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date) AS end_date, ad.effective_from AS appendix_start, billing.period,
            (to_date(billing.period || '-01','YYYY-MM-DD') + interval '1 month')::date AS next_month
        FROM price_list p JOIN contract c USING(contract_id) CROSS JOIN billing
        LEFT JOIN contract a ON a.contract_id=appendix AND a.parent_contract_id=c.contract_id
            AND a.document_type='Appendix' AND a.status IN ('Signed','Active','Expired')
        LEFT JOIN contract_appendix_detail ad ON ad.contract_id=a.contract_id
        WHERE p.price_list_id=source AND (appendix IS NULL OR ad.contract_id IS NOT NULL)
    )
    SELECT effective_from,start_date,end_date,appendix_start,period,next_month-1,
           greatest(effective_from,start_date,appendix_start,next_month) FROM basis
$$;

-- Final recheck belongs inside the transaction of SYS-PRC-09 / SYS-PRC-12, including external writers.
CREATE FUNCTION qtkd.guard_price_review() RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE basis record;
BEGIN
    IF NEW.parent_price_list_id IS NULL OR NEW.status NOT IN ('Submitted','Approved') OR NEW.status=OLD.status THEN RETURN NEW; END IF;
    PERFORM 1 FROM contract WHERE contract_id=NEW.contract_id AND status <> 'Cancelled' FOR UPDATE;
    IF NOT FOUND THEN RAISE EXCEPTION 'PRICE_CONTRACT_UNAVAILABLE' USING ERRCODE='23514'; END IF;
    LOCK TABLE payment_statement, payment_statement_line IN SHARE MODE;
    SELECT * INTO basis FROM price_date_basis(NEW.parent_price_list_id,NEW.effective_from,NEW.appendix_contract_id);
    IF NOT FOUND OR NEW.effective_from < basis."Earliest" OR NEW.effective_to > basis."ContractEnd" THEN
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
CREATE TRIGGER price_review_dates BEFORE UPDATE OF status ON qtkd.price_list
FOR EACH ROW EXECUTE FUNCTION qtkd.guard_price_review();

-- Evaluation is side-effect free. UI, daily processing and official-delivery processing share the same decision.
CREATE FUNCTION qtkd.price_readiness(pid uuid, business_day date) RETURNS jsonb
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
        'deliveries',coalesce((SELECT jsonb_agg(jsonb_build_object('party',party,'channel',channel,'state',state,'at',coalesce(sent_at,created_at))
              ORDER BY created_at) FROM mail_outbox WHERE price_list_id=pid AND content_version=p.version AND purpose='PriceListOfficial'),'[]'),
        'billingReviewPending', EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_PENDING')
            AND NOT EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_CHECKED'),
        'customerNotice',(SELECT CASE WHEN m.state='Sent' THEN 'Sent' ELSE 'Pending' END FROM mail_outbox m
          WHERE m.price_list_id=pid AND m.purpose IN ('PriceListEffective','PriceListExpired','PriceListSuperseded')
          ORDER BY m.created_at DESC LIMIT 1));

END;
$$;

CREATE FUNCTION qtkd.price_accounting_notice(pid uuid, event_key text, message text) RETURNS integer
LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE delivered integer;
BEGIN
    INSERT INTO notification(recipient_id,record_type,record_id,content,source_event_key,send_status)
    SELECT u.user_account_id,'PriceList',pid,message,event_key,'Sent' FROM user_account u JOIN department d USING(department_id)
    WHERE d.code='KTOAN' AND u.status='Active' ON CONFLICT DO NOTHING;
    GET DIAGNOSTICS delivered = ROW_COUNT;
    RETURN delivered;
END;
$$;

-- Keep a durable Accounting request if the department temporarily has no active recipients.
CREATE FUNCTION qtkd.queue_price_accounting_notice(pid uuid, event_key text, message text) RETURNS integer
LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE delivered integer;
BEGIN
    delivered := price_accounting_notice(pid,event_key,message);
    IF delivered=0 AND NOT EXISTS (SELECT 1 FROM notification WHERE source_event_key=event_key) THEN
        INSERT INTO audit_log(entity_type,entity_id,action,note,value_after)
        VALUES ('PriceList',pid,'PRICE_ACCOUNTING_PENDING',message,jsonb_build_object('eventKey',event_key));
    END IF;
    RETURN delivered;
END;
$$;

CREATE FUNCTION qtkd.retry_price_accounting_notices() RETURNS void
LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE pending record;
BEGIN
    FOR pending IN SELECT a.entity_id,a.note,a.value_after->>'eventKey' AS event_key
        FROM audit_log a WHERE a.entity_type='PriceList' AND a.action='PRICE_ACCOUNTING_PENDING'
          AND NOT EXISTS (SELECT 1 FROM notification n WHERE n.source_event_key=a.value_after->>'eventKey')
        ORDER BY a.acted_at LIMIT 100 FOR UPDATE SKIP LOCKED LOOP
        PERFORM price_accounting_notice(pending.entity_id,pending.event_key,pending.note);
    END LOOP;
END;
$$;

-- Reconciliation can be retried independently after effectivity is committed.
CREATE FUNCTION qtkd.reconcile_price_billing(pid uuid, last_affected date) RETURNS void
LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE p price_list; item record; detail text; new_price numeric; lookup_line uuid;
BEGIN
    PERFORM 1 FROM contract c JOIN price_list v USING(contract_id) WHERE v.price_list_id=pid FOR UPDATE OF c;
    IF EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_CHECKED') THEN RETURN; END IF;
    SELECT * INTO STRICT p FROM price_list WHERE price_list_id=pid;
    IF coalesce(nullif(current_setting('qtkd.price_billing_source',true),''),'qtkd.payment_statement_line') <> 'qtkd.payment_statement_line' THEN
        RAISE EXCEPTION 'BILLING_SOURCE_UNAVAILABLE' USING ERRCODE='55000';
    END IF;
    FOR item IN SELECT sl.payment_statement_line_id AS line_id, sl.unit_price, sl.price_list_line_id, vl.volume_line_id, (vl.performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date AS occurred_on,
            vl.service_id,vl.area_id,st.billing_period,st.status,st.payment_statement_id AS statement_id
        FROM payment_statement_line sl JOIN payment_statement st USING(payment_statement_id)
        JOIN volume_line vl USING(volume_line_id)
        WHERE st.contract_id=p.contract_id AND st.status NOT IN ('Rejected','Cancelled')
          AND EXISTS (SELECT 1 FROM price_list_line l WHERE l.price_list_id=pid AND l.service_id=vl.service_id AND l.area_id IS NOT DISTINCT FROM vl.area_id)
          AND ((vl.performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date BETWEEN p.effective_from AND last_affected OR ((vl.performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date IS NULL
            AND st.billing_period BETWEEN to_char(p.effective_from,'YYYY-MM') AND to_char(last_affected,'YYYY-MM'))) LOOP
        SELECT l.price_list_line_id,l.unit_price INTO lookup_line,new_price FROM price_list pl JOIN price_list_line l USING(price_list_id)
        WHERE pl.contract_id=p.contract_id AND l.service_id=item.service_id AND l.area_id IS NOT DISTINCT FROM item.area_id
          AND item.occurred_on BETWEEN pl.applied_from AND pl.applied_to;
        IF item.occurred_on IS NOT NULL AND lookup_line=item.price_list_line_id AND new_price=item.unit_price THEN CONTINUE; END IF;
        detail := format('Kế toán đối chiếu dòng sản lượng %s, kỳ %s, ngày %s, đơn giá đã lưu %s, tra lại %s. Trạng thái bảng thanh toán %s.',
            item.volume_line_id,item.billing_period,coalesce(item.occurred_on::text,'chưa có ngày phát sinh'),
            item.unit_price,CASE WHEN item.occurred_on IS NULL THEN 'chờ ngày phát sinh' ELSE coalesce(new_price::text,'thiếu giá') END,item.status);
        PERFORM queue_price_accounting_notice(pid,'price:review:'||pid||':'||item.line_id,detail);
        INSERT INTO audit_log(entity_type,entity_id,action,note,value_after) VALUES ('PriceList',pid,'PRICE_BILLING_REVIEW',detail,
            jsonb_build_object('statementId',item.statement_id,'lineId',item.line_id,'volumeLineId',item.volume_line_id,
                'occurredOn',item.occurred_on,'storedPrice',item.unit_price,'lookupLineId',lookup_line,'lookupPrice',new_price));
    END LOOP;
    INSERT INTO audit_log(entity_type,entity_id,action,value_after) VALUES
        ('PriceList',pid,'PRICE_BILLING_CHECKED',jsonb_build_object('through',last_affected));
EXCEPTION WHEN OTHERS THEN
    IF NOT EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_PENDING') THEN
        INSERT INTO audit_log(entity_type,entity_id,action,value_after) VALUES
            ('PriceList',pid,'PRICE_BILLING_PENDING',jsonb_build_object('through',last_affected,'sqlState',SQLSTATE));
    END IF;
END;
$$;

CREATE FUNCTION qtkd.apply_price_version(pid uuid, business_day date) RETURNS void
LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE p price_list; prior price_list; both_sent timestamptz; final_status price_list_status;
    last_affected date; notice_count integer;
    old_end date; closed_status price_list_status;
BEGIN
    -- All revisions, jobs and receipt writers acquire the contract lock before changing a version.
    PERFORM 1 FROM contract c JOIN price_list pl USING(contract_id) WHERE pl.price_list_id=pid FOR UPDATE OF c;
    SELECT * INTO STRICT p FROM price_list WHERE price_list_id=pid FOR UPDATE;
    IF price_readiness(pid,business_day)->>'code' IS DISTINCT FROM 'READY' THEN RETURN; END IF;
    SELECT max(sent_at) INTO STRICT both_sent FROM price_delivery_receipt WHERE price_list_id=pid;
    final_status := CASE WHEN p.effective_to < business_day THEN 'Expired' ELSE 'Effective' END;
    last_affected := p.effective_to;
    FOR prior IN WITH RECURSIVE ancestors AS (
            SELECT a.* FROM price_list a WHERE a.price_list_id=p.parent_price_list_id
            UNION ALL SELECT a.* FROM price_list a JOIN ancestors child ON child.parent_price_list_id=a.price_list_id
        ) SELECT * FROM ancestors WHERE status IN ('Approved','Effective','Expired','Superseded') LOOP
        IF prior.applied_from IS NULL AND prior.status <> 'Approved' THEN CONTINUE; END IF;
        last_affected := greatest(last_affected,prior.applied_to);
        old_end := CASE WHEN prior.applied_from IS NOT NULL THEN least(prior.applied_to,p.effective_from-1) END;
        closed_status := CASE WHEN prior.status='Expired' THEN prior.status ELSE 'Superseded' END;
        IF (prior.applied_to,prior.status) IS DISTINCT FROM (old_end,closed_status) THEN
            UPDATE price_list SET status=closed_status,applied_to=old_end WHERE price_list_id=prior.price_list_id;
            INSERT INTO audit_log(entity_type,entity_id,action,status_before,status_after,value_before,value_after)
            VALUES ('PriceList',prior.price_list_id,'PRICE_INTERVAL_CLOSED',prior.status::text,closed_status::text,
                jsonb_build_object('to',prior.applied_to),jsonb_build_object('to',old_end,'replacedBy',pid,'version',p.version_no));
        END IF;
    END LOOP;
    UPDATE price_list SET status=final_status, applied_from=effective_from, applied_to=effective_to, applied_at=clock_timestamp() WHERE price_list_id=pid;
    INSERT INTO audit_log(entity_type,entity_id,action,status_before,status_after,value_after)
    VALUES ('PriceList',pid,'PRICE_APPLIED','Approved',final_status::text,jsonb_build_object('sourceId',p.parent_price_list_id,'from',p.effective_from,
        'to',p.effective_to,'bothSentAt',both_sent,'businessDay',business_day));
    SELECT count(*) INTO notice_count FROM notification WHERE source_event_key='price:status:'||pid||':'||final_status::text;
    -- The external customer delivery adapter consumes this committed request. No external success is inferred.
    INSERT INTO audit_log(entity_type,entity_id,action,value_after)
    VALUES ('PriceList',pid,'PRICE_NOTICE_REQUESTED',jsonb_build_object('customer','Pending','accountingRecipients',notice_count,'replaces',p.parent_price_list_id));

    IF (both_sent AT TIME ZONE 'Asia/Ho_Chi_Minh')::date <= p.effective_from THEN RETURN; END IF;
    PERFORM reconcile_price_billing(pid,last_affected);
END;
$$;
