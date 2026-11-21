-- EF Core owns the qtkd schema; the old Prisma history table is no longer read.
DROP TABLE IF EXISTS qtkd._prisma_migrations;
