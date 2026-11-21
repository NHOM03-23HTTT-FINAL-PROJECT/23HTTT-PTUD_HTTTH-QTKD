-- SYS-PRC-03 step 5: the log of each official delivery names the sender, recipient, content version and result.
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
