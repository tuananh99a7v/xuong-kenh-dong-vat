-- Prompt 21. Loạt video có khuôn chung.
CREATE TABLE series (
    id uuid PRIMARY KEY,
    channel_id uuid NOT NULL REFERENCES channels ON DELETE CASCADE,
    name varchar(80) NOT NULL,
    description text NOT NULL,
    format varchar(20) NOT NULL,
    opening text NOT NULL DEFAULT '',         -- câu mở quen thuộc của loạt
    closing text NOT NULL DEFAULT '',
    next_episode integer NOT NULL DEFAULT 1,  -- chỉ tăng, số của tập đã xóa không dùng lại
    created_at timestamptz NOT NULL,
    archived_at timestamptz
);
CREATE INDEX ON series (channel_id);
ALTER TABLE videos ADD COLUMN series_id uuid REFERENCES series ON DELETE SET NULL;
ALTER TABLE videos ADD COLUMN episode_no integer CHECK (episode_no > 0);
CREATE UNIQUE INDEX ux_videos_episode ON videos (series_id, episode_no) WHERE series_id IS NOT NULL AND deleted_at IS NULL;
