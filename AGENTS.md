# AGENTS.md

## Repository layout

- `backend/EBikeRental.sln` — .NET 10 solution with a layered dependency direction:
  `Domain` (no project refs) <- `Application` <- `Infrastructure` <- `Api`.
- `backend/src/EBikeRental.Infrastructure/Persistence/Configurations` maps the existing
  `bd.sql` schema with EF Core + Npgsql. `Api` exposes minimal API endpoints.
- `frontend/` — React 19 + Vite 9 + TypeScript. Router: `src/app/router.tsx`;
  HTTP wrapper: `src/api/client.ts`; domain UI: `src/features`; screens: `src/pages`.
- `bd.sql` — schema source of truth. `docker-compose.yml` mounts it into PostgreSQL
  init scripts, so it runs only when the Docker volume is first created.
  `db/migrations/` contains separate SQL for already initialized databases.
- `Directory.Build.props` / `global.json` — .NET 10 SDK, nullable and implicit usings.

## Commands

- Start local PostgreSQL: `docker compose up -d postgres`
  (Docker publishes PostgreSQL on host port `5433`; the API dev connection string
  in `appsettings.Development.json` uses the same port.)
- Reset DB and re-apply schema: `docker compose down -v` then `docker compose up -d postgres`
- Apply auth migration to an existing DB:
  `Get-Content -Raw db/migrations/20261203_add_auth.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply payment-link migration to an existing DB:
  `Get-Content -Raw db/migrations/20261207_add_payment_links.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply product-card field migration to an existing DB:
  `Get-Content -Raw db/migrations/20261214_add_bike_offer_fields.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the phone-call verification migration (adds `phone_call_verifications`, drops
  `phone_login_codes`) to an existing DB:
  `Get-Content -Raw db/migrations/20261214_add_phone_call_verifications.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the migration removing obsolete bike statuses `lost`/`retired` to an existing DB:
  `Get-Content -Raw db/migrations/20261218_remove_lost_retired_bike_statuses.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the daily-rental migration (renames price columns, converts stored weekly
  prices to the equivalent daily rate, switches `payments.kind` to `daily`) to an
  existing DB:
  `Get-Content -Raw db/migrations/20261219_switch_to_daily_rental.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the bike-request migration (adds `bike_requests`) to an existing DB:
  `Get-Content -Raw db/migrations/20261219_add_bike_requests.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the bike price-without-discount migration (adds nullable
  `daily_price_without_discount_kop`) to an existing DB:
  `Get-Content -Raw db/migrations/20261220_add_bike_price_without_discount.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the battery inventory migration (adds `batteries` and `rental_batteries`) to an
  existing DB:
  `Get-Content -Raw db/migrations/20261221_add_batteries.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the bike charger migration (adds `charger` and `charger_value_kop`) to an
  existing DB:
  `Get-Content -Raw db/migrations/20261221_add_bike_charger.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the bike value/loss penalty migration (adds `bikes.value_kop`,
  `bikes.loss_penalty_kop`, `batteries.loss_penalty_kop` and
  `rental_batteries.loss_penalty_kop`) to an existing DB:
  `Get-Content -Raw db/migrations/20261221_add_bike_value_and_loss_penalties.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the bike-models migration (adds `bike_models`, assigns each existing bike
  its own folder, makes `bikes.model_id` NOT NULL) to an existing DB:
  `Get-Content -Raw db/migrations/20261223_add_bike_models.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the rental-flow migration (adds `rentals.start_date`/`term_days`, return-act
  fields and the unique `(rental_id, act_type)` index) to an existing DB:
  `Get-Content -Raw db/migrations/20261225_rework_rental_flow.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the shared-email migration (drops the unique constraint/index on
  `users.email`) to an existing DB:
  `Get-Content -Raw db/migrations/20261225_allow_duplicate_user_emails.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the nullable-birth-date migration (allows customer registration without a
  birth date; the admin fills it in passport data) to an existing DB:
  `Get-Content -Raw db/migrations/20261226_make_user_birth_date_nullable.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the bike-request duration migration (adds `bike_requests.days` 1..365) to an
  existing DB:
  `Get-Content -Raw db/migrations/20261227_add_bike_request_days.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the active-payment-period migration (unique pending/succeeded payment per
  `(rental_id, period_start)`) to an existing DB:
  `Get-Content -Raw db/migrations/20261229_unique_active_payment_period.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the SBP payment-method migration (adds `rentals.payment_method_type`,
  `payment_methods.method_type`, `payments.method_type`/`sbp_request_key` and makes SBP
  the default for new rentals) to an existing DB:
  `Get-Content -Raw db/migrations/20261230_add_sbp_payment_method.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the next-payment linking migration (adds
  `rentals.link_method_on_next_payment`) to an existing DB:
  `Get-Content -Raw db/migrations/20261230_add_rental_next_payment_linking.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the late-return penalty migration (adds `kind` to
  `uq_payments_active_period` so a penalty payment and a daily payment can share a
  period start date) to an existing DB:
  `Get-Content -Raw db/migrations/20261231_add_late_return_penalty.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the battery number/type migration (adds `number` and `type` to `batteries` and
  `rental_batteries`) to an existing DB:
  `Get-Content -Raw db/migrations/20270101_add_battery_number_and_type.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Apply the parental-consent migration (adds signer fields to `signable_documents`/
  `document_signatures`, makes `document_signatures.pep_agreement_acceptance_id`
  nullable, adds parental-consent link columns to `rentals` and the
  `parental_consent` document kind) to an existing DB:
  `Get-Content -Raw db/migrations/20270101_add_parental_consent.sql | docker compose exec -T postgres psql -U ebikerental -d ebikerental -v ON_ERROR_STOP=1`
- Run API: `dotnet run --project backend/src/EBikeRental.Api`
  - HTTP: `http://localhost:5080`
  - OpenAPI (Development): `http://localhost:5080/openapi/v1.json`
