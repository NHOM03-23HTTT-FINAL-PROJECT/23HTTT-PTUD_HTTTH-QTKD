-- One status per review step and per case; negotiation becomes a recorded state instead of a flag.
ALTER TABLE qtkd.contract_exit
    ADD COLUMN negotiations jsonb NOT NULL DEFAULT '[]'::jsonb CHECK (jsonb_typeof(negotiations) = 'array');

DO $$
DECLARE c record;
BEGIN
  FOR c IN SELECT conname, conrelid::regclass AS tbl FROM pg_constraint
           WHERE contype = 'c' AND conrelid IN ('qtkd.contract_exit'::regclass, 'qtkd.contract_exit_task'::regclass)
             AND pg_get_constraintdef(oid) LIKE '%status%' LOOP
    EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I', c.tbl, c.conname);
  END LOOP;
END;
$$;

-- Legal reviews flagged "needs negotiation" become an open negotiation round.
UPDATE qtkd.contract_exit e
SET negotiations = jsonb_build_array(jsonb_build_object(
    'id', gen_random_uuid(), 'stage', 'legal', 'status', 'open',
    'topic', coalesce(nullif(t.note, ''), 'Cần đàm phán thêm'),
    'requestedBy', t.assignee_id, 'requestedAt', now()))
FROM qtkd.contract_exit_task t
WHERE t.case_id = e.case_id AND t.stage = 'legal' AND t.result->>'needsNegotiation' = 'true'
  AND t.status IN ('in-progress', 'confirmed');
UPDATE qtkd.contract_exit_task
SET status = 'negotiating', confirmed_at = NULL, source_version = NULL
WHERE stage = 'legal' AND result->>'needsNegotiation' = 'true' AND status IN ('in-progress', 'confirmed');
UPDATE qtkd.contract_exit_task SET result = result - 'needsNegotiation' WHERE result ? 'needsNegotiation';

-- Acceptance and provisional results are no longer separate states.
UPDATE qtkd.contract_exit_task SET status = 'in-progress' WHERE status IN ('pending', 'temporary');
UPDATE qtkd.contract_exit_task SET confirmed_at = NULL, source_version = NULL WHERE status <> 'confirmed';

ALTER TABLE qtkd.contract_exit_task
    ADD CONSTRAINT contract_exit_task_status_check
        CHECK (status IN ('unassigned', 'in-progress', 'revision-requested', 'negotiating', 'confirmed')),
    ADD CONSTRAINT contract_exit_task_assignee_check CHECK ((status = 'unassigned') = (assignee_id IS NULL)),
    ADD CONSTRAINT contract_exit_task_confirmed_check
        CHECK (status <> 'confirmed' OR confirmed_at IS NOT NULL AND source_version IS NOT NULL);

UPDATE qtkd.contract_exit e SET status = CASE
    WHEN e.status = 'draft' THEN 'draft'
    WHEN EXISTS (SELECT 1 FROM qtkd.contract_exit_task t WHERE t.case_id = e.case_id AND t.stage = 'accounting' AND t.status = 'confirmed') THEN 'ready'
    WHEN EXISTS (SELECT 1 FROM qtkd.contract_exit_task t WHERE t.case_id = e.case_id AND t.status = 'negotiating') THEN 'negotiating'
    WHEN EXISTS (SELECT 1 FROM qtkd.contract_exit_task t WHERE t.case_id = e.case_id AND t.status = 'revision-requested') THEN 'revision-requested'
    WHEN EXISTS (SELECT 1 FROM qtkd.contract_exit_task t WHERE t.case_id = e.case_id AND t.stage = 'accounting')
     AND NOT EXISTS (SELECT 1 FROM qtkd.contract_exit_task t WHERE t.case_id = e.case_id AND t.stage <> 'accounting' AND t.status <> 'confirmed') THEN 'accounting'
    ELSE 'review' END;

ALTER TABLE qtkd.contract_exit
    ADD CONSTRAINT contract_exit_status_check
        CHECK (status IN ('draft', 'review', 'revision-requested', 'negotiating', 'accounting', 'ready'));
