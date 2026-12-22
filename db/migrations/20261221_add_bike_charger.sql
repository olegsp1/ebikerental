-- Charger fields on bikes, printed in the handover act.
-- charger is the charger name/model shown in the equipment table; charger_value_kop
-- is its estimated value in kopecks shown in the property valuation line.
-- Safe to apply to an existing database that already has the bikes table.

BEGIN;

ALTER TABLE bikes
    ADD COLUMN IF NOT EXISTS charger varchar(200),
    ADD COLUMN IF NOT EXISTS charger_value_kop int NOT NULL DEFAULT 0;

ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_charger_value_kop_check;
ALTER TABLE bikes ADD CONSTRAINT bikes_charger_value_kop_check
    CHECK (charger_value_kop >= 0);

COMMENT ON COLUMN bikes.charger IS
    'Зарядное устройство (марка/модель) для акта приёма-передачи';
COMMENT ON COLUMN bikes.charger_value_kop IS
    'Оценочная стоимость зарядного устройства, коп.';

COMMIT;
