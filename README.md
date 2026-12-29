# dotnet-webapi — authentication API

Back-end course project (group A1, lessons `1.1.0 Регистрация` and `1.1.1 Аутентификация`):
a minimal-API service with registration, email confirmation, sign-in with cookie-based
JWT sessions, refresh and logout, on .NET 10, PostgreSQL and EF Core.

## Requirements

- .NET 10 SDK
- Docker (for PostgreSQL and Mailpit)
- `dotnet-ef` tool (`dotnet tool install --global dotnet-ef`)

## Run

```bash
cd src/FEDept.BackendCourse.GroupA1.Api.Template
docker compose up -d
```

Set the local secrets once. They are stored in your user profile, not in the repository:

```bash
dotnet user-secrets set "Jwt:AccessSecret"       "$(openssl rand -base64 48)"
dotnet user-secrets set "Jwt:RefreshSecret"      "$(openssl rand -base64 48)"
dotnet user-secrets set "Jwt:Issuer"             "dotnet-webapi"
dotnet user-secrets set "Jwt:Audience"           "dotnet-webapi"
dotnet user-secrets set "Login:ChallengeHmacKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "Audit:UnknownUserKey"   "$(openssl rand -base64 48)"
dotnet user-secrets set "Code:Key"               "$(openssl rand -base64 48)"
dotnet user-secrets set "Login:EmailConfirmationEnabled" "false"
dotnet user-secrets set "Login:EmailConfirmationMethod"  "otp"
```

Then:

```bash
dotnet ef database update
dotnet run --launch-profile http
```

The API listens on `http://localhost:5117`. `docker compose` starts:

- **db** — PostgreSQL 18 on `localhost:5432`, password `devpass`
- **mailpit** — SMTP on `localhost:1025`, web UI on <http://localhost:8025>

Every email lands in Mailpit. Open <http://localhost:8025> to read the code or the link.

Migrations are not applied on startup; run `dotnet ef database update` yourself after
pulling changes.

## Tests

```bash
dotnet test
```

Some tests talk to the real database, so `docker compose up -d` and
`dotnet ef database update` must have run first.

## Endpoints

| Method | Path | Access | Purpose |
| ------ | ---- | ------ | ------- |
| `GET` | `/health` | public | Liveness plus a database round trip |
| `POST` | `/auth/register` | public | Create an account |
| `POST` | `/auth/register/confirm` | public | Confirm a pending account |
| `POST` | `/auth/register/resend` | public | Send the confirmation email again |
| `POST` | `/auth/login` | public | Sign in with email and password |
| `POST` | `/auth/login/confirm` | public | Finish sign-in with the emailed code or link |
| `POST` | `/auth/login/resend` | public | Send the sign-in code or link again |
| `POST` | `/auth/refresh` | refresh cookie | Get a new token pair |
| `POST` | `/auth/logout` | public | Clear both cookies |

In Development the OpenAPI document is served at `/openapi/v1.json`. It lists every
status code, problem type and body; the tables below are a summary.

Errors are `application/problem+json`. The `type` field is `urn:fedept:auth:<name>`. Three problems also carry a
`code` field: `invalid_credentials`, `invalid_session` and `csrf_rejected`.
Every `POST` can answer `403` (`csrf-rejected`), and every `POST` with a body answers
`415` when `Content-Type` is not `application/json`.

Outside the `Development` environment every `/auth` request over plain HTTP is refused with `400`
(`https-required`). Behind a TLS-terminating proxy, forwarded headers must be configured first.

### `POST /auth/register`

```json
{ "email": "user@example.com", "password": "secret12" }
```

The password needs 8 characters or more, at most 72 bytes, a letter and a digit.
The email is at most 254 characters. A password over 72 bytes never signs in.

| Status | When |
| ------ | ---- |
| `201` | Created active — `{ id, email, status }`. Returned when confirmation is off |
| `202` | Created pending — the confirmation ticket below |
| `400` | Validation failed, with an `errors` map |
| `409` | Email already registered (`email-taken`) |
| `429` | Registration rate limit (`register-rate-limit`) |
| `503` | The email could not be sent (`mail-not-sent`; the pending account is kept, use resend), or the database is unavailable |

The confirmation ticket:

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

By code `{ "attemptId": "018f...", "code": "123456" }`, or by magic link `{ "token": "..." }`.

| Status | When |
| ------ | ---- |
| `200` | Confirmed — `{ id, email, status: "active" }` |
| `400` | Invalid request, or the code or token is wrong, expired or used (`code-invalid`) |
| `429` | Attempt used up by five wrong codes (`attempts-exhausted`), or the rate limit (`confirm-rate-limit`) |
| `503` | The database is unavailable |

