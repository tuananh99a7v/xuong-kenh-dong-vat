-- Prompt 03. Hàng đợi việc nền nằm ngay trong PostgreSQL.
CREATE TABLE jobs (
    id uuid PRIMARY KEY,
    type varchar(40) NOT NULL,
    status varchar(12) NOT NULL,              -- Queued, Running, Done, Failed, Canceled
    payload jsonb NOT NULL,
    result jsonb,
    video_id uuid REFERENCES videos ON DELETE CASCADE,
    dedupe_key varchar(200),
    priority integer NOT NULL DEFAULT 0,
    attempts integer NOT NULL DEFAULT 0,
    max_attempts integer NOT NULL DEFAULT 3,
    run_at timestamptz NOT NULL,
    progress integer NOT NULL DEFAULT 0 CHECK (progress BETWEEN 0 AND 100),
    message varchar(200) NOT NULL DEFAULT '',
    error text NOT NULL DEFAULT '',
    cancel_requested boolean NOT NULL DEFAULT false,
    locked_by varchar(80),
    locked_until timestamptz,
    created_at timestamptz NOT NULL,
    started_at timestamptz,
    finished_at timestamptz
);
CREATE INDEX ix_jobs_waiting ON jobs (priority DESC, run_at) WHERE status = 'Queued';
CREATE INDEX ix_jobs_running ON jobs (locked_until) WHERE status = 'Running';
CREATE INDEX ON jobs (video_id);
-- Bấm hai lần không tạo hai việc giống nhau.
CREATE UNIQUE INDEX ux_jobs_dedupe ON jobs (dedupe_key) WHERE status IN ('Queued', 'Running');

-- Việc chạy mỗi ngày: dọn dẹp, kéo số liệu, gia hạn khóa đăng nhập nền tảng.
CREATE TABLE recurring_jobs (
    type varchar(40) PRIMARY KEY,
    time_of_day time NOT NULL,                -- giờ Việt Nam
    is_enabled boolean NOT NULL DEFAULT true,
    next_run_at timestamptz NOT NULL
);
