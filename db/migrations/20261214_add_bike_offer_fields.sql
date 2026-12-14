-- Product-card fields required by the acquiring bank in a terminal application.
-- Safe to apply to an existing database that already has the bikes table.

ALTER TABLE bikes
    ADD COLUMN IF NOT EXISTS description       text,
    ADD COLUMN IF NOT EXISTS country_of_origin varchar(100),
    ADD COLUMN IF NOT EXISTS warranty_info     varchar(200),
    ADD COLUMN IF NOT EXISTS service_life      varchar(100),
    ADD COLUMN IF NOT EXISTS safety_rules      text;

COMMENT ON COLUMN bikes.description IS 'Подробное описание товара и потребительские свойства';
COMMENT ON COLUMN bikes.country_of_origin IS 'Страна-производитель';
COMMENT ON COLUMN bikes.warranty_info IS 'Гарантийный срок и условия гарантии';
COMMENT ON COLUMN bikes.service_life IS 'Срок службы';
COMMENT ON COLUMN bikes.safety_rules IS 'Правила безопасного использования';
