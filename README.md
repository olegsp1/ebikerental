# eBikeRental

Сервис аренды электровелосипедов: каталог доступных велосипедов, вход клиентов по
телефону с подтверждением звонком (sms.ru), админ-панель с логином и паролем, личный
кабинет с посуточной оплатой и договоры с ПЭП через `podpislon.ru`.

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
docker-compose.yml       локальная разработка (PostgreSQL)
docker-compose.prod.yml  production-стек для VPS (PostgreSQL + API + web)
backend/Dockerfile       сборка API (context — корень репозитория)
frontend/Dockerfile      сборка frontend и раздача через Caddy
frontend/Caddyfile       SPA + proxy /api и /health, авто-HTTPS для домена
.env.prod.example        шаблон переменных для VPS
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

   Для генерации договора нужен установленный Chrome, Chromium или Edge. Путь можно
   задать переменной `CONTRACT_BROWSER_PATH` (или `PUPPETEER_EXECUTABLE_PATH`).

3. Запустить frontend:

   ```powershell
   cd frontend
   npm install
   npm run dev
   ```

   UI: `http://localhost:5173`. Vite проксирует `/api` и `/health` на `:5080`.

4. Войти в Development-режиме:

   - клиент: номер телефона и звонок с него на выданный номер (в Development
     работает эмулятор sms.ru: звонок имитируется, номер подтверждается сразу);
   - администратор: отдельная страница `/admin/login` (ссылок на неё в интерфейсе нет).
     Главный администратор `admin` имеет полный доступ и создаёт остальных
     администраторов в разделе «Администраторы». Остальные администраторы видят
     только подписание документов. Публичной регистрации администраторов нет.

   На пустой БД главный администратор создаётся один раз при старте API из
   `Auth:BootstrapAdmin:Login` / `Password` (или переменных
   `Auth__BootstrapAdmin__Login` / `Auth__BootstrapAdmin__Password`). Если в
   `admin_accounts` уже есть записи, bootstrap ничего не меняет.

## Запуск на VPS (Docker)

Файлы для production-развёртывания всего стека:

- `docker-compose.prod.yml` — PostgreSQL, API и frontend (Caddy);
- `backend/Dockerfile` — сборка и запуск .NET 10 API;
- `frontend/Dockerfile` + `frontend/Caddyfile` — сборка Vite и раздача статики
  с проксированием `/api` и `/health` на API;
- `.env.prod.example` — шаблон переменных окружения;
- `.dockerignore` (корень) и `frontend/.dockerignore`.

Наружу публикуются только порты `HTTP_PORT`/`HTTPS_PORT` (по умолчанию 80 и 443)
контейнера `web`; PostgreSQL и API доступны только внутри сети compose. Проект
называется `ebikerental-prod`, поэтому сети и volumes не пересекаются с локальным
`docker-compose.yml`. Загруженные фото и документы хранятся в именованных volumes
`ebikerental-prod_photos` и `ebikerental-prod_documents`, данные БД — в
`ebikerental-prod_postgres_data`, сертификаты Caddy — в `ebikerental-prod_caddy_data`.

1. Установите Docker Engine с плагином Compose v2 и скопируйте репозиторий на VPS.
   Шаблон договора/акта `backend/src/EBikeRental.Infrastructure/Documents/contract-template.html`
   встраивается в сборку API, заполняется данными и конвертируется в PDF через
   headless Chrome (PuppeteerSharp). Образ API устанавливает Google Chrome и шрифты;
   отдельный PDF в корне репозитория не нужен.

2. Создайте `.env.prod` и заполните секреты:

   ```bash
   cp .env.prod.example .env.prod
   # POSTGRES_PASSWORD, Auth__Jwt__SigningKey (>= 32 байт),
   # Auth__BootstrapAdmin__Password, SmsRu__ApiId, Podpislon__ApiKey,
   # Passport__EncryptionKey (base64, 32 байта), TBank__TerminalKey/Password,
   # Rentals__* и Shop__* — реальные данные продавца.
   ```

   `Auth__BootstrapAdmin__Password` должен содержать 8–128 символов, минимум одну
   букву и одну цифру — иначе API падает при старте. Для входа клиентов нужен ключ
   sms.ru `SmsRu__ApiId` (в Development включается эмулятор `SmsRu__Emulator=true`,
   см. «Аутентификация»).

   `.env.prod` читается контейнером `api` целиком, поэтому файл обязателен и не
   должен попадать в git (он уже в `.gitignore`).

   Для HTTPS задайте в `.env.prod` домен вместо `:80`:

   ```bash
   APP_ADDRESS=example.com
   ```

   Caddy сам получит и будет продлевать сертификат Let's Encrypt; домен должен
   указывать на VPS, а порты 80 и 443 — быть доступны из интернета. Без домена
   Caddy отдаёт сайт по HTTP, и TLS можно терминировать внешним proxy.

