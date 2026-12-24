-- Prompt 17. Sổ chi phí AI.
CREATE TABLE ai_runs (
    id uuid PRIMARY KEY,
    task varchar(20) NOT NULL,                -- Script, Hooks, Ideas, Names, Verify, Report
    model varchar(60) NOT NULL,               -- 'thu-cong' khi bạn tự dán câu trả lời
    video_id uuid REFERENCES videos ON DELETE SET NULL,
    status varchar(12) NOT NULL,              -- Running, Done, Failed; Running mang tiền ước tính để giữ chỗ
    input_tokens bigint NOT NULL DEFAULT 0,
    cache_write_tokens bigint NOT NULL DEFAULT 0,
    cache_read_tokens bigint NOT NULL DEFAULT 0,
    output_tokens bigint NOT NULL DEFAULT 0,
    web_searches integer NOT NULL DEFAULT 0,
    cost_usd numeric(10, 4) NOT NULL DEFAULT 0,
    error text NOT NULL DEFAULT '',
    created_at timestamptz NOT NULL
);
CREATE INDEX ON ai_runs (created_at);
INSERT INTO app_settings VALUES ('ai.monthlyBudgetUsd', '5');
