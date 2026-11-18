CREATE SEQUENCE qtkd.appendix_code_seq AS bigint MINVALUE 1 MAXVALUE 999999 START WITH 1 NO CYCLE;

-- Keep existing codes and URLs unchanged. Reserve every existing six-digit PL code,
-- even if imported through a different document type, since contract_code is globally unique.
WITH existing AS (
    SELECT COALESCE(MAX(substring(contract_code FROM 4)::bigint), 0) AS last_number
    FROM qtkd.contract
    WHERE contract_code ~ '^PL-[0-9]{6}$'
)
SELECT setval('qtkd.appendix_code_seq', GREATEST(last_number, 1), last_number >= 1)
FROM existing;