3. Соберите и запустите стек:

   ```bash
   docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build
   ```

4. Проверьте:

   ```bash
   docker compose -f docker-compose.prod.yml --env-file .env.prod ps
   curl http://127.0.0.1/health/ready
   ```

   Сайт — `http://<VPS_IP>/`, вход администратора — `/admin/login`. Главный
   администратор создаётся при первом старте из `Auth__BootstrapAdmin__Login` /
   `Auth__BootstrapAdmin__Password`, если таблица `admin_accounts` пуста.

Полезные команды:

```bash
# логи API
docker compose -f docker-compose.prod.yml logs -f api

# обновление после git pull
docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build

# миграции для уже существующей БД (bd.sql применяется только к пустому volume).
# На уже развёрнутой БД после обновления кода примените новые миграции по порядку:
docker compose -f docker-compose.prod.yml --env-file .env.prod exec -T postgres \
  psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1 \
  < db/migrations/20261219_switch_to_daily_rental.sql
docker compose -f docker-compose.prod.yml --env-file .env.prod exec -T postgres \
  psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1 \
  < db/migrations/20261219_add_bike_requests.sql

# проверить, что колонка и таблица появились
docker compose -f docker-compose.prod.yml --env-file .env.prod exec -T postgres \
  psql -U ebikerental -d ebikerental -c "\d bikes" -c "\d bike_requests"
```

Резервное копирование: `pg_dump` для `ebikerental-prod_postgres_data` и отдельная
копия файлов из volumes `ebikerental-prod_photos` и `ebikerental-prod_documents` (они
не входят в бэкап PostgreSQL). Логи контейнеров ограничены 10 МБ × 5 файлов, чтобы не
забить диск. На уже существующей БД применяйте миграции из `db/migrations/` —
`bd.sql` выполняется только при создании пустого volume. Если перед `web` стоит
внешний proxy, ограничьте публикацию портов, например `HTTP_PORT=127.0.0.1:80` и
`HTTPS_PORT=127.0.0.1:443`.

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

- Для БД, созданной до перехода на подтверждение телефона звонком, примените
  миграцию (создаёт `phone_call_verifications`, удаляет `phone_login_codes`):

  ```powershell
  Get-Content -Raw db/migrations/20261214_add_phone_call_verifications.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до перехода с недельной оплаты на посуточную, примените
  миграцию (переименовывает ценовые колонки, пересчитывает сохранённые недельные
  цены в эквивалентную стоимость за сутки и меняет `payments.kind` на `daily`):

  ```powershell
  Get-Content -Raw db/migrations/20261219_switch_to_daily_rental.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления заявок на велосипеды, примените миграцию
  (создаёт `bike_requests`):

  ```powershell
  Get-Content -Raw db/migrations/20261219_add_bike_requests.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления склада аккумуляторов, примените миграцию
  (создаёт `batteries` и `rental_batteries`):

  ```powershell
  Get-Content -Raw db/migrations/20261221_add_batteries.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления полей зарядного устройства у велосипеда,
  примените миграцию (добавляет `bikes.charger` и `bikes.charger_value_kop`):

  ```powershell
  Get-Content -Raw db/migrations/20261221_add_bike_charger.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления оценочной стоимости и штрафов за потерю,
  примените миграцию (добавляет `bikes.value_kop`, `bikes.loss_penalty_kop`,
  `batteries.loss_penalty_kop` и `rental_batteries.loss_penalty_kop`):

  ```powershell
  Get-Content -Raw db/migrations/20261221_add_bike_value_and_loss_penalties.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления отдельно создаваемых папок моделей каталога,
  примените миграцию (создаёт `bike_models`, заводит отдельную папку каждому
  существующему велосипеду и делает `bikes.model_id` обязательным):

  ```powershell
  Get-Content -Raw db/migrations/20261223_add_bike_models.sql |
    docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1
  ```

- Для БД, созданной до появления необязательной цены без скидки, примените
  миграцию `db/migrations/20261220_add_bike_price_without_discount.sql`.

