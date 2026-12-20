-- Customer rental requests submitted from the bike detail page.
-- Safe to apply once to an initialized database.

BEGIN;

CREATE TABLE IF NOT EXISTS bike_requests (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     uuid NOT NULL REFERENCES users(id),
    bike_id     uuid NOT NULL REFERENCES bikes(id) ON DELETE CASCADE,
    created_at  timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT uq_bike_requests_user_bike UNIQUE (user_id, bike_id)
);

CREATE INDEX IF NOT EXISTS idx_bike_requests_created
    ON bike_requests (created_at DESC);

COMMIT;
