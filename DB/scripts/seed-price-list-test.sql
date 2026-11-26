-- Demo contracts of demo.sales with no price list yet, for testing price list creation.
-- Idempotent: fixed ids, skipped when already present.
DO $$
DECLARE
  sales qtkd.user_account;
  demo record;
  cust qtkd.customer;
BEGIN
  SELECT * INTO sales FROM qtkd.user_account WHERE username = 'demo.sales';
  IF sales.user_account_id IS NULL THEN RAISE EXCEPTION 'Missing demo.sales'; END IF;

  FOR demo IN SELECT * FROM (VALUES
    ('de000000-0000-4000-8000-00000000c101'::uuid, 'KH-000005', 'Approved', '[Test lập BG] 1 - Nhiều dịch vụ',
     'DV-000001:DEMO-B03,DV-000002:DEMO-B03,DV-000006:DEMO-CFS,DV-000007:DEMO-KL,DV-000008:DEMO-CB01'),
    ('de000000-0000-4000-8000-00000000c102', 'KH-000007', 'Signed', '[Test lập BG] 2 - Một dịch vụ nhiều khu vực',
     'DV-000001:DEMO-B04,DV-000001:DEMO-ICD-CY,DV-000002:DEMO-CFS'),
    ('de000000-0000-4000-8000-00000000c103', 'KH-000012', 'Active', '[Test lập BG] 3 - Hợp đồng có hiệu lực',
     'DV-000001:DEMO-B01,DV-000002:DEMO-B01,DV-000006:DEMO-CFS'),
    ('de000000-0000-4000-8000-00000000c104', 'KH-000008', 'Approved', '[Test lập BG] 4 - Kho lạnh và cầu tàu',
     'DV-000007:DEMO-KL,DV-000008:DEMO-CB01'),
    ('de000000-0000-4000-8000-00000000c105', 'KH-000001', 'Approved', '[Test lập BG] 5 - Có khu vực tạm ngưng',
     'DV-000001:DEMO-B05,DV-000001:DEMO-B03,DV-000002:DEMO-B04'),
    ('de000000-0000-4000-8000-00000000c106', 'KH-000010', 'Approved', '[Test lập BG] 6 - Khách hàng tạm ngưng',
     'DV-000001:DEMO-B03')
  ) AS t(id, customer_code, status, title, items)
  LOOP
    CONTINUE WHEN EXISTS (SELECT 1 FROM qtkd.contract WHERE contract_id = demo.id);
    SELECT * INTO cust FROM qtkd.customer WHERE customer_code = demo.customer_code;
    IF cust.customer_id IS NULL THEN RAISE EXCEPTION 'Missing customer %', demo.customer_code; END IF;

    INSERT INTO qtkd.contract (contract_id, customer_id, customer_snapshot, title, contract_type, start_date, end_date,
      contract_value, payment_terms, content, status, owner_id, owning_department_id)
    VALUES (demo.id, cust.customer_id,
      jsonb_build_object('code', cust.customer_code, 'name', cust.customer_name, 'taxCode', cust.tax_code, 'address', cust.address,
        'representative', cust.legal_representative, 'contactName', cust.contact_name, 'email', cust.email, 'phone', cust.phone),
      demo.title, 'Dịch vụ logistics', DATE '2026-11-01', DATE '2027-12-31', 100000000,
      'Thanh toán trong 30 ngày (dữ liệu demo).', 'Nội dung giả lập phục vụ kiểm tra dữ liệu; không phải hợp đồng thực tế.',
      demo.status::qtkd.contract_status, sales.user_account_id, sales.department_id);

    INSERT INTO qtkd.contract_item (contract_id, service_id, area_id, area_name_snapshot)
    SELECT demo.id, s.service_id, a.area_id, a.area_name
    FROM unnest(string_to_array(demo.items, ',')) AS i(pair)
    JOIN qtkd.service s ON s.service_code = split_part(i.pair, ':', 1)
    JOIN qtkd.area a ON a.area_code = split_part(i.pair, ':', 2);

    IF (SELECT count(*) FROM qtkd.contract_item WHERE contract_id = demo.id) <> cardinality(string_to_array(demo.items, ',')) THEN
      RAISE EXCEPTION 'Missing service or area for %', demo.title;
    END IF;
  END LOOP;
END $$;

SELECT c.contract_code, c.title, c.status, cu.customer_name, count(i.contract_item_id) AS items,
  (SELECT count(*) FROM qtkd.price_list p WHERE p.contract_id = c.contract_id) AS price_lists
FROM qtkd.contract c
JOIN qtkd.customer cu USING (customer_id)
JOIN qtkd.contract_item i USING (contract_id)
WHERE c.contract_id::text LIKE 'de000000-0000-4000-8000-00000000c10%'
GROUP BY c.contract_id, cu.customer_name
ORDER BY c.contract_code;
