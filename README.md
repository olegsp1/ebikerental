# eBikeRental

Сервис аренды электровелосипедов: каталог доступных велосипедов, вход клиентов по
телефону и SMS-коду, админ-панель с логином и паролем, личный кабинет с еженедельной
оплатой и договоры с ПЭП через `podpislon.ru`.

## Стек

- PostgreSQL 17, схема в `bd.sql`.
- Backend: ASP.NET Core (.NET 10), EF Core + Npgsql.
- Frontend: React 19 + Vite + TypeScript, React Router, TanStack Query.

Требуется .NET SDK 10, Node.js 24+ и Docker (для локального PostgreSQL).

## Структура

```text
backend/
  EBikeRental.sln
  src/
    EBikeRental.Domain/          сущности и enum'ы
    EBikeRental.Application/     use cases и интерфейсы репозиториев
    EBikeRental.Infrastructure/  EF Core, Npgsql, Podpislon boundary
    EBikeRental.Api/             minimal API, endpoints, DI, конфигурация
  tests/
    EBikeRental.UnitTests/
frontend/
  src/
    app/       router и провайдеры
    api/       HTTP-клиент и endpoint-обёртки
    components/
    features/  доменные UI-модули
    pages/
    types/
bd.sql         bootstrap-схема PostgreSQL
db/migrations/ отдельные миграции для уже созданных БД
docker-compose.yml
```

## Быстрый старт

1. Поднять PostgreSQL. При первом создании volume схема `bd.sql` применяется
   автоматически:

   ```powershell
   docker compose up -d postgres
   ```

2. Запустить API:

   ```powershell
   dotnet run --project backend/src/EBikeRental.Api
   ```

   API: `http://localhost:5080`, OpenAPI в Development:
   `http://localhost:5080/openapi/v1.json`.

3. Запустить frontend:

   ```powershell
   cd frontend
   npm install
   npm run dev
   ```

   UI: `http://localhost:5173`. Vite проксирует `/api` и `/health` на `:5080`.

4. Войти в Development-режиме:

   - клиент: номер телефона, тестовый SMS-код `1234`;
   - администратор: отдельная страница `/admin/login` (ссылок на неё в интерфейсе нет).
     Главный администратор `admin` имеет полный доступ и создаёт остальных
     администраторов в разделе «Администраторы». Остальные администраторы видят
     только подписание документов. Публичной регистрации администраторов нет.

   На пустой БД главный администратор создаётся один раз при старте API из
   `Auth:BootstrapAdmin:Login` / `Password` (или переменных
   `Auth__BootstrapAdmin__Login` / `Auth__BootstrapAdmin__Password`). Если в
   `admin_accounts` уже есть записи, bootstrap ничего не меняет.

## Проверка

```powershell
dotnet build backend/EBikeRental.sln
dotnet test backend/EBikeRental.sln

cd frontend
npm run lint
npm run build
```

## База данных

- `bd.sql` — bootstrap-скрипт, а не миграция. Повторно на существующей БД он не
  применяется.
