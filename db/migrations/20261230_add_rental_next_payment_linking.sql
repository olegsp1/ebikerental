-- Allow an administrator to request payment-method binding on the next renewal
-- payment of an active rental whose card/SBP account is not linked yet.
-- Apply once to an existing database:
--   psql -d ebikerental -f db/migrations/20261230_add_rental_next_payment_linking.sql

ALTER TABLE rentals
    ADD COLUMN link_method_on_next_payment boolean NOT NULL DEFAULT false;
