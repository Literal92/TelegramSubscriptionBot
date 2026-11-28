# Telegram Subscription Manager

Production-oriented .NET 10 Worker that manages **one** Telegram group subscription lifecycle:

- detect joins → create one-calendar-month subscription
- remind the group 5 days before expiration
- remove unpaid members at expiration
- admin payment confirmation via Telegram commands
- preserve full membership and payment history

No payment gateway, website, or web dashboard. Administration is Telegram-only.

> **Important:** Telegram Bot API cannot list all existing group members. Membership tracking begins when monitoring starts. Existing members are **not** imported automatically.

---

## Architecture

Clean architecture with clear dependency direction:

```
Worker → Application → Domain
Infrastructure → Application interfaces + Domain
```

| Project | Role |
|---|---|
| `TelegramSubscriptionBot.Domain` | Entities and enums |
| `TelegramSubscriptionBot.Application` | Business services, calendar math, DTOs |
| `TelegramSubscriptionBot.Infrastructure` | EF Core/PostgreSQL, Telegram API adapter, repositories |
| `TelegramSubscriptionBot.Worker` | Long polling, commands, background processor |
| `tests/*` | Unit + PostgreSQL integration tests |

### Runtime flow

1. `TelegramUpdatePollingService` long-polls Telegram (`message`, `chat_member`, `my_chat_member`).
2. Join/leave events create/close membership sessions and subscriptions.
3. Admin `/paid` confirms payment inside a DB transaction.
4. `SubscriptionProcessorBackgroundService` periodically sends reminders and expires/bans unpaid members.
5. All durable state lives in PostgreSQL (including update offset / processed update ids).

---

## Prerequisites

- Windows 10/11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- PostgreSQL 17+ (local install **or** Docker Desktop)
- Telegram account + BotFather bot
- PowerShell 7+ recommended (Windows PowerShell 5.1 also works)

### Verified on this machine during setup

| Dependency | Status |
|---|---|
| .NET SDK 10.0.404 | Ready |
| PostgreSQL 18 (`postgresql-x64-18`) | Ready (local port **5434**) |
| Docker Desktop / Compose | Missing |
| WSL | Missing |

If Docker is unavailable, use local PostgreSQL (as documented below).

---

## Windows installation

```powershell
# Confirm SDK
dotnet --version

# Clone / open the repo
cd C:\Users\ToosArax\source\repos\TelegramSubscriptionBot

# Restore
dotnet restore
```

---

## Docker Desktop setup (optional)

