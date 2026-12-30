-- Add СБП (SBP) as a payment method and make it the default for new rentals.
-- Existing saved card methods, payments and rentals stay card-based.
-- Apply once to an existing database:
--   psql -d ebikerental -f db/migrations/20261230_add_sbp_payment_method.sql

ALTER TABLE rentals
    ADD COLUMN payment_method_type varchar(20) NOT NULL DEFAULT 'card'
        CHECK (payment_method_type IN ('card', 'sbp'));

ALTER TABLE rentals
    ALTER COLUMN payment_method_type SET DEFAULT 'sbp';

ALTER TABLE payment_methods
    ADD COLUMN method_type varchar(20) NOT NULL DEFAULT 'card'
        CHECK (method_type IN ('card', 'sbp'));

ALTER TABLE payments
    ADD COLUMN method_type varchar(20) NOT NULL DEFAULT 'card'
        CHECK (method_type IN ('card', 'sbp')),
    ADD COLUMN sbp_request_key varchar(255);

CREATE INDEX idx_payments_sbp_request_key
    ON payments(sbp_request_key)
    WHERE sbp_request_key IS NOT NULL;
