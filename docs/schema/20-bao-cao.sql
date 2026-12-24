-- Prompt 20. Báo cáo tuần.
CREATE TABLE weekly_reports (
    id uuid PRIMARY KEY,
    channel_id uuid NOT NULL REFERENCES channels ON DELETE CASCADE,
    week_start date NOT NULL,                 -- thứ Hai
    numbers jsonb NOT NULL,                   -- số tính bằng SQL
    lessons text NOT NULL DEFAULT '',         -- phần nhận xét, trống nếu không dùng Claude
    created_at timestamptz NOT NULL
);
CREATE UNIQUE INDEX ON weekly_reports (channel_id, week_start);