- Для БД, созданной до появления номера и типа аккумулятора, примените миграцию
  (добавляет `batteries.number`, `batteries.type`, `rental_batteries.number` и
  `rental_batteries.type`):

  ```powershell
  Get-Content -Raw db/migrations/20270101_add_battery_number_and_type.sql |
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
| GET | `/api/bikes` | доступные велосипеды (`?includeUnavailable=true` — все, сначала доступные) |
| GET | `/api/bikes/{id}` | карточка велосипеда |
| GET | `/api/shop` | реквизиты продавца и условия аренды для страницы товара |
| POST | `/api/auth/phone/call` | получить номер для подтверждающего звонка и идентификатор проверки |
| GET | `/api/auth/phone/call/{id}` | статус проверки: `pending`, `expired`, токен или регистрация |
| POST | `/api/auth/phone/register` | создать клиента после подтверждения телефона (email + оба согласия обязательны) |
| POST | `/api/auth/admin/login` | вход администратора |
| GET | `/api/auth/me` | текущий пользователь по access-токену (включая email клиента) |
| PUT | `/api/auth/me/email` | клиент меняет свой email в настройках профиля |
| GET | `/api/admin/admins` | список администраторов (главный админ) |
| POST | `/api/admin/admins` | создать администратора с доступом к документам (главный админ) |
| GET | `/api/admin/bikes` | все велосипеды (любой админ) |
| POST | `/api/admin/bikes` | добавить велосипед (главный админ) |
| PUT | `/api/admin/bikes/{id}` | обновить велосипед (главный админ) |
| PATCH | `/api/admin/bikes/{id}/status` | изменить статус/доступность велосипеда (главный админ) |
| DELETE | `/api/admin/bikes/{id}` | удалить велосипед без аренд (главный админ) |
| POST | `/api/admin/bikes/{id}/photos` | загрузить фото велосипеда (главный админ) |
| GET | `/api/admin/bike-models` | папки моделей каталога (любой админ) |
| POST | `/api/admin/bike-models` | создать папку модели (главный админ) |
| PUT | `/api/admin/bike-models/{id}` | переименовать папку модели (главный админ) |
| DELETE | `/api/admin/bike-models/{id}` | удалить пустую папку модели (главный админ) |
| GET | `/api/admin/batteries` | список аккумуляторов (`?activeOnly=true` — только доступные; любой админ) |
| POST | `/api/admin/batteries` | добавить аккумулятор (главный админ) |
| PUT | `/api/admin/batteries/{id}` | обновить аккумулятор (главный админ) |
| DELETE | `/api/admin/batteries/{id}` | удалить аккумулятор без сделок (главный админ) |
| GET | `/api/admin/users` | поиск пользователей для подписания и паспортных данных (роль `admin`) |
| GET | `/api/admin/users/{id}/passport` | расшифрованные паспортные данные клиента (любой админ) |
| PUT | `/api/admin/users/{id}/passport` | сохранить паспортные данные клиента в зашифрованном виде (любой админ) |
| GET | `/api/admin/documents` | список документов на подпись: подписанные и не подписанные менее суток (роль `admin`) |
| GET | `/api/admin/documents/hidden` | скрытые договоры: не подписанные более суток (роль `admin`) |
| POST | `/api/admin/documents` | загрузить PDF и отправить на подпись (роль `admin`) |
| POST | `/api/admin/documents/{id}/refresh` | обновить статус из Подпислона (роль `admin`) |
| GET | `/api/admin/documents/{id}/file` | скачать исходный/подписанный PDF (роль `admin`) |
| GET | `/api/admin/bike-requests` | все заявки клиентов на велосипеды (любой админ) |
| DELETE | `/api/admin/bike-requests/{id}` | удалить заявку клиента (любой админ) |
| GET | `/api/admin/rental-deals` | список сделок аренды (любой админ) |
| POST | `/api/admin/rental-deals` | создать сделку, договор, ссылку на оплату и QR (любой админ) |
| POST | `/api/admin/rental-deals/{id}/refresh` | проверить платёж в Т-Банке (любой админ) |
| PUT | `/api/admin/rental-deals/{id}/contract` | заменить PDF черновика договора (любой админ) |
| POST | `/api/admin/rental-deals/{id}/submit` | отправить проверенный договор в Подпислон (любой админ) |
| POST | `/api/admin/rental-deals/{id}/cancel` | отменить неоплаченную сделку и освободить велосипед (любой админ) |
| POST | `/api/admin/rental-deals/{id}/retry-payment` | создать новую ссылку на оплату после неуспешного платежа (любой админ) |
| POST | `/api/admin/rental-deals/{id}/confirm` | только Development: сымитировать успешную оплату |
| POST | `/api/payments/tbank/notification` | публичное HTTP-уведомление Т-Банка о статусе платежа и привязке карты (проверка токена, ответ `OK`) |
| GET | `/api/account/rental-deals` | аренда и ссылка на оплату клиента (роль `customer`) |
| POST | `/api/account/rental-deals/{id}/retry-payment` | повторить неуспешную оплату своей аренды (роль `customer`) |
| POST | `/api/account/bike-requests` | подать заявку на велосипед (роль `customer`) |

Токены — JWT Bearer. Клиентские токены имеют роль `customer`, админские — `admin`
и claim `admin_role` (`admin` — главный администратор, `manager` — сделки аренды и
документы). Управление велосипедами и администраторами требует политику
`super_admin`; сделки аренды, `/api/admin/documents`, `/api/admin/users`,
паспортные данные и чтение `/api/admin/bikes` доступны любой административной роли.

## Регистрация клиента

- После подтверждения телефона клиент заполняет ФИО и обязательный адрес
  электронной почты, а также отмечает два обязательных чекбокса:
  ознакомление с политикой обработки персональных данных
  (`/docs/privacy_policy_final.pdf`) и согласие на обработку персональных данных
  (`/docs/сonsent_Personal_Data.pdf`).
- Кнопка «Создать аккаунт» недоступна, пока оба чекбокса не отмечены; API
  дополнительно проверяет согласия и формат email (регистр не важен) и сохраняет
  факт согласия в `legal_documents` / `user_acceptances`. Несколько клиентов могут
  указывать одну и ту же почту — уникальным остаётся только телефон.
- PDF-файлы лежат в `frontend/public/docs/` и отдаются как статические файлы.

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

- Зарегистрированный клиент на странице велосипеда (`/bikes/{id}`) нажимает «Подать
  заявку». `POST /api/account/bike-requests` сохраняет заявку в `bike_requests` (одна
  заявка на пару клиент–велосипед, повторная возвращает `409`). Все заявки с ФИО,
  телефоном, велосипедом и временем подачи показываются администратору на странице
  `/admin/bike-requests` через `GET /api/admin/bike-requests`; заявку можно удалить кнопкой
  «Удалить» (`DELETE /api/admin/bike-requests/{id}`).
- Администратор (главный или `manager`) выбирает клиента, свободный велосипед, дату
  начала, срок в днях и при необходимости аккумуляторы. Менеджеры оформляют сделки,
  проверяют договоры и отправляют их на подпись; управление парком велосипедов,
  аккумуляторами и администраторами остаётся у главного администратора.
- API создаёт аренду со статусом `active` (велосипед резервируется через
  `uq_active_rental_bike`), черновики договора и акта приёма-передачи в
  `signable_documents`, отправляет их в Подпислон и позже создаёт платёж `pending` в
  `payments`. Сумма — `(daily_price_kop велосипеда + сумма
  daily_price_kop выбранных аккумуляторов) × дни` в копейках; цена за сутки, залог
  и снимок выбранных аккумуляторов фиксируются в аренде. Если клиент уже подписывал
  рамочный договор, при повторной аренде он переиспользуется, а на подпись
  отправляется только новый акт приёма-передачи.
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
- Если платёж не прошёл, аренда остаётся активной, а велосипед закреплённым за сделкой.
  Кнопка «Повторить оплату» (`POST /api/admin/rental-deals/{id}/retry-payment` или
  `POST /api/account/rental-deals/{id}/retry-payment` для клиента) создаёт новую
  попытку платежа за тот же период и новую ссылку с QR-кодом: для первой оплаты — с
  `Recurrent=Y` и `CustomerKey` для привязки карты, для продления — обычную ссылку на
  оплату. Успешная повторная оплата продления сдвигает дату следующего списания.
- Для Т-Банка задайте `TBank__TerminalKey`, `TBank__Password`, `TBank__BaseUrl` и
  `TBank__NotificationUrl`/`SuccessUrl`/`FailUrl`. `TBank__Password` — пароль
  терминала, не API-ключ. Без настроек платёж вернёт `502`. Для привязки карты и
  автопродления `TBank__NotificationUrl` должен указывать на публичный HTTPS-адрес
  `https://<домен>/api/payments/tbank/notification` (Т-Банк обращается только на
  порт 443), а в терминале должна быть включена возможность платежей по сохранённым
  реквизитам (на DEMO-терминале её включает поддержка Т-Банка). `RebillId` приходит
  в HTTP-уведомлении `AUTHORIZED`; если `GetState` подтвердил платёж без `RebillId`,
  API дополнительно запрашивает `GetCardList` по `CustomerKey`. Фронтенд опрашивает
  сделку, пока карта не привязана, и показывает «Карта привязана», как только
  сохранён токен способа оплаты. Для тестовой среды используйте
  `TBank__BaseUrl=https://rest-api-test.tinkoff.ru/v2`, боевой терминал без
  приставки `DEMO`, белый список IP и актуальные тестовые карты из документации
  Т-Банка. Сертификат `securepay.tinkoff.ru` выпущен под Russian Trusted Root CA,
  поэтому production-образ API добавляет
  `backend/certs/russian_trusted_root_ca.crt` в системное хранилище доверенных
  сертификатов при сборке.