1. Install [Docker Desktop for Windows](https://www.docker.com/products/docker-desktop/).
2. Enable WSL2 backend if prompted.
3. Confirm:

```powershell
docker --version
docker compose version
```

Start PostgreSQL via Compose:

```powershell
cd C:\Users\ToosArax\source\repos\TelegramSubscriptionBot
Copy-Item .env.example .env
# Edit .env, then:
docker compose up -d
docker compose ps
```

Compose binds Postgres only to `127.0.0.1:5432`, uses a named volume, healthcheck, and `restart: unless-stopped`.

---

## PostgreSQL startup (local, without Docker)

If PostgreSQL is already installed locally (example: service `postgresql-x64-18`):

```powershell
Get-Service postgresql*
# Start if needed:
# Start-Service postgresql-x64-18

# Create databases (adjust -p / password for your install)
$env:PGPASSWORD = 'YOUR_PASSWORD'
& "C:\Program Files\PostgreSQL\18\bin\psql.exe" -U postgres -h 127.0.0.1 -p 5434 -c "CREATE DATABASE telegram_subscription_bot;"
& "C:\Program Files\PostgreSQL\18\bin\psql.exe" -U postgres -h 127.0.0.1 -p 5434 -c "CREATE DATABASE telegram_subscription_bot_test;"
```

Update `.env`:

```text
POSTGRES_CONNECTION_STRING=Host=127.0.0.1;Port=5434;Database=telegram_subscription_bot;Username=postgres;Password=YOUR_PASSWORD
```

---

## Telegram BotFather setup

1. Open Telegram and chat with [@BotFather](https://t.me/BotFather).
2. `/newbot` → choose name and username.
3. Copy the bot token into `.env` as `TELEGRAM_BOT_TOKEN`.
4. Disable privacy mode if you need broader group message visibility (`/setprivacy` → Disable). For membership events, add the bot as a group admin (required for bans + `chat_member` updates).

---

## Group administrator setup

1. Create/open the target Telegram group.
2. Add the bot as an **administrator** with permission to **Ban users**.
3. Get your numeric Telegram user ID (e.g. via `@userinfobot`) and set `TELEGRAM_ADMIN_IDS`.
4. Get the group chat ID (negative for groups/supergroups) and optionally set `TELEGRAM_GROUP_ID`, or run `/setgroup` inside the group after the bot starts.

Authorization uses **numeric Telegram user IDs only** — never usernames.

---

## Configuration

Copy the example file:

```powershell
Copy-Item .env.example .env
notepad .env
```

| Variable | Purpose |
|---|---|
| `TELEGRAM_BOT_TOKEN` | BotFather token |
| `TELEGRAM_ADMIN_IDS` | Comma-separated numeric admin IDs |
| `TELEGRAM_GROUP_ID` | Optional managed group chat id |
| `POSTGRES_CONNECTION_STRING` | Npgsql connection string |
| `GROUP_TIMEZONE` | IANA/Windows timezone id (default `UTC`) |
| `REMINDER_DAYS` | Days before expiration to remind (default `5`) |
| `WORKER_INTERVAL_SECONDS` | Background processor interval (default `60`) |

Never commit `.env`. Never log tokens or DB passwords.

If `TELEGRAM_BOT_TOKEN` is empty, the Worker starts in **ConfigurationValidation** mode and does **not** call Telegram.

---

## Database migrations

Migrations apply automatically on Worker startup. To run manually:

```powershell
$env:POSTGRES_CONNECTION_STRING = "Host=127.0.0.1;Port=5434;Database=telegram_subscription_bot;Username=postgres;Password=YOUR_PASSWORD"
dotnet ef database update --project src/TelegramSubscriptionBot.Infrastructure --startup-project src/TelegramSubscriptionBot.Worker
```

---

## Local execution

```powershell
cd C:\Users\ToosArax\source\repos\TelegramSubscriptionBot
dotnet restore
dotnet build
dotnet run --project src/TelegramSubscriptionBot.Worker
```

Exact run command:

```powershell
dotnet run --project src/TelegramSubscriptionBot.Worker
```

### Admin commands

`/start` `/help` `/setgroup` `/members` `/count` `/stats` `/expiring` `/expired`  
`/paid USER_ID` `/status USER_ID` `/history USER_ID` `/adddays USER_ID DAYS` `/ban USER_ID`

### User commands

`/start` `/status` `/help`

Payment confirmation extends an active subscription by one calendar month, or creates a new subscription from confirmation time if expired. **Expired members are never auto-re-added**; an admin must invite them manually. When they rejoin, a new membership + subscription is created.

---

## Running tests

```powershell
cd C:\Users\ToosArax\source\repos\TelegramSubscriptionBot
dotnet test
```

Integration tests use database `telegram_subscription_bot_test` by default. Override with:

```powershell
$env:TEST_POSTGRES_CONNECTION_STRING = "Host=127.0.0.1;Port=5434;Database=telegram_subscription_bot_test;Username=postgres;Password=YOUR_PASSWORD"
dotnet test
```

Telegram API is mocked in automated tests — the real group is never touched.

---

## Troubleshooting

| Symptom | Fix |
|---|---|
| Worker says ConfigurationValidation mode | Set `TELEGRAM_BOT_TOKEN` in `.env` |
| Unauthorized on admin commands | Put your numeric ID in `TELEGRAM_ADMIN_IDS` |
| Cannot ban members | Make the bot a group admin with ban permission |
| Connection refused to Postgres | Check service status / port (this machine uses `5434`) |
| Docker command not found | Install Docker Desktop or use local PostgreSQL |
| Reminder not sent | Ensure subscription is Active, within reminder window, and `ReminderSentAt` is null |
| Member removed incorrectly | Confirm payment before expiration with `/paid USER_ID` |

---

## Backup and restore

```powershell
# Backup
$env:PGPASSWORD = 'YOUR_PASSWORD'
& "C:\Program Files\PostgreSQL\18\bin\pg_dump.exe" -U postgres -h 127.0.0.1 -p 5434 -Fc -f telegram_bot_backup.dump telegram_subscription_bot

# Restore
& "C:\Program Files\PostgreSQL\18\bin\pg_restore.exe" -U postgres -h 127.0.0.1 -p 5434 -d telegram_subscription_bot --clean --if-exists telegram_bot_backup.dump
```

---

## Future VPS deployment

1. Install Docker on the VPS.
2. Copy the project (or pull from git).
3. Create production `.env` with real secrets.
4. Start Postgres: `docker compose up -d`
5. Build/run the app image:

```powershell
docker build -t telegram-subscription-bot .
docker run -d --name telegram-subscription-bot --env-file .env --restart unless-stopped telegram-subscription-bot
```

Prefer placing the Worker on the same Docker network as Postgres and removing host port publishing in production.

---

## License

Private project — all rights reserved unless otherwise stated.
"# TelegramSubscriptionBot" 