- Для БД, созданной до появления аутентификации, примените миграцию:

  ```powershell
  Get-Content -Raw db/migrations/20261203_add_auth.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления ссылок на оплату, примените миграцию:

  ```powershell
  Get-Content -Raw db/migrations/20261207_add_payment_links.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления полей карточки товара для эквайринга, примените
  миграцию:

  ```powershell
  Get-Content -Raw db/migrations/20261214_add_bike_offer_fields.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Сбросить локальную БД и применить схему заново:

  ```powershell
  docker compose down -v
  docker compose up -d postgres
  ```

- Строка подключения для локального API уже есть в
  `backend/src/EBikeRental.Api/appsettings.Development.json` и совпадает с
  defaults в `docker-compose.yml` (Docker публикует PostgreSQL на порту `5433`,
  чтобы не конфликтовать с локальным PostgreSQL на `5432`).

## Основные endpoints

| Метод | Путь | Назначение |
| --- | --- | --- |
| GET | `/health` | liveness |
| GET | `/health/ready` | проверка подключения к PostgreSQL |
| GET | `/api/bikes` | доступные велосипеды |
| GET | `/api/bikes/{id}` | карточка велосипеда |
| GET | `/api/shop` | реквизиты продавца и условия аренды для страницы товара |
| POST | `/api/auth/phone/request-code` | запросить SMS-код клиента |
| POST | `/api/auth/phone/verify` | проверить код; вернуть токен или токен регистрации |
| POST | `/api/auth/phone/register` | создать клиента после подтверждения телефона |
| POST | `/api/auth/admin/login` | вход администратора |
| GET | `/api/auth/me` | текущий пользователь по access-токену |
| GET | `/api/admin/admins` | список администраторов (главный админ) |
| POST | `/api/admin/admins` | создать администратора с доступом к документам (главный админ) |
| GET | `/api/admin/bikes` | все велосипеды (любой админ) |
| POST | `/api/admin/bikes` | добавить велосипед (главный админ) |
| PUT | `/api/admin/bikes/{id}` | обновить велосипед (главный админ) |
| POST | `/api/admin/bikes/{id}/photos` | загрузить фото велосипеда (главный админ) |
| GET | `/api/admin/users` | поиск пользователей для подписания (роль `admin`) |
| GET | `/api/admin/documents` | список документов на подпись (роль `admin`) |
| POST | `/api/admin/documents` | загрузить PDF и отправить на подпись (роль `admin`) |
| POST | `/api/admin/documents/{id}/refresh` | обновить статус из Подпислона (роль `admin`) |
| GET | `/api/admin/documents/{id}/file` | скачать исходный/подписанный PDF (роль `admin`) |
| GET | `/api/admin/rental-deals` | список сделок аренды (любой админ) |
| POST | `/api/admin/rental-deals` | создать сделку, договор, ссылку на оплату и QR (любой админ) |
| POST | `/api/admin/rental-deals/{id}/refresh` | проверить платёж в Т-Банке (любой админ) |
| PUT | `/api/admin/rental-deals/{id}/contract` | заменить PDF черновика договора (любой админ) |
| POST | `/api/admin/rental-deals/{id}/submit` | отправить проверенный договор в Подпислон (любой админ) |
| POST | `/api/admin/rental-deals/{id}/cancel` | отменить неоплаченную сделку и освободить велосипед (любой админ) |
| POST | `/api/admin/rental-deals/{id}/confirm` | только Development: сымитировать успешную оплату |
| GET | `/api/account/rental-deals` | аренда и ссылка на оплату клиента (роль `customer`) |

Токены — JWT Bearer. Клиентские токены имеют роль `customer`, админские — `admin`
и claim `admin_role` (`admin` — главный администратор, `manager` — сделки аренды и
документы). Управление велосипедами и администраторами требует политику
`super_admin`; сделки аренды, `/api/admin/documents`, `/api/admin/users` и чтение
`/api/admin/bikes` доступны любой административной роли.

## Подписание документов

- Админ загружает PDF, выбирает зарегистрированного пользователя и тип документа
  (`rental_contract`, `handover_act`, `return_act`, `additional_agreement`).
- API сохраняет исходный PDF в `Storage:Documents:RootPath` (`uploads/documents`),
  считает SHA-256 и создаёт строку в `signable_documents`.
- Файл отправляется в Подпислон (`PUT /add-document`); пользователь получает SMS
  со ссылкой на подпись. `external_doc_id` и событие `sent` сохраняются в БД.
- Кнопка «Обновить статус» опрашивает Подпислон. При статусе «Подписан» API
  скачивает подписанный PDF, сохраняет его, пишет `document_signatures` и
  `signing_events`. Подписанный файл можно скачать из админки.
- Для работы задайте `Podpislon__ApiKey` (ключ создаётся в личном кабинете
  Подпислона, раздел «Интеграции»). Без ключа отправка возвращает `502` с понятным
  сообщением. В Development API сам читает `.env` в корне репозитория (переменные
  `Podpislon__ApiKey`, `Storage__*` и т. п.); реальные переменные окружения имеют
  приоритет. Вне Development задайте переменные окружения или appsettings.
- Шаблон `legal_documents` и согласие `user_acceptances` создаются автоматически
  при первом использовании, потому что соответствующие FK в схеме `NOT NULL`.

## Аренда и оплата

- Администратор (главный или `manager`) выбирает клиента, свободный велосипед, дату
  начала и срок в неделях. Менеджеры оформляют сделки, проверяют договоры и отправляют
  их на подпись; управление парком велосипедов и администраторами остаётся у главного
  администратора.
- API создаёт аренду со статусом `active` (велосипед резервируется через
  `uq_active_rental_bike`), черновик договора в `signable_documents` и платёж
  `pending` в `payments`. Сумма — `weekly_price_kop × недели` в копейках; ставка и
  залог фиксируются в снимке аренды.
- `ITBankClient` инициирует платёж в Т-Банке (`Init`), сохраняет `provider_tx_id` и
  `payment_url`. QR-код генерируется на сервере из ссылки (`QRCoder`) и отдаётся как
  `data:image/png;base64,...`; ссылка и QR доступны и менеджеру, и клиенту в личном
  кабинете.
- Статус проверяется через `GetState` при ручном обновлении и фоновым
  `RentalPaymentPollingService`. При успешной оплате договор остаётся черновиком:
  админка показывает «Оплачено, ожидает проверки», менеджер может открыть PDF,
  заменить его (`PUT /api/admin/rental-deals/{id}/contract`) и затем отправить в
  Подпислон (`POST /api/admin/rental-deals/{id}/submit`). Реквизиты расчётного счёта
  берутся из `Rentals:SettlementRequisites`.
- Отменить сделку можно только до оплаты: `cancel` перепроверяет платёж в Т-Банке и
  возвращает `409`, если он уже подтверждён (возврат средств не реализован).
- Для Т-Банка задайте `TBank__TerminalKey`, `TBank__Password`, `TBank__BaseUrl` и
  (опционально) `TBank__NotificationUrl`/`SuccessUrl`/`FailUrl`. `TBank__Password` —
  пароль терминала, не API-ключ. Без настроек платёж вернёт `502`.
- В Development включён `TBank:SandboxEmulator`: он выдаёт локальную ссылку на оплату
  и никогда не подтверждает платёж сам. Для сквозной проверки используйте
  `POST /api/admin/rental-deals/{id}/confirm` (маршрут существует только в
  Development).
- Реквизиты для договора задаются в `Rentals__SettlementRequisites`. Поля паспорта в
  шаблоне заполняются прочерком: приложение не хранит паспортные данные в открытом
  виде.

## Карточка товара для эквайринга

- В админской форме велосипеда есть поля карточки товара: подробное описание и
  потребительские свойства, страна-производитель, гарантия, срок службы и правила
  безопасного использования. Они показываются на публичной странице `/bikes/{id}`
  вместе с ценой в рублях.
- Реквизиты продавца, контакты, режим работы, условия оплаты/получения/возврата и
  ссылки на оферту и политику ПДн отдаёт `GET /api/shop` из секции `Shop`
  (`Shop__SellerName`, `Shop__SellerFullName`, `Shop__Inn`, `Shop__Ogrn`,
  `Shop__Address`, `Shop__Phone`, `Shop__Email`, `Shop__WorkingHours`,
  `Shop__OfferUrl`, `Shop__PrivacyPolicyUrl`, а также тексты условий). Блок выводится
  под карточкой товара.
- Перед подачей заявки на терминал заполните `Shop:*` реальными данными продавца:
  банк проверяет их на сайте. Логотипы Т-Банка и платёжных систем размещаются по
  правилам банка; в репозитории готовых ассетов нет.

## Аутентификация

- Клиент вводит телефон, получает код и подтверждает его. Если телефона ещё нет в
  `users`, после проверки кода выдаётся короткоживущий registration-token и
  запрашиваются ФИО и дата рождения. Коды хранятся в `phone_login_codes` только в
  виде SHA-256 хэша.
- В Development используется тестовый генератор кода `1234`
  (`Auth:Phone:TestCode`), а `Auth:Phone:ExposeTestCode` возвращает его в ответе
  `request-code`, чтобы UI мог показать подсказку. Реальный SMS-провайдер
  подключается заменой `ISmsSender`/`ILoginCodeGenerator`.
- Пароли администраторов хранятся как PBKDF2-SHA256 хэши. JWT подписывается
  `Auth:Jwt:SigningKey`; в Development ключ лежит в
  `appsettings.Development.json`, для других окружений задайте
  `Auth__Jwt__SigningKey` (не менее 32 байт).

## Текущие ограничения

- Реальный SMS-провайдер не подключён: в Development всегда используется код
  `1234`. Без настроенного `Auth:Phone:TestCode` API не стартует.
- `Auth:AllowPublicAdminRegistration` удалён: публичной регистрации администраторов
  нет. Главный администратор создаёт остальных через `/api/admin/admins`, а на пустой
  БД может быть создан из `Auth:BootstrapAdmin` при старте.
- Нет rate limiting для `/api/auth/phone/request-code` и `/api/auth/admin/login`;
  добавьте его перед публичным запуском.
- Интеграция с Подпислоном реализована (`IPodpislonClient` + HTTP-клиент), но для
  реальной отправки нужен `Podpislon__ApiKey`. Без ключа API возвращает `502` с
  сообщением о необходимости настройки.
- Т-Банк реализован по известной схеме acquiring API v2 (`Init`, `GetState`); сверьте
  параметры и подпись с актуальной документацией провайдера перед продакшеном.
  Платёжные уведомления (webhook) не подключены — статус тянется polling-ом.
- Очередной недельный платёж, залог-холд и возврат средств пока не создаются
  автоматически: первая оплата покрывает выбранный срок.
