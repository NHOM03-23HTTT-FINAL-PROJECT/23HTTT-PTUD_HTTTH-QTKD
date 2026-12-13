-- PostgreSQL cannot use a newly added enum value before this migration commits.
ALTER TYPE qtkd.user_role ADD VALUE IF NOT EXISTS 'AccountingManager' AFTER 'Accountant';