A magic link activates the account **only through `POST`**. Opening the link with `GET`
changes nothing, so mail scanners and previews cannot consume the token.

### `POST /auth/register/resend`

```json
{ "email": "user@example.com" }
```

| Status | When |
| ------ | ---- |
| `202` | A new code or link was sent; it replaces the previous one |
| `202` | Unknown or already active email: `confirmationRequired: false`, empty `method`, zero `attemptId` |
| `400` | Validation failed |
| `429` | Cooldown or rate limit (`resend-rate-limit`), with `Retry-After` |
| `503` | The email could not be sent (`mail-not-sent`), or the database is unavailable |

### `POST /auth/login`

```json
{ "email": "user@example.com", "password": "secret12" }
```

| Status | When |
| ------ | ---- |
| `204` | Signed in; both cookies are set |
| `202` | Sign-in confirmation is on — the confirmation ticket, and a code or link by email |
| `400` | Validation failed |
| `401` | Unknown email, wrong password or inactive account, all alike (`invalid-credentials`) |
| `429` | Rate limit or resend pause (`login-rate-limit`), or too many failures (`login-failure-limit`), with `Retry-After` |
| `503` | Database or token signing unavailable (`service-unavailable`), or email not sent (`confirmationRequired`, `method`, `attemptId`, `retryAfterSeconds`) |

Too many failures means `Login:FailureLimit` failed attempts for one email from one IP
within `Login:FailureWindowMinutes`. The counter is kept in memory.

### `POST /auth/login/confirm`

By code `{ "attemptId": "...", "code": "123456" }`, or by magic link `{ "token": "..." }`,
never both.

| Status | When |
| ------ | ---- |
| `204` | Signed in; both cookies are set |
| `400` | Invalid request, or the code or token is wrong, replaced, expired or used (`code-invalid`) |
| `401` | The account stopped being active (`invalid-credentials`) |
| `429` | Attempt used up by five wrong codes (`attempts-exhausted`), or the rate limit |
| `503` | Database or token signing unavailable |

### `POST /auth/login/resend`

```json
{ "attemptId": "..." }
```

| Status | When |
| ------ | ---- |
| `202` | A new code or link was sent |
| `400` | Invalid request, or the attempt is unknown, used, or its account is inactive (`code-invalid`) |
| `429` | Resend pause or rate limit (`resend-rate-limit`), or attempt used up (`attempts-exhausted`) |
| `503` | Database unavailable, or email not sent (same body as login) |

### `POST /auth/refresh`

No body. Reads the `refresh_token` cookie.

| Status | When |
| ------ | ---- |
| `204` | A new pair is set. The old refresh token is not revoked |
| `401` | Token missing, invalid, expired or of the wrong kind, or user gone or inactive (`invalid-session`) |
| `429` | Rate limit (`refresh-rate-limit`) |
| `503` | Database or token signing unavailable |

### `POST /auth/logout`

Always `204` once the CSRF check passes. Tokens already issued stay valid until they expire.

## Sessions, CSRF and CORS

| Cookie | Path | Lifetime |
| ------ | ---- | -------- |
| `access_token` | `/` | 15 minutes |
| `refresh_token` | `/auth/refresh` | 30 days |

Both are `HttpOnly`, `Secure` and `SameSite=Strict` (`None` when `Cors:CrossSite` is `true`).

A protected endpoint validates the access cookie and checks that the user is still
`active`: `401` (`invalid-session`) otherwise, `503` when the database is unavailable.
No endpoint uses it yet.

CSRF applies to every method except `GET`, `HEAD` and `OPTIONS`:

- **Same origin** (`Cors:TrustedOrigin` empty): a request with an `Origin` header must
  match the API's own origin.
- **Cross origin** (`Cors:TrustedOrigin` set): `Origin` must equal it **and** the request
  must send `X-CSRF-Protection: 1`. CORS allows that origin only, with credentials.

## curl walkthrough

With `Login:EmailConfirmationEnabled` set to `false`:

```bash
API=http://localhost:5117
JSON='Content-Type: application/json'
BODY='{"email":"user@example.com","password":"secret12"}'

curl -s $API/auth/register -H "$JSON" -d "$BODY"
# copy attemptId from the 202, read the code in Mailpit
curl -s $API/auth/register/confirm -H "$JSON" -d '{"attemptId":"<attemptId>","code":"<code>"}'

curl -s -i -c cookies.txt $API/auth/login -H "$JSON" -d "$BODY"
curl -s -i -b cookies.txt -c cookies.txt -X POST $API/auth/refresh
curl -s -i -b cookies.txt -c cookies.txt -X POST $API/auth/logout
```

