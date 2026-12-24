-- Prompt 13. Tài khoản YouTube, TikTok đã nối. Khóa được mã hóa trước khi ghi.
CREATE TABLE connected_accounts (
    id uuid PRIMARY KEY,
    channel_id uuid NOT NULL REFERENCES channels ON DELETE CASCADE,
    platform varchar(10) NOT NULL,            -- YouTube, TikTok
    external_id varchar(120) NOT NULL,
    display_name varchar(200) NOT NULL,
    scopes text[] NOT NULL,
    access_token_enc text NOT NULL,
    refresh_token_enc text NOT NULL,
    access_expires_at timestamptz NOT NULL,
    refresh_expires_at timestamptz,
    status varchar(12) NOT NULL,              -- Active, NeedsLogin
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL
);
CREATE UNIQUE INDEX ON connected_accounts (channel_id, platform);
