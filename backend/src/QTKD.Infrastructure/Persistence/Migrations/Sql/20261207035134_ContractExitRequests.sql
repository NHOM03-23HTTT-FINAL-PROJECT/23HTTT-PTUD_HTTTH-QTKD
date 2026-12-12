CREATE TABLE qtkd.contract_exit (
    case_id uuid CONSTRAINT contract_exit_pkey PRIMARY KEY,
    code varchar(40) NOT NULL,
    contract_id uuid NOT NULL CONSTRAINT contract_exit_contract_fk REFERENCES qtkd.contract(contract_id) ON DELETE RESTRICT,
    owner_id uuid NOT NULL CONSTRAINT contract_exit_owner_fk REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
    kind varchar(20) NOT NULL CHECK (kind IN ('cancellation', 'termination')),
    title varchar(500) NOT NULL,
    requesting_party varchar(20) NOT NULL CHECK (requesting_party IN ('company', 'customer', 'both')),
    requested_on date NOT NULL,
    effective_on date NOT NULL CHECK (effective_on >= requested_on),
    reason varchar(4000) NOT NULL,
    status varchar(20) NOT NULL CHECK (status IN ('draft', 'review', 'ready')),
    version integer NOT NULL CHECK (version > 0)
);
CREATE UNIQUE INDEX contract_exit_code_key ON qtkd.contract_exit(code);
CREATE UNIQUE INDEX contract_exit_contract_id_key ON qtkd.contract_exit(contract_id);
CREATE INDEX contract_exit_owner_idx ON qtkd.contract_exit(owner_id);

CREATE TABLE qtkd.contract_exit_task (
    case_id uuid NOT NULL CONSTRAINT contract_exit_task_case_fk REFERENCES qtkd.contract_exit(case_id) ON DELETE RESTRICT,
    stage varchar(20) NOT NULL CHECK (stage IN ('legal', 'operations', 'accounting')),
    status varchar(24) NOT NULL CHECK (status IN ('unassigned', 'pending', 'in-progress', 'revision-requested', 'temporary', 'confirmed')),
    assignee_id uuid CONSTRAINT contract_exit_task_assignee_fk REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT,
    result jsonb,
    note varchar(4000),
    confirmed_at timestamptz,
    source_version varchar(128),
    history jsonb NOT NULL CHECK (jsonb_typeof(history) = 'array'),
    CONSTRAINT contract_exit_task_pkey PRIMARY KEY (case_id, stage),
    CHECK ((status = 'unassigned') = (assignee_id IS NULL)),
    CHECK (status <> 'temporary' OR stage = 'operations'),
    CHECK (status <> 'confirmed' OR confirmed_at IS NOT NULL AND source_version IS NOT NULL)
);
CREATE INDEX contract_exit_task_assignee_idx ON qtkd.contract_exit_task(assignee_id);

CREATE TABLE qtkd.contract_exit_file (
    file_id uuid CONSTRAINT contract_exit_file_pkey PRIMARY KEY,
    case_id uuid NOT NULL CONSTRAINT contract_exit_file_case_fk REFERENCES qtkd.contract_exit(case_id) ON DELETE RESTRICT,
    name varchar(255) NOT NULL,
    size bigint NOT NULL CHECK (size > 0),
    storage_key text NOT NULL,
    uploaded_by uuid NOT NULL CONSTRAINT contract_exit_file_uploader_fk REFERENCES qtkd.user_account(user_account_id) ON DELETE RESTRICT
);
CREATE INDEX contract_exit_file_case_idx ON qtkd.contract_exit_file(case_id);

ALTER TABLE qtkd.contract_exit ENABLE ROW LEVEL SECURITY;
ALTER TABLE qtkd.contract_exit_task ENABLE ROW LEVEL SECURITY;
ALTER TABLE qtkd.contract_exit_file ENABLE ROW LEVEL SECURITY;
DO $$
DECLARE browser_role text;
BEGIN
  FOR browser_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated') LOOP
    EXECUTE format('REVOKE ALL ON qtkd.contract_exit, qtkd.contract_exit_task, qtkd.contract_exit_file FROM %I', browser_role);
  END LOOP;
END;
$$;
