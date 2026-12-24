-- Prompt 18. Mỗi câu khẳng định trong lời đọc được đối chiếu với một câu trích ở nguồn.
CREATE TABLE claims (
    id uuid PRIMARY KEY,
    video_id uuid NOT NULL REFERENCES videos ON DELETE CASCADE,
    scene_id uuid NOT NULL,
    text text NOT NULL,
    source_url varchar(500) NOT NULL DEFAULT '',
    quote text NOT NULL DEFAULT '',
    quote_found boolean,                      -- máy chủ tự tìm câu trích trong trang; trống là chưa mở được trang
    verdict varchar(12) NOT NULL,             -- Supported, Partial, Missing, Wrong
    note text NOT NULL DEFAULT '',
    accepted_at timestamptz,                  -- bạn đã tự đọc và chấp nhận
    narration_hash char(64) NOT NULL,         -- lời đọc đổi thì kết quả hết hiệu lực
    created_at timestamptz NOT NULL
);
CREATE INDEX ON claims (video_id);
CREATE TABLE source_pages (
    url varchar(500) PRIMARY KEY,
    title varchar(300) NOT NULL,
    text text NOT NULL,
    http_status integer NOT NULL,
    fetched_at timestamptz NOT NULL
);
