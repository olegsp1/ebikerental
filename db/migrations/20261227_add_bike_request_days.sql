-- Add the requested rental duration (days) to customer bike requests.
-- Safe to apply once to an initialized database.

BEGIN;

ALTER TABLE bike_requests
    ADD COLUMN IF NOT EXISTS days integer NOT NULL DEFAULT 1;

ALTER TABLE bike_requests
    DROP CONSTRAINT IF EXISTS chk_bike_requests_days;
ALTER TABLE bike_requests
    ADD CONSTRAINT chk_bike_requests_days CHECK (days BETWEEN 1 AND 365);

COMMIT;
