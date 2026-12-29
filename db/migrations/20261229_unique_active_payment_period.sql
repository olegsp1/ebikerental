-- Allow at most one active (pending or succeeded) payment per rental period.
-- Failed attempts are kept for history and do not block a retry.
--
-- Before creating the index, close duplicate pending attempts that could have
-- been created by concurrent refresh/poller runs: keep the earliest active
-- payment for each (rental_id, period_start) and mark later pending rows failed.
-- Duplicate succeeded rows (if any) are left intact so index creation fails
-- loudly and the double charge can be reconciled manually.

UPDATE payments p
SET status = 'failed'
WHERE p.status = 'pending'
  AND p.period_start IS NOT NULL
  AND EXISTS (
      SELECT 1
      FROM payments o
      WHERE o.rental_id = p.rental_id
        AND o.period_start = p.period_start
        AND o.status IN ('pending', 'succeeded')
        AND (
            o.created_at < p.created_at OR
            (o.created_at = p.created_at AND o.id < p.id)
        )
  );

CREATE UNIQUE INDEX IF NOT EXISTS uq_payments_active_period
    ON payments(rental_id, period_start)
    WHERE status IN ('pending', 'succeeded')
      AND period_start IS NOT NULL;
