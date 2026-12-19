-- A terminated contract closes its unfinished price lists the same way a cancelled one does.
CREATE OR REPLACE FUNCTION qtkd.guard_price_list_content()
 RETURNS trigger
 LANGUAGE plpgsql
 SET search_path TO 'pg_catalog', 'qtkd'
AS $function$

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

      AND EXISTS (SELECT 1 FROM qtkd.contract WHERE contract_id = NEW.contract_id AND status IN ('Cancelled', 'Terminated'))) OR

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

$function$;

CREATE OR REPLACE FUNCTION qtkd.cancel_contract_price_lists() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE p record; ended constant text := CASE WHEN NEW.status = 'Terminated' THEN 'chấm dứt' ELSE 'hủy' END;
  reason constant text := 'Hợp đồng bị hủy/chấm dứt'; actor uuid;
BEGIN
  FOR p IN SELECT * FROM price_list WHERE contract_id=NEW.contract_id
      AND status IN ('Draft','Submitted','UnderReview','RevisionRequested','Rejected') ORDER BY price_list_code FOR UPDATE LOOP
    actor := coalesce(NEW.cancelled_by, p.owner_id);
    INSERT INTO notification(recipient_id,record_type,record_id,content)
    SELECT DISTINCT s.assignee_id,'PriceList'::record_type,p.price_list_id,format('Bảng giá %s đã hủy do hợp đồng %s bị %s. Dừng phê duyệt.',p.price_list_code,NEW.contract_code,ended)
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
    VALUES(p.owner_id,'PriceList',p.price_list_id,format('Bảng giá %s đã tự động hủy vì hợp đồng %s bị %s.',p.price_list_code,NEW.contract_code,ended));
  END LOOP;
  RETURN NEW;
END;
$$;

DROP TRIGGER contract_cancels_price_lists ON qtkd.contract;
CREATE TRIGGER contract_cancels_price_lists AFTER UPDATE OF status ON qtkd.contract
FOR EACH ROW WHEN (NEW.status IN ('Cancelled', 'Terminated') AND OLD.status NOT IN ('Cancelled', 'Terminated'))
EXECUTE FUNCTION qtkd.cancel_contract_price_lists();
