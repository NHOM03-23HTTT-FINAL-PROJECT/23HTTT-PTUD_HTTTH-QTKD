-- EF Core history table: same protection as every other qtkd table. Created by EF before the first migration.
ALTER TABLE qtkd.ef_migrations_history ENABLE ROW LEVEL SECURITY;
REVOKE ALL ON TABLE qtkd.ef_migrations_history FROM PUBLIC;
DO $$
BEGIN
  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'anon') THEN
    EXECUTE 'REVOKE ALL ON TABLE qtkd.ef_migrations_history FROM anon';
  END IF;
  IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'authenticated') THEN
    EXECUTE 'REVOKE ALL ON TABLE qtkd.ef_migrations_history FROM authenticated';
  END IF;
END $$;
