-- Prompt 19. Số liệu theo thời gian, để so các video ở cùng tuổi.
CREATE TABLE metric_snapshots (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    video_id uuid NOT NULL REFERENCES videos ON DELETE CASCADE,
    platform varchar(10) NOT NULL,
    captured_at timestamptz NOT NULL,
    age_hours integer,                        -- tính từ lúc đăng, trống nếu chưa biết giờ đăng
    views bigint,
    engaged_views bigint,
    likes bigint,
    comments bigint,
    shares bigint,
    average_view_percentage double precision,
    average_view_seconds double precision,
    new_followers bigint,
    is_manual boolean NOT NULL
);
CREATE INDEX ON metric_snapshots (video_id, platform, captured_at DESC);
CREATE TABLE retention_curves (
    video_id uuid REFERENCES videos ON DELETE CASCADE,
    platform varchar(10),
    points jsonb NOT NULL,                    -- [{"Ratio": 0.01, "Watching": 1.12}]
    fetched_at timestamptz NOT NULL,
    PRIMARY KEY (video_id, platform)
);
ALTER TABLE video_posts ADD COLUMN published_at timestamptz;
-- Video đã đăng trước đây: lấy ngày xếp lịch cộng giờ đăng của kênh, theo giờ Việt Nam.
UPDATE video_posts p SET published_at = (v.publish_date + c.post_time) AT TIME ZONE 'Asia/Ho_Chi_Minh'
FROM videos v JOIN channels c ON c.id = v.channel_id
WHERE v.id = p.video_id AND p.url <> '' AND v.publish_date IS NOT NULL AND v.publish_date + c.post_time < now() AT TIME ZONE 'Asia/Ho_Chi_Minh';
ALTER TABLE videos ADD COLUMN hook_type varchar(20) NOT NULL DEFAULT '';
-- Số đã ghi tay trước đây thành mốc đầu tiên.
INSERT INTO metric_snapshots (video_id, platform, captured_at, views, likes, average_view_percentage, new_followers, is_manual)
SELECT video_id, platform, now(), views, likes, retention, new_followers, true FROM video_posts
WHERE views IS NOT NULL OR likes IS NOT NULL OR retention IS NOT NULL OR new_followers IS NOT NULL;
