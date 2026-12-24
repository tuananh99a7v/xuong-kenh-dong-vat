-- Prompt 09. Giọng máy của từng kênh và số ký tự đã dùng trong tháng.
ALTER TABLE channels ADD COLUMN tts_voice varchar(80) NOT NULL DEFAULT '';
ALTER TABLE channels ADD COLUMN tts_rate double precision NOT NULL DEFAULT 1 CHECK (tts_rate BETWEEN 0.5 AND 2);
CREATE TABLE tts_usage (
    provider varchar(20),
    month date,                               -- ngày đầu tháng
    characters bigint NOT NULL,
    PRIMARY KEY (provider, month)
);
