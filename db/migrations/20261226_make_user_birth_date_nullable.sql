-- Migration: birth date is no longer collected during registration and is filled by
-- an admin in the customer's passport data panel, so users.birth_date becomes nullable.
-- Apply once to an existing database:
--   psql -d ebikerental -f db/migrations/20261226_make_user_birth_date_nullable.sql
-- Fresh databases get the same schema from bd.sql.

ALTER TABLE users ALTER COLUMN birth_date DROP NOT NULL;
