-- Migration: allow multiple customers to share the same email address.
-- Apply once to an existing database:
--   psql -d ebikerental -f db/migrations/20261225_allow_duplicate_user_emails.sql
-- Fresh databases get the same schema from bd.sql.

ALTER TABLE users DROP CONSTRAINT IF EXISTS users_email_key;
DROP INDEX IF EXISTS ix_users_email;
