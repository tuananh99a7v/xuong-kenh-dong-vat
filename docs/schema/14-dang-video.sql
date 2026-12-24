-- Prompt 14. Một lần đăng lên một nền tảng.
CREATE TABLE publications (
    id uuid PRIMARY KEY,
    video_id uuid NOT NULL REFERENCES videos ON DELETE CASCADE,
    platform varchar(10) NOT NULL,
    mode varchar(12) NOT NULL,                -- Schedule, Now, Inbox
    status varchar(12) NOT NULL,              -- Queued, Uploading, Processing, Scheduled, Inbox, Published, Failed, Canceled
    account_id uuid REFERENCES connected_accounts ON DELETE SET NULL,
    render_id uuid REFERENCES renders ON DELETE SET NULL,
    title varchar(100) NOT NULL,
    description text NOT NULL,
    tags text[] NOT NULL,
    publish_at timestamptz,
    made_for_kids boolean NOT NULL,
    synthetic_media boolean NOT NULL,
    paid_promotion boolean NOT NULL,
    external_id varchar(120),
    upload_url_enc text,                      -- địa chỉ tải lên dở, dùng để nối lại
    error text NOT NULL DEFAULT '',
    confirmed_by uuid REFERENCES users ON DELETE SET NULL,
    confirmed_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL
);
CREATE INDEX ON publications (video_id);
-- Mỗi video chỉ có một lần đăng còn hiệu lực trên mỗi nền tảng.
CREATE UNIQUE INDEX ux_publications_active ON publications (video_id, platform)
    WHERE status NOT IN ('Failed', 'Canceled');
ALTER TABLE video_posts ADD COLUMN external_id varchar(120);
