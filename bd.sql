-- Схема БД: аренда электровелосипедов физлицам, посуточная оплата, ПЭП через внешний сервис СМС-подписи (PostgreSQL)
-- Без геотреков, без тарифов, без служебных таблиц запросов и журнала доступа к ПДн.

CREATE EXTENSION IF NOT EXISTS pgcrypto;

-- ============ Пользователи ============
CREATE TABLE users (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    phone           varchar(20)  NOT NULL UNIQUE,
    email           varchar(255),
    last_name       varchar(100) NOT NULL,
    first_name      varchar(100) NOT NULL,
    middle_name     varchar(100),
    birth_date      date,
    status          varchar(20) NOT NULL DEFAULT 'active'
                    CHECK (status IN ('active','blocked','deleted')),
    created_at      timestamptz NOT NULL DEFAULT now(),
    updated_at      timestamptz NOT NULL DEFAULT now(),
    deleted_at      timestamptz
);

-- ============ Аутентификация ============
-- Администраторы входят по логину и паролю; пароль хранится только как PBKDF2-хэш.
CREATE TABLE admin_accounts (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    login           varchar(64) NOT NULL UNIQUE CHECK (login = lower(login)),
    password_hash   varchar(255) NOT NULL,
    role            varchar(20) NOT NULL DEFAULT 'admin'
                    CHECK (role IN ('admin','manager')),
    status          varchar(20) NOT NULL DEFAULT 'active'
                    CHECK (status IN ('active','blocked')),
    created_at      timestamptz NOT NULL DEFAULT now(),
    updated_at      timestamptz NOT NULL DEFAULT now(),
    last_login_at   timestamptz
);

