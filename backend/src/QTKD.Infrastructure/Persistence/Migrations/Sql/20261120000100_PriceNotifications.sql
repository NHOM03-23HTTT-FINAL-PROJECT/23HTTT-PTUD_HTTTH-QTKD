-- Status notifications are committed with the legal status transition, then sent over their own channels.
CREATE UNIQUE INDEX mail_outbox_price_notice_key ON qtkd.mail_outbox(price_list_id,content_version,purpose)
WHERE purpose IN ('PriceListEffective','PriceListSuperseded','PriceListExpired');

CREATE FUNCTION qtkd.notify_price_transition() RETURNS trigger LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE purpose_name text; message text; target record;
BEGIN
  IF NEW.status=OLD.status OR NEW.status NOT IN ('Effective','Superseded','Expired') THEN RETURN NEW; END IF;
  purpose_name := 'PriceList'||NEW.status::text;
  message := CASE NEW.status
    WHEN 'Effective' THEN format('Bảng giá %s (phiên bản %s) có hiệu lực từ %s đến %s.',NEW.price_list_code,NEW.version_no,NEW.effective_from,NEW.effective_to)
    WHEN 'Superseded' THEN format('Bảng giá %s (phiên bản %s) đã bị thay thế. %s',NEW.price_list_code,NEW.version_no,
      CASE WHEN NEW.applied_to IS NULL THEN 'Chưa có kỳ áp dụng.' ELSE 'Áp dụng đến '||NEW.applied_to||'.' END)
    ELSE format('Bảng giá %s (phiên bản %s) hết hiệu lực. Thời hạn đã duyệt từ %s đến %s.',NEW.price_list_code,NEW.version_no,NEW.effective_from,NEW.effective_to) END;
  SELECT m.source_id,m.recipient INTO target FROM mail_outbox m WHERE m.price_list_id=NEW.price_list_id
    AND m.content_version=NEW.version AND m.purpose='PriceListOfficial' AND m.party='customer' AND m.state='Sent' LIMIT 1;
  INSERT INTO mail_outbox(mail_outbox_id,record_type,price_list_id,purpose,party,channel,recipient,source_id,content_version,
    subject,body,state,attempts,next_attempt_at)
    VALUES(gen_random_uuid(),'PriceList',NEW.price_list_id,purpose_name,'customer','Email',coalesce(target.recipient,''),
      coalesce(target.source_id,NEW.recipient_contact_id),NEW.version,'Thông báo bảng giá '||NEW.price_list_code,message,'Pending',0,clock_timestamp())
    ON CONFLICT DO NOTHING;
  PERFORM queue_price_accounting_notice(NEW.price_list_id,'price:status:'||NEW.price_list_id||':'||NEW.status::text,message);
  RETURN NEW;
END;
$$;
CREATE TRIGGER price_transition_notice AFTER UPDATE OF status ON qtkd.price_list
FOR EACH ROW EXECUTE FUNCTION qtkd.notify_price_transition();

CREATE FUNCTION qtkd.price_calendar_tick() RETURNS void LANGUAGE plpgsql SET search_path=pg_catalog,qtkd AS $$
DECLARE today date := (clock_timestamp() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date;
BEGIN
  UPDATE price_list SET status='Expired' WHERE status='Effective' AND effective_to<today;
  -- One reminder per effective appendix, price chain and Sales recipient, including after a restart.
  INSERT INTO notification(recipient_id,record_type,record_id,content,source_event_key,send_status)
  SELECT u.user_account_id,'PriceList',p.price_list_id,
    format('Phụ lục %s có hiệu lực từ %s. Kiểm tra và tạo phiên bản mới cho bảng giá %s.',a.contract_code,d.effective_from,p.price_list_code),
    'price:appendix:'||a.contract_id||':'||price_chain_root(p.price_list_id),'Sent'
  FROM contract a JOIN contract_appendix_detail d ON d.contract_id=a.contract_id
  JOIN price_list p ON p.contract_id=a.parent_contract_id AND p.status IN ('Approved','Effective')
  JOIN department dept ON dept.code='KD' JOIN user_account u ON u.department_id=dept.department_id AND u.status='Active'
  WHERE a.document_type='Appendix' AND a.status IN ('Active','Signed') AND d.effective_from<=today
    AND (d.applicable_until IS NULL OR d.applicable_until>=today)
    AND (EXISTS(SELECT 1 FROM jsonb_array_elements(d.service_changes) change
                  WHERE coalesce(change->>'operation',change->>'Operation')='add')
         OR (d.adjustment_types ? 'other' AND coalesce(d.other_name,'') ~* '(đơn giá|bảng giá|unit price|pricing)'))
    AND NOT EXISTS(SELECT 1 FROM price_list newer WHERE newer.parent_price_list_id=p.price_list_id AND newer.status IN ('Approved','Effective'))
    AND p.appendix_contract_id IS DISTINCT FROM a.contract_id
  ON CONFLICT DO NOTHING;
END;
$$;
