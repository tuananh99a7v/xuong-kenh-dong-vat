-- Prompt 08. Nhớ kết quả tìm 24 giờ: Pixabay bắt buộc, Pexels thì đỡ tốn lượt.
CREATE TABLE footage_searches (
    cache_key char(64) PRIMARY KEY,           -- sha256 của kho + từ khóa + bộ lọc + trang
    response jsonb NOT NULL,
    fetched_at timestamptz NOT NULL
);
