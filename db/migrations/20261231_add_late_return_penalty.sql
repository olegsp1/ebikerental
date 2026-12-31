-- Separate late-return penalty payments (kind = 'penalty') from rental period
-- payments: the unique active-payment index must allow a penalty payment and a
-- daily payment to share a period start date.
-- Apply once to an existing database:
--   psql -d ebikerental -f db/migrations/20261231_add_late_return_penalty.sql

UPDATE payments p
SET status = 'failed'
WHERE p.status = 'pending'
  AND p.period_start IS NOT NULL
  AND EXISTS (
      SELECT 1
      FROM payments o
      WHERE o.rental_id = p.rental_id
        AND o.kind = p.kind
        AND o.period_start = p.period_start
        AND o.status IN ('pending', 'succeeded')
        AND (
            o.created_at < p.created_at OR
            (o.created_at = p.created_at AND o.id < p.id)
        )
  );

DROP INDEX IF EXISTS uq_payments_active_period;

CREATE UNIQUE INDEX uq_payments_active_period
    ON payments(rental_id, kind, period_start)
    WHERE status IN ('pending', 'succeeded')
      AND period_start IS NOT NULL;
