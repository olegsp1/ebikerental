-- Bike photos for the catalog and admin gallery.
-- Safe to apply to an existing database that already has the bikes table.

CREATE TABLE IF NOT EXISTS bike_photos (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    bike_id         uuid NOT NULL REFERENCES bikes(id) ON DELETE CASCADE,
    file_key        varchar(255) NOT NULL,
    content_type    varchar(100) NOT NULL,
    sort_order      smallint NOT NULL DEFAULT 0,
    created_at      timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_bike_photos_bike_sort ON bike_photos (bike_id, sort_order);
