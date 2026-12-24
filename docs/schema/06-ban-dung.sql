-- Prompt 06. Clip của từng cảnh và thiết lập dựng của video.
CREATE TABLE scene_clips (
    id uuid PRIMARY KEY,
    video_id uuid NOT NULL REFERENCES videos ON DELETE CASCADE,
    scene_id uuid NOT NULL,
    sort_order integer NOT NULL,
    asset_id uuid NOT NULL REFERENCES media_assets ON DELETE RESTRICT,
    in_ms integer NOT NULL DEFAULT 0 CHECK (in_ms >= 0),
    duration_ms integer CHECK (duration_ms > 0),  -- trống: lấp hết phần còn lại của cảnh
    fit varchar(10) NOT NULL,                 -- Cover, Blur
    focus_x double precision NOT NULL DEFAULT 0.5 CHECK (focus_x BETWEEN 0 AND 1),
    species_ok boolean NOT NULL DEFAULT false -- bạn đã nhìn và xác nhận đúng loài
);
CREATE INDEX ON scene_clips (video_id, scene_id, sort_order);
CREATE INDEX ON scene_clips (asset_id);

CREATE TABLE edit_settings (
    video_id uuid PRIMARY KEY REFERENCES videos ON DELETE CASCADE,
    pause_ms integer NOT NULL DEFAULT 250 CHECK (pause_ms BETWEEN 0 AND 3000),
    show_subtitles boolean NOT NULL DEFAULT true,
    show_on_screen_text boolean NOT NULL DEFAULT true,
    music_asset_id uuid REFERENCES media_assets ON DELETE SET NULL,
    music_db double precision NOT NULL DEFAULT -20 CHECK (music_db BETWEEN -40 AND 0)
);
