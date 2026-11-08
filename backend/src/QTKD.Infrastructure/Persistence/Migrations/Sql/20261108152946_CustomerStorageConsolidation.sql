-- EF runs this migration atomically. Deploy during a maintenance window: old API
-- instances must stop writing the customer-specific tables before schema upgrade.
ALTER TABLE qtkd.customer
  ADD COLUMN created_at TIMESTAMPTZ(6),
  ADD COLUMN created_by UUID,
  ADD COLUMN profile_updated_at TIMESTAMPTZ(6),
  ADD COLUMN service_groups TEXT[] NOT NULL DEFAULT ARRAY[]::TEXT[];
ALTER TABLE qtkd.customer ADD CONSTRAINT customer_created_by_fkey
  FOREIGN KEY (created_by) REFERENCES qtkd.user_account(user_id) ON DELETE RESTRICT;
ALTER TABLE qtkd.notification ADD COLUMN source_event_key VARCHAR(180);
CREATE UNIQUE INDEX notification_source_event_recipient_key
  ON qtkd.notification(source_event_key,recipient_id) WHERE source_event_key IS NOT NULL;

-- Moving storage is not a business edit. Do not increment versions or invent
-- creation metadata for legacy customers that never had a profile row.
ALTER TABLE qtkd.customer DISABLE TRIGGER customer_guard;
UPDATE qtkd.customer c SET service_groups=p.service_groups, created_at=p.created_at,
  created_by=p.created_by, profile_updated_at=p.updated_at
FROM qtkd.customer_profile_data p WHERE p.customer_id=c.customer_id;
ALTER TABLE qtkd.customer ENABLE TRIGGER customer_guard;

LOCK TABLE qtkd.idempotency_request IN SHARE ROW EXCLUSIVE MODE;
DO $$ BEGIN
  IF EXISTS (
    SELECT 1 FROM qtkd.customer_operation c JOIN qtkd.idempotency_request r
      ON r.actor_id=c.actor_id AND r.operation='customer:'||c.operation AND r.key=c.request_key
    WHERE r.fingerprint IS DISTINCT FROM c.request_hash
       OR r.response IS DISTINCT FROM jsonb_build_object('customerId',c.customer_id,'result',c.response)
  ) THEN
    RAISE EXCEPTION 'Shared idempotency data conflicts with a customer receipt; review before upgrade' USING ERRCODE='23505';
  END IF;
END $$;
INSERT INTO qtkd.idempotency_request(actor_id,operation,key,fingerprint,response,created_at)
SELECT actor_id,'customer:'||operation,request_key,request_hash,
  jsonb_build_object('customerId',customer_id,'result',response),created_at
FROM qtkd.customer_operation
ON CONFLICT(actor_id,operation,key) DO NOTHING;

-- Copy unresolved requests only when all configured departments have real active
-- recipients. Otherwise refuse the upgrade instead of silently discarding them.
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM qtkd.customer_status_outbox
    WHERE status IN ('Pending','Failed') AND jsonb_typeof(payload->'departments') IS DISTINCT FROM 'array') THEN
    RAISE EXCEPTION 'A legacy customer notification has invalid routing; resolve it before upgrade';
  END IF;
END $$;
CREATE TEMP TABLE customer_notification_routing ON COMMIT DROP AS
SELECT o.decision_id, CASE lower(target.department)
  WHEN 'kinh doanh' THEN 'KD' WHEN 'kd' THEN 'KD'
  WHEN 'khai thác' THEN 'KT' WHEN 'kt' THEN 'KT'
  WHEN 'kế toán' THEN 'KTOAN' WHEN 'ktoan' THEN 'KTOAN'
  WHEN 'pháp chế' THEN 'PC' WHEN 'pc' THEN 'PC' END AS department_code
FROM qtkd.customer_status_outbox o
CROSS JOIN LATERAL jsonb_array_elements_text(o.payload->'departments') target(department)
WHERE o.status IN ('Pending','Failed');
DO $$ BEGIN
  IF EXISTS (SELECT 1 FROM customer_notification_routing route
    WHERE route.department_code IS NULL OR NOT EXISTS (
      SELECT 1 FROM qtkd.user_account u JOIN qtkd.department d USING(department_id)
      WHERE d.code=route.department_code AND u.status='Active')) THEN
    RAISE EXCEPTION 'A legacy customer notification has no valid recipient; resolve it before upgrade';
  END IF;
END $$;
INSERT INTO qtkd.notification(recipient_id,record_type,record_id,content,is_read,send_status,created_at,source_event_key)
SELECT DISTINCT u.user_id,'Customer'::qtkd.record_type,c.customer_id,
  'Khách hàng '||c.customer_code||' đã được '||
    CASE WHEN decision.decision_type='Suspend' THEN 'tạm ngưng' ELSE 'kích hoạt lại' END||
    '. Vui lòng phối hợp với phòng Kinh doanh theo phạm vi công việc.',
  false,'Pending'::qtkd.send_status,o.created_at,'customer:decision:'||o.decision_id::text
FROM customer_notification_routing route
JOIN qtkd.customer_status_outbox o USING(decision_id)
JOIN qtkd.customer_status_decision decision USING(decision_id)
JOIN qtkd.customer c ON c.customer_id=decision.customer_id
JOIN qtkd.department dept ON dept.code=route.department_code
JOIN qtkd.user_account u ON u.department_id=dept.department_id AND u.status='Active'
ON CONFLICT(source_event_key,recipient_id) WHERE source_event_key IS NOT NULL DO NOTHING;

-- Preserve retired delegation and queue records as explicit migration audit events.
-- NULL actor distinguishes this storage migration from a user's business decision.
INSERT INTO qtkd.audit_log(entity_type,entity_id,action,actor_id,acted_at,value_before,value_after,note)
SELECT 'CustomerDelegation',d.delegation_id,'CUSTOMER_DELEGATION_RETIRED',NULL,CURRENT_TIMESTAMP,
  to_jsonb(d),'{"permissionModel":"SalesManagerRole","retired":true}'::jsonb,
  'Migration: kết thúc cơ chế ủy quyền cá nhân; giữ nguyên lịch sử cấp/thu hồi.'
FROM qtkd.customer_status_delegation d;
INSERT INTO qtkd.audit_log(entity_type,entity_id,action,actor_id,acted_at,value_before,value_after,note)
SELECT 'CustomerNotificationMigration',o.decision_id,'CUSTOMER_NOTIFICATION_QUEUE_MIGRATED',NULL,CURRENT_TIMESTAMP,
  to_jsonb(o),jsonb_build_object('storage','notification',
    'sourceEventKey',CASE WHEN o.status='Sent' THEN NULL
      WHEN jsonb_array_length(o.payload->'departments')=0 THEN NULL ELSE 'customer:decision:'||o.decision_id::text END,
    'migrationDisposition',CASE WHEN o.status='Sent' THEN 'PreviouslyTransferred'
      WHEN jsonb_array_length(o.payload->'departments')=0 THEN 'NoApplicableRouting' ELSE 'Queued' END),
  'Migration: chuyển hàng đợi customer sang Notifications; yêu cầu đã chuyển trước đây không được gửi lại.'
FROM qtkd.customer_status_outbox o;

DROP TABLE qtkd.customer_operation;
DROP TABLE qtkd.customer_profile_data;
DROP TABLE qtkd.customer_status_delegation;
DROP TABLE qtkd.customer_status_outbox;
