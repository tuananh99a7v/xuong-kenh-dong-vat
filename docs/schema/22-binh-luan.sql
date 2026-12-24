-- Prompt 22. Câu hỏi của người xem. Không lưu tên hay ảnh người bình luận.
CREATE TABLE viewer_questions (
    id uuid PRIMARY KEY,
    video_id uuid NOT NULL REFERENCES videos ON DELETE CASCADE,
    external_id varchar(120) NOT NULL,
    text text NOT NULL,
    likes integer NOT NULL,
    commented_at timestamptz NOT NULL,
    idea_id varchar(60) REFERENCES ideas ON DELETE SET NULL,
    hidden_at timestamptz,
    fetched_at timestamptz NOT NULL
);
CREATE UNIQUE INDEX ON viewer_questions (external_id);
CREATE INDEX ON viewer_questions (video_id);
