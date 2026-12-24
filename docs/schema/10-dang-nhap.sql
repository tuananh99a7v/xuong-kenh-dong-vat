-- Prompt 10. Người dùng, nhật ký các việc quan trọng và thiết lập chung.
CREATE TABLE users (
    id uuid PRIMARY KEY,
    username varchar(40) NOT NULL,            -- luôn lưu chữ thường
    display_name varchar(80) NOT NULL,
    password_hash varchar(300) NOT NULL,
    role varchar(10) NOT NULL,                -- Owner, Editor
    session_stamp uuid NOT NULL,              -- đổi mật khẩu thì đổi, phiên cũ hết hiệu lực
    created_at timestamptz NOT NULL,
    disabled_at timestamptz
);
CREATE UNIQUE INDEX ON users (username);
CREATE TABLE audit_log (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    user_id uuid REFERENCES users ON DELETE SET NULL,
    action varchar(40) NOT NULL,
    target varchar(120) NOT NULL DEFAULT '',
    created_at timestamptz NOT NULL
);
CREATE INDEX ON audit_log (created_at DESC);
CREATE TABLE app_settings (
    key varchar(60) PRIMARY KEY,              -- 'tiktok.inboxEnabled' (15), 'ai.monthlyBudgetUsd' (17)
    value jsonb NOT NULL
);
