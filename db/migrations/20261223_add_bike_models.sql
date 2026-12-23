-- Separate catalog folders (model groups) managed independently from bikes.
-- Instead of merging bikes by name in the catalog, every existing bike gets
-- its own folder; administrators can then reassign bikes to shared folders.
-- Safe to apply once to an initialized database.

BEGIN;

CREATE TABLE IF NOT EXISTS bike_models (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name        varchar(100) NOT NULL,
    created_at  timestamptz NOT NULL DEFAULT now()
);

ALTER TABLE bikes
    ADD COLUMN IF NOT EXISTS model_id uuid REFERENCES bike_models(id);

DO $$
DECLARE
    bike_row RECORD;
    new_model_id uuid;
BEGIN
    FOR bike_row IN
        SELECT id, name
        FROM bikes
        WHERE model_id IS NULL
        ORDER BY created_at, id
    LOOP
        INSERT INTO bike_models (id, name)
        VALUES (
            gen_random_uuid(),
            COALESCE(NULLIF(btrim(bike_row.name), ''), 'Без названия')
        )
        RETURNING id INTO new_model_id;

        UPDATE bikes
        SET model_id = new_model_id
        WHERE id = bike_row.id;
    END LOOP;
END $$;

ALTER TABLE bikes ALTER COLUMN model_id SET NOT NULL;
ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_model_id_fkey;
ALTER TABLE bikes ADD CONSTRAINT bikes_model_id_fkey
    FOREIGN KEY (model_id) REFERENCES bike_models(id) ON DELETE RESTRICT;

CREATE INDEX IF NOT EXISTS ix_bikes_model_id ON bikes (model_id);

COMMENT ON TABLE bike_models IS
    'Папки моделей каталога, создаваемые отдельно от велосипедов';
COMMENT ON COLUMN bikes.model_id IS
    'Папка модели каталога, к которой относится велосипед';

COMMIT;
