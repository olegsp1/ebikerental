-- Login switched from SMS codes to a call from the customer's own phone
-- (sms.ru callcheck). Safe to apply to an existing database.
--
-- phone_login_codes only held one-time SMS codes: the codes are no longer issued,
-- so the table is dropped. Active sessions are JWT-based and are not affected.

CREATE TABLE IF NOT EXISTS phone_call_verifications (
    id                  uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    phone               varchar(20) NOT NULL,
    provider_check_id   varchar(100) NOT NULL,
    call_phone          varchar(20) NOT NULL,
    call_phone_pretty   varchar(40) NOT NULL,
    call_phone2         varchar(20),
    call_phone2_pretty  varchar(40),
    expires_at          timestamptz NOT NULL,
    confirmed_at        timestamptz,
    consumed_at         timestamptz,
    created_at          timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_phone_call_verifications_phone
    ON phone_call_verifications(phone, created_at DESC);

COMMENT ON TABLE phone_call_verifications IS
    'Подтверждение телефона звонком с номера клиента (sms.ru callcheck)';

DROP TABLE IF EXISTS phone_login_codes;
