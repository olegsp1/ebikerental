-- Battery stock and batteries attached to rental deals.
-- Each battery stores its daily rental surcharge (daily_price_kop) and its
-- replacement value printed in the handover act (value_kop), plus the bike
-- models it fits. rental_batteries snapshots the battery at deal creation so
-- later catalogue edits never rewrite an existing rental or its contract.
-- Safe to apply once to an initialized database.

BEGIN;

CREATE TABLE IF NOT EXISTS batteries (
    id                  uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    brand               varchar(100) NOT NULL,            -- марка АКБ
    name                varchar(100) NOT NULL,            -- модель АКБ
    compatible_models   varchar(200) NOT NULL,            -- подходящие модели велосипедов
    daily_price_kop     int NOT NULL DEFAULT 0 CHECK (daily_price_kop >= 0), -- доплата за сутки
    value_kop           int NOT NULL DEFAULT 0 CHECK (value_kop >= 0),       -- оценочная стоимость
    is_active           boolean NOT NULL DEFAULT true,
    created_at          timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_batteries_brand ON batteries (brand);

CREATE TABLE IF NOT EXISTS rental_batteries (
    rental_id           uuid NOT NULL REFERENCES rentals(id) ON DELETE CASCADE,
    battery_id          uuid NOT NULL REFERENCES batteries(id),
    brand               varchar(100) NOT NULL,
    name                varchar(100) NOT NULL,
    compatible_models   varchar(200) NOT NULL,
    daily_price_kop     int NOT NULL,
    value_kop           int NOT NULL,
    PRIMARY KEY (rental_id, battery_id)
);

CREATE INDEX IF NOT EXISTS ix_rental_batteries_battery ON rental_batteries (battery_id);

COMMIT;
