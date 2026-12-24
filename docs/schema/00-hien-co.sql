-- Bảng đang có trong bản hiện tại (migration InitialCreate). Chỉ để đối chiếu, không chạy lại.
CREATE TABLE ideas (
    id varchar(60) PRIMARY KEY,
    animal_group varchar(20) NOT NULL,
    format varchar(20) NOT NULL,
    animal varchar(120) NOT NULL,
    english_name varchar(120) NOT NULL,
    scientific_name varchar(120) NOT NULL,
    hook varchar(300) NOT NULL,
    fact text NOT NULL,
    caution text NOT NULL,
    angle text NOT NULL,
    keywords text[] NOT NULL,
    origin varchar(10) NOT NULL,
    is_checked boolean NOT NULL,
    is_breaking boolean NOT NULL,
    created_at timestamptz NOT NULL,
    deleted_at timestamptz,
    sources jsonb NOT NULL
);
CREATE INDEX ON ideas (animal_group);

CREATE TABLE script_templates (
    idea_id varchar(60) PRIMARY KEY REFERENCES ideas ON DELETE CASCADE,
    sort_order integer NOT NULL,
    title varchar(200) NOT NULL,
    footage_note text NOT NULL,
    personal_prompt text NOT NULL,
    caption text NOT NULL,
    tags text NOT NULL,
    scenes jsonb NOT NULL
);

CREATE TABLE videos (
    id uuid PRIMARY KEY,
    idea_id varchar(60) REFERENCES ideas ON DELETE SET NULL,
    title varchar(200) NOT NULL,
    animal_group varchar(20) NOT NULL,
    format varchar(20) NOT NULL,
    stage varchar(12) NOT NULL,
    publish_date date,
    caption text NOT NULL,
    tags text NOT NULL,
    facts text NOT NULL,
    caution text NOT NULL,
    personal_prompt text NOT NULL,
    sources_unchecked boolean NOT NULL,
    ai_draft boolean NOT NULL,
    done_checks text[] NOT NULL,
    created_at timestamptz NOT NULL,
    updated_at timestamptz NOT NULL,
    deleted_at timestamptz,
    credits jsonb NOT NULL,
    scenes jsonb NOT NULL,
    sources jsonb NOT NULL
);
CREATE INDEX ON videos (idea_id);
CREATE INDEX ON videos (publish_date);

CREATE TABLE video_posts (
    video_id uuid REFERENCES videos ON DELETE CASCADE,
    platform varchar(10),
    url varchar(500) NOT NULL,
    views bigint,
    retention double precision,
    likes bigint,
    new_followers bigint,
    PRIMARY KEY (video_id, platform)
);

CREATE TABLE channel_settings (
    id integer PRIMARY KEY CHECK (id = 1),
    name varchar(60) NOT NULL,
    angle text NOT NULL,
    post_days integer[] NOT NULL,
    post_time time NOT NULL,
    pace double precision NOT NULL
);
