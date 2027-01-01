-- Battery number and type fields.
-- number is the inventory/serial number of the physical battery, type is its
-- battery type (for example Li-ion or LiFePO4). rental_batteries snapshots both
-- at deal creation so later catalogue edits never rewrite an existing rental or
-- its contract. Existing rows receive empty strings. Safe to apply once to an
-- initialized database.

BEGIN;

ALTER TABLE batteries
    ADD COLUMN IF NOT EXISTS number varchar(100) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS type varchar(100) NOT NULL DEFAULT '';

ALTER TABLE rental_batteries
    ADD COLUMN IF NOT EXISTS number varchar(100) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS type varchar(100) NOT NULL DEFAULT '';

COMMENT ON COLUMN batteries.number IS 'Номер аккумулятора (инвентарный/серийный)';
COMMENT ON COLUMN batteries.type IS 'Тип аккумулятора (например, Li-ion)';

COMMIT;