- Build / test backend: `dotnet build backend/EBikeRental.sln`,
  `dotnet test backend/EBikeRental.sln`
- Run frontend: `cd frontend`, `npm install`, `npm run dev` (`http://localhost:5173`;
  Vite proxies `/api` and `/health` to `:5080`)
- Verify frontend: `npm run lint` (oxlint), `npm run build` (`tsc -b && vite build`),
  or `npm run typecheck` for types only. No frontend test runner is configured yet.
- Run the production stack on a VPS: copy `.env.prod.example` to `.env.prod`, fill in the
  secrets, then
  `docker compose -f docker-compose.prod.yml --env-file .env.prod up -d --build`.
  `backend/Dockerfile` builds from the repository root because the rental contract
  HTML template is embedded at build time; the production image also installs Google Chrome
  and fonts so the API can convert the filled template to PDF. `frontend/Dockerfile` + `frontend/Caddyfile`
  serve the SPA and proxy `/api` and `/health` to the API. The compose project is
  `ebikerental-prod`, so its networks/volumes never collide with the dev stack. Only the
  web ports (80/443) are published; PostgreSQL and the API stay on the internal network,
  uploads live in the `photos`/`documents`/`receipts` named volumes, and `bd.sql` runs
  only on a fresh postgres volume. `APP_ADDRESS` is the Caddy site address: `:80` serves plain
  HTTP, a domain turns on automatic HTTPS (certificates live in `caddy_data`).
  `Auth__BootstrapAdmin__Password` must contain a digit, otherwise the API crash-loops
  at startup.

## Backend conventions

- Preserve the dependency direction above; do not make `Domain`/`Application` reference
  EF Core, ASP.NET Core, or Infrastructure.
- EF mappings live in `Persistence/Configurations`. Enum properties use
  `SnakeCaseEnumConverter<T>` so stored values match the lowercase/snake_case `CHECK`
  constraints in `bd.sql`. Use it for every new enum-backed column.
- `bd.sql` is a bootstrap script, not a migration. On an initialized database add a
  separate SQL migration; do not make `bd.sql` re-runnable or edit applied schema in place.
- Money is integer kopecks (`*_kop`). Convert to rubles only in the API/UI display layer.
- `GET /api/bikes` returns only `available` bikes; `?includeUnavailable=true` returns
  the full fleet with available bikes first (used by the public catalog on `/`).
  `/api/admin/*` requires the `admin`
  JWT policy; keep it protected.
- Development configuration: when `ASPNETCORE_ENVIRONMENT=Development` the API loads a
  repo-root `.env` (`Infrastructure/Configuration/DotEnv.cs`). Real environment variables
  win and empty values are ignored, so `Auth__Jwt__SigningKey=` cannot blank the dev key.
  Use `.env` for local secrets such as `Podpislon__ApiKey`; never commit it.
- Bike photo metadata lives in `bike_photos`; binary files go through `IPhotoStorage`
  (`LocalPhotoStorage` in Infrastructure). Configure the root with
  `Storage:Photos:RootPath`. Public photos are served by
  `GET /api/bikes/{bikeId}/photos/{photoId}`; admin upload/delete use
  `POST /api/admin/bikes/{bikeId}/photos` and
  `DELETE /api/admin/bikes/{bikeId}/photos/{photoId}`. `BikeResponse.photos` is ordered by
  `sortOrder`, and the first item is the catalog cover.
- Product cards publish acquiring-application data: `bikes.description`,
  `country_of_origin`, `warranty_info`, `service_life`, `safety_rules` are edited in the
  admin bike form and rendered on `/bikes/:id`. Seller requisites, contacts, purchase
  terms and the privacy policy text come from `ShopOptions` (`Shop:*` configuration)
  through the public `GET /api/shop`; do not hardcode them in the UI. Requisites and the
  link to `/docs/privacy_policy_final.pdf` are rendered by `src/features/shop/ShopFooter.tsx`
  in the site footer; `src/pages/OfferPage.tsx` and `src/pages/PrivacyPage.tsx` render the legal
  information using the shared `src/features/shop/SellerRequisites.tsx` block.
- Authentication lives in `Application/Auth` (use cases and boundaries) and
  `Infrastructure/Auth` (JWT, PBKDF2).
  Customer access tokens use role
  `customer`; admin tokens use role `admin` plus claim `admin_role` (`admin` = main
  administrator, `manager` = rental deals and documents). Bike mutations, photo uploads
  and `/api/admin/admins` require the `super_admin` policy; rental deals, reading
  `/api/admin/bikes`, and document endpoints accept any admin. There is no public admin
  registration: the main admin (`admin`) creates managers through
  `POST /api/admin/admins`; on an empty database the main admin is created once at
  startup from `Auth:BootstrapAdmin` (opt-in, never overwrites).
  Admin login is the standalone `/admin/login` frontend route, intentionally unlinked
  from navigation. Registration tokens have `token_use=phone_registration` and must
  never be accepted as access tokens. Customer registration collects last name,
  first name, optional middle name and a valid email (birth date is not collected
  there; `users.birth_date` is nullable and set by an admin in passport data).
  Multiple users may share one email; only phone stays unique. Registration requires
  both mandatory consents (privacy policy and personal-data processing);
  the API rejects missing consents and records `user_acceptances` for
  `privacy_policy` and `pd_consent`. Consent PDFs are served from
  `frontend/public/docs/`. Customers can change their own email in the profile
  settings on `/account`; the API validates and normalizes it (`PUT /api/auth/me/email`,
  customer role only) and returns `email` from `GET /api/auth/me`.