- В Development включён `TBank:SandboxEmulator`: он выдаёт локальную ссылку на оплату
  и никогда не подтверждает платёж сам. Ссылка ведёт на страницу-эмулятор
  `GET /api/dev/payments/{orderId}` (адрес задаётся `TBank:EmulatorPaymentUrlBase`,
  по умолчанию `http://localhost:5080/api/dev/payments`): на ней видно сделку и есть
  кнопка «Подтвердить оплату» (`POST /api/dev/payments/{orderId}/pay`). Альтернатива —
  `POST /api/admin/rental-deals/{id}/confirm`. Оба маршрута существуют только в
  Development.
- Реквизиты для договора задаются в `Rentals__SettlementRequisites`. Серия и номер
  паспорта подставляются в шаблон из зашифрованных данных клиента (см. «Паспортные
  данные»); если они не заполнены, в договоре остаются прочерки.
- Акт приёма-передачи печатает марку велосипеда, инвентарный номер как модель,
  номер рамы, выбранные аккумуляторы с их оценочной стоимостью, зарядное устройство
  и его стоимость из полей велосипеда (`bikes.charger`, `bikes.charger_value_kop`).
  Оценочная стоимость велосипеда (`bikes.value_kop`) и штраф в случае его потери
  (`bikes.loss_penalty_kop`) задаются в карточке велосипеда, а штраф в случае потери
  аккумулятора (`batteries.loss_penalty_kop`) — в карточке аккумулятора и
  снимке `rental_batteries`. Годовая сумма материальной ответственности остаётся
  в `Rentals:MaterialLiabilityYearKop`. Нулевые суммы печатаются как прочерк; все
  суммы хранятся в копейках.

