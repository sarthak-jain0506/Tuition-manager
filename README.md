# Tuition Desk

A family app to run Mummy's tuition classes: students, monthly fees, attendance, and **free automatic fee reminders on WhatsApp and SMS**, in Hindi or English. Mummy, Papa and Sarthak all see the same data, live.

## What's inside

| Folder | What it is | Tech |
|---|---|---|
| `server/TuitionDesk.Api` | API, database, reminder scheduler, reply reader, live sync | ASP.NET Core 8, EF Core, PostgreSQL, SignalR |
| `web` | The app everyone uses (installs on phones as a PWA) | React, Vite, TypeScript |
| `wa-service` | Free WhatsApp sender/receiver linked to Mummy's WhatsApp by QR | Node 20+, Baileys |
| `sms-gateway` | Android app on Mummy's phone that sends SMS from her SIM and reads replies | .NET MAUI (Android) |

```
 Phones (PWA) ──REST + SignalR──► API ──► PostgreSQL
                                  │  ├──HTTP──► wa-service ──► WhatsApp
                                  │  └─SignalR─► sms-gateway (Mummy's phone) ──► SMS
   parents' replies ◄─────────────┘  (WhatsApp webhook / IncomingSms → pause detector)
```

## Features

- **Students & batches**: name, class, subject, batch time, parent's name and mobile, monthly fee, message channel (WhatsApp + SMS / WhatsApp only / SMS only) and message language.
- **Fees**: this month's fee is created automatically for every active student. Mark paid (cash/UPI, partial allowed), optional receipt message to the parent. Payments are append-only and carry a client id, so an offline replay can never count a fee twice.
- **Reminders (free)**: from the `DueDay` of the month, at most `DailyLimit` parents a day (default 5), between 10 AM and 7 PM IST, 2–5 minutes apart, one message per parent covering all their children. Sent on WhatsApp and SMS; if WhatsApp fails, SMS is sent anyway. A parent is reminded at most every 3 days and at most 3 times per month's fee.
- **Pause**:
  - *Automatic*: if a parent replies "agle mahine de denge", "next month", "15 tarik ko"… reminders pause until the 1st of next month (or the date they named). Mummy gets a notification with **Undo**. Replies the app can't understand are shown to her.
  - *Manual*: Pause until next month / until a date / stop for this student. Paused fees stay pending with a "⏸ Paused till…" label and resume automatically.
  - Phrases are editable in Settings.
- **Attendance**: per batch, P/A (उ/अ in Hindi), "All present", monthly count.
- **Sync**: every change is pushed to all phones through SignalR. Changes made offline are kept in an outbox on the phone and sent when it's back online; the header shows "Synced" or "Offline · 2 changes waiting".
- **Roles**: Admin (Mummy, Sarthak) can do everything; Member (Papa) can view, mark fees paid, mark attendance and pause.
- **Hindi / English**: Hindi by default, switch per user; messages to parents use each parent's language.

## Run it locally

Needs .NET 8 SDK, Node 20+, PostgreSQL (or Docker).

```bash
# database
docker run -d --name td-db -e POSTGRES_DB=tuitiondesk -e POSTGRES_USER=tuition -e POSTGRES_PASSWORD=CHANGE_ME -p 5432:5432 postgres:16-alpine

# API (edit appsettings.json first: Jwt:Key, passwords, phones)
cd server/TuitionDesk.Api && dotnet run --urls http://localhost:8080

# WhatsApp service (same secret as WhatsApp:Secret)
cd wa-service && npm install && WA_SECRET=CHANGE_ME_SHARED_SECRET npm start

# Web app
cd web && npm install && npm run dev     # http://localhost:5173 (proxies /api and /hubs to :8080)
```

Log in with a phone/password from `SeedUsers` (they are created on first start only).

## Deploy (free)

1. Create an Oracle Cloud *Always Free* VM (Ubuntu), install Docker.
2. `cp .env.example .env`, fill it in, then `docker compose up -d --build`.
3. Serve `web/dist` (`npm run build`) over **HTTPS** (Caddy or nginx with Let's Encrypt), proxying `/api` and `/hubs` to `:8080`. HTTPS is needed for the PWA install and offline mode.
4. Log in as Mummy or Sarthak → **Settings** → scan the WhatsApp QR from Mummy's phone (WhatsApp › Linked devices).
5. Build and install the SMS app (below) on Mummy's phone.

## SMS app (Android)

```bash
cd sms-gateway
dotnet workload install maui-android
dotnet publish -f net8.0-android -c Release
```

Copy the `.apk` from `bin/Release/net8.0-android/publish/` to Mummy's phone and install it (allow "install unknown apps"). Open it, enter the server address and `SMS_DEVICE_KEY`, tap **Save and start**, allow SMS and notifications, then tap **Allow running in background**. It reconnects by itself and starts again after a reboot.

## Important notes

- **WhatsApp is unofficial** (Baileys = WhatsApp Web protocol). At 5 messages a day to parents who already know Mummy's number the risk is low, but WhatsApp can still restrict the number. If that happens, switch to the official WhatsApp Cloud API (about ₹0.145 per message): only `WhatsAppClient` changes.
- **SMS** goes from Mummy's SIM and uses her plan's free SMS. Keep volume low; operators may flag bulk SMS from personal SIMs.
- Change every `CHANGE_ME` value before going live. `wa-service/auth/` holds the WhatsApp session: never commit or share it.
- The database schema is created with `EnsureCreated` for this first version. Before changing the model with real data in it, switch to EF Core migrations (`dotnet ef migrations add Initial`).

## Tests

```bash
cd server/TuitionDesk.Api.Tests && dotnet test   # pause-date parsing, phone normalization
cd web && npm run typecheck
```
