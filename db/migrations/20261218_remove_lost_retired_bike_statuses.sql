-- Remove obsolete bike statuses 'lost' and 'retired'.
-- Existing bikes with those statuses become 'service' (unavailable for rent).
-- Safe to apply to an initialized database.

UPDATE bikes
SET status = 'service'
WHERE status IN ('lost', 'retired');

ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_status_check;
ALTER TABLE bikes ADD CONSTRAINT bikes_status_check
    CHECK (status IN ('available', 'rented', 'service'));
