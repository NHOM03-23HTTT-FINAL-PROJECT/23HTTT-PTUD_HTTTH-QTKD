-- Recover the display state of legacy, still usable signing sessions without changing
-- their evidence-pinned document version. Leave stale/inconsistent records untouched.
DO $$
DECLARE skipped integer;
BEGIN
 WITH RECURSIVE
 business_day AS (SELECT (CURRENT_TIMESTAMP AT TIME ZONE 'Asia/Ho_Chi_Minh')::date AS today),
 signed_extensions AS (
  SELECT c.parent_contract_id, d.original_end_date, d.new_contract_end_date
  FROM qtkd.contract c
  JOIN qtkd.contract_appendix_detail d USING (contract_id)
  CROSS JOIN business_day b
  WHERE c.document_type='Appendix' AND d.effective_from<=b.today
    AND d.new_contract_end_date>d.original_end_date
    AND (d.applicable_until IS NULL OR d.applicable_until>=d.new_contract_end_date)
    AND (c.status IN ('Signed','Active') OR EXISTS (
      SELECT 1 FROM qtkd.signing_session s WHERE s.contract_id=c.contract_id AND s.status='Succeeded') OR EXISTS (
      SELECT 1 FROM qtkd.audit_log a WHERE a.entity_id=c.contract_id AND a.action='CONTRACT_EXPIRED'
        AND a.status_before IN ('Signed','Active')))
 ),
 extension_chain(contract_id,effective_end) AS (
  SELECT contract_id,end_date FROM qtkd.contract WHERE document_type='Contract'
  UNION
  SELECT p.contract_id,e.new_contract_end_date FROM extension_chain p
  JOIN signed_extensions e ON e.parent_contract_id=p.contract_id AND e.original_end_date=p.effective_end
 ),
 live_parents AS (
  SELECT p.contract_id,max(e.effective_end) AS effective_end
  FROM qtkd.contract p JOIN extension_chain e USING (contract_id)
  CROSS JOIN business_day b
  WHERE p.status NOT IN ('Cancelled','Expired')
  GROUP BY p.contract_id,b.today HAVING max(e.effective_end)>=b.today
 )
 UPDATE qtkd.contract c SET status='Signing'
 FROM live_parents p, business_day b
 WHERE c.status='Approved'
   AND ((c.document_type='Contract' AND c.contract_id=p.contract_id)
     OR (c.document_type='Appendix' AND c.parent_contract_id=p.contract_id AND EXISTS (
       SELECT 1 FROM qtkd.contract_appendix_detail d WHERE d.contract_id=c.contract_id
         AND coalesce(d.applicable_until,p.effective_end)>=b.today)))
   AND NOT EXISTS (SELECT 1 FROM qtkd.contract_cancellation_request r
     WHERE r.contract_id IN (c.contract_id,p.contract_id) AND r.status IN ('pending-sales','pending-board'))
   AND EXISTS (SELECT 1 FROM qtkd.signing_session s
     JOIN qtkd.signing_evidence e USING (signing_session_id)
     WHERE s.contract_id=c.contract_id AND s.record_type='Contract' AND s.status IN ('PendingSend','Signing')
       AND e.document_version=c.version AND e.expires_at>CURRENT_TIMESTAMP);

 SELECT count(*) INTO skipped FROM qtkd.contract c
 WHERE c.status='Approved' AND EXISTS (SELECT 1 FROM qtkd.signing_session s
   WHERE s.contract_id=c.contract_id AND s.status IN ('PendingSend','Signing'));
 IF skipped>0 THEN
  RAISE NOTICE 'Signing state backfill skipped % stale or inconsistent legacy records; review session evidence, lifecycle and pending cancellations.', skipped;
 END IF;
END;
$$;