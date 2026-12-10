-- D13 · Hàng đã gửi trả lại khách trước quy tắc D13 vẫn tính là hàng cách ly.
-- Từ bản 14, resolve_return tự gỡ khi nhân viên đơn ghi gửi trả. Các hồ sơ đã gửi trả trước đó không tự sửa.
-- Trên bản sao botzone_baseline_test_claude_ux, câu 1 tìm ra 2 dòng (PAG001, PAG005). Câu 2 đã gỡ cả hai, chạy lại câu 1 thì không còn dòng nào.
-- Claude chưa chạy câu nào trên database botzone. Khang chạy câu 1 trước; chỉ chạy câu 2 nếu Khang đồng ý với danh sách câu 1 trả về.

-- 1. KIỂM TRA (chỉ đọc): hàng đã gửi trả lại khách nhưng vẫn tính là hàng cách ly, do gửi trả trước quy tắc D13.
WITH sent AS (
  SELECT r.id FROM return_requests r
  WHERE r.state='rejected' AND (r.inspection_result::jsonb ? 'sendBack'
    OR EXISTS(SELECT 1 FROM audit_events e WHERE e.entity_type='return' AND e.action='return_rejected_goods' AND e.entity_id=r.id::text))
), holds AS (
  -- Hồ sơ đang giữ hàng ở cửa hàng: kho đã nhận lại, hoặc từ chối sau kiểm mà chưa gửi trả.
  SELECT ru.order_item_unit_amount_id unit_amount, ru.inventory_unit_id unit
  FROM return_requests r JOIN return_items ri ON ri.return_request_id=r.id JOIN return_item_units ru ON ru.return_item_id=ri.id
  WHERE r.state IN('received','inspected','credited','closed')
     OR (r.state='rejected' AND r.inspection_result::jsonb ? 'condition' AND r.id NOT IN(SELECT id FROM sent))
),
stale_rows AS (
  SELECT DISTINCT q.id FROM inventory_quarantine q
  JOIN return_item_units ru ON ru.order_item_unit_amount_id=q.order_item_unit_amount_id
  JOIN return_items ri ON ri.id=ru.return_item_id
  WHERE ri.return_request_id IN(SELECT id FROM sent) AND q.state='quarantine' AND q.order_item_unit_amount_id NOT IN(SELECT unit_amount FROM holds)
), stale_units AS (
  SELECT DISTINCT u.id FROM inventory_units u
  JOIN return_item_units ru ON ru.inventory_unit_id=u.id
  JOIN return_items ri ON ri.id=ru.return_item_id
  WHERE ri.return_request_id IN(SELECT id FROM sent) AND u.custody_status='quarantine' AND u.id NOT IN(SELECT unit FROM holds WHERE unit IS NOT NULL)
)
SELECT 'inventory_quarantine' bang,q.id,(SELECT string_agg(DISTINCT o.order_no,', ') FROM return_item_units ru JOIN orders o ON o.id=(SELECT order_id FROM order_items oi WHERE oi.id=ru.order_item_id) WHERE ru.order_item_unit_amount_id=q.order_item_unit_amount_id) don,v.sku,q.quantity
FROM inventory_quarantine q JOIN inventory_lots l ON l.id=q.lot_id JOIN product_variants v ON v.id=l.variant_id WHERE q.id IN(SELECT id FROM stale_rows)
UNION ALL
SELECT 'inventory_units',u.id,(SELECT string_agg(DISTINCT o.order_no,', ') FROM return_item_units ru JOIN orders o ON o.id=(SELECT order_id FROM order_items oi WHERE oi.id=ru.order_item_id) WHERE ru.inventory_unit_id=u.id),v.sku,1
FROM inventory_units u JOIN inventory_lots l ON l.id=u.lot_id JOIN product_variants v ON v.id=l.variant_id WHERE u.id IN(SELECT id FROM stale_units);

-- 2. SỬA (chỉ chạy khi Khang đồng ý, trong một giao dịch): gỡ đúng các dòng câu 1 liệt kê.
BEGIN;
CREATE TEMP TABLE d13_fix ON COMMIT DROP AS
WITH sent AS (
  SELECT r.id FROM return_requests r
  WHERE r.state='rejected' AND (r.inspection_result::jsonb ? 'sendBack'
    OR EXISTS(SELECT 1 FROM audit_events e WHERE e.entity_type='return' AND e.action='return_rejected_goods' AND e.entity_id=r.id::text))
), holds AS (
  -- Hồ sơ đang giữ hàng ở cửa hàng: kho đã nhận lại, hoặc từ chối sau kiểm mà chưa gửi trả.
  SELECT ru.order_item_unit_amount_id unit_amount, ru.inventory_unit_id unit
  FROM return_requests r JOIN return_items ri ON ri.return_request_id=r.id JOIN return_item_units ru ON ru.return_item_id=ri.id
  WHERE r.state IN('received','inspected','credited','closed')
     OR (r.state='rejected' AND r.inspection_result::jsonb ? 'condition' AND r.id NOT IN(SELECT id FROM sent))
),
stale_rows AS (
  SELECT DISTINCT q.id FROM inventory_quarantine q
  JOIN return_item_units ru ON ru.order_item_unit_amount_id=q.order_item_unit_amount_id
  JOIN return_items ri ON ri.id=ru.return_item_id
  WHERE ri.return_request_id IN(SELECT id FROM sent) AND q.state='quarantine' AND q.order_item_unit_amount_id NOT IN(SELECT unit_amount FROM holds)
), stale_units AS (
  SELECT DISTINCT u.id FROM inventory_units u
  JOIN return_item_units ru ON ru.inventory_unit_id=u.id
  JOIN return_items ri ON ri.id=ru.return_item_id
  WHERE ri.return_request_id IN(SELECT id FROM sent) AND u.custody_status='quarantine' AND u.id NOT IN(SELECT unit FROM holds WHERE unit IS NOT NULL)
)
SELECT 'q' kind,id FROM stale_rows UNION ALL SELECT 'u',id FROM stale_units;
UPDATE inventory_quarantine SET state='disposed',reason='Đã gửi trả lại khách (dọn dữ liệu trước quy tắc D13)' WHERE id IN(SELECT id FROM d13_fix WHERE kind='q');
UPDATE inventory_units SET custody_status='shipped' WHERE id IN(SELECT id FROM d13_fix WHERE kind='u');
COMMIT;
