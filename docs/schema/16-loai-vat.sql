-- Prompt 16. Loài đang nói tới, tên khoa học đã đối chiếu, loài dễ nhầm.
CREATE TABLE species (
    id uuid PRIMARY KEY,
    vi_name varchar(120) NOT NULL,
    english_name varchar(120) NOT NULL,
    scientific_name varchar(120) NOT NULL,
    gbif_key varchar(60),
    accepted_name varchar(200) NOT NULL DEFAULT '',
    match_type varchar(20) NOT NULL DEFAULT '',   -- giữ nguyên chữ GBIF trả về
    lookalikes jsonb NOT NULL DEFAULT '[]',       -- [{"Name": "...", "HowToTell": "..."}]
    checked_at timestamptz,
    created_at timestamptz NOT NULL
);
CREATE UNIQUE INDEX ON species (lower(scientific_name));
ALTER TABLE ideas ADD COLUMN species_id uuid REFERENCES species ON DELETE SET NULL;
ALTER TABLE videos ADD COLUMN species_id uuid REFERENCES species ON DELETE SET NULL;
INSERT INTO species (id, vi_name, english_name, scientific_name, created_at)
SELECT gen_random_uuid(), min(animal), min(english_name), min(scientific_name), now()
FROM ideas WHERE scientific_name <> '' GROUP BY lower(scientific_name);
UPDATE ideas i SET species_id = s.id FROM species s WHERE lower(s.scientific_name) = lower(i.scientific_name);
UPDATE videos v SET species_id = i.species_id FROM ideas i WHERE i.id = v.idea_id;
CREATE INDEX ON ideas (species_id);
CREATE INDEX ON videos (species_id);