## Configuration

Defaults are in `appsettings.json`; `appsettings.Development.json` overrides some of
them locally. Secrets and the `Jwt` and sign-in confirmation settings come from user
secrets or environment variables (`Jwt__AccessSecret`).

| Key | Meaning |
| --- | ------- |
| `ConnectionStrings:Default` | PostgreSQL connection string |
| `Registration:RequireConfirmation` | `true`: new accounts start `pending`; `false`: `active` at once |
| `Registration:Method` | `otp` or `magic_link` |
| `Registration:PerMinute` | Registrations per IP per minute |
| `Login:EmailConfirmationEnabled` | Whether sign-in needs an emailed code or link |
| `Login:EmailConfirmationMethod` | `otp` or `magic_link` |
| `Login:PerMinute` | Login requests per IP per minute |
| `Login:FailureLimit` / `FailureWindowMinutes` | Failed sign-ins per email and IP, and the window |
| `Login:ChallengeHmacKey` | Secret. HMAC key for sign-in codes and links |
| `Jwt:AccessSecret` / `RefreshSecret` | Secrets. Token signing keys |
| `Jwt:Issuer` / `Audience` | Required token claims |
| `Refresh:PerMinute` | Refresh requests per IP per minute |
| `Code:Key` | Secret. HMAC key for registration codes and links |
| `Code:MaxAttempts` | Wrong codes before the attempt is consumed. Must be below `Code:PerMinute` |
| `Code:TtlMinutes` | Lifetime of a code or link |
| `Code:PerMinute` | Confirm requests per IP per minute |
| `Resend:CooldownSeconds` | Minimum gap between two sends |
| `Resend:PerMinute` | Resend requests per IP per minute |
| `Audit:UnknownUserKey` | Secret. HMAC key that pseudonymizes unknown emails in the audit log |
| `Security:WorkFactor` | BCrypt cost, 12 to 31. Defaults to 12 |
| `Email:ConfirmationLinkBaseUrl` | Page the registration link points at; the token is appended as `#token=`. The page must `POST` it |
| `Email:LoginConfirmationLinkBaseUrl` | Page the sign-in link points at; the token is appended as `#token=` |
| `Smtp:Host` / `Port` / `From` / `Security` | SMTP endpoint; defaults match Mailpit |
| `Smtp:TimeoutSeconds` | How long sending may take before it counts as failed; default 10 |
| `Cors:TrustedOrigin` | Frontend origin (`scheme://host[:port]`); empty for same origin |
| `Cors:CrossSite` | `true` sends cookies with `SameSite=None`. Needs `TrustedOrigin` |

Options are validated at startup, so bad configuration stops the application and the
error names the key. The five secrets must each be at least 32 bytes and all different.

The course specification's names also work and win over the keys above: `JWT_ACCESS_SECRET`,
`JWT_REFRESH_SECRET`, `JWT_ISSUER`, `JWT_AUDIENCE`, `LOGIN_CHALLENGE_HMAC_KEY`,
`LOGIN_EMAIL_CONFIRMATION_ENABLED`, `LOGIN_EMAIL_CONFIRMATION_METHOD`.

## What is never stored or logged

- The password is kept only as a BCrypt hash.
- A code or link is stored only as HMAC-SHA256 of the secret; the secret itself exists
  in the email and nowhere else.
- Audit events (`auth.register.*`, `auth.confirmation.*`, `auth.confirm.*`, `auth.resend.*`,
  `auth.login.*`, `auth.refresh.*`, `auth.logout`, `auth.access.*`, `auth.csrf.rejected`,
  `auth.rate_limited`) never carry the password, the hash, the code, the token or a
  request body.

## Layout

```
src/FEDept.BackendCourse.GroupA1.Api.Template
├── Infrastructure/        persistence, repositories, email, errors, configuration
├── Migrations/            EF Core migrations
└── Modules/
    ├── Auth/              registration, sign-in, sessions, CSRF
    │   ├── Abstractions/  interfaces, results, error types
    │   ├── Challenges/    confirmation email delivery
    │   ├── Confirm/       registration confirmation by code or token
    │   ├── Csrf/          Origin and header check
    │   ├── Domain/        email normalization, code and token generation
    │   ├── Jwt/           token signing and validation
    │   ├── Login/         sign-in, its confirmation and resend
    │   ├── Logout/        cookie clearing
    │   ├── Refresh/       new token pair
    │   ├── Register/      registration
    │   ├── Resend/        repeated sending
    │   └── Session/       access token check for protected endpoints
    └── Health/            liveness endpoint
```
