-- A price line prices a service; area_id stays only on lines created before areas were assigned by the Operations manager.

-- A line without an area may point at any item of its service.
CREATE OR REPLACE FUNCTION qtkd.guard_price_list_line() RETURNS trigger LANGUAGE plpgsql
SET search_path = pg_catalog, qtkd AS $$
DECLARE p qtkd.price_list; ci qtkd.contract_item;
BEGIN
  SELECT * INTO p FROM qtkd.price_list WHERE price_list_id = CASE WHEN TG_OP = 'DELETE' THEN OLD.price_list_id ELSE NEW.price_list_id END FOR SHARE;
  IF TG_OP = 'UPDATE' AND (to_jsonb(NEW) - ARRAY['is_open', 'applied_from', 'applied_to'])
     IS NOT DISTINCT FROM (to_jsonb(OLD) - ARRAY['is_open', 'applied_from', 'applied_to']) THEN
    RETURN NEW; -- synchronized columns only
  END IF;
  -- Lines of an already-decided list are frozen. Only the demo seed/import sets qtkd.history_import (SET LOCAL) to load history.
  IF p.status NOT IN ('Draft', 'RevisionRequested', 'Rejected')
     AND NOT (TG_OP = 'INSERT' AND coalesce(current_setting('qtkd.history_import', true), '') = 'on') THEN
    RAISE EXCEPTION 'Price lines can only change while the price list is Draft, RevisionRequested or Rejected' USING ERRCODE = '23514';
  END IF;
  IF TG_OP IN ('UPDATE', 'DELETE') AND EXISTS (SELECT 1 FROM qtkd.payment_statement_line WHERE price_list_line_id = OLD.price_list_line_id) THEN
    RAISE EXCEPTION 'A price line used by a payment statement cannot be changed; create a new version' USING ERRCODE = '23514';
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  IF TG_OP = 'UPDATE' AND NEW.price_list_id <> OLD.price_list_id THEN
    RAISE EXCEPTION 'Price line cannot move to another price list' USING ERRCODE = '23514';
  END IF;
  SELECT * INTO ci FROM qtkd.contract_item WHERE contract_item_id = NEW.contract_item_id;
  IF NOT FOUND OR ci.service_id <> NEW.service_id OR (NEW.area_id IS NOT NULL AND ci.area_id IS DISTINCT FROM NEW.area_id)
     OR (ci.contract_id <> p.contract_id AND NOT EXISTS (
          SELECT 1 FROM qtkd.contract a WHERE a.contract_id = ci.contract_id AND a.parent_contract_id = p.contract_id AND a.document_type = 'Appendix')) THEN
    RAISE EXCEPTION 'Price line service and area must belong to the contract' USING ERRCODE = '23514';
  END IF;
  NEW.contract_id := p.contract_id;
  NEW.is_open := p.status IN ('Draft', 'Submitted', 'UnderReview', 'RevisionRequested', 'Rejected');
  RETURN NEW;
END;
$$;

-- Look prices up by the exact area first, then by the service.
CREATE OR REPLACE FUNCTION qtkd.reconcile_price_billing(pid uuid, last_affected date) RETURNS void
LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE p price_list; item record; detail text; new_price numeric; lookup_line uuid;
BEGIN
    PERFORM 1 FROM contract c JOIN price_list v USING(contract_id) WHERE v.price_list_id=pid FOR UPDATE OF c;
    IF EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_CHECKED') THEN RETURN; END IF;
    SELECT * INTO STRICT p FROM price_list WHERE price_list_id=pid;
    IF coalesce(nullif(current_setting('qtkd.price_billing_source',true),''),'qtkd.payment_statement_line') <> 'qtkd.payment_statement_line' THEN
        RAISE EXCEPTION 'BILLING_SOURCE_UNAVAILABLE' USING ERRCODE='55000';
    END IF;
    FOR item IN SELECT sl.payment_statement_line_id AS line_id, sl.unit_price, sl.price_list_line_id, vl.volume_line_id, (vl.performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date AS occurred_on,
            vl.service_id,vl.area_id,st.billing_period,st.status,st.payment_statement_id AS statement_id
        FROM payment_statement_line sl JOIN payment_statement st USING(payment_statement_id)
        JOIN volume_line vl USING(volume_line_id)
        WHERE st.contract_id=p.contract_id AND st.status NOT IN ('Rejected','Cancelled')
          AND EXISTS (SELECT 1 FROM price_list_line l WHERE l.price_list_id=pid AND l.service_id=vl.service_id AND (l.area_id IS NULL OR l.area_id=vl.area_id))
          AND ((vl.performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date BETWEEN p.effective_from AND last_affected OR ((vl.performed_at AT TIME ZONE 'Asia/Ho_Chi_Minh')::date IS NULL
            AND st.billing_period BETWEEN to_char(p.effective_from,'YYYY-MM') AND to_char(last_affected,'YYYY-MM'))) LOOP
        SELECT l.price_list_line_id,l.unit_price INTO lookup_line,new_price FROM price_list pl JOIN price_list_line l USING(price_list_id)
        WHERE pl.contract_id=p.contract_id AND l.service_id=item.service_id AND (l.area_id IS NULL OR l.area_id=item.area_id)
          AND item.occurred_on BETWEEN pl.applied_from AND pl.applied_to
        ORDER BY l.area_id IS NULL LIMIT 1;
        IF item.occurred_on IS NOT NULL AND lookup_line=item.price_list_line_id AND new_price=item.unit_price THEN CONTINUE; END IF;
        detail := format('Kế toán đối chiếu dòng sản lượng %s, kỳ %s, ngày %s, đơn giá đã lưu %s, tra lại %s. Trạng thái bảng thanh toán %s.',
            item.volume_line_id,item.billing_period,coalesce(item.occurred_on::text,'chưa có ngày phát sinh'),
            item.unit_price,CASE WHEN item.occurred_on IS NULL THEN 'chờ ngày phát sinh' ELSE coalesce(new_price::text,'thiếu giá') END,item.status);
        PERFORM queue_price_accounting_notice(pid,'price:review:'||pid||':'||item.line_id,detail);
        INSERT INTO audit_log(entity_type,entity_id,action,note,value_after) VALUES ('PriceList',pid,'PRICE_BILLING_REVIEW',detail,
            jsonb_build_object('statementId',item.statement_id,'lineId',item.line_id,'volumeLineId',item.volume_line_id,
                'occurredOn',item.occurred_on,'storedPrice',item.unit_price,'lookupLineId',lookup_line,'lookupPrice',new_price));
    END LOOP;
    INSERT INTO audit_log(entity_type,entity_id,action,value_after) VALUES
        ('PriceList',pid,'PRICE_BILLING_CHECKED',jsonb_build_object('through',last_affected));
EXCEPTION WHEN OTHERS THEN
    IF NOT EXISTS (SELECT 1 FROM audit_log WHERE entity_type='PriceList' AND entity_id=pid AND action='PRICE_BILLING_PENDING') THEN
        INSERT INTO audit_log(entity_type,entity_id,action,value_after) VALUES
            ('PriceList',pid,'PRICE_BILLING_PENDING',jsonb_build_object('through',last_affected,'sqlState',SQLSTATE));
    END IF;
END;
$$;
