-- Parental consent for rental deals where the renter is under 18.
-- The consent document is sent to the legal representative's phone and must be
-- signed before the framework contract and handover act are sent to the renter.
-- Apply once to an existing database:
--   psql -d ebikerental -f db/migrations/20270101_add_parental_consent.sql

ALTER TABLE signable_documents
    ADD COLUMN IF NOT EXISTS signer_full_name varchar(255),
    ADD COLUMN IF NOT EXISTS signer_phone varchar(20);

ALTER TABLE signable_documents DROP CONSTRAINT IF EXISTS signable_documents_kind_check;
ALTER TABLE signable_documents ADD CONSTRAINT signable_documents_kind_check
    CHECK (kind IN ('rental_contract','handover_act','return_act',
                    'additional_agreement','parental_consent'));

ALTER TABLE document_signatures
    ALTER COLUMN pep_agreement_acceptance_id DROP NOT NULL,
    ADD COLUMN IF NOT EXISTS signer_full_name varchar(255);

ALTER TABLE rentals
    ADD COLUMN IF NOT EXISTS parent_full_name varchar(255),
    ADD COLUMN IF NOT EXISTS parent_phone varchar(20),
    ADD COLUMN IF NOT EXISTS parental_consent_document_id uuid REFERENCES signable_documents(id),
    ADD COLUMN IF NOT EXISTS parental_consent_valid_until date;
