-- A customer decline, like a failure or cancellation, must keep its reason.
ALTER TABLE qtkd.signing_session
  DROP CONSTRAINT signing_failure_reason,
  ADD CONSTRAINT signing_failure_reason CHECK (status NOT IN ('Failed','Cancelled','Declined') OR nullif(btrim(reason),'') IS NOT NULL);