- Phone ownership is verified by a call from the customer's own number through sms.ru
  callcheck: `IPhoneCallVerifier` in Application is the boundary, `SmsRuCallClient` in
  Infrastructure calls `callcheck/add` and `callcheck/status`, and `SmsRuOptions` holds
  `BaseUrl`, `ApiId`, `TimeoutSeconds`, `Emulator`. Challenges are stored in
  `phone_call_verifications`; the provider's check id and the numbers to call are
  per-check and never reused across customers. `SmsRu:Emulator` is Development-only and
  confirms a check without a real call; production requires `SmsRu__ApiId`. Never log
  phone numbers or call ids.
- Admin passwords are PBKDF2-SHA256 hashes. JWT signing key comes from
  `Auth:Jwt:SigningKey` (at least 32 bytes); do not commit production keys.
- Public auth entry points are rate-limited per client IP by the ASP.NET Core rate
  limiter: `POST /api/auth/admin/login` (`RateLimiting:AdminLogin`, default 5 per
  5 minutes) and `POST /api/auth/phone/call` (`RateLimiting:PhoneCall`, default 5 per
  10 minutes). Rejections return `429` with `AuthErrorResponse` (`rate_limited`) and
  `Retry-After`; production trusts client IPs from Caddy via
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`.
- Podpislon is an external PEP provider: `IPodpislonClient` in Application is the
  boundary, `PodpislonClient` in Infrastructure talks to
  `https://podpislon.ru/integration` using `X-Api-Key`, and `PodpislonOptions` holds
  configuration (`BaseUrl`, `ApiKey`, `TimeoutSeconds`). There are no local OTP tables for
  signing; phone login is verified by the sms.ru call flow. Persist provider
  IDs, hashes, signed file keys, and proof payloads.
- The `/admin` overview renders `src/features/services/AdminServicesSection.tsx` using
  `GET /api/admin/services` (any admin). The endpoint reports Podpislon company data and
  remaining documents (`IPodpislonClient.GetAccountInfoAsync` → `GET /get-info`) and the
  sms.ru balance (`ISmsRuAccountClient.GetAccountInfoAsync` → `GET /my/balance`, converted
  to `balanceKop`). Each provider returns its own status
  (`ok`/`not_configured`/`emulator`/`error`); API keys stay server-side and are never
  returned or logged, and failures are isolated per service.
- Admin document signing lives in `Application/Documents` and
  `Api/Endpoints/DocumentEndpoints.cs`. `POST /api/admin/documents` accepts multipart
  `file` (PDF) + `userId` + `kind`, sends the file to Podpislon, and stores a
  `signable_documents` row. `POST /api/admin/documents/{id}/refresh` polls the provider,
  saves the signed PDF through `IDocumentStorage`, and writes `document_signatures` plus
  `signing_events` once the status becomes signed. Original and signed PDFs are served by
  `GET /api/admin/documents/{id}/file` and `.../file?signed=true`. `GET /api/admin/documents`
  hides unsigned documents created more than 24 hours ago; those are returned by
  `GET /api/admin/documents/hidden` and shown on the separate admin page
  `/admin/documents/hidden`. Signed documents always stay in the main list.
- Document files use `Storage:Documents:RootPath` (`uploads/documents` in development),
  separate from bike photos. Legal template/acceptance rows are auto-created on first use
  because `signable_documents.template_id` and
  `document_signatures.pep_agreement_acceptance_id` are `NOT NULL`.
- Bike requests live in `Application/BikeRequests` (`BikeRequestService`,
  `IBikeRequestRepository`) and `Api/Endpoints/BikeRequestEndpoints.cs`. A `customer`
  submits one request per bike via `POST /api/account/bike-requests` from the bike
  detail page (`/bikes/:id`); duplicate requests return `409`. Any admin reads all
  requests with customer and bike details via `GET /api/admin/bike-requests` and can
  delete a request via `DELETE /api/admin/bike-requests/{id}`, rendered in the admin
  page by `src/features/bikeRequests/AdminBikeRequestsSection.tsx`.
  Requests cascade-delete with their bike; there is no request status or processing
  workflow yet.
- Sensitive data: `user_sensitive.passport_enc` is encrypted by the application with
  AES-256-GCM (`AesGcmPassportDataProtector`, key from `Passport__EncryptionKey`,
  user id bound as AAD, random 12-byte nonce; blob layout `[1][nonce][tag][ciphertext]`).
  Never add plaintext passport columns or log PII. Admin passport endpoints live in
  `Application/Passports` + `Api/Endpoints/PassportEndpoints.cs`: `GET/PUT
  /api/admin/users/{id}/passport` accept any admin, validate fields, save the
  customer's birth date to `users.birth_date`, set `retention_until` to at least
  today + 3 years, and fill contract passport tokens.
  User deletion is pseudonymization; preserve signed documents/signatures and honor
  `retention_until` plus contract + 3 years.
