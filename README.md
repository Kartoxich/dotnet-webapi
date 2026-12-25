# dotnet-webapi — registration module

Back-end course project (group A1, lesson `1.1.0 Регистрация`): a minimal-API service
with registration, email confirmation (one-time code or magic link) and resend, on
.NET 10, PostgreSQL and EF Core.

## Requirements

- .NET 10 SDK
- Docker (for PostgreSQL and Mailpit)

## Run

```bash
cd src/FEDept.BackendCourse.GroupA1.Api.Template
docker compose up -d
dotnet ef database update
dotnet run
```

The API listens on `http://localhost:5117`. `docker compose` starts:

- **db** — PostgreSQL 18 on `localhost:5432`, password `devpass`
- **mailpit** — SMTP on `localhost:1025`, web UI on <http://localhost:8025>

Every confirmation email lands in Mailpit. Open <http://localhost:8025> to read the
code or the link.

Migrations are not applied on startup; run `dotnet ef database update` yourself after
pulling changes.

## Tests

```bash
dotnet test
```

`RegisterConflictTests` talks to the real database and uses
`appsettings.Development.json`, so `docker compose up -d` and `dotnet ef database update`
must have run first.

## Endpoints

| Method | Path | Purpose |
| ------ | ---- | ------- |
| `GET` | `/health` | Liveness plus a database round trip |
| `POST` | `/auth/register` | Create an account |
| `POST` | `/auth/register/confirm` | Confirm a pending account |
| `POST` | `/auth/register/resend` | Send the confirmation email again |

In Development the OpenAPI document is served at `/openapi/v1.json`.

### `POST /auth/register`

```json
{ "email": "user@example.com", "password": "secret12" }
```

| Status | When |
| ------ | ---- |
| `201` | Created active — `{ id, email, status }`. Returned when confirmation is off |
| `202` | Created pending — the confirmation ticket below |
| `400` | Validation failed — `application/problem+json` with an `errors` map |
| `409` | Email already registered |
| `429` | Registration rate limit reached |
| `503` | The confirmation email could not be sent; the account is not created |

A `202` body:

```json
{
  "confirmationRequired": true,
  "method": "otp",
  "attemptId": "018f...",
  "expiresInSeconds": 600,
  "resendAfterSeconds": 60
}
```

### `POST /auth/register/confirm`

By code:

```json
{ "attemptId": "018f...", "code": "123456" }
```

By magic link token:

```json
{ "token": "..." }
```

| Status | When |
| ------ | ---- |
| `200` | Confirmed — `{ id, email, status: "active" }` |
| `400` | Invalid code or invalid request |
| `429` | Five wrong codes used up the attempt, or the confirm rate limit was hit |

A magic link activates the account **only through `POST`**. Opening the link with `GET`
changes nothing, so mail scanners and previews cannot consume the token.

### `POST /auth/register/resend`

```json
{ "email": "user@example.com" }
```

| Status | When |
| ------ | ---- |
| `202` | A new code or link was sent; a new code replaces the previous one |
| `202` | Neutral answer for an unknown or already active email — identical to the one above |
| `400` | Validation failed |
| `429` | Asked again inside the cooldown, or the resend rate limit was hit; carries `Retry-After` |
| `503` | The email could not be sent |

## curl walkthrough

```bash
curl -s http://localhost:5117/auth/register \
  -H 'Content-Type: application/json' \
  -d '{"email":"user@example.com","password":"secret12"}'
```

Copy `attemptId` from the `202`, read the code in Mailpit, then:

```bash
curl -s http://localhost:5117/auth/register/confirm \
  -H 'Content-Type: application/json' \
  -d '{"attemptId":"<attemptId>","code":"<code>"}'
```

Resend:

```bash
curl -s -i http://localhost:5117/auth/register/resend \
  -H 'Content-Type: application/json' \
  -d '{"email":"user@example.com"}'
```

`-i` shows the `Retry-After` header on a `429`.

## Configuration

All keys live in `appsettings.json`; `appsettings.Development.json` overrides the ones
that differ locally.

| Key | Meaning |
| --- | ------- |
| `ConnectionStrings:Default` | PostgreSQL connection string. Required, not blank |
| `Registration:RequireConfirmation` | `true`: new accounts start `pending`; `false`: `active` immediately. Required |
| `Registration:Method` | `otp` or `magic_link`. Required |
| `Registration:PerMinute` | Registration requests allowed per IP per minute |
| `Code:MaxAttempts` | Wrong codes before the attempt is consumed |
| `Code:TtlMinutes` | Lifetime of a code or link |
| `Code:PerMinute` | Confirm requests allowed per IP per minute. Must stay above `Code:MaxAttempts`, or the lockout hides behind the rate limiter |
| `Code:Key` | HMAC key for the stored code and token hash. At least 32 bytes, must differ from the other secrets. Never commit a real one |
| `Resend:CooldownSeconds` | Minimum gap between two sends |
| `Resend:PerMinute` | Resend requests allowed per IP per minute |
| `Login:PerMinute` | Login requests allowed per IP per minute. Required, must be greater than zero |
| `Refresh:PerMinute` | Refresh requests allowed per IP per minute. Required, must be greater than zero |
| `Security:WorkFactor` | BCrypt cost, 4 to 31. Defaults to 12 when absent |
| `Email:ConfirmationLinkBaseUrl` | Page the confirmation link points at. The page must `POST` the token |
| `Smtp:Host` / `Port` / `From` / `Security` | SMTP endpoint; defaults match Mailpit. `Port` is 1 to 65535, `From` must be a mailbox address such as `noreply@corp.local` |

`Registration:RequireConfirmation`, `Registration:Method` and `Login:EmailConfirmationEnabled`
have no defaults: a missing key stops the application at startup instead of silently
picking a mode.

### Validation

Options are validated at startup (`ValidateOnStart`), so bad configuration stops the
application before the first request. Simple per-key rules are DataAnnotations
attributes on the options class; rules across keys use `IValidateOptions<T>`
validators. Every error message names the key, for example `Code:Key must be at least 32 bytes`.

Secrets (`Jwt:AccessSecret`, `Jwt:RefreshSecret`, `Login:ChallengeHmacKey`, `Code:Key`,
`Audit:UnknownUserKey`) must each be at least 32 bytes and all different. The Jwt,
Login and Audit secrets are not in `appsettings.json`: supply them through user secrets
or environment variables (for example `Jwt__AccessSecret`). Without them the
application does not start.

## What is never stored or logged

- The password is kept only as a BCrypt hash.
- A code or link is stored only as HMAC-SHA256 of the secret; the secret itself exists
  in the email and nowhere else.
- Audit events (`auth.register.*`, `auth.confirm.*`, `auth.resend.*`,
  `auth.confirmation.sent`) carry the event name, the method and the user id. They never
  carry the password, the hash, the code, the token or a request body.

## Layout

```
src/FEDept.BackendCourse.GroupA1.Api.Template
├── Infrastructure/        persistence, repositories, email, errors, configuration
├── Migrations/            EF Core migrations
└── Modules/
    ├── Auth/              registration, confirmation, resend
    │   ├── Abstractions/  interfaces, results, errors, audit events
    │   ├── Confirm/       confirmation by code or token
    │   ├── Domain/        email normalization, code and token generation
    │   ├── Register/      registration
    │   └── Resend/        repeated sending
    └── Health/            liveness endpoint
```