## Паспортные данные

- В админ-панели на странице `/admin/passport` («Персональные данные», раздел
  «Паспортные данные клиента») можно найти
  зарегистрированного пользователя, указать дату рождения, серию и номер паспорта,
  дату выдачи, код подразделения, кем выдан, адрес регистрации и фактическое место
  проживания. Дата рождения при регистрации не запрашивается: она хранится в
  `users.birth_date` и заполняется администратором здесь же.
  Сохранение идёт через `PUT /api/admin/users/{id}/passport`, чтение — через
  `GET /api/admin/users/{id}/passport` (любой админ, ответы с `Cache-Control:
  no-store`).
- Данные шифруются на backend алгоритмом AES-256-GCM и хранятся только в
  `user_sensitive.passport_enc` в формате `[версия][nonce 12 байт][tag 16 байт]
  [шифротекст]`; идентификатор пользователя привязан как AAD, поэтому шифротекст
  нельзя перенести на другого клиента. Открытых колонок с паспортом нет, PII не
  логируется.
- Ключ задаётся переменной окружения `Passport__EncryptionKey` (base64 или 64 hex
  символа, ровно 32 байта). Сгенерировать: `openssl rand -base64 32`. В Development
  используется отдельный dev-ключ из `appsettings.Development.json`; в production
  без корректного ключа API не стартует. Не меняйте ключ без перешифрования
  существующих записей — иначе старые данные не расшифруются.
- При сохранении `retention_until` устанавливается не раньше чем через 3 года от
  текущей даты (если срок уже больше, он не сокращается).
- Серия и номер паспорта автоматически подставляются в черновик договора аренды,
  если паспортные данные клиента сохранены.

## Карточка товара для эквайринга

- Каталог на главной странице показывает папки моделей из `bike_models`, а не
  группирует велосипеды по названию. Папки создаются отдельно в разделе «Папки
  моделей» на `/admin/bikes`; названия могут совпадать, удалить можно только пустую
  папку. В форме велосипеда выбирается папка модели (`modelId`).
