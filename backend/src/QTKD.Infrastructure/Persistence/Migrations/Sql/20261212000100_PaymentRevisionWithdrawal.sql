-- A withdrawn request has no decision; it carries its withdrawal time instead.
ALTER TABLE qtkd.change_request
  DROP CONSTRAINT change_decision_time,
  ADD CONSTRAINT change_decision_time CHECK (
    (status = 'Pending' AND decided_at IS NULL AND withdrawn_at IS NULL) OR
    (status = 'Withdrawn' AND decided_at IS NULL AND withdrawn_at IS NOT NULL) OR
    (status IN ('Approved', 'Rejected') AND decided_at IS NOT NULL AND withdrawn_at IS NULL));
