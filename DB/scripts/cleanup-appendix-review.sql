-- Cancels demo appendices from seed-appendix-review.sql that are still open. History is append-only, so nothing is deleted.
DO $$
DECLARE ids uuid[] := ARRAY(SELECT contract_id FROM qtkd.contract
  WHERE contract_id::text LIKE 'de000000-0000-4000-8000-00000000a%' AND status NOT IN ('Cancelled', 'Expired'));
BEGIN
  UPDATE qtkd.approval_step SET step_status = 'Skipped'
  WHERE decision IS NULL AND approval_round_id IN (SELECT approval_round_id FROM qtkd.approval_round WHERE contract_id = ANY(ids) AND result = 'Running');
  UPDATE qtkd.approval_round SET result = 'Withdrawn', ended_at = now(), end_reason = 'DocumentCancelled'
  WHERE contract_id = ANY(ids) AND result = 'Running';
  UPDATE qtkd.contract SET status = 'Cancelled', cancelled_at = now(), cancellation_reason = 'Dọn dữ liệu demo rà soát phụ lục.'
  WHERE contract_id = ANY(ids);
END $$;