-- Подтверждение телефона клиента звонком с его номера (sms.ru callcheck).
-- provider_check_id — идентификатор проверки у провайдера, номера для звонка
-- выдаются на каждую проверку и не переиспользуются между клиентами.
CREATE TABLE phone_call_verifications (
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
CREATE INDEX idx_phone_call_verifications_phone
    ON phone_call_verifications(phone, created_at DESC);

-- Верификация личности: храним факт, а не копии документов
CREATE TABLE user_verifications (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         uuid NOT NULL REFERENCES users(id),
    provider        varchar(30) NOT NULL,                   -- 'gosuslugi','manual'
    external_id     varchar(100),
    verified_at     timestamptz NOT NULL,
    expires_at      timestamptz,
    UNIQUE (user_id, provider)
);

-- Паспортные данные для договора (шифровать на уровне приложения)
CREATE TABLE user_sensitive (
    user_id             uuid PRIMARY KEY REFERENCES users(id),
    passport_enc        bytea,
    document_scan_key   varchar(255),
    retention_until     date NOT NULL
);

-- ============ Документы и согласия ============
CREATE TABLE legal_documents (                               -- шаблоны и версии
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    doc_type        varchar(30) NOT NULL
                    CHECK (doc_type IN ('offer','rules','privacy_policy','pd_consent',
                                        'marketing_consent','pep_agreement')),
    version         varchar(20) NOT NULL,
    content_hash    char(64) NOT NULL,
    published_at    timestamptz NOT NULL,
    UNIQUE (doc_type, version)
);

CREATE TABLE user_acceptances (                              -- галочки: ПДн, реклама, соглашение о ПЭП
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         uuid NOT NULL REFERENCES users(id),
    document_id     uuid NOT NULL REFERENCES legal_documents(id),
    accepted_at     timestamptz NOT NULL DEFAULT now(),
    ip_address      inet,
    user_agent      text,
    revoked_at      timestamptz
);

-- ============ Транспорт ============
-- ============ Папки моделей каталога ============
CREATE TABLE bike_models (
    id                          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name                        varchar(100) NOT NULL,        -- название папки модели
    created_at                  timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE bikes (
    id                          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    model_id                    uuid NOT NULL REFERENCES bike_models(id), -- папка модели каталога
    name                        varchar(100) NOT NULL,        -- модель / название
    inventory_no                varchar(50) NOT NULL UNIQUE,
    serial_no                   varchar(100),

    -- характеристики
    wheel_size_in               numeric(4,1),                 -- размер колёс, дюймы
    brakes                      varchar(100),                 -- тормоза
    drive                       varchar(100),                 -- привод
    max_speed_kmh               smallint,                     -- максимальная скорость
    battery                     varchar(100),                 -- батарея (напр. "48V 15Ah")
    battery_cells               varchar(100),                 -- элементы батареи
    full_charge_hours           numeric(4,1),                 -- время полной зарядки
    range_two_batteries_km      smallint,                     -- пробег на 2 АКБ
    weight_without_battery_kg   numeric(5,1),                 -- вес без батареи
    weight_with_battery_kg      numeric(5,1),                 -- вес с батареей
    max_load_kg                 smallint,                     -- максимальная нагрузка
    ingress_protection          varchar(20),                  -- защита от влаги и пыли (IP54...)
    stand_type                  varchar(50),                  -- тип подножки
    charger                     varchar(200),                 -- зарядное устройство (марка/модель)
    charger_value_kop           int NOT NULL DEFAULT 0 CHECK (charger_value_kop >= 0), -- стоимость зарядного устройства, коп.
    value_kop                   int NOT NULL DEFAULT 0 CHECK (value_kop >= 0), -- оценочная стоимость велосипеда для акта, коп.
    loss_penalty_kop            int NOT NULL DEFAULT 0 CHECK (loss_penalty_kop >= 0), -- штраф при потере велосипеда, коп.

    -- карточка товара для заявки на терминал (эквайринг)
    description                 text,                         -- подробное описание и потребительские свойства
    country_of_origin           varchar(100),                 -- страна-производитель
    warranty_info               varchar(200),                 -- гарантийный срок и условия
    service_life                varchar(100),                 -- срок службы
    safety_rules                text,                         -- правила безопасного использования

    -- коммерческие условия
    daily_price_kop                 int NOT NULL CHECK (daily_price_kop > 0),
    daily_price_without_discount_kop int CHECK (daily_price_without_discount_kop IS NULL
                                                OR daily_price_without_discount_kop > daily_price_kop),
    deposit_kop                     int NOT NULL DEFAULT 0,   -- уберите, если залога нет

    status                      varchar(20) NOT NULL DEFAULT 'available'
                                CHECK (status IN ('available','rented','service')),
    created_at                  timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE bike_photos (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    bike_id         uuid NOT NULL REFERENCES bikes(id) ON DELETE CASCADE,
    file_key        varchar(255) NOT NULL,                    -- файл в локальном хранилище
    content_type    varchar(100) NOT NULL,                    -- image/jpeg, image/png, ...
    sort_order      smallint NOT NULL DEFAULT 0,              -- порядок в галерее
    created_at      timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX ix_bike_photos_bike_sort ON bike_photos (bike_id, sort_order);

-- ============ Аккумуляторы ============
CREATE TABLE batteries (
    id                  uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    brand               varchar(100) NOT NULL,            -- марка АКБ
    name                varchar(100) NOT NULL,            -- модель АКБ
    number              varchar(100) NOT NULL DEFAULT '', -- номер АКБ
    type                varchar(100) NOT NULL DEFAULT '', -- тип АКБ
    compatible_models   varchar(200) NOT NULL,            -- подходящие модели велосипедов
    daily_price_kop     int NOT NULL DEFAULT 0 CHECK (daily_price_kop >= 0), -- доплата за сутки
    value_kop           int NOT NULL DEFAULT 0 CHECK (value_kop >= 0),       -- оценочная стоимость
    loss_penalty_kop    int NOT NULL DEFAULT 0 CHECK (loss_penalty_kop >= 0), -- штраф при потере АКБ
    is_active           boolean NOT NULL DEFAULT true,
    created_at          timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_batteries_brand ON batteries (brand);

-- ============ Заявки на аренду ============
CREATE TABLE bike_requests (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     uuid NOT NULL REFERENCES users(id),
    bike_id     uuid NOT NULL REFERENCES bikes(id) ON DELETE CASCADE,
    days        integer NOT NULL DEFAULT 1
                CONSTRAINT chk_bike_requests_days CHECK (days BETWEEN 1 AND 365),
    created_at  timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT uq_bike_requests_user_bike UNIQUE (user_id, bike_id)
);
CREATE INDEX idx_bike_requests_created ON bike_requests (created_at DESC);

-- ============ Электронные документы и подпись ============
CREATE TABLE signable_documents (                            -- конкретный документ клиента
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         uuid NOT NULL REFERENCES users(id),
    template_id     uuid NOT NULL REFERENCES legal_documents(id),
    kind            varchar(30) NOT NULL
                    CHECK (kind IN ('rental_contract','handover_act','return_act',
                                    'additional_agreement','parental_consent')),
    file_key        varchar(255) NOT NULL,                    -- исходный PDF в вашем хранилище
    content_hash    char(64) NOT NULL,                        -- SHA-256 исходного PDF
    provider        varchar(30) NOT NULL DEFAULT 'podpislon', -- сервис подписания
    signer_full_name varchar(255),                            -- законный представитель, если подписывает не владелец
    signer_phone    varchar(20),
    external_doc_id varchar(100),                             -- ID документа в сервисе
    status          varchar(20) NOT NULL DEFAULT 'pending'
                    CHECK (status IN ('draft','pending','signed','expired','cancelled')),
    created_at      timestamptz NOT NULL DEFAULT now(),
    expires_at      timestamptz,
    signed_at       timestamptz
);
CREATE INDEX idx_signdocs_user ON signable_documents(user_id, created_at DESC);

-- СМС отправляет и проверяет внешний сервис (Подпислон), поэтому своих таблиц
-- с кодами нет: храним ссылки на сервис и копии доказательств подписания.
CREATE TABLE document_signatures (
    id                      uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id             uuid NOT NULL UNIQUE REFERENCES signable_documents(id), -- одна подпись клиента
    user_id                 uuid NOT NULL REFERENCES users(id),
    signature_type          varchar(10) NOT NULL DEFAULT 'pep' CHECK (signature_type = 'pep'),
    pep_agreement_acceptance_id uuid REFERENCES user_acceptances(id), -- соглашение о ПЭП (NULL для внешнего подписанта)
    signer_full_name        varchar(255),                     -- ФИО подписанта, если подписывает не владелец документа
    phone_at_signing        varchar(20) NOT NULL,             -- номер, на который пришёл код
    signed_at               timestamptz NOT NULL,             -- время подписи по данным сервиса
    original_hash           char(64) NOT NULL,                -- SHA-256 файла, отправленного на подпись
    signed_hash             char(64) NOT NULL,                -- SHA-256 подписанного файла от сервиса
    signed_file_key         varchar(255) NOT NULL,            -- ваша копия подписанного PDF
    protocol_file_key       varchar(255),                     -- протокол/выписка о подписании от сервиса
    provider_proof          jsonb,                            -- ответ API: СМС, IP, время и т.д.
    ip_address              inet,
    user_agent              text,
    created_at              timestamptz NOT NULL DEFAULT now()
);

-- Журнал подписания: доказательство в споре. Уберите, если не нужен
CREATE TABLE signing_events (
    id              bigserial PRIMARY KEY,
    document_id     uuid NOT NULL REFERENCES signable_documents(id),
    event           varchar(30) NOT NULL,                     -- created, sent, viewed, confirmed, signed, expired
    ip_address      inet,
    details         jsonb,
    at              timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX idx_signevents_doc ON signing_events(document_id, at);

-- ============ Аренда ============
CREATE TABLE rentals (
    id                      uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id                 uuid NOT NULL REFERENCES users(id),
    bike_id                 uuid NOT NULL REFERENCES bikes(id),
    contract_document_id    uuid NOT NULL REFERENCES signable_documents(id),
    parent_full_name        varchar(255),                     -- законный представитель (арендатор младше 18 лет)
    parent_phone            varchar(20),
    parental_consent_document_id uuid REFERENCES signable_documents(id),
    parental_consent_valid_until date,
    daily_price_kop         int NOT NULL,                     -- цена за сутки, зафиксированная в договоре
    deposit_kop             int NOT NULL DEFAULT 0,
    payment_method_type     varchar(20) NOT NULL DEFAULT 'sbp'
                            CHECK (payment_method_type IN ('card','sbp')),
    link_method_on_next_payment boolean NOT NULL DEFAULT false,
    start_date              date NOT NULL,                    -- дата начала первого периода аренды
    term_days               int NOT NULL DEFAULT 1
                            CHECK (term_days BETWEEN 1 AND 365),
    started_at              timestamptz NOT NULL DEFAULT now(),
    next_payment_due        date,                             -- дата начала следующего оплачиваемого периода
    ended_at                timestamptz,
    status                  varchar(20) NOT NULL DEFAULT 'active'
                            CHECK (status IN ('active','finished','cancelled','disputed'))
);
CREATE INDEX idx_rentals_user ON rentals(user_id, started_at DESC);
CREATE INDEX idx_rentals_due  ON rentals(next_payment_due) WHERE status = 'active';
CREATE UNIQUE INDEX uq_active_rental_bike ON rentals(bike_id) WHERE status = 'active';

CREATE TABLE rental_batteries (                              -- аккумуляторы, выданные по сделке
    rental_id           uuid NOT NULL REFERENCES rentals(id) ON DELETE CASCADE,
    battery_id          uuid NOT NULL REFERENCES batteries(id),
    brand               varchar(100) NOT NULL,            -- снимок марки на момент сделки
    name                varchar(100) NOT NULL,            -- снимок модели на момент сделки
    number              varchar(100) NOT NULL DEFAULT '', -- снимок номера АКБ
    type                varchar(100) NOT NULL DEFAULT '', -- снимок типа АКБ
    compatible_models   varchar(200) NOT NULL,
    daily_price_kop     int NOT NULL,                     -- доплата за сутки, зафиксированная в сделке
    value_kop           int NOT NULL,                     -- оценочная стоимость для акта
    loss_penalty_kop    int NOT NULL,                     -- штраф при потере АКБ для акта
    PRIMARY KEY (rental_id, battery_id)
);
CREATE INDEX ix_rental_batteries_battery ON rental_batteries (battery_id);

CREATE TABLE rental_acts (                                    -- акты передачи и возврата
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    rental_id       uuid NOT NULL REFERENCES rentals(id),
    act_type        varchar(10) NOT NULL CHECK (act_type IN ('handover','return')),
    document_id     uuid REFERENCES signable_documents(id),
    checklist       jsonb,
    photo_keys      text[],
    actual_return_date  date,
    actual_return_time  time,
    return_condition    text,
    damage_description  text,
    created_at      timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX uq_rental_acts_rental_type ON rental_acts(rental_id, act_type);

CREATE TABLE incidents (                                      -- повреждения, штрафы
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    rental_id       uuid NOT NULL REFERENCES rentals(id),
    kind            varchar(30) NOT NULL,                     -- 'damage','loss','late_return'
    description     text,
    penalty_kop     int NOT NULL DEFAULT 0,
    created_at      timestamptz NOT NULL DEFAULT now()
);

-- ============ Платежи ============
CREATE TABLE payment_methods (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         uuid NOT NULL REFERENCES users(id),
    provider        varchar(30) NOT NULL,
    method_type     varchar(20) NOT NULL DEFAULT 'card'
                    CHECK (method_type IN ('card','sbp')),
    token           varchar(255) NOT NULL,                    -- токен провайдера, не номер карты
    card_mask       varchar(19),
    card_brand      varchar(20),
    is_default      boolean NOT NULL DEFAULT false,
    created_at      timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE payments (
    id              uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         uuid NOT NULL REFERENCES users(id),
    rental_id       uuid NOT NULL REFERENCES rentals(id),
    method_id       uuid REFERENCES payment_methods(id),
    method_type     varchar(20) NOT NULL DEFAULT 'card'
                    CHECK (method_type IN ('card','sbp')),
    kind            varchar(20) NOT NULL
                    CHECK (kind IN ('daily','deposit_hold','deposit_release','refund','penalty')),
    period_start    date,                                     -- начало оплаченного периода (сутки)
    period_end      date,
    amount_kop      int NOT NULL,
    status          varchar(20) NOT NULL
                    CHECK (status IN ('pending','succeeded','failed')),
    provider_tx_id  varchar(100),                             -- PaymentId в T-Bank
    sbp_request_key varchar(255),                             -- RequestKey привязки счёта СБП
    payment_url     text,                                     -- ссылка на оплату / QR
    paid_at         timestamptz,
    receipt_url     text,                                     -- чек по 54-ФЗ
    created_at      timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX idx_payments_rental ON payments(rental_id, period_start);
CREATE INDEX idx_payments_user   ON payments(user_id, created_at DESC);
CREATE INDEX idx_payments_pending ON payments(created_at) WHERE status = 'pending';
CREATE INDEX idx_payments_sbp_request_key ON payments(sbp_request_key) WHERE sbp_request_key IS NOT NULL;
CREATE UNIQUE INDEX uq_payments_active_period
    ON payments(rental_id, kind, period_start)
    WHERE status IN ('pending', 'succeeded') AND period_start IS NOT NULL;

-- ============ Защита от правок доказательств ============
CREATE OR REPLACE FUNCTION forbid_signed_doc_change() RETURNS trigger AS $$
BEGIN
    IF OLD.status <> 'draft'
       AND (NEW.file_key <> OLD.file_key OR NEW.content_hash <> OLD.content_hash) THEN
        RAISE EXCEPTION 'Документ уже отправлен на подпись, менять содержимое нельзя';
    END IF;
    RETURN NEW;
END $$ LANGUAGE plpgsql;

CREATE TRIGGER trg_signdocs_immutable
    BEFORE UPDATE ON signable_documents
    FOR EACH ROW EXECUTE FUNCTION forbid_signed_doc_change();

CREATE OR REPLACE FUNCTION forbid_append_only_change() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'Таблица только для добавления записей';
END $$ LANGUAGE plpgsql;

CREATE TRIGGER trg_signatures_append_only
    BEFORE UPDATE OR DELETE ON document_signatures
    FOR EACH ROW EXECUTE FUNCTION forbid_append_only_change();

CREATE TRIGGER trg_signevents_append_only
    BEFORE UPDATE OR DELETE ON signing_events
    FOR EACH ROW EXECUTE FUNCTION forbid_append_only_change();

-- Сроки хранения (ориентиры, уточните у юриста):
-- user_sensitive: по retention_until; договор, акты, подписи, журнал, платежи: срок договора + 3 года
-- при удалении пользователя обезличивайте users, а подписанные документы и подписи не удаляйте