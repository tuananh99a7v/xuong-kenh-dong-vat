-- Prompt 07. Mỗi lần xuất video.
CREATE TABLE renders (
    id uuid PRIMARY KEY,
    video_id uuid NOT NULL REFERENCES videos ON DELETE CASCADE,
    job_id uuid REFERENCES jobs ON DELETE SET NULL,
    profile varchar(10) NOT NULL,             -- Draft, Final
    input_hash char(64) NOT NULL,             -- đổi khi lời, giọng, clip hay thiết lập đổi
    asset_id uuid REFERENCES media_assets ON DELETE SET NULL, -- có khi dựng xong
    subtitles_srt text NOT NULL DEFAULT '',
    scenes jsonb NOT NULL,                    -- [{"SceneId": "...", "Frames": 68}], để so với đường giữ chân sau này
    created_at timestamptz NOT NULL
);
CREATE INDEX ON renders (video_id, created_at DESC);
