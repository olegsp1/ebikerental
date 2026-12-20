-- Switch bike rental pricing and payments from weekly to daily.
-- Existing weekly bike prices and rental price snapshots are converted to the
-- equivalent daily rate (rounded to the nearest kopeck); the amounts already
-- stored in payments are left unchanged. Safe to apply once to an initialized DB.

BEGIN;

ALTER TABLE bikes RENAME COLUMN weekly_price_kop TO daily_price_kop;
ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_weekly_price_kop_check;
ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_daily_price_kop_check;

UPDATE bikes
SET daily_price_kop = GREATEST(1, ROUND(daily_price_kop / 7.0)::int);

ALTER TABLE bikes ADD CONSTRAINT bikes_daily_price_kop_check
    CHECK (daily_price_kop > 0);

ALTER TABLE rentals RENAME COLUMN weekly_price_kop TO daily_price_kop;

UPDATE rentals
SET daily_price_kop = GREATEST(1, ROUND(daily_price_kop / 7.0)::int);

COMMENT ON COLUMN rentals.daily_price_kop IS 'Цена за сутки, зафиксированная в договоре';
COMMENT ON COLUMN rentals.next_payment_due IS 'Следующий платёж по аренде';

ALTER TABLE payments DROP CONSTRAINT IF EXISTS payments_kind_check;

UPDATE payments
SET kind = 'daily'
WHERE kind = 'weekly';

ALTER TABLE payments ADD CONSTRAINT payments_kind_check
    CHECK (kind IN ('daily','deposit_hold','deposit_release','refund','penalty'));

COMMENT ON COLUMN payments.period_start IS 'Начало оплаченного периода (сутки)';

COMMIT;
