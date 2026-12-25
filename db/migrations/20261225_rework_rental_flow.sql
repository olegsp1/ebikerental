-- Rework rental lifecycle:
--   * framework agreement + handover act are signed before the first payment;
--   * recurring payments extend the rental by the original term;
--   * finishing a rental creates and sends a return act with actual return data.
-- Existing rentals keep their contract as the framework agreement, and their
-- first period is reconstructed from the earliest payment.

ALTER TABLE rentals
    ADD COLUMN IF NOT EXISTS start_date date,
    ADD COLUMN IF NOT EXISTS term_days int;

UPDATE rentals r
SET start_date = COALESCE(
        (SELECT MIN(p.period_start)
         FROM payments p
         WHERE p.rental_id = r.id AND p.period_start IS NOT NULL),
        (r.started_at AT TIME ZONE 'UTC')::date),
    term_days = COALESCE(
        (SELECT GREATEST(1, MAX(p.period_end - p.period_start + 1))
         FROM payments p
         WHERE p.rental_id = r.id
           AND p.period_start IS NOT NULL
           AND p.period_end IS NOT NULL),
        1);

ALTER TABLE rentals
    ALTER COLUMN start_date SET NOT NULL,
    ALTER COLUMN term_days SET DEFAULT 1,
    ALTER COLUMN term_days SET NOT NULL;

ALTER TABLE rentals
    ADD CONSTRAINT chk_rentals_term_days CHECK (term_days BETWEEN 1 AND 365);

ALTER TABLE rental_acts
    ADD COLUMN IF NOT EXISTS actual_return_date date,
    ADD COLUMN IF NOT EXISTS actual_return_time time,
    ADD COLUMN IF NOT EXISTS return_condition text,
    ADD COLUMN IF NOT EXISTS damage_description text;

CREATE UNIQUE INDEX IF NOT EXISTS uq_rental_acts_rental_type
    ON rental_acts(rental_id, act_type);
