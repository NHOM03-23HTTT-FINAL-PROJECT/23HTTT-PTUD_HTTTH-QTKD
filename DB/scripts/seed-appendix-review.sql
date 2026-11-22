-- Demo appendices waiting for business and legal review, one per parent contract.
-- Idempotent: fixed ids, skipped when already present. Remove with cleanup-appendix-review.sql.
DO $$
DECLARE
  parent qtkd.contract;
  sales uuid; manager uuid; legal uuid;
  demo record;
  round_id uuid;
BEGIN
  SELECT user_account_id INTO sales FROM qtkd.user_account WHERE username = 'demo.sales';
  SELECT user_account_id INTO manager FROM qtkd.user_account WHERE username = 'demo.sales.manager';
  SELECT user_account_id INTO legal FROM qtkd.user_account WHERE username = 'demo.legal';
  IF sales IS NULL OR manager IS NULL OR legal IS NULL THEN
    RAISE EXCEPTION 'Missing demo users';
  END IF;

  FOR demo IN SELECT * FROM (VALUES
    ('de000000-0000-4000-8000-00000000a005'::uuid, 'HD-000045', DATE '2027-01-01', '[Demo rà soát] Rút ngắn hạn thanh toán', 'terms',
     'Thanh toán trong 15 ngày kể từ ngày nhận hóa đơn.', 'Khách hàng đề nghị rút ngắn thời hạn thanh toán.', 'sales-pending'),
    ('de000000-0000-4000-8000-00000000a006'::uuid, 'HD-000066', DATE '2027-01-01', '[Demo rà soát] Bổ sung phụ phí ngoài giờ', 'other',
     'Áp dụng phụ phí 10% cho tác nghiệp ngoài giờ hành chính.', 'Bổ sung phụ phí tác nghiệp ngoài giờ.', 'sales-reviewing'),
    ('de000000-0000-4000-8000-00000000a003'::uuid, 'HD-000001', DATE '2027-01-01', '[Demo rà soát] Điều chỉnh điều khoản phạt chậm thanh toán', 'terms',
     'Phạt chậm thanh toán 0,05%/ngày trên số tiền chậm trả.', 'Thống nhất mức phạt chậm thanh toán mới.', 'legal-pending'),
    ('de000000-0000-4000-8000-00000000a007'::uuid, 'HD-000071', DATE '2026-12-01', '[Demo rà soát] Cập nhật điều khoản bất khả kháng', 'terms',
     'Bổ sung dịch bệnh và sự cố hệ thống cảng vào trường hợp bất khả kháng.', 'Cập nhật điều khoản bất khả kháng theo đề nghị khách hàng.', 'legal-unassigned')
  ) AS t(id, parent_code, effective_from, title, kind, after_text, reason, stage)
  LOOP
    CONTINUE WHEN EXISTS (SELECT 1 FROM qtkd.contract WHERE contract_id = demo.id);
    SELECT * INTO parent FROM qtkd.contract WHERE contract_code = demo.parent_code AND document_type = 'Contract';
    IF parent.contract_id IS NULL OR demo.effective_from NOT BETWEEN parent.start_date AND parent.end_date THEN
      RAISE EXCEPTION 'Parent % missing or % outside its term', demo.parent_code, demo.effective_from;
    END IF;
    IF EXISTS (SELECT 1 FROM qtkd.contract WHERE parent_contract_id = parent.contract_id AND status IN ('Submitted', 'UnderReview')) THEN
      RAISE EXCEPTION 'Parent % already has an appendix in review', demo.parent_code;
    END IF;

    INSERT INTO qtkd.contract (contract_id, contract_code, document_type, parent_contract_id, customer_id, customer_snapshot,
      title, contract_type, start_date, end_date, contract_value, payment_terms, content, status, owner_id, owning_department_id)
    VALUES (demo.id, 'PL-' || lpad(nextval('qtkd.appendix_code_seq')::text, 6, '0'), 'Appendix', parent.contract_id,
      parent.customer_id, parent.customer_snapshot, demo.title, parent.contract_type, demo.effective_from, parent.end_date,
      parent.contract_value, parent.payment_terms, demo.after_text, 'Draft', sales, parent.owning_department_id);

    INSERT INTO qtkd.contract_appendix_detail (contract_id, created_by, adjustment_types, effective_from, service_changes,
      terms_before, terms_after, other_name, other_before, other_after, reason)
    VALUES (demo.id, sales, jsonb_build_array(demo.kind), demo.effective_from, '[]'::jsonb,
      CASE WHEN demo.kind = 'terms' THEN parent.payment_terms END, CASE WHEN demo.kind = 'terms' THEN demo.after_text END,
      CASE WHEN demo.kind = 'other' THEN 'Phụ phí ngoài giờ' END, CASE WHEN demo.kind = 'other' THEN 'Chưa áp dụng phụ phí' END,
      CASE WHEN demo.kind = 'other' THEN demo.after_text END, demo.reason);

    UPDATE qtkd.contract SET status = CASE WHEN demo.stage = 'sales-pending' THEN 'Submitted' ELSE 'UnderReview' END::qtkd.contract_status
    WHERE contract_id = demo.id;

    round_id := gen_random_uuid();
    INSERT INTO qtkd.approval_round (approval_round_id, record_type, contract_id, record_version, round_no, submitted_by, record_snapshot)
    VALUES (round_id, 'Contract', demo.id, 1, 1, sales,
      jsonb_build_object('title', demo.title, 'content', demo.after_text,
        'workflow', jsonb_build_object('version', 1, 'stages', jsonb_build_array('SalesManager', 'LegalStaff', 'BoardMember'))));

    INSERT INTO qtkd.approval_step (approval_round_id, step_name, step_order, assignee_id, assigned_at, accepted_at, step_status, decision, comment, decided_by, decided_at)
    VALUES (round_id, 'Rà soát kinh doanh', 1, manager, now(),
      CASE WHEN demo.stage <> 'sales-pending' THEN now() END,
      CASE demo.stage WHEN 'sales-pending' THEN 'Pending' WHEN 'sales-reviewing' THEN 'Reviewing' ELSE 'Completed' END::qtkd.approval_step_status,
      CASE WHEN demo.stage LIKE 'legal-%' THEN 'Approve'::qtkd.approval_decision END,
      CASE WHEN demo.stage LIKE 'legal-%' THEN 'Phù hợp nhu cầu kinh doanh.' END,
      CASE WHEN demo.stage LIKE 'legal-%' THEN manager END,
      CASE WHEN demo.stage LIKE 'legal-%' THEN now() END);

    INSERT INTO qtkd.approval_step (approval_round_id, step_name, step_order, assignee_id, assigned_at, step_status)
    VALUES (round_id, 'Rà soát pháp lý', 2,
      CASE WHEN demo.stage = 'legal-pending' THEN legal END,
      CASE WHEN demo.stage = 'legal-pending' THEN now() END,
      CASE WHEN demo.stage = 'legal-pending' THEN 'Pending' ELSE 'NotStarted' END::qtkd.approval_step_status);

    INSERT INTO qtkd.approval_step (approval_round_id, step_name, step_order, step_status)
    VALUES (round_id, 'Phê duyệt', 3, 'NotStarted');
  END LOOP;
END $$;

SELECT c.contract_code, p.contract_code AS parent, c.status, s.step_name, s.step_status, u.username AS assignee
FROM qtkd.contract c
JOIN qtkd.contract p ON p.contract_id = c.parent_contract_id
JOIN qtkd.approval_round r ON r.contract_id = c.contract_id
JOIN qtkd.approval_step s ON s.approval_round_id = r.approval_round_id
LEFT JOIN qtkd.user_account u ON u.user_account_id = s.assignee_id
WHERE c.contract_id::text LIKE 'de000000-0000-4000-8000-00000000a%'
ORDER BY c.contract_code, s.step_order;