- Rental deals live in `Application/Rentals` (`RentalDealService`, `IRentalRepository`,
  `ITBankClient`, `IQrCodeGenerator`, `IContractDocumentGenerator`) and
  `Api/Endpoints/RentalEndpoints.cs`. `POST /api/admin/rental-deals` reserves an
  `available` bike, snapshots its price/batteries, renders the framework agreement and
  handover act, creates both `signable_documents` drafts and submits them to Podpislon.
  If the customer already has a signed framework agreement (resolved through
  `IDocumentSigningService.GetLatestSignedDocumentAsync` and `IDocumentRepository`),
  the new rental reuses that document (`rentals.contract_document_id`) and only a fresh
  handover act is created and sent for signing.
  Under-18 rentals: `CreateRentalDealCommand`/`CreateRentalDealRequest` accept optional
  `parentFullName` and `parentPhone` (normalized via `PhoneNumber.Normalize`). The renter
  is under 18 when `users.birth_date` is present and the business today is before their
  18th birthday (missing birth date is treated as an adult). For a minor the admin must
  provide the legal representative's full name (at least two parts, max 255 chars) and
  valid phone (`parent_full_name_required`/`invalid_parent_full_name`/
  `parent_full_name_too_long`/`invalid_parent_phone`); the service renders
  `Documents/parental-consent-template.html` (`RenderParentalConsentAsync`, consent
  number `СОГ-yyyyMMdd-xxxxxxxx`, valid until the renter's 18th birthday) with the
  parent as external signer (`signable_documents.signer_full_name`/`signer_phone`,
  `document_signatures.signer_full_name`/`phone_at_signing`, nullable
  `pep_agreement_acceptance_id`, no renter PEP acceptance). Only the consent is
  submitted first; the framework contract and handover act stay `draft` until the
  consent is signed (or the renter turns 18). Refresh/poller submits the staged drafts
  after the consent is signed and reuses an already signed framework contract for a
  repeat rental while still creating a fresh consent linked to that contract number/date.
  While the required consent is unsigned/expired/cancelled, initial payment, retry,
  renewal, and finish/return-act creation are blocked (`409 parental_consent_required`),
  and `RentalDealView` exposes `parentalConsentDocumentId`, `parentalConsentStatus`,
  `parentalConsentSigned`, `parentalConsentRequired`, `parentalConsentValidUntil`, and
  `parentFullName` (never the parent phone). Cancelling an active rental expires a
  pending consent; a consent is no longer required on/after the 18th birthday.
  `POST /api/admin/rental-deals` accepts an optional `paymentMethod` (`sbp` default or
  `card`), stored in `rentals.payment_method_type` and returned as `paymentMethod` in
  `RentalDealView`.
  No payment exists yet (`paymentStatus=missing`). `refresh`/the background poller sync
  signing status; once both documents are signed (or the reused framework contract plus
  the new handover act), the service creates the first daily
  payment for the initial period (`term_days` days). With `paymentMethod=sbp` (default)
  the service calls T-Bank `Init` with `Recurrent=Y`, `DATA.QR=true` and a description
  of at most 140 characters (no card `OperationInitiatorType`), then `GetQr` with
  `PaymentMethod=SBP` and `DataType=PAYLOAD`; the QR payload is stored in
  `payments.payment_url` and the binding `RequestKey` in `payments.sbp_request_key`.
  If the terminal rejects SBP account binding/autopayments (T-Bank `ErrorCode=5`), the
  client retries `Init` without `Recurrent` and the rental still gets a regular SBP QR
  payment. With `paymentMethod=card` it calls `Init` with `Recurrent=Y` and
  `CustomerKey`, so the payment page also binds the card. After a confirmed initial
  payment the saved method is stored in `payment_methods` (card: `RebillId`; SBP:
  `AccountToken` from the payment notification's `Data.AccountToken`, a `LINKACCOUNT`
  notification, or `GetAddAccountQrState` by `RequestKey`), linked through
  `payments.method_id` with `method_type`, and `rentals.next_payment_due` is set to the
  day after the paid period. When due, the poller charges the same period amount for the
  next `term_days` using the saved method type and advances `next_payment_due`: card
  methods call `Init` with `OperationInitiatorType=R` + T-Bank `Charge` with the
  `RebillId`; SBP methods call SBP `Init` + `ChargeQr` with the `AccountToken`. If no
  saved method token exists (for example an SBP terminal without autopayments), the due
  renewal creates a fresh `pending` payment link/QR for that period so the customer can
  pay it manually. A failed renewal is recorded and does not extend the rental. A
  failed payment no longer cancels the rental: it stays `active` and the bike stays
  `rented` so the customer can retry.
  When an active rental has no saved payment-method token, the admin deal row shows a
  «Привязать способ оплаты при следующей оплате» checkbox and a card/SBP selector
  (`PATCH /api/admin/rental-deals/{id}/next-payment` updates
  `rentals.link_method_on_next_payment` and `rentals.payment_method_type`). The next
  renewal payment (or retry of a failed renewal) then requests binding with
  `Recurrent=Y` + `CustomerKey` + `OperationInitiatorType=1` for card, or `Recurrent=Y`
  + `DATA.QR=true` for SBP, and clears the flag once that payment link/QR is created.
  `POST /api/admin/rental-deals/{id}/retry-payment`
  and the customer-owned `POST /api/account/rental-deals/{id}/retry-payment` create a
  fresh `pending` payment for the same unpaid period with a new T-Bank `Init` link
  (or SBP QR) (initial card retries keep `Recurrent=Y` + `CustomerKey`, initial SBP
  retries attempt account binding and fall back to a regular SBP QR; renewal retries
  use a regular payment link or SBP QR) and leave the old failed attempt for history.
  `RETRY_PAYMENT` is rejected with `409` unless the rental is `active` and its latest
  payment is `failed`.
  `POST /api/admin/rental-deals/{id}/finish` accepts actual return date/time,
  return condition and damage description, creates/submits the return act (kind
  `return_act`) and pauses recurring payments while the rental stays `active` and the
  bike stays `rented` (a second finish returns `409`). Only when the return act is
  signed does refresh/poller mark the rental `finished`, set `ended_at`, clear
  `next_payment_due` and free the bike. If the return act stays unsigned longer than
  `Rentals:ReturnActSigningTimeoutMinutes` (default `60`), the document is expired and
  the return act row is removed, so the rental continues with recurring payments; the
  admin can start the return flow again. Cancel is rejected while an active rental has
  a return act.
  `/api/admin/rental-deals` accepts any admin (main administrator or `manager`);
  `/api/account/rental-deals` is `customer` and mirrors the payment link + QR and
  document statuses. `cancel` is allowed only before any succeeded payment: it
  re-checks `GetState` and returns `409` when a payment is already confirmed (refunds
  are not implemented).
  Late-return penalty (`неустойка` per contract clause 5.9): 500 RUB (50 000 kop)
  per calendar day from the day after a succeeded `daily` payment's `period_end`
  through the confirmation date of the next period's payment (minus one day) or the
  actual return date inclusive (capped at today); a late renewal therefore leaves a
  fixed penalty gap while a finished rental is capped by its return date. No penalty
  accrues while the rental term is paid/auto-renewed. While the next period is unpaid
  and the rental is `active`, the penalty is still accruing (`isFixed=false`,
  `paymentStatus='accruing'`) and cannot be paid: the penalty-payment endpoints return
  `409 penalty_not_fixed`. Once the late renewal is paid or the return act is signed
  and the rental is `finished`, the penalty becomes fixed (`isFixed=true`) and payable.
  The view exposes `penalty` (`RentalPenaltyView`/`RentalPenaltyResponse`) separately
  from the rental payment: accrued/paid/outstanding days and amounts, period, fixed
  flag, and the current penalty payment status/link/QR.
  `POST /api/admin/rental-deals/{id}/penalty-payment` and
  `POST /api/account/rental-deals/{id}/penalty-payment` create (or reuse) a one-off
  `payments.kind='penalty'` payment for the currently outstanding fixed days using
  T-Bank `Init` without `Recurrent` (card `OperationInitiatorType=0`, or SBP QR),
  marking older pending penalty attempts `failed`. Penalty collection is independent
  from recurring payments: success never changes `next_payment_due` or links a saved
  card/SBP method, and a pending penalty stays refreshable/payable after the return
  act is signed and the rental is `finished`. Refresh fails stale pending penalty
  payments when the accrued range changes, clears, or is no longer fixed.
- T-Bank boundary: `ITBankClient` in Application, `TBankClient`/`TBankOptions` in
  Infrastructure. The token is SHA-256 over sorted top-level key/value pairs plus the
  terminal password; nested objects/arrays (`DATA`, `Receipt`) are excluded. Card `Init`
  sends `DATA.OperationInitiatorType`: `1` for the parent card-capture payment
  (`Recurrent=Y` + `CustomerKey`), `0` for regular payment links and `R` for
  merchant-initiated renewals. SBP `Init` sends `DATA={"QR":true}` with no
  `OperationInitiatorType` and includes `Recurrent=Y` only when account binding is
  requested (initial/retry-initial payment); if T-Bank rejects SBP account binding with
  `ErrorCode=5`/`9999`, the client retries the same `Init` without `Recurrent`. `GetQr`
  returns the QR payload (`DataType=PAYLOAD`, `PaymentMethod=SBP`) and `RequestKey`,
  `GetAddAccountQrState` resolves the `AccountToken` of an SBP autopayment binding, and
  `ChargeQr` charges a saved SBP account with `AccountToken` + `PaymentMethod=SBP`. If
  `GetState` reports that a pending transaction is not found (for example after the
  terminal credentials changed), the payment is marked `failed` so the period can be
  retried instead of returning a permanent 502. SBP supports only one-stage
  payments and has a 10 RUB minimum; existing saved card methods keep renewing with
  `Charge`/`RebillId` and SBP methods use `ChargeQr`/`AccountToken`. T-Bank `GetState`
  may confirm a payment without returning `RebillId`/`Pan`/`CardType`; the
  initial/retry-initial card `Init` sends `Recurrent=Y` + `CustomerKey` so the
  `RebillId` arrives in the `AUTHORIZED` notification. After a confirmed card payment
  without a saved token the service also falls back to `GetCardList` by `CustomerKey`
  (active `A` cards only; poller retries on later ticks). `POST /api/payments/tbank/notification`
  is the public notification endpoint: it validates the notification token (excluding
  `Token`/`Data`/`Receipt`), parses `Data.AccountToken`/`Data.RequestKey` and
  `NotificationType`, applies `AUTHORIZED`/`CONFIRMED`/failed statuses and
  `LINKACCOUNT` account bindings, and answers `200 OK`. Configure
  `TBank:NotificationUrl` to the public HTTPS endpoint
  `https://<public-host>/api/payments/tbank/notification` (T-Bank calls port 443);
  recurring/autopayments must be enabled for the terminal by T-Bank. On the test
  environment use `TBank:BaseUrl=https://rest-api-test.tinkoff.ru/v2`, a production
  terminal without the `DEMO` prefix, a whitelisted IP and the current test cards.
  `RentalDealView.CardLinked` is derived from the saved payment method token of the
  latest succeeded payment (not from `CardMask`); the UI must use `cardLinked` to
  decide whether a card or SBP account is linked and show the corresponding wording
  without a mask.
  `TBank:SandboxEmulator=true` is Development-only: `Init` returns a link to the dev
  payment page `GET /api/dev/payments/{orderId}` (base URL from
  `TBank:EmulatorPaymentUrlBase`), which confirms via
  `POST /api/dev/payments/{orderId}/pay`; sandbox `GetQr` returns that dev URL,
  `GetAddAccountQrState` returns an active sandbox SBP account, and sandbox `Charge`/
  `ChargeQr` confirm saved methods automatically. The dev-only `POST .../{id}/confirm`
  emulates confirmation from the admin UI. Signing statuses are polled; payment statuses
  are updated by notifications and by the background/on-demand polling. The frontend
  rental lists poll every 5s while a deal waits for documents, payment, or the saved
  payment method link.
- Contract rendering: `ContractDocumentGenerator` renders the embedded
  `Documents/framework-contract-template.html`, `handover-act-template.html` and
  `return-act-template.html` with `ContractTokenValues` and converts each result to PDF
  with headless Chrome through PuppeteerSharp. The browser is auto-detected (Chrome/Edge
  on Windows, `/usr/bin/google-chrome` in the production image);
  `CONTRACT_BROWSER_PATH` or `PUPPETEER_EXECUTABLE_PATH` overrides it. The framework
  agreement and handover act include `МАРКА`/`МОДЕЛЬ`/`НОМЕР_РАМЫ`-style bike details
  (`bike.name`, `bike.inventory_no`, `bike.serial_no`), passport data from decrypted
  `user_sensitive.passport_enc` (dashes when absent), charger fields and the
  `rental_batteries` snapshot. The return act fills actual return date/time, return
  condition and damage description from `rental_acts`; the date/time tokens stay on one
  line in the SVG/HTML layout. Bike/battery values and loss penalties still come from
  `bikes.value_kop`, `bikes.charger_value_kop`, `bikes.loss_penalty_kop` and
  `rental_batteries.loss_penalty_kop`; only `Rentals:MaterialLiabilityYearKop` stays
  global. `Documents/parental-consent-template.html` is rendered with
  `ContractTokenValues.BuildParentalConsent` tokens (`НОМЕР_СОГЛАСИЯ`, `ДАТА_СОГЛАСИЯ`,
  `РОДИТЕЛЬ_ФИО`, `РОДИТЕЛЬ_ТЕЛЕФОН`, `АРЕНДАТОР_ФИО`, `АРЕНДАТОР_ДАТА_РОЖДЕНИЯ`,
  `НОМЕР_ДОГОВОРА`, `ДАТА_ДОГОВОРА`, `СОГЛАСИЕ_ДЕЙСТВУЕТ_ДО`); the parent is the
  external signer and the template has no parent email token. Keep money in kopecks
  until the display layer. Rental calendar dates
  (`start_date`, contract date, renewal/return date checks) use the business timezone
  offset from `Rentals:TimeZoneOffsetMinutes` (default `180`, Moscow time), not the UTC
  date, so late-evening admin actions do not shift to the previous day. The production
  image also trusts the Russian Trusted Root CA (`backend/certs/russian_trusted_root_ca.crt`)
  so calls to `securepay.tinkoff.ru` work.
- Batteries live in `Application/Batteries` (`BatteryService`, `IBatteryRepository`)
  and `Api/Endpoints/BatteryEndpoints.cs`: any admin reads `GET /api/admin/batteries`,
  while POST/PUT/DELETE require `super_admin`; a battery with rental history cannot be
  deleted (409). `CreateRentalDealCommand.BatteryIds` selects active batteries; the
  total is `(bike.daily_price_kop + Σ battery.daily_price_kop) × days`, and the
  selected batteries are snapshotted into `rental_batteries`. Admin UI is
  `src/features/batteries/AdminBatteriesSection.tsx` on `/admin/bikes`; rental creation
  selects batteries in `AdminRentalDealsSection.tsx`.
- Customers see their own non-draft documents in the account «Документы» section via
  `GET /api/account/documents` and can download signed PDFs through
  `GET /api/account/documents/{id}/file` (ownership checked, response `no-store`).

## Frontend conventions

- Call the API through `src/api/client.ts`; `VITE_API_URL` defaults to `/api`, and the Vite
  dev proxy handles it. Do not hardcode `localhost:5080` in components.
- Keep amounts in kopecks in data/types; format rubles only when rendering.
- Add routes in `src/app/router.tsx`, screens in `src/pages`, reusable domain components
  in `src/features/<feature>`. The model catalog lives on the home page (`/`, with
  `?model=` selecting an explicit model folder by ID). Catalog folders are separate
  `bike_models` records managed on `/admin/bikes` (`AdminBikeModelsSection.tsx`), not
  derived by merging bike names; each bike stores `modelId`. Bike cards use `photos[0]` as the cover and link to the
  detail route `/bikes/:id`; the detail page shows the gallery, all specifications and
  the acquiring product-card fields. Seller requisites live in the site footer
  (`src/features/shop/ShopFooter.tsx`), not on the product card.
- TypeScript uses `verbatimModuleSyntax`: use `import type` for type-only imports.
  Linting is oxlint, not ESLint.
- Auth state lives in `src/features/auth`; tokens are attached by `src/api/client.ts`
  and persisted in `localStorage` under `ebikerental.auth.session`. Protect routes with
  `RequireAuth`; do not read tokens directly in components.
- Admin fleet management lives on the separate `/admin/bikes` page
  (`src/pages/AdminBikesPage.tsx` + `src/features/bikes/AdminBikesSection.tsx`): any
  admin can read bikes, bike model folders and their rentals (renter, dates, history from
  `/api/admin/rental-deals`); creating/renaming/deleting folders via
  `/api/admin/bike-models`, editing bike data/photos, changing status via
  `PATCH /api/admin/bikes/{id}/status`, and deleting via `DELETE /api/admin/bikes/{id}`
  remain `super_admin`. A folder containing bikes cannot be deleted (409). Bike statuses
  are `available`, `rented` and `service`; bikes with
  rental history cannot be deleted (409). The main `/admin` page (`AdminPage.tsx`) is an
  overview with cards linking to every separate admin section: `/admin/payments`,
  `/admin/bikes`, `/admin/bike-requests`, `/admin/rentals`, `/admin/passport`,
  `/admin/documents` and `/admin/admins` (super admin only). The top-nav «Админка» item
  opens a hover/focus dropdown with the same links (`Layout.tsx`).
- Manual payment receipts live in `Application/Payments` (`PaymentService`,
  `IPaymentRepository`, `IReceiptStorage`) and `Api/Endpoints/PaymentEndpoints.cs`.
  `GET /api/admin/payments` lists every payment with exact timestamps, renter and
  bike/battery data, payment type (`rental` for the first period, `renewal` for
  subsequent periods) and receipt presence. `POST /api/admin/payments/{id}/receipt`
  uploads a PDF/image receipt (20 MB max), stored as a file key in
  `payments.receipt_url` under `Storage:Receipts:RootPath`; `GET .../receipt`
  downloads it; `POST .../send-receipt` emails it to the customer's email through
  `IEmailSender` / `SmtpEmailSender` (`Smtp:Host`, `Smtp:Port`, `Smtp:UseSsl`,
  `Smtp:Username`, `Smtp:Password`, `Smtp:FromEmail`, `Smtp:FromName`). Mail is sent
  with MailKit: `Port=465` + `UseSsl=true` uses implicit TLS (`SslOnConnect`), other
  ports with `UseSsl=true` use STARTTLS. `Smtp:CheckCertificateRevocation` defaults to
  `false` because online CRL/OCSP endpoints are often unreachable; certificate chain
  and hostname validation remain enabled. All `/api/admin/payments` endpoints accept
  any admin.
- Admin document signing is rendered by `src/features/documents/AdminDocumentsSection.tsx`
  on `/admin/documents`. It searches existing users, uploads a PDF, sends it to Podpislon,
  refreshes the status, and downloads original/signed files through authenticated blob
  requests. The document rows are shared via `AdminDocumentsList.tsx`; hidden contracts
  (unsigned for more than a day) are rendered on `/admin/documents/hidden` by
  `src/pages/AdminHiddenDocumentsPage.tsx`. `AdminAdminsSection.tsx` (main admin only)
  lists admins and creates document-only managers on the separate `/admin/admins` page.
  Passport data lives on `/admin/passport` (`AdminPassportSection.tsx`).
- The bike detail page (`/bikes/:id`) renders a «Подать заявку» button below the price.
  A `customer` submits via `src/api/bikeRequests.ts` and is redirected to the instruction
  page `/instruction` (`BikeRequestInstructionPage.tsx`, text and Podpislon SMS example
  image from `frontend/public/images/podpislon-sms.jpg`); unauthenticated visitors go to
  `/login?returnTo=/bikes/:id`, and admins do not see the button. The separate
  `/admin/bike-requests` page renders `AdminBikeRequestsSection.tsx` showing all requests.
- Every payment is shown on the separate `/admin/payments` page
  (`src/pages/AdminPaymentsPage.tsx` + `src/features/payments/AdminPaymentsSection.tsx`,
  linked from `AdminPage.tsx`). Each row shows the exact Moscow time, renter data,
  rented bike/batteries, payment type (`Аренда` / `Продление`), amount, receipt upload
  (PDF or image), receipt opening and the SMTP send button.
- Rental deals are rendered on `/admin/rentals` by
  `src/features/rentals/AdminRentalDealsSection.tsx`
  (available to every admin, including `manager`), and `AccountRentalsSection.tsx` in the
  customer account. Both use `src/api/rentals.ts` and `RentalDeal` from
  `src/types/rental.ts`; the shared payment/signing/renewal block is
  `RentalPaymentPanel.tsx`. When `paymentStatus` is `failed` on an active deal the panel
  (and the admin deal row) shows «Повторить оплату», which calls the admin/customer
  retry-payment endpoint and replaces the link + QR. The admin list shows
  framework/handover/return document buttons and a «Закончить аренду» form that posts actual return date/time, condition
  and damage description to `POST /api/admin/rental-deals/{id}/finish`. While the return
  act awaits signing, the deal remains `active`, the UI labels autocontinuation as
  paused, and the finish button is hidden until the act is signed or expires. When the
  selected client is under 18, the admin rental form requires the legal representative's
  full name and phone (`parentFullName`/`parentPhone`), shows the consent status plus an
  «Открыть согласие» button, polls while `parentalConsentStatus` is `pending` or the
  staged contract/handover drafts await submission, and disables payment retry/finish
  until `parentalConsentSigned` (or consent is no longer required). The parent phone is
  never shown in the UI or API responses.

## Database invariants worth remembering

- `bd.sql` is not idempotent; apply once with `psql -d <database> -f bd.sql` or via the
  Docker first-init mount.
- Most PKs are UUIDs from `gen_random_uuid()`; `signing_events` uses `bigserial`.
  Timestamps are `timestamptz`; payment periods/due dates are `date`.
- `bikes.daily_price_kop` is the current daily price and is snapshotted into
  `rentals.daily_price_kop`; existing rentals must not follow later bike price changes.
  `bikes.daily_price_without_discount_kop` is an optional old price shown struck through
  when it is set and must be greater than `daily_price_kop`; NULL means there is no
  discount. The current price is always `daily_price_kop`.
- `bike_models` stores manually created catalog folders (`name`, duplicate names
  allowed, no merging by bike name). `bikes.model_id` is `NOT NULL` and references
  `bike_models(id)` with `RESTRICT`, so a non-empty folder cannot be deleted.
- `bike_photos` rows cascade-delete with their bike; `sort_order` controls gallery order
  (uploaded photos get the next value). The actual files are outside PostgreSQL and are
  not covered by DB backups.
- `bike_requests` stores one row per `(user_id, bike_id)` with the requested rental
  duration `days` (1..30) and `created_at`; rows cascade-delete with their bike, and a
  customer can submit only one request per bike. The admin «Оформить» action opens
  `/admin/rentals` prefilled from the request.
- `batteries` stores `brand`, `name`, `number` (inventory/serial number), `type`
  (battery type, e.g. Li-ion), `compatible_models` (free text), `daily_price_kop`
  (daily rental surcharge), `value_kop` (replacement value in the act),
  `loss_penalty_kop` (penalty if the battery is lost) and `is_active`.
  `rental_batteries` snapshots brand/model/number/type/compatible models, daily price,
  value and loss penalty per `(rental_id, battery_id)`; rows cascade-delete with the
  rental, and the battery FK is `RESTRICT` so a battery with rental history cannot be
  deleted.
- `bikes.value_kop` is the estimated bike value printed on page 1 of the act;
  `bikes.loss_penalty_kop` is the bike-loss penalty printed on page 3. Both default to
  0 and must be non-negative; zero renders as `—`.
- One active rental per bike is enforced by `uq_active_rental_bike`. One active
  (`pending`/`succeeded`) payment per `(rental_id, kind, period_start)` is enforced by
  `uq_payments_active_period`; failed attempts are kept for history. A renewal
  payment is persisted as `pending` before `Init`, its `provider_tx_id` is saved
  before `Charge`, and an ambiguous `Charge` outcome is verified via `GetState`
  instead of being marked failed.
- `rentals.contract_document_id` is `NOT NULL`: create the `signable_documents` row first.
  `rentals.start_date` is the first period start and `rentals.term_days` (1..365) is the
  renewal term; `rentals.next_payment_due` is the start of the next unpaid period and is
  NULL until the initial payment succeeds (or after finish/cancel).
  `rentals.parent_full_name`/`parent_phone` store the legal representative supplied for
  an under-18 renter; `rentals.parental_consent_document_id` links the consent document
  (`signable_documents.kind='parental_consent'`) and
  `rentals.parental_consent_valid_until` is the renter's 18th birthday. The parent is
  stored on the document as `signer_full_name`/`signer_phone`; the parent phone is never
  returned by the API or logged.
- `rental_acts` has one row per `(rental_id, act_type)` (`handover`, `return`); the return
  row stores `actual_return_date`, `actual_return_time`, `return_condition`,
  `damage_description` and the `document_id` of the generated return act. An unsigned
  return act that times out (1 hour by default) is removed from `rental_acts`; its
  `signable_documents` row is marked `expired` (documents with signing events are kept
  for audit) and a later finish creates a fresh return act/document.
- `payments.rental_id` and `payments.user_id` are `NOT NULL`; create the rental before the
  payment. `payments.payment_url` stores the acquiring link (for SBP — the QR payload),
  `payments.sbp_request_key` the SBP account-binding `RequestKey`, `paid_at` the
  confirmation time. `payments.kind` only allows `daily`, `deposit_hold`,
  `deposit_release`, `refund`, `penalty`; each deal/renewal period payment is `daily` for
  `(daily_price_kop + Σ battery daily_price_kop) × term_days`, while late-return
  penalty payments are `penalty` for `outstanding_days × 50 000` kop and stored with
  the penalized date range in `period_start`/`period_end`.
  Rental duration is specified in days (1..365) and the contract rate token uses the
  full daily price. `payment_methods.token` stores the T-Bank `RebillId` (card) or
  `AccountToken` (SBP) — never a card number; `payments.method_id` links a payment to
  that saved method. `rentals.payment_method_type` defaults to `sbp` for new rentals
  (the migration keeps existing rows as `card`); `payment_methods.method_type` and
  `payments.method_type` default to `card` for existing data and record `sbp` for new
  SBP methods/payments so renewals route to `ChargeQr` instead of `Charge`.
- Bikes are reserved by setting `bikes.status='rented'`; cancel or a signed return act
  finishes the rental, returns the bike to `available` and sets `ended_at`. An initial
  payment failure keeps the rental `active` and bike `rented` so the payment can be
  retried; only explicit `cancel` releases the bike. While the return act is pending the
  bike stays `rented` and the rental stays `active`.
- `signable_documents.file_key`/`content_hash` become immutable after `draft`;
  `document_signatures` and `signing_events` are append-only triggers.
  `document_signatures.pep_agreement_acceptance_id` is nullable for external signers
  (the parent); `document_signatures.signer_full_name` and
  `signable_documents.signer_full_name` store the external signer while
  `document_signatures.user_id` still points to the renter owner.
- `admin_accounts.login` is stored lowercase and unique; `password_hash` is PBKDF2.
  `phone_call_verifications` stores the provider check id, the numbers issued for the
  call, expiry, confirmation and consumption times. It replaced `phone_login_codes`.
- The schema intentionally omits geotracks, tariffs, and PII access logs. Do not add
  them without an explicit request.
