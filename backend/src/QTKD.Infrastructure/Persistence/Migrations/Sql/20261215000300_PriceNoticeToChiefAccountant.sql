-- Price notices go to the chief accountant only; accounting staff cannot open price lists.
CREATE OR REPLACE FUNCTION qtkd.price_accounting_notice(pid uuid, event_key text, message text) RETURNS integer
LANGUAGE plpgsql SET search_path = pg_catalog,qtkd AS $$
DECLARE delivered integer;
BEGIN
    INSERT INTO notification(recipient_id,record_type,record_id,content,source_event_key,send_status)
    SELECT u.user_account_id,'PriceList',pid,message,event_key,'Sent' FROM user_account u JOIN department d USING(department_id)
    WHERE d.code='KTOAN' AND u.role='AccountingManager' AND u.status='Active'
        AND EXISTS (SELECT 1 FROM role_permission p WHERE p.role=u.role AND p.permission_code='prices.view')
    ON CONFLICT DO NOTHING;
    GET DIAGNOSTICS delivered = ROW_COUNT;
    RETURN delivered;
END;
$$;
