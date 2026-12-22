-- Bike value/loss penalty and battery loss penalty printed in the handover act.
-- bikes.value_kop is the bike's estimated value ({{ВЕЛОСИПЕД_СТОИМОСТЬ}} page 1);
-- bikes.loss_penalty_kop and batteries.loss_penalty_kop are the material-liability
-- penalties in case of loss ({{МАТ_ОТВЕТСТВЕННОСТЬ_ПОТЕРЯ_ВЕЛО}} and
-- {{МАТ_ОТВЕТСТВЕННОСТЬ_ПОТЕРЯ_АКБ}} page 3). rental_batteries snapshots the
-- battery penalty at deal creation. Safe to apply once to an initialized database.

BEGIN;

ALTER TABLE bikes
    ADD COLUMN IF NOT EXISTS value_kop int NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS loss_penalty_kop int NOT NULL DEFAULT 0;

ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_value_kop_check;
ALTER TABLE bikes ADD CONSTRAINT bikes_value_kop_check
    CHECK (value_kop >= 0);
ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_loss_penalty_kop_check;
ALTER TABLE bikes ADD CONSTRAINT bikes_loss_penalty_kop_check
    CHECK (loss_penalty_kop >= 0);

ALTER TABLE batteries
    ADD COLUMN IF NOT EXISTS loss_penalty_kop int NOT NULL DEFAULT 0;

ALTER TABLE batteries DROP CONSTRAINT IF EXISTS batteries_loss_penalty_kop_check;
ALTER TABLE batteries ADD CONSTRAINT batteries_loss_penalty_kop_check
    CHECK (loss_penalty_kop >= 0);

ALTER TABLE rental_batteries
    ADD COLUMN IF NOT EXISTS loss_penalty_kop int NOT NULL DEFAULT 0;

COMMENT ON COLUMN bikes.value_kop IS
    'Оценочная стоимость велосипеда для акта приёма-передачи, коп.';
COMMENT ON COLUMN bikes.loss_penalty_kop IS
    'Штраф в случае потери велосипеда (подписка, стр. 3), коп.';
COMMENT ON COLUMN batteries.loss_penalty_kop IS
    'Штраф в случае потери аккумулятора (подписка, стр. 3), коп.';
COMMENT ON COLUMN rental_batteries.loss_penalty_kop IS
    'Штраф при потере аккумулятора на момент создания сделки, коп.';

COMMIT;
