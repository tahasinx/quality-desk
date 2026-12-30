# Quality Desk

The quality management of a company on one desk: controlled documents with signatures, issues from the first photo to the proof that the fix held, audits, calibration and certificates. One installation serves many companies, and each one only ever sees its own data. In English and Bangla.

![A person's desk with everything that waits for them](docs/desk.webp)

## What it does

- **My desk.** Everything that waits for one person, late things first: sign, read, solve, check, audit, calibrate, renew.
- **Documents.** Versions, signatures with a password, a day of coming into force, regular reviews, and a list of who has read them. Only one version is ever in force, and nobody signs their own text. A signature is tied to the exact text and files by a SHA-256 fingerprint.
- **Issues.** Stop the damage, find the cause by asking why, act, then check. A step only opens when the one before is complete, and whoever solved an issue cannot be the one who declares it solved. If the fault returns, the issue goes back to the search for its cause.
- **Audits.** Question lists answered on a phone, with evidence. Every finding becomes an issue by itself.
- **Measuring tools.** Calibration points against a limit. A tool that fails is blocked at once, and an issue asks what was measured with it since it was last right.
- **Certificates.** Yours and your suppliers', with a warning 60 days ahead.
- **Record.** Who did what, and when. Each line is sealed to the one before, so a change made straight in the database shows up at the exact line.
- **As a service.** Sign-up with a 14-day trial, plans with limits, invitations by link, roles with one for outside auditors, API keys, and a console for whoever runs the service.

![A signed work instruction with its stamp, versions and readers](docs/document.webp)

| Bangla, dark | On the phone |
|---|---|
| ![](docs/desk-bangla-dark.webp) | <img src="docs/phone.webp" width="220"> |

## Try it

You need [Docker](https://www.docker.com/products/docker-desktop/).

```
git clone https://github.com/tahasinx/quality-desk
cd quality-desk
docker compose up --build
```

Open http://localhost:8080 and choose a role on the sign-in page. The demo starts afresh each time.

Without Docker, with .NET 10 and Node 22, the demo runs in memory:

```
cd web
npm install
npm run build
cd ..
dotnet run --project src/QualityDesk.Api --urls http://localhost:5080
```

## Run it for real

Put this in a file named `.env` next to `docker-compose.yml`, with your own values, and start it the same way:

```
DEMO=false
DATABASE_PASSWORD=...
APP_PASSWORD=...
PLATFORM_EMAIL=you@example.com
PLATFORM_PASSWORD=...
```

The first start creates the tables, a limited database account for the app, and your own account for the service console. Companies then sign up themselves. Put a proxy with HTTPS in front, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` on the app so that limits count each visitor and not the proxy, and back up the `database` volume.

What is left to you on purpose: there is no card payment and no email. Plans are switched on in the console, and invitations are links to pass on.

This app helps to work in the way standards such as ISO 9001 ask for. It is not a certificate, and its signatures are not qualified electronic signatures in the legal sense.

## How far the record can be trusted

Each line holds a hash of its content and of the line before. The app's database account can add lines and has no right to change or delete them. Somebody with the owner's password to the database can still rewrite the whole chain from one line to the end. To rule that out as well, write down the last seal from time to time somewhere else, for example in the minutes of an audit.

## How companies are kept apart

1. Every query in the app is narrowed to one company, in one place (`DeskContext`).
2. PostgreSQL checks again with row-level security. The app signs in with an account that cannot switch it off, and a connection that does not say which company it works for sees nothing.
3. The company is part of every foreign key, so a version can never point at another company's document.

Tests cover each of these, the database ones with plain SQL that bypasses the app.

## API

Companies on the Business plan create keys in their settings.

| | |
|---|---|
| `GET /api/v1/documents` | Documents in force |
| `GET /api/v1/issues?closed=false` | Issues with step and due date |
| `POST /api/v1/issues` | `{"title": "Scratch on the lid", "severity": "minor", "product": "Lid 40", "quantity": 12}` |

Send the key as `Authorization: Bearer qd_...`. A key allows 300 calls a minute.

## How it is built

| | |
|---|---|
| `src/QualityDesk.Domain` | The rules: document steps, issue steps, audits, calibration, the sealed record, plans. No dependencies. |
| `src/QualityDesk.Api` | ASP.NET Core API, the services, and storage in memory for the demo |
| `src/QualityDesk.Postgres` | Entity Framework Core, migrations, row-level security |
| `src/QualityDesk.Host` | The app on PostgreSQL |
| `web` | React, TypeScript and Vite |

```
dotnet test tests/QualityDesk.Domain.Tests
dotnet test tests/QualityDesk.Api.Tests
dotnet test tests/QualityDesk.Postgres.Tests    # needs the database from docker compose
cd web && npm test && npx playwright install chromium && npm run e2e
```

## Licence

Copyright (c) 2026 Tahasin Islam. All rights reserved. See [LICENSE](LICENSE).