- В админской форме велосипеда есть поля карточки товара: подробное описание и
  потребительские свойства, страна-производитель, гарантия, срок службы и правила
  безопасного использования. Они показываются на публичной странице `/bikes/{id}`
  вместе с ценой в рублях. Необязательное поле «Цена без скидки» хранится в
  `bikes.daily_price_without_discount_kop` и должно быть больше обычной цены
  `daily_price_kop`; при заполнении текущей остаётся цена из поля «Цена», а цена без
  скидки показывается зачёркнутой.
- Реквизиты продавца, контакты, условия оплаты/получения/возврата и политика
  обработки персональных данных отдаются через `GET /api/shop` из секции `Shop`
  (`Shop__SellerName`, `Shop__SellerFullName`, `Shop__Inn`, `Shop__Ogrn`,
  `Shop__Address`, `Shop__Phone`, `Shop__Email`, `Shop__Site`, а также тексты условий;
  длинный текст политики задаётся в `ShopOptions`/appsettings). Реквизиты продавца
  (ИП, ИНН, ОГРНИП) и ссылка на политику ПДн выводятся в футере сайта, включая
  главную страницу с каталогом; документы открываются на страницах `/offer` (условия оплаты,
  получения и возврата) и `/privacy`.
- Перед подачей заявки на терминал заполните `Shop:*` реальными данными продавца:
  банк проверяет их на сайте. Логотипы Т-Банка и платёжных систем размещаются по
  правилам банка; в репозитории готовых ассетов нет.

## Аутентификация

- Клиент вводит телефон и получает номер, на который нужно позвонить с этого же
  телефона. `IPhoneCallVerifier` (`sms.ru` callcheck) выдаёт номер на каждую проверку;
  UI опрашивает `GET /api/auth/phone/call/{id}`, пока провайдер не подтвердит звонок.
  Подтверждение хранится в `phone_call_verifications` (id проверки у провайдера, номера
  для звонка, срок, время подтверждения и расхода). Код из SMS не используется.
- Если телефона ещё нет в `users`, после подтверждения звонка выдаётся короткоживущий
  registration-token и запрашиваются ФИО и адрес электронной почты.
- Настройки провайдера — секция `SmsRu` (`BaseUrl`, `ApiId`, `TimeoutSeconds`,
  `Emulator`). В Development `SmsRu:Emulator=true`: граница `IPhoneCallVerifier`
  возвращает заглушечные номера и подтверждает проверку без реального звонка. В
  production нужен `SmsRu__ApiId`; без него и без эмулятора API не стартует.
- Пароли администраторов хранятся как PBKDF2-SHA256 хэши. JWT подписывается
  `Auth:Jwt:SigningKey`; в Development ключ лежит в
  `appsettings.Development.json`, для других окружений задайте
  `Auth__Jwt__SigningKey` (не менее 32 байт).

## Текущие ограничения

- Подтверждение телефона идёт через sms.ru callcheck: в production нужен
  `SmsRu__ApiId`, эмулятор допустим только в Development. Webhook провайдера не
  подключён — статус тянется опросом `callcheck/status`. Лимита попыток и rate
  limiting для `/api/auth/phone/call` и `/api/auth/admin/login` нет; проверка живёт
  `Auth:Phone:CallTtlMinutes` (по умолчанию 5 минут, как у sms.ru), после чего
  запрашивается новый номер.
- `Auth:AllowPublicAdminRegistration` удалён: публичной регистрации администраторов
  нет. Главный администратор создаёт остальных через `/api/admin/admins`, а на пустой
  БД может быть создан из `Auth:BootstrapAdmin` при старте.
- Интеграция с Подпислоном реализована (`IPodpislonClient` + HTTP-клиент), но для
  реальной отправки нужен `Podpislon__ApiKey`. Без ключа API возвращает `502` с
  сообщением о необходимости настройки.
- Т-Банк реализован по схеме acquiring API v2 (`Init`, `GetState`, `Charge`,
  `GetCardList`) с HTTP-уведомлениями на `/api/payments/tbank/notification` и
  фоновым опросом статусов; сверьте параметры и подпись с актуальной документацией
  провайдера перед продакшеном.
- Автопродление списывает оплату следующего периода с сохранённой карты
  (`RebillId`) и требует включённых платежей по сохранённым реквизитам в терминале.
  Залог-холд и возврат средств пока не реализованы.
