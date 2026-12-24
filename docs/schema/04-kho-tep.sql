-- Prompt 04. Mọi tệp: cảnh, ảnh, giọng, nhạc, bản dựng. Thông tin bản quyền chụp lại lúc lấy về.
CREATE TABLE media_assets (
    id uuid PRIMARY KEY,
    kind varchar(10) NOT NULL,                -- Video, Image, Audio, Render
    origin varchar(12) NOT NULL,              -- Upload, Recording, Tts, Pexels, Pixabay, Commons, Render
    status varchar(12) NOT NULL,              -- Processing, Ready, Failed
    title varchar(200) NOT NULL,
    file_path varchar(300) NOT NULL,          -- tương đối so với thư mục kho
    preview_path varchar(300),                -- bản 540 px để xem nhanh
    thumb_path varchar(300),
    content_type varchar(100) NOT NULL,
    bytes bigint NOT NULL,
    sha256 char(64),
    width integer,
    height integer,
    duration_ms integer,
    author varchar(200) NOT NULL DEFAULT '',
    author_url varchar(500) NOT NULL DEFAULT '',
    license varchar(60) NOT NULL DEFAULT '',
    license_url varchar(500) NOT NULL DEFAULT '',
    source_url varchar(500) NOT NULL DEFAULT '',
    external_id varchar(120),
    error text NOT NULL DEFAULT '',
    created_at timestamptz NOT NULL,
    deleted_at timestamptz
);
CREATE INDEX ON media_assets (kind, created_at DESC);
CREATE UNIQUE INDEX ux_media_external ON media_assets (origin, external_id)
    WHERE external_id IS NOT NULL AND deleted_at IS NULL;
