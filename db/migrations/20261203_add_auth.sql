-- Migration: authentication tables.
-- Apply once to a database created from an earlier bd.sql:
--   psql -d ebikerental -f db/migrations/20261203_add_auth.sql
-- Fresh databases get the same objects from bd.sql.

CREATE TABLE admin_accounts (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    login           varchar(64) NOT NULL UNIQUE CHECK (login = lower(login)),
    password_hash   varchar(255) NOT NULL,
    role            varchar(20) NOT NULL DEFAULT 'admin'
                    CHECK (role IN ('admin','manager')),
    status          varchar(20) NOT NULL DEFAULT 'active'
                    CHECK (status IN ('active','blocked')),
    created_at      timestamptz NOT NULL DEFAULT now(),
    updated_at      timestamptz NOT NULL DEFAULT now(),
    last_login_at   timestamptz
);

CREATE TABLE phone_login_codes (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    phone           varchar(20) NOT NULL,
    code_hash       char(64) NOT NULL,
    attempts        smallint NOT NULL DEFAULT 0,
    expires_at      timestamptz NOT NULL,
    consumed_at     timestamptz,
    created_at      timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX idx_phone_login_codes_phone ON phone_login_codes(phone, created_at DESC);
