-- A pending price list may only be cancelled together with its contract; otherwise status rules are unchanged.
CREATE OR REPLACE FUNCTION qtkd.guard_price_list_content() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE changed boolean;
BEGIN
  IF NEW.owner_id <> OLD.owner_id OR NEW.created_by <> OLD.created_by OR NEW.price_list_code <> OLD.price_list_code
     OR NEW.contract_id <> OLD.contract_id OR NEW.version_no <> OLD.version_no
     OR NEW.parent_price_list_id IS DISTINCT FROM OLD.parent_price_list_id THEN
    RAISE EXCEPTION 'Price list identity, owner and version chain are immutable' USING ERRCODE = '23514';
  END IF;
  changed := (to_jsonb(NEW) - ARRAY['recipient_contact_id','status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason'])
    IS DISTINCT FROM (to_jsonb(OLD) - ARRAY['recipient_contact_id','status','version','updated_at','approved_at','applied_at','applied_from','applied_to','cancelled_by','cancelled_at','cancellation_reason']);
  IF OLD.status IN ('Cancelled', 'Superseded', 'Expired') AND NEW IS DISTINCT FROM OLD
     AND NOT (OLD.status IN ('Superseded','Expired') AND NOT changed AND NEW.status=OLD.status
       AND NEW.applied_from IS NOT DISTINCT FROM OLD.applied_from AND NEW.applied_at IS NOT DISTINCT FROM OLD.applied_at
       AND NEW.applied_to <= OLD.applied_to AND NEW.applied_to >= NEW.applied_from
       AND (to_jsonb(NEW)-'applied_to') = (to_jsonb(OLD)-'applied_to')) THEN
    RAISE EXCEPTION 'Ended price list is read-only' USING ERRCODE = '23514';
  END IF;
  IF changed AND OLD.status NOT IN ('Draft', 'RevisionRequested', 'Rejected') THEN
    RAISE EXCEPTION 'Price list content can only change in Draft, RevisionRequested or Rejected' USING ERRCODE = '23514';
  END IF;
  IF NEW.status <> OLD.status AND NOT (
    (OLD.status = 'Draft' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Submitted' AND NEW.status IN ('UnderReview', 'Draft')) OR
    (OLD.status = 'UnderReview' AND NEW.status IN ('Approved', 'RevisionRequested', 'Rejected')) OR
    (OLD.status IN ('Submitted', 'UnderReview') AND NEW.status = 'Cancelled'
      AND EXISTS (SELECT 1 FROM qtkd.contract WHERE contract_id = NEW.contract_id AND status = 'Cancelled')) OR
    (OLD.status = 'RevisionRequested' AND NEW.status IN ('Submitted', 'Cancelled')) OR
    (OLD.status = 'Rejected' AND NEW.status IN ('Draft','Cancelled')) OR
    (OLD.status = 'Approved' AND NEW.status IN ('Effective', 'Superseded', 'Expired')) OR
    (OLD.status = 'Effective' AND NEW.status IN ('Superseded', 'Expired'))) THEN
    RAISE EXCEPTION 'Invalid price list status transition % -> %', OLD.status, NEW.status USING ERRCODE = '23514';
  END IF;
  IF NEW.version NOT IN (OLD.version, OLD.version + 1) THEN RAISE EXCEPTION 'Invalid version' USING ERRCODE = '23514'; END IF;
  NEW.version := OLD.version + CASE WHEN changed OR NEW.version = OLD.version + 1 THEN 1 ELSE 0 END;
  NEW.updated_at := CURRENT_TIMESTAMP;
  RETURN NEW;
END;
$$;

-- Tells the customer a cancelled draft is void, only when the draft was ever handed over or emailed to them.
CREATE FUNCTION qtkd.notify_price_cancelled() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE sent record;
BEGIN
  SELECT m.channel, m.recipient, m.source_id INTO sent FROM mail_outbox m
  WHERE m.price_list_id=NEW.price_list_id AND m.purpose='PriceListDraft' AND m.party='customer' AND m.state='Sent'
  ORDER BY m.sent_at DESC NULLS LAST LIMIT 1;
  IF NOT FOUND THEN RETURN NEW; END IF;
  INSERT INTO mail_outbox(mail_outbox_id,record_type,price_list_id,purpose,party,channel,recipient,source_id,content_version,
    subject,body,state,attempts,next_attempt_at,created_by,created_at)
  VALUES(gen_random_uuid(),'PriceList',NEW.price_list_id,'PriceListCancelled','customer','Email',
    CASE WHEN sent.channel='Email' THEN sent.recipient ELSE '' END,sent.source_id,NEW.version,
    'Thông báo hủy bảng giá '||NEW.price_list_code,
    format('Bảng giá dự thảo %s (hiệu lực %s – %s) đã bị hủy và không còn giá trị. Lý do: %s',
      NEW.price_list_code,to_char(NEW.effective_from,'DD/MM/YYYY'),to_char(NEW.effective_to,'DD/MM/YYYY'),NEW.cancellation_reason),
    'Pending',0,clock_timestamp(),NEW.cancelled_by,clock_timestamp());
  RETURN NEW;
END;
$$;
CREATE TRIGGER price_cancellation_notice AFTER UPDATE OF status ON qtkd.price_list
FOR EACH ROW WHEN (NEW.status = 'Cancelled' AND OLD.status <> 'Cancelled') EXECUTE FUNCTION qtkd.notify_price_cancelled();

-- A cancelled contract closes its unapproved price lists: running approval rounds stop, the lists become Cancelled,
-- and the owner and pending approvers are told.
CREATE FUNCTION qtkd.cancel_contract_price_lists() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE p record; reason constant text := 'Hợp đồng bị hủy/chấm dứt'; actor uuid;
BEGIN
  FOR p IN SELECT * FROM price_list WHERE contract_id=NEW.contract_id
      AND status IN ('Draft','Submitted','UnderReview','RevisionRequested','Rejected') ORDER BY price_list_code FOR UPDATE LOOP
    actor := coalesce(NEW.cancelled_by, p.owner_id);
    INSERT INTO notification(recipient_id,record_type,record_id,content)
    SELECT DISTINCT s.assignee_id,'PriceList'::record_type,p.price_list_id,format('Bảng giá %s đã hủy do hợp đồng %s bị hủy. Dừng phê duyệt.',p.price_list_code,NEW.contract_code)
    FROM approval_step s JOIN approval_round r ON r.approval_round_id=s.approval_round_id
    WHERE r.price_list_id=p.price_list_id AND r.result='Running' AND s.decision IS NULL AND s.assignee_id IS NOT NULL
      AND s.step_status IN ('Pending','Reviewing');
    UPDATE approval_step s SET step_status='Skipped' FROM approval_round r
    WHERE r.approval_round_id=s.approval_round_id AND r.price_list_id=p.price_list_id AND r.result='Running' AND s.decision IS NULL;
    UPDATE approval_round SET result='Withdrawn',ended_at=clock_timestamp(),end_reason='DocumentCancelled'
    WHERE price_list_id=p.price_list_id AND result='Running';
    UPDATE price_list SET status='Cancelled',cancelled_by=actor,cancelled_at=clock_timestamp(),cancellation_reason=reason
    WHERE price_list_id=p.price_list_id;
    INSERT INTO audit_log(entity_type,entity_id,action,actor_id,acted_at,status_before,status_after,note,value_after)
    VALUES('PriceList',p.price_list_id,'PRICE_CANCELLED',actor,clock_timestamp(),p.status::text,'Cancelled',reason,
      jsonb_build_object('contractId',NEW.contract_id,'contractCode',NEW.contract_code));
    INSERT INTO notification(recipient_id,record_type,record_id,content)
    VALUES(p.owner_id,'PriceList',p.price_list_id,format('Bảng giá %s đã tự động hủy vì hợp đồng %s bị hủy.',p.price_list_code,NEW.contract_code));
  END LOOP;
  RETURN NEW;
END;
$$;
CREATE TRIGGER contract_cancels_price_lists AFTER UPDATE OF status ON qtkd.contract
FOR EACH ROW WHEN (NEW.status = 'Cancelled' AND OLD.status <> 'Cancelled') EXECUTE FUNCTION qtkd.cancel_contract_price_lists();
