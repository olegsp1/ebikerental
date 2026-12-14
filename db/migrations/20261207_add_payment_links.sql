-- Payment links for the rental deal flow.
-- Safe to apply to an existing database that already has the payments table.

ALTER TABLE payments ADD COLUMN IF NOT EXISTS payment_url text;
ALTER TABLE payments ADD COLUMN IF NOT EXISTS paid_at timestamptz;

CREATE INDEX IF NOT EXISTS idx_payments_pending
    ON payments (created_at)
    WHERE status = 'pending';
