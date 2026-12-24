-- Prompt 02. Kênh thay cho thiết lập một dòng; mỗi cảnh có mã riêng để gắn giọng và clip.
CREATE TABLE channels (
    id uuid PRIMARY KEY,
    name varchar(60) NOT NULL,
    angle text NOT NULL,
    post_days integer[] NOT NULL,
    post_time time NOT NULL,
    pace double precision NOT NULL,
    created_at timestamptz NOT NULL,
    archived_at timestamptz
);
INSERT INTO channels (id, name, angle, post_days, post_time, pace, created_at)
SELECT gen_random_uuid(), name, angle, post_days, post_time, pace, now() FROM channel_settings;
-- Database chưa có thiết lập nào thì vẫn phải có một kênh.
INSERT INTO channels (id, name, angle, post_days, post_time, pace, created_at)
SELECT gen_random_uuid(), '', '', '{2,4,0}', '19:00', 3.5, now() WHERE NOT EXISTS (SELECT 1 FROM channels);
DROP TABLE channel_settings;

ALTER TABLE videos ADD COLUMN channel_id uuid REFERENCES channels ON DELETE RESTRICT;
UPDATE videos SET channel_id = (SELECT id FROM channels ORDER BY created_at LIMIT 1);
ALTER TABLE videos ALTER COLUMN channel_id SET NOT NULL;
CREATE INDEX ON videos (channel_id);

-- Khóa trong jsonb viết hoa chữ đầu vì EF Core dùng tên thuộc tính C#.
UPDATE videos v SET scenes = (
    SELECT coalesce(jsonb_agg(s.value || jsonb_build_object('Id', gen_random_uuid()) ORDER BY s.ordinality), '[]')
    FROM jsonb_array_elements(v.scenes) WITH ORDINALITY s);
UPDATE script_templates t SET scenes = (
    SELECT coalesce(jsonb_agg(s.value || jsonb_build_object('Id', gen_random_uuid()) ORDER BY s.ordinality), '[]')
    FROM jsonb_array_elements(t.scenes) WITH ORDINALITY s);
