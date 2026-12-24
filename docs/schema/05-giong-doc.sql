-- Prompt 05. Mỗi cảnh thu được nhiều lần, đang dùng một lần.
CREATE TABLE voice_takes (
    id uuid PRIMARY KEY,
    video_id uuid NOT NULL REFERENCES videos ON DELETE CASCADE,
    scene_id uuid NOT NULL,                   -- mã cảnh trong videos.scenes, không có khóa ngoại vì nằm trong jsonb
    asset_id uuid NOT NULL REFERENCES media_assets ON DELETE RESTRICT,
    narration_hash char(64) NOT NULL,         -- lời đọc đổi thì biết bản thu đã cũ
    voice_name varchar(80) NOT NULL DEFAULT '',
    is_selected boolean NOT NULL,
    created_at timestamptz NOT NULL
);
CREATE INDEX ON voice_takes (video_id, scene_id);
CREATE INDEX ON voice_takes (asset_id);
CREATE UNIQUE INDEX ux_voice_selected ON voice_takes (video_id, scene_id) WHERE is_selected;
