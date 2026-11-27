-- Xoá các bản ghi audit cũ có chứa field nhạy cảm (password/token/otp)
-- Chạy 1 lần sau khi nâng cấp middleware có mask password.
DELETE FROM "AMMS_DB".audit_log
WHERE new_value::text ILIKE '%"password"%'
   OR new_value::text ILIKE '%"token"%'
   OR new_value::text ILIKE '%"otp"%';

-- Kiểm tra còn sót không
-- SELECT audit_id, path, new_value FROM "AMMS_DB".audit_log
-- WHERE new_value::text ILIKE '%"password"%';
