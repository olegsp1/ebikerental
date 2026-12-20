-- Add an optional "price without discount" for bikes.
-- daily_price_kop is the current rental price and is charged as before; when
-- daily_price_without_discount_kop is set (and must be greater than daily_price_kop),
-- it is displayed struck through as the old price. NULL means there is no discount.
-- Also converts a database that already applied the earlier discounted-price column.

BEGIN;

ALTER TABLE bikes
    ADD COLUMN IF NOT EXISTS daily_price_without_discount_kop int;

ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_discounted_daily_price_kop_check;

DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = current_schema()
          AND table_name = 'bikes'
          AND column_name = 'discounted_daily_price_kop'
    ) THEN
        UPDATE bikes
        SET daily_price_without_discount_kop = daily_price_kop,
            daily_price_kop = discounted_daily_price_kop
        WHERE discounted_daily_price_kop IS NOT NULL;

        ALTER TABLE bikes DROP COLUMN discounted_daily_price_kop;
    END IF;
END $$;

ALTER TABLE bikes DROP CONSTRAINT IF EXISTS bikes_daily_price_without_discount_kop_check;

ALTER TABLE bikes ADD CONSTRAINT bikes_daily_price_without_discount_kop_check
    CHECK (daily_price_without_discount_kop IS NULL
           OR daily_price_without_discount_kop > daily_price_kop);

COMMENT ON COLUMN bikes.daily_price_kop IS
    'Текущая цена за сутки, коп.';
COMMENT ON COLUMN bikes.daily_price_without_discount_kop IS
    'Цена без скидки за сутки, коп.; NULL — скидки нет';

COMMIT;
