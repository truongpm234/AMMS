-- =====================================================================
-- Bảng nhật ký thao tác (audit trail)
-- Dự án KHÔNG dùng EF Migration -> chạy tay script này trên Supabase/DBeaver.
-- An toàn: dùng IF NOT EXISTS, chạy nhiều lần không lỗi.
-- Chạy sau khi đã SET search_path TO "AMMS_DB", public;
-- =====================================================================

CREATE SCHEMA IF NOT EXISTS "AMMS_DB";

CREATE TABLE IF NOT EXISTS "AMMS_DB".audit_log
(
    audit_id      bigserial     PRIMARY KEY,
    user_id       integer       NULL,
    user_name     varchar(120)  NULL,
    role_id       varchar(20)   NULL,
    action        varchar(50)   NOT NULL,
    entity        varchar(100)  NULL,
    entity_id     varchar(200)  NULL,
    old_value     jsonb         NULL,
    new_value     jsonb         NULL,
    ip_address    varchar(60)   NULL,
    http_method   varchar(10)   NULL,
    path          varchar(400)  NULL,
    note          varchar(1000) NULL,
    created_at    timestamp without time zone NOT NULL DEFAULT now()
);

-- Truy vấn thường dùng: theo user, theo entity, theo thời gian
CREATE INDEX IF NOT EXISTS ix_audit_log_user_id    ON "AMMS_DB".audit_log (user_id);
CREATE INDEX IF NOT EXISTS ix_audit_log_created_at ON "AMMS_DB".audit_log (created_at DESC);
CREATE INDEX IF NOT EXISTS ix_audit_log_entity     ON "AMMS_DB".audit_log (entity, entity_id);

-- Kiểm tra
-- SELECT * FROM "AMMS_DB".audit_log ORDER BY audit_id DESC LIMIT 20;
