# CinemaWatch SaaS - Knowledge Base

> Companion to [`KNOWLEDGE_BASE.md`](KNOWLEDGE_BASE.md). The product, the Cinema City API, the domain rules and the
> profile format live there and are not repeated here. This document covers the SaaS (web) track: goals, risks,
> target architecture, the MVP, the plan and the decisions. What has actually been set up for CinemaWatch (containers,
> tunnel, Access, e-mail, backups), with a work log and runbooks, lives in [`SAAS_INFRA.md`](SAAS_INFRA.md); the
> shared server itself (domain, DNS, the VPS, its Ansible configuration) is documented in the private repository
> `damiankowalski/VPS-1` since 12 Nov 2026 (§9).
> Order of trust: **repository code** > **KNOWLEDGE_BASE.md** > **this document** > chat history. For live
> infrastructure settings the provider panels are the source of truth; `SAAS_INFRA.md` records them.
> Keep it current: update *Plan* (§7), *Decision log* (§9) and *Open questions* (§10) after every step, and
> `SAAS_INFRA.md` after every infrastructure change.
>
> **13 December 2026:** the stable SaaS **0.8.0** runs on the live site (stage 8 done): the operator's dashboard in
> tabs, usage per account, request analysis; with it `cloudflared` 2026.11.2 and the Microsoft packages 10.0.16 (a
> security fix). Dependabot now proposes the compose file's images (§9). On 14 Dec 2026 the old address
> `staging-cinemawatch` was removed (stage 7.1-7.2 done). **Next:** the screenshots of 7.3, then the backlog.
>
> **13-14 November 2026:** sped up (§9): the stable SaaS 0.7.0 (the wizard and hall map) runs since
> 14 Nov (stage 6 done) and answers at `cinemawatch.damiankowalski.pl` (stage 7, steps 1-4 done 14 Nov). **Next:**
> the owner's check on the new address, the testers told, the old address removed (15 Nov), documents, READMEs (7.3).
>
> Last updated: 8 November 2026. Status: **stage 5 started** (first SaaS test). Stage 4 done; its optional 4.6 was
> skipped on purpose (§11). CinemaWatch runs on the VPS at `staging-cinemawatch.damiankowalski.pl` since 6 Nov 2026
> (now 0.5.2), behind Cloudflare Access; e-mail through Resend; heartbeat and backup monitored by Healthchecks.io; daily
> encrypted backups to Backblaze B2, restore tested; testers invited, the two-week test runs since 7 Nov 2026. Decided
> (§9): no public account request form; the owner deletes accounts; the switch to access model A postponed (§11),
> Access stays in front of the whole site. SaaS 0.6.0-beta.1 runs on staging since 7-8 Nov 2026 (account deletion,
> hardened public pages); stable 0.6.0 on or after 13 Nov with `cloudflared` 2026.10.7. Next: MVP 1 (stage 6),
> **planned and decided on 8 Nov 2026** (§5.2, §7, §9): the wizard and hall map as close to the desktop app as possible,
> with multi-select on the map built for the desktop (1.5.0) and the site together. Desktop 1.5.0 released (6.4.1);
> 6.4.2 (wizard data, SaaS 0.7.0) built on `feature/saas-wizard`, merged only after the `web-v0.6.0` tag (§9).

---

## 1. Goals and ground rules

- **Learning first.** CinemaWatch is the reference project for learning how a SaaS is built and run: hosting,
  accounts, per-user data, background work, e-mail, limits, payments, containers. Real users and real money come
  later, if ever.
- **Smallest thing that runs.** Add a component only when the current step needs it. The full vision (§4) is a map,
  not a to-do list.
- **Same guardrails as the desktop app.** Read-only use of the Cinema City API; no cart, reservations or purchases;
  never bypass Cloudflare Turnstile; respect the request budget (KB §3.6). No secrets or personal data in the
  repository.
- **Desktop keeps priority.** SaaS work must not destabilise desktop releases (§6).
- **Hosted only.** The SaaS runs on rented infrastructure. The development PC is used for coding only; an on-prem lab
  is parked (§11).

---

## 2. Key risks (read first)

| # | Risk | What we do about it |
| --- | --- | --- |
| R1 | Cloudflare in front of Cinema City blocks or challenges requests from datacenter IPs (KB §10) | Tested first (stage 2): green on 5 Nov 2026 - 4,997 requests from the VPS in 3.1 days, no block or challenge (§7 stage 4). The poller's request log (`check_log`, operator's panel) keeps measuring. Fallback: pollers on residential IPs (§11) |
| R2 | Terms of use: a public (and possibly paid) service built on an unofficial API is a different category than a personal tool | Terms read in Oct 2026: personal and learning use within the guardrails; no public launch or payments without written consent from Cinema City (§9) |
| R3 | Personal data (GDPR): e-mail addresses, notification history | EU hosting, privacy notice, account deletion, store only what the service needs. Exception: the e-mail provider Resend keeps account data (recipients, logs) in the US; the privacy notice names it (§9) |
| R4 | The request budget grows with users | De-duplicate screenings, adaptive intervals, global rate limiter, limits per account (§4.3, §5) |
| R5 | Real payments mean being a seller (VAT, consumer law, invoices) | Payments only in test mode; a Merchant of Record if it ever becomes real (§4.5) |

### 2.1 Load estimate

50 users × 3 profiles × 3 screenings ≈ 450 watched screenings; after de-duplication (many people watch the same
premiere) roughly 200-300 unique screenings. With a check every 10 minutes and 1-2 requests per screening this is
40,000-90,000 requests a day from one IP (about one per second).

- For the server this is nothing: the smallest VPS handles it, and profiles are kilobytes of JSON.
- For Cloudflare in front of Cinema City this can look like a bot. **The bottleneck is the upstream request budget,
  not hosting.** Limits per account (§4.5, §5.1) are this budget expressed as a product.

---

## 3. From the desktop app to the SaaS

| Desktop (1.4.0) | SaaS |
| --- | --- |
| Wizard window (`CinemaWatch.exe`) | Web app in the browser (MVP 1) |
| `--profile` headless run by Task Scheduler | Poller: a background service on the server |
| `*.cinemawatch.json` files in `Profiles\` | Rows in PostgreSQL; the profile JSON (format v1, KB §5) stored as is |
| `State\{hash}.json` (`NotificationState`) | Notification state table per profile and screening |
| `Cache\seatplan-*.json` (7 days) | Server-side cache shared by all users (layouts, later the repertoire) |
| Windows toast with a booking link | E-mail with a booking link |
| *Check all* de-duplication | Fan-out: each screening checked once for every profile that watches it |
| Time: Europe/Warsaw (KB §4) | Same; the server must not assume its own time zone |

`CinemaWatch.Core` is UI-free `net10.0` without packages, so the API client, parser, `SeatMatcher`, the
notification-state logic and the profile format can be reused directly. `CinemaWatch.ViewModels` have no WPF
references; whether a Blazor UI can use them is an open question (§10).

---

## 4. Target architecture (full vision)

```
Browser
   |  HTTPS
Cloudflare (DNS, TLS, WAF, Tunnel, Access, Turnstile)
   |  tunnel: no inbound web ports on the server
Server (containers)
   |- Web app + API (ASP.NET Core): accounts, profiles, history; later wizard + hall map (SVG)
   |- Identity: ASP.NET Core Identity first; an OIDC provider (Keycloak / managed) later
   |- PostgreSQL: users, profiles (JSONB), watched screenings, state, history; later plans and payments
   |- Poller (worker): unique screenings, rate limit, backoff   --> Cinema City API (read-only)
   '- Notifier: e-mail (later web push)                          --> e-mail provider
Stripe (later): Checkout, Billing, webhooks                       --> web app
```

### 4.1 Components

| Component | Role | MVP 0 | Later |
| --- | --- | --- | --- |
| Cloudflare | DNS, TLS, protection, tunnel to the server, login gate for staging | Yes | Turnstile on sign-up |
| Web app + API | Accounts, profile import and list, history | Yes | Wizard and hall map (MVP 1) |
| Identity | Sign-up, e-mail confirmation, login, password reset | ASP.NET Core Identity | OIDC provider |
| PostgreSQL | All data | Yes | Row-Level Security |
| Poller | Checks watched screenings (KB §5.4) | Yes (in the worker) | Separate service, several instances |
| Notifier | Sends e-mails about newly free seats | Yes (in the worker) | Separate service behind a queue |
| Operator's panel | Status of the components, request statistics, events, pause switch, poller settings (owner only) | Yes (`/admin`) | Alerts beyond e-mail |
| Heartbeat monitor (external) | E-mails the owner when the server stops reporting ("dead man's switch") | Yes: Healthchecks.io (account and check since 4.2) | - |
| Queue | Poller → notifier events | No | RabbitMQ (learning) |
| E-mail provider | Transactional e-mail with SPF / DKIM / DMARC | Yes: Resend over SMTP, from `mail.damiankowalski.pl` (4.2) | - |
| Stripe | Payments | No | Test mode first |

### 4.2 Data model (sketch)

- `users` - ASP.NET Core Identity tables (e-mail, password hash, confirmation); `max_profiles` = the account's own
  profile limit set by the owner (null = the default from configuration).
- `profiles` - `id` (UUID v7), `user_id` (cascade on account deletion), `name` (unique per account: re-importing a
  profile with the same name replaces it), `enabled`, `ends_at` (start of the last screening, UTC), `created_at`,
  `updated_at`, `document` (JSONB: profile format v1, normalised as the desktop saves it, so import and export with
  desktop and Android stay free).
- `profiles` also keep `last_manual_check_at` and `check_pending` ("check now", increment 3).
- `watched_screenings` - one row per unique screening id: `cinema_id`, `starts_at` (UTC, converted from the
  profile's Polish time), `interval_minutes` (the shortest of the profiles that watch it), `next_check_at`,
  `manual_requested_at`, the last result (`last_checked_at`, `last_succeeded_at`, `last_outcome` Ok / Failed /
  Blocked, `last_http_status`, `last_error`, `free_seat_keys`, `free_count`, `total_count`) and the cached details
  (`venue_id`, `seatplan_id`, `venue_type_id`, `is_reserved`). Derived from the profiles at every poller cycle; the
  poller works on this table, not on profiles.
- `seat_plans` - hall layouts as Cinema City returned them, shared by all users (`venue_id`, `seatplan_id`, `json`,
  `fetched_at`; fetched again after 7 days, deleted after 30 days unused).
- `notification_state` - `profile_id`, `screening_id`, the set of available watched seats from the last check
  (KB §4 "notify only about new seats"); deleted with the profile, dropped for screenings that are over.
- `notifications` - history: when, which profile, subject, one line per screening, delivered or not (and the error);
  deleted with the profile, kept 90 days.
- `check_log` - per request, the probe's columns: time, cycle, screening, manual or not, method, host, endpoint,
  target, HTTP status, duration, content type, `cf-mitigated`, `cf-ray`, `Retry-After`, error. No personal data; kept
  30 days.
- `poller_state` - one row: `blocked_until`, `block_count` (blocks in a row), `blocked_at`, `block_reason`,
  `last_cycle_at`, `last_cleanup_at`, `paused_by_operator_at` (the owner's pause, no end time); survives a restart.
- `service_events` - blocks, resumptions, an exhausted budget, mail failures, failing cycles, starts, the owner's
  settings changes and pauses, heartbeat failures; kept 90 days; shown in the operator's panel.
- `poller_settings` - one row of overrides set in the operator's panel (null = the configuration's value): minimum
  interval, random addition, hourly budget, pauses between screenings (background, "check now"), how fresh a stored
  result "check now" reuses, pauses after a block, `reuse_screening_details`; `updated_at`.
- `component_status` - one row per component the database cannot see otherwise (`mail`, `heartbeat`): `last_ok_at`,
  `last_failure_at`, `last_failure` (e-mail addresses cut out).
- All times in the database are UTC (`timestamptz`); Polish time only at the edges (pages, e-mails).
- Later: `plans` / entitlements, `stripe_customers`, `subscriptions`, `payment_events`.

Multi-tenancy: **one database, every row has an owner** (`user_id`). A database per user is a pattern for business
customers with isolation requirements and an anti-pattern here. PostgreSQL Row-Level Security can later act as a
safety net against application bugs.

### 4.3 Poller rules (as built in increment 3)

- Check each unique screening once and fan the result out to every enabled profile that watches it. The poller is
  global: one queue for all users; profiles only decide which screenings are in it and how often.
- Settings: the configuration gives the defaults; the operator's panel changes some of them within ranges fixed in
  code (`PollerTuning`): minimum interval 5-60 min, random addition 0-50%, budget 10-300 requests an hour, pauses
  between screenings 2-60 s (background) and 1-10 s ("check now"), fresh result 0-10 min, first pause after a block
  15-720 min, longest 15 min-7 days, `ReuseScreeningDetails` on/off. Only differences from the configuration are
  stored; each cycle reads the effective settings at its start; every change is an event with old and new values.
- Interval per screening: the shortest profile interval of its watchers, never below the server minimum
  (`Saas:Limits:MinIntervalMinutes`, 10 min; cannot be configured below 5), plus up to 20% at random (10-12 min). A
  new screening is checked within a minute of the import.
- One check = screening details + free seats, the pair the R1 probe measured; the layout comes from `seat_plans`.
  Reusing the details (1 request per check) exists as a switch (`ReuseScreeningDetails`), off until measured.
- Pace and budget: the two requests of a screening go directly one after the other (like a browser opening the
  screening's page); between screenings 3-6 s at random in the background and 1-2 s for "check now" (somebody waits);
  a global budget of 120 requests an hour (scheduled and manual), refilled steadily, at most a sixth of an hour saved
  up. When it is used up, due screenings wait in the
  order of their due times: everybody is checked a little less often instead of the server sending more.
- Failed check (HTTP 5xx, another 4xx such as 404, timeout, network error, unreadable answer): the notification
  state stays, no retry, the next attempt at the normal time (R1 data: one HTTP 500 in 1,144 requests on 3 Nov 2026).
- Block (HTTP 403 / 429, a response marked `cf-mitigated`, HTML instead of JSON): nothing more is sent in the cycle;
  all requests pause for 1 hour, doubling with every block in a row up to 24 hours, a longer `Retry-After` wins
  (at most 7 days); the pause survives a restart. Pending "check now" requests are dropped. After the pause the
  blocked screening is tried first, alone; once a request gets through, the counter returns to 0. The owner gets an
  e-mail when a block starts and when it ends; users see a banner and a greyed-out "check now".
- Notifications: at most one e-mail per profile per cycle, in the account's language, one line per screening with
  its booking link; the state is saved only after the e-mail went out.
- "Check now": no cooldown; unavailable (greyed out) only while the profile's check runs or checks are paused.
  Cinema City is asked only about screenings checked more than a minute ago, fresher ones answer at once from the
  stored result. Results are saved screening by screening, so the page fills in row by row.
- The owner's pause (operator's panel): from the next cycle no requests at all, scheduled or "check now", until
  resumed, restarts included; pending "check now" requests are dropped; users see a notice and a greyed-out button;
  nobody is e-mailed. Independent of a block's pause, which a resume does not shorten.
- Heartbeat: after every cycle that finished (idle, paused and blocked ones included), at most every 5 minutes, a GET
  to the external "dead man's switch" (`Saas:Heartbeat:Url`, a secret; 10 s timeout; not a Cinema City request). A
  cycle that throws sends nothing, so a failing or stuck poller raises the alarm too. A failed ping is recorded and
  never stops the poller.
- Past screenings drop out; a profile whose screenings are all over (`ends_at`) is skipped (not switched off: the
  page already shows it as ended).
- One session (`uuid` header, cookies, connection) per cycle, like one probe run. Honest User-Agent:
  `Mozilla/5.0 (<platform>) CinemaWatch-Server/<version> (+<repository URL>)` (KB §3.1).
- Development and tests use a fake of Cinema City (captured responses steered by files); the app refuses it outside
  the Development environment.
- Adaptive interval (proposal, not built): screenings weeks away less often, the last 48 hours more often; never more
  often than the minimum allowed for the profile.
- Wizard requests (MVP 1, decided 8 Nov 2026, not built yet): a budget of their own next to the poller's (§5.2), so the
  wizard never slows the poller; the same request guard (block, pause, request log, honest User-Agent).

### 4.4 Hosting and infrastructure

- **Server:** one Linux VPS in the EU with Docker and Docker Compose: OVHcloud VPS-1 in Warsaw with Ubuntu 26.04 LTS,
  ordered in stage 2 (state and runbooks: [`SAAS_INFRA.md`](SAAS_INFRA.md)). One server, many containers; future
  products get their own subdomains on the same server. Requirements and sizing: §4.6.
- **Addresses:** the server's IP addresses and host name never go into this public repository; with the tunnel the
  origin stays unknown, so nobody can bypass Cloudflare.
- **Edge:** Cloudflare Free plan in front. The server runs `cloudflared` (Cloudflare Tunnel): it opens an outbound
  connection to Cloudflare, so no web ports are opened on the server (only SSH) and no TLS certificates are needed
  on the server. Cloudflare Access protects staging (team domain `damiankowalski.cloudflareaccess.com`, one-time PIN by
  e-mail; the whole host for the owner and testers, `/admin` for the owner only). The host firewall (`ufw`) lets in SSH only. Containers publish no
  ports: ports published by Docker bypass `ufw`.
- **Domain:** `damiankowalski.pl` - one "umbrella" domain for all future products, subdomains per product and
  environment (e.g. `cinemawatch.damiankowalski.pl`, `staging-cinemawatch.damiankowalski.pl`; first-level names, so
  Cloudflare's free certificate covers them). Registrar OVHcloud, DNS on Cloudflare, DNSSEC on. Current state and
  runbooks: [`SAAS_INFRA.md`](SAAS_INFRA.md).
- **Images and deployment:** GitHub Actions builds container images → GitHub Container Registry (GHCR, public
  package: the server pulls without a token) → the server pulls a named version (never `latest`). No build tools on
  the server. The web image: `aspnet:10.0-resolute-chiseled-extra` (Ubuntu 26.04, no shell, non-root, ICU and
  tzdata), read-only file system; `infra/compose/compose.yaml` with `postgres` (18), `web`, `cloudflared`, log size
  limits; secrets in `.env` on the server (template `infra/compose/env.example`). The app applies database migrations
  at start-up (`Saas:MigrateDatabaseOnStart`; one instance, a `pg_dump` before every deployment). Deployment starts by
  hand (one script on the server); automation from GitHub Actions is optional (§7, 4.6).
- **Docker on the server:** from Docker's own repository, with its origin added to `unattended-upgrades` (security
  updates arrive by themselves); configured by Ansible run on the server itself (§9).
- **Backups:** daily `pg_dump` encrypted with `age` and copied to Backblaze B2 (EU Central) with a write-only key,
  the newest 7 also on the server, plus the provider's daily backup; restore tested (`SAAS_INFRA.md` §4.25, §4.26).
- **Kubernetes:** not needed at this scale; a learning item for later (k3s), same images.

### 4.5 Plans, limits and payments (after MVP)

- **Audience:** possibly only the owner (§9). Plans, a trial and test-mode payments stay on the roadmap even then,
  as self-tests.
- **Free plan vs trial:** CinemaWatch is used around premieres, so a permanent free plan with limits fits better than
  a time-limited trial.
- **Entitlements:** a plan defines limits - profiles, screenings per profile, date range, watched seats,
  minimum interval, channels. The first exists since increment 2: profiles per account, default from configuration,
  set per account by the owner (`users.max_profiles`); a plan would set the same value. Enforced on the server (API and worker), never only in the UI. The interval is the
  most expensive limit (request budget).
- **Payments:** Stripe in test mode - Checkout (card data never touches our server), Billing, Customer Portal,
  webhooks. Build both a one-time "pass" (e.g. 30 days around a premiere) and a subscription to learn both. Stripe is
  the source of truth; we keep a mirror updated from webhooks plus an event log with ids (idempotency) and derive
  entitlements from it. BLIK and Przelewy24 matter for Polish users.
- **Real money** means being a seller (VAT, consumer law, invoices, terms). A Merchant of Record (Paddle, Lemon
  Squeezy, Stripe Managed Payments) takes this over for a higher fee. Not without written consent from Cinema City
  (R2, §9).

### 4.6 VPS requirements and sizing (Nov 2026)

What a server must offer for the whole plan, from MVP 0 to the full vision:

| Requirement | Why |
| --- | --- |
| Full virtualisation (KVM, VMware, Xen HVM), not OpenVZ / LXC | Docker, k3s and the firewall need their own kernel |
| x86-64 (amd64) | Images are built on GitHub Actions for amd64; ARM means multi-arch builds |
| Ubuntu LTS image or own ISO | Ubuntu 26.04 LTS in use |
| EU location, preferably Poland | GDPR (R3); latency for Polish users |
| Own static public IPv4 (+ IPv6), no NAT | SSH; the Cinema City polling comes from this IP (R1) |
| Inbound TCP and UDP ports can be opened | Today SSH only; TURN or a game server needs more (below) |
| Emergency console (KVM / VNC), rescue mode, reinstall from the panel | Way back when SSH is locked out |
| Provider backup or snapshot at least every 24 h | Plus our own `pg_dump` off the server (stage 4) |
| Monthly or hourly billing | No yearly commitment while learning |
| 2FA on the provider panel | Whoever has the panel has the server |
| Terms allow automated HTTP requests (and game servers) | Polling; possible game server |
| NVMe disk, at least 40 GB; any transfer limit (we use a few GB a day) | Images, logs, database |

Sizing (estimates; measure with `docker stats` in stage 4):

| Scope | Components | RAM | Server |
| --- | --- | --- | --- |
| MVP 0 | OS + Docker, PostgreSQL, web, worker, `cloudflared` | about 1-1.5 GB | 2 vCPU / 4 GB / 40 GB (current VPS-1) |
| Full vision | MVP 0 + staging next to production, Keycloak, RabbitMQ, Prometheus / Grafana, k3s | about 4-6 GB | 4 vCPU / 8 GB / 80 GB |

OVHcloud upgrades a VPS in place within the same data centre; a smaller plan or another location means a new order
and a migration.

**Game servers (other projects, e.g. swapDuel).** A static game page and a PeerJS signalling server fit behind the
tunnel. A TURN server (coturn) or an authoritative UDP game server does not: it needs direct inbound UDP/TCP ports,
"DNS only" records, temporary TURN credentials, anti-DDoS better than blackholing, steady CPU and a location close to
the players (Poland). TURN over TLS also needs a certificate on the server (DNS-01 with a Cloudflare API token, which
the account cannot create today, or HTTP-01 on port 80). Such a server goes on a separate small VPS (or a managed TURN
service): an attack on the game's IP must not take down this server's SSH and polling, and this server keeps the
"SSH only" model (§9).

---

## 5. MVP

### 5.1 MVP 0 - "server-side profile proxy"

The desktop app stays the profile editor; the SaaS checks the profiles and sends e-mails. This is the Android concept
(KB §2.2) on a server, with the same contract (KB §5).

In scope:
- The whole site sits behind the login: `cinemawatch.damiankowalski.pl` shows only the login page (with "forgot
  password" by e-mail) to anyone not signed in.
- Accounts by invitation only (the owner creates them; no open sign-up form): e-mail confirmation, login, logout,
  password reset, account deletion (with all data).
- Import of a `*.cinemawatch.json` file (validation as in KB §5.3: refuse a higher `version`, ignore unknown fields).
- Profile list: screenings, number of watched seats, enabled/disabled, last check, last notification; enable,
  disable, delete, download the stored JSON.
- "Check now" per profile, like the desktop, without a cooldown; a screening checked in the last minute is not asked
  again (§4.3).
- Background checks per KB §5.4 with de-duplication and the poller rules (§4.3), at the profile's own interval
  (`intervalMinutes`) but never more often than a server minimum (e.g. 10 minutes).
- E-mail "Wolne miejsca: {film}" with one line per screening and the booking link; a "send a test e-mail" button
  to check delivery and spam placement.
- Notification history per profile.
- Limits in configuration (`Saas:Limits`): 5 profiles per account (enabled, disabled and ended alike; the owner can
  set another limit per account, 1-50), 20 screenings per profile, minimum interval 10 minutes; a global request
  budget (`Saas:Poller`, 120 an hour).
- Privacy notice page (names the services that receive personal data: OVHcloud, Cloudflare with Access, Resend,
  Healthchecks.io; since SaaS 0.5.1); UI in Polish and English like the desktop app.
- Operator's panel at `/admin` (owner only): status of the components as a checklist (poller, Cinema City, e-mail,
  database, heartbeat), events, requests per hour, answers per HTTP status, the latest requests, poller settings and a
  pause switch; a heartbeat for an external "dead man's switch".

Out of scope: wizard and hall map, plans and payments, OIDC provider, queue broker, Kubernetes, web push, mobile
integration.

Done when: it runs on the VPS for 2 weeks with a few test users, notifications arrive within one interval, there are
no 403/429 blocks, e-mails land in the inbox (not spam) and requests stay within the budget.

### 5.2 MVP 1 - wizard and hall map in the browser

Goal: the result as close to the desktop app as possible (decided 8 Nov 2026, §9). Profile import stays as it is.

- **Steps** as in the desktop app: city & dates → film & screenings → hall map → summary. Clickable steps: back is
  instant, forward runs the same checks and loading as *Next*. Date ranges as in the desktop: 31 days for one city,
  14 days for all six. Cities and cinemas from `Locations` (no request). The suggested profile name, the minimum of
  adjacent seats, copying a selection to screenings with the same layout and the row labels that toggle a whole row
  (wheelchair spaces excluded) work as in the desktop app.
- **State between steps** travels in the form (hidden fields), not in the database: no migration. The server checks
  everything again when the profile is saved.
- **Saving** builds a format-1 profile (KB §5) and runs it through the same validation and limits as an import, so a
  profile made on the site equals an imported one (list, check now, download for the desktop app). **Editing** any
  profile (imported ones too) opens the wizard; the notification state stays for screenings that did not change.
- **Cinema City data on demand** (only for signed-in people, read-only): a cache in the server's memory shared by all
  accounts - repertoire per cinema and day 30 minutes for today and tomorrow, 3 hours for later days; screening
  details 1 day; free seats for the map from the poller's latest result when younger than 10 minutes, otherwise
  fetched; layouts from `seat_plans`. Identical requests running at the same time go out once. A **wizard budget**
  of its own (proposed 120 requests an hour, at most 90 saved up - enough for the largest search, 6 cinemas × 14 days
  = 84 requests) next to the poller's 120; limits per account: one loading at a time, at most 90 requests an hour that
  miss the cache. Values in configuration and changeable in the operator's panel; final numbers after the stage 5
  test (§10). Requests one after the other, 1 s apart; loading runs in the background and the page shows its progress
  (Cloudflare ends a proxied request after 100 s). A block, the owner's pause or a used-up budget: nothing is sent and
  the page says when to try again; no queue.
- **Hall map:** HTML checkboxes drawn as circles in a scaled container, positioned from the layout's `cx/cy` (+ group
  offset) and `seatRadius` (KB §3.3), not SVG (an SVG circle cannot be a form field). The same geometry as the
  desktop map (row numbers in two edge columns, the screen bar). A small own script (`wwwroot/seatmap.js`, no
  libraries) adds the row toggle without a reload, a live counter and multi-select; without JavaScript the map still
  works through the form. `CinemaWatch.ViewModels` is not used on the site (WPF-shaped); the logic comes from
  `CinemaWatch.Core`.
- **Multi-select** (the desktop app gets the same in 1.5.0): a click toggles one seat (also wheelchair spaces);
  **painting** - press on a seat and drag: the first seat decides whether the seats passed over are selected or
  deselected; **rectangle** - press on the background and drag: the seats whose centre lies inside are all selected,
  or all deselected when every one of them already was (the row-label rule). Painting and the rectangle skip
  wheelchair spaces; a press on a wheelchair space toggles only that space, also when the pointer then moves. A
  gesture runs from the press to the release; Esc during a gesture, or a lost pointer capture, restores the state
  from before it. No modifier keys (a click already adds
  to the selection). On a touch screen a tap toggles one seat and dragging scrolls the page; painting and the
  rectangle work with a mouse or a pen. The rules live once in `CinemaWatch.Core` (reference implementation); the
  script mirrors them; one file of cases (`tests/Fixtures/seat-selection-cases.json`, gestures as pointer paths in plan units, so
  hit testing is shared too) is run by the C# tests and by a JavaScript test in CI (`node --test`, no packages).

---

## 6. Repository and engineering (monorepo)

- The SaaS lives in this repository. Projects: `tools/CinemaWatch.Probe` (risk test, stage 2; tests in
  `tests/CinemaWatch.Probe.Tests`); `src/CinemaWatch.Server` (no HTTP: database, accounts, e-mail; later the poller
  and the notifier); `src/CinemaWatch.Web` (ASP.NET Core, Blazor static server-side rendering; hosts the background
  services in MVP 0, a separate worker host can follow); `tests/CinemaWatch.Saas.Tests`. Local setup and runbook:
  [`src/CinemaWatch.Web/README.md`](../src/CinemaWatch.Web/README.md).
- `CinemaWatch.Core` is shared. A change in Core needs the desktop tests to pass and must not change desktop
  behaviour unintentionally.
- Branches `feature/saas-<name>`; the same Squash-and-merge flow as the desktop (KB §7.1).
- **Separate versioning:** the root `Directory.Build.props` holds the desktop version; SaaS projects set their own
  `<Version>` in the project file (`CinemaWatch.Server` and `CinemaWatch.Web` 0.6.0). Tags `web-vX.Y.Z` do not match the desktop `release.yml`
  filter `v*`, so no desktop release is created by mistake.
- CI: the Windows job (tests + desktop build) stays and also runs the probe tests and the SaaS tests without a
  database; the `linux` job runs the shared tests, the probe tests and all SaaS tests on `ubuntu-26.04` (the server's
  release) with a PostgreSQL 18 service container (`CINEMAWATCH_REQUIRE_DB=1`: a missing database fails the job) and
  publishes the probe; the `container` job builds the web image and runs `infra/compose/smoke-test.sh` (postgres + web
  from the compose file, no tunnel, no e-mail, no poller). Tags `web-vX.Y.Z` (betas `web-vX.Y.Z-beta.N`) run
  `web-image.yml`: the same build and test, then the image goes to GHCR as `cinemawatch-web:X.Y.Z` and `sha-<commit>`;
  no GitHub release. The server's Ansible playbook and its CI checks moved to the
  repository `damiankowalski/VPS-1` on 12 Nov 2026 (§9). Actions: `actions/checkout@v7`, `actions/setup-dotnet@v6` (Node 24). The probe itself is not released: it has its own version in its project file and no tag.
- Conventions from KB §7 apply: English code and docs, UI texts via `T("polski", "English")`, tests for every
  behaviour change, no secrets in the repository (configuration via environment variables and GitHub Secrets).

---

## 7. Plan (SaaS only)

Each stage ends with an update of this document.

### Stage 0 - Documents (done Oct 2026)
- [x] This file in the repository; KB §2.3 links here.

### Stage 1 - Accounts and decisions (done 31 Oct 2026; details in `SAAS_INFRA.md` §3)
- [x] Password manager entries and 2FA: GitHub, Google, OVHcloud (hosting provider and registrar). Cloudflare:
      Google sign-in only, no own 2FA (accepted risk, §9). E-mail provider: moved to stage 4.
- [x] Cloudflare account (Free plan).
- [x] Umbrella domain `damiankowalski.pl` bought at OVHcloud; DNS moved to Cloudflare; zone cleaned to
      `v=spf1 -all`; DNSSEC on.
- [x] Hosting account (OVHcloud). The VPS itself is ordered at the start of stage 2 (monthly billing).
- [x] Cinema City terms of use read (R2); findings in §9.

### Stage 2 - First server and the risk test (R1) (done 2 Nov 2026; details in `SAAS_INFRA.md` §1.4, §3)
- [x] SSH key on Windows (built-in OpenSSH; ed25519 with a passphrase, backup in the password manager); VPS ordered:
      OVHcloud VPS-1 in Warsaw, monthly, **Ubuntu 26.04 LTS** instead of 24.04 (§9); first login.
- [x] Basic hardening: system updated; key-only SSH, no root login; `ufw` lets in SSH only; automatic security updates
      with an automatic reboot at 03:30 UTC. Changed from the plan (§9): the image's `ubuntu` user is kept instead of
      an own user; the time zone stays UTC. Emergency access through the KVM console tested.
- [x] `CinemaWatch.Probe` 0.1.0 ([README](../tools/CinemaWatch.Probe/README.md)):
      console app on `CinemaWatch.Core`, published as a self-contained `linux-x64` single file. One run checks every
      profile once (KB §5.4, de-duplicated, layouts cached), logs every request to a monthly CSV (time, endpoint,
      status, duration, size, Cloudflare headers), stops the run at the first 403 / 429 / challenge, logs what it
      would e-mail (no notifications) and fetches the repertoire of the watched cinemas once an hour.
- [x] Smoke test from home (Windows), then deployment (2 Nov): `systemd` service with a temporary user
      (`DynamicUser`) and a timer every 10-12 minutes.
- [x] Run started 2 Nov 2026 on two profiles with six IMAX screenings in Sadyba (21 Nov - 18 Dec). Control group: the
      same profiles in the desktop app's Task Scheduler at home. It keeps running during stage 3.
- [x] Provisional gate (2 Nov, first runs): green - 38 requests, all HTTP 200, no Cloudflare challenges, both hosts;
      "would notify" matched the desktop toast. Thin evidence on purpose: the full check moves to stage 4 (§9).
- Gate criteria (full check before stage 4). Green: at least 5 days without 403 / 429 and without Cloudflare
      challenges; other errors (timeouts, 5xx) under 1% and also seen from home → deploy in stage 4. Red: repeated
      403 / 429 / challenges from the server while home works at the same time → evaluate the residential-poller
      fallback (§11) first. Unclear (single incidents) → collect a few more days. Limit: about 1,600 requests a day
      is a desktop user's load, not the SaaS load of §2.1; green means "the datacenter IP is not blocked outright",
      not "full load is fine".
- How the result is checked: the server's log (statuses and "would notify" lines) against the desktop's toasts at
      home for the same seats at about the same time. From stage 3 the proof is the e-mail (a test inbox on the
      development PC first, then the real inbox).

### Stage 3 - MVP 0 on the development PC (done 5 Nov 2026)
Four increments, each a `feature/saas-<name>` branch squash-merged into `main` after CI; nothing is deployed or tagged.
Every increment ends with something testable in the browser on the PC (`src/CinemaWatch.Web/README.md`).
- [x] 1 `saas-skeleton` (2 Nov 2026): `CinemaWatch.Server` and `CinemaWatch.Web`, PostgreSQL 18 on the PC (EDB zip, no
      service), EF Core migrations; accounts by invitation only (owner from configuration, invitation and reset links,
      sign-in with lockout, account page, password change, data download, account deletion); e-mail over SMTP to a
      local test inbox (smtp4dev); Polish/English UI; privacy page (draft); `Localizer.Use` in Core (language per
      request / e-mail); tests incl. the whole web flow on a real database; CI with PostgreSQL.
- [x] 2 `saas-profiles` (3 Nov 2026): import of one or more `*.cinemawatch.json` files with a server-side check
      (`ProfileImport`, rules in §9), a file with the name of an existing profile replaces it; profile list with
      screenings (cinema from the IMAX list, so profiles from before desktop 1.4 show it too) and watched-seat counts;
      enable / disable / delete (question with "Keep it") / download (the desktop's file and file name); 5 profiles per
      account, the owner sets a different limit per account on the users page; profiles in the
      personal data download, deleted with the account; privacy text; SaaS 0.2.0. No Cinema City requests.
- [x] 3 `saas-poller` (3 Nov 2026): background loop in the web app; `watched_screenings` derived from the enabled
      profiles at every cycle; scheduling (profile interval, server minimum 10 min, up to 20% jitter, new screenings
      within a minute); details + free seats per check, layouts in `seat_plans`; 3-6 s between requests; global budget
      120 requests an hour; failed check (5xx etc.) without retry and without a state change; block (403 / 429 /
      challenge / HTML) stops the cycle, pauses 1 h doubling up to 24 h, one screening first afterwards, e-mails to the
      owner, banner for users; notification state in the database, e-mail "Wolne miejsca" per profile with booking
      links, history; "check now" (no cooldown, greyed out while running, stored result under 1 min, results row by
      row) with a self-refreshing page; test e-mail (the page says when it went to the local test inbox); `check_log`, `service_events`, retention (30 / 90 days); watched and free seat names in the profile list;
      the development fake of Cinema City (files in `C:\DEV\CINEMAWATCH\saas-fake`), refused outside Development;
      SaaS 0.3.3 (0.3.0 plus the owner's first tests: check now without a cooldown and with 1-2 s between screenings,
      the blocked screening first after a pause, a page that reloads itself also after "check now" and around a pause,
      several profiles open at once, kept in the address). Rules in §4.3, decisions in §9.
- [x] 4 `saas-operator` (5 Nov 2026): the operator's panel at `/admin` (owner only, all owner pages and forms under
      `/admin`): status of the components as a checklist (poller: last cycle, pauses; Cinema City: last request, last
      success, last block; e-mail: last sent, last error of any e-mail; database: version, size, last migration,
      largest tables; heartbeat), requests of the last 24 hours hour by hour, answers per HTTP status (24 h, 7 days), the
      latest 20 requests, the latest 100 events; a pause / resume switch (`poller_state.paused_by_operator_at`); poller
      settings stored as overrides in `poller_settings` within fixed ranges, applied from the next cycle, every change
      an event, "restore all values from the configuration"; `component_status` for the mail server and the heartbeat;
      the heartbeat after every finished cycle (at most every 5 min; address a secret, empty = off); e-mail addresses cut
      out of stored mail errors; privacy text reviewed against what is stored; SaaS 0.4.0. Rules in §4.3, decisions
      in §9.
- Done when: the whole flow (invitation → import → freed seat → e-mail with the booking link) works on the PC, one
      manual check against the real API passes, and the SaaS and desktop tests are green in CI. Checked by the owner
      with increment 4's test, before its merge.

### Stage 4 - Deploy to the VPS (staging)
Increments like stage 3; code on `feature/saas-<name>` branches, server and account work recorded in `SAAS_INFRA.md`.
Order: 4.0 → 4.1 and 4.2 side by side → 4.3 → 4.4 → 4.5 → 4.6.
- [x] 4.0 R1 final check (5 Nov 2026, brought forward from "at least 5 days", §9): 3.1 days of probe data
      (2 Nov 15:44 - 5 Nov 19:21 UTC), 410 runs without a gap, 4,997 requests on both hosts: 4,995 HTTP 200, 2 HTTP 500
      (0.04%, about 5 s each, one screening), no 403 / 429, no `cf-mitigated`, every answer JSON, every request through
      Cloudflare Warsaw; median 66-118 ms, 25 answers over 2 s (longest 13.4 s). Control group at home: one HTTP 500
      too (3 Nov), so 5xx are Cinema City's, not a block. Result: **green**. The probe keeps running until the
      reinstall in 4.3 (then removed, `SAAS_INFRA.md` §4.19); the poller's `check_log` keeps measuring after it.
- [x] 4.1 `saas-container` (SaaS 0.5.0; merged 6 Nov 2026, #8): `Saas:TrustForwardedHeaders` (forwarded headers from the tunnel), Secure
      sign-in cookies for an https `Saas:BaseUrl`, `Saas:MigrateDatabaseOnStart`, a start-up check for tzdata and ICU,
      `GET /healthz`; `src/CinemaWatch.Web/Dockerfile`, `infra/compose/` (compose file, `.env` template, container
      test); CI job `container`; `web-image.yml` (GHCR on `web-v*`). Done: CI green, `web-v0.5.0-beta.1` published as
      `0.5.0-beta.1` and `sha-75f16cb`, package public.
- [x] 4.2 Accounts and DNS (6 Nov 2026; `SAAS_INFRA.md` §1.5-1.7): Resend (TOTP) with the domain
      `mail.damiankowalski.pl` in region Ireland; DKIM TXT and two return-path CNAMEs (DNS only) in Cloudflare; test
      e-mail from the PC: Gmail inbox, SPF / DKIM / DMARC pass; DMARC on the apex tightened from `p=none` to `p=reject`;
      the apex keeps `v=spf1 -all`. Cloudflare Zero Trust Free (a card on file), team `damiankowalski`; tunnel
      `staging-cinemawatch` with the route `staging-cinemawatch.damiankowalski.pl` → `http://web:8080` (Inactive until
      4.4); one-time PIN; Access applications for the whole host (owner and testers, 1 week) and for the path `admin`
      (owner only, 24 h); checked from outside (530 before Access, 302 to the login after). Healthchecks.io (2FA),
      check `cinemawatch-staging`, period 5 min, grace 10 min. No secret copied anywhere yet: the Resend key, the tunnel
      token and the ping address go straight into `.env` in 4.4.
- [x] 4.3 `saas-ansible` (SaaS 0.5.1; 6 Nov 2026): `infra/ansible/site.yml` run on the server itself (`ansible-playbook` with a
      local connection, repository cloned there): the stage 2 hardening (SSH drop-in, `ufw`, automatic updates with
      the 03:30 reboot), swap file (2 GB, swappiness 10), Docker from Docker's repository (key fingerprint checked,
      origin in `unattended-upgrades`, `daemon.json` with log limits and `live-restore`), `/opt/cinemawatch`; refuses
      to switch passwords off without a key in `authorized_keys`; CI job `ansible` (syntax check, `ansible-lint
      --profile production`, Ubuntu 26.04 packages). The privacy notice names OVHcloud, Cloudflare (Access), Resend and
      Healthchecks.io and is no longer a draft. Verified by reinstalling the VPS from scratch (`SAAS_INFRA.md` §4.13,
      §3): dry run `failed=0`, real run, reboot for the new kernel, second run `changed=0`, SSH tests, Docker 29.9.3 /
      Compose v5.7.0, swap 2 GB, containers reach the internet. The probe went with the old system.
- [x] 4.4 `saas-deploy` - first deployment (staging; 6-7 Nov 2026): `infra/compose/deploy.sh` (checks; `pg_dump`
      before every deployment, the newest 10 kept; the compose file of the tag; the version into `.env`; pull, `up -d`,
      `/healthz` and all services running; no automatic rollback); CI runs `shellcheck` on the scripts. On the server
      (`SAAS_INFRA.md` §4.23, §4.24, §3): `.env`, deployment of `0.5.1`; invitation by real e-mail (inbox), test e-mail
      (SPF / DKIM / DMARC pass), all cookies Secure, Access in front of the app and of `/admin`, profile import and
      "Check now" from the server's IP (HTTP 200, notification e-mail), heartbeat alarm ("DOWN" and "UP" e-mails),
      about 280 MiB for the three containers. Found and fixed: the tunnel's DNS record pointed at a deleted tunnel
      (error 1033); the heartbeat check had no e-mail switched on. SaaS 0.5.2: no Kerberos probe in the log
      (`GSS Encryption Mode=Disable` in the compose file, checked by the container test) - to deploy.
- [x] `cloudflared` 2026.10.7: moved to stage 5 (5.5).
- [x] 4.5 `saas-backup` (7 Nov 2026): `infra/backup/backup.sh` (`pg_dump` → `age` for a public key → Backblaze B2 EU Central with a
      write-only key → the newest 7 copies kept locally → Healthchecks `/start`, success or `/fail` with the reason);
      `infra/backup/restore-test.sh` (the newest local or B2 copy into a scratch database, every table compared with
      the live one); the playbook installs `age`, `rclone`, the script and a systemd timer (02:30 UTC); CI runs
      `shellcheck` on `infra/backup`. On the accounts and the server (`SAAS_INFRA.md` §4.25, §4.26): B2 account and
      bucket with a 30-day lifecycle rule, write-only key, age key pair (private key only in the password manager),
      `/etc/cinemawatch/backup.env`, check `cinemawatch-backup`, the first backup, a restore test from B2. Done: first
      backup 56 KB uploaded with the write-only key; restore from B2 `PASS` (16 tables).
- [x] 4.6 (optional) Deployment from GitHub Actions: **skipped on purpose** (7 Nov 2026); deploying by hand with
      `deploy.sh` is enough for one staging server. Kept in §11 with its design (a `deploy` user whose key may only run
      the deployment script, `command=` in `authorized_keys`; not the `docker` group, which equals root).

### Stage 5 - First SaaS test
Started 7 Nov 2026. Decisions first (§10), then code on `feature/saas-<name>` branches as in stages 3 and 4; account
and server work recorded in `SAAS_INFRA.md`. Items 5.2-5.4 get a short plan and the owner's approval before any code.
- [x] 5.1 Documents (7 Nov 2026): this list, the open questions (§10), the backlog (§11); in `SAAS_INFRA.md` the lesson
      about the Access policy (testers invited in the app but missing from the policy got no PIN; a duplicate policy
      appeared while editing) and runbook §4.22 made more precise.
- [x] 5.2 Access model: **decided A** (7 Nov 2026, §9), **switch postponed** on 8 Nov 2026 (§9, §11): step 1 shipped in
      SaaS 0.6.0, steps 3-4 (Cloudflare rule, removing the Access application of the whole host) wait. Original plan: Cloudflare Access only on `/admin`; everything else behind the
      app's own sign-in; accounts only by the owner's invitation. Rule: a visitor without an account can cause no cost
      and no damage (§9). Order: (1) SaaS 0.6.0 hardens everything a visitor without an account can reach - password
      help e-mails limited per account and per day and sent in the background, sign-in and password help answer in the
      same time whether the account exists or not, `/admin` only in lower case, `/healthz` only from inside the server,
      `robots.txt` and `noindex`, a test that anonymous requests write nothing to the database; (2) deploy and test;
      (3) one Cloudflare rate limiting rule on the account forms, `curl` checks (`SAAS_INFRA.md` §4.21); (4) only then
      remove the Access application of the whole host; `/admin` keeps its own. Runbooks §2.4, §4.21, §4.22 updated.
      Step 1 **built in SaaS 0.6.0** (7 Nov 2026; also: the sign-in answer is the same for unknown, waiting and locked
      accounts and the lockout page is gone; refused forms get a plain 400). Steps 3-4: `SAAS_INFRA.md` §4.28 (kept as
      a ready runbook for later).
- [x] 5.3 The owner deletes an account in `/admin/users` (SaaS 0.6.0; decided 7 Nov 2026, §9): with all its data
      (profiles, notification state, history), after a confirmation, enforced on the server (owner policy,
      antiforgery, never the owner's own account); a pending invitation is withdrawn the same way. The person gets a
      short e-mail (active accounts only); the event names no e-mail address; sessions are re-checked every minute,
      so a deleted account is signed out at once. Runbook §4.22 ("remove a tester") then uses it. **Done:** 0.6.0-beta.1
      deployed on staging and checked by the owner in the browser (by 8 Nov 2026).
- [x] 5.4 "Request an account": **dropped** (7 Nov 2026, §9). New accounts come only from the owner's invitation by
      e-mail; there is no public form.
- [x] 5.5 `cloudflared` 2026.10.3 → 2026.10.7 (released 30 Oct 2026): **no exception** (7 Nov 2026, §9). **Moved into
      SaaS 0.7.0** (13 Nov 2026, §9): the compose change is committed on `feature/saas-wizard` on 13 Nov (two weeks
      after the release); there is no separate stable `web-v0.6.0`. The 0.7.0 image also carries the .NET patch of
      10 Nov 2026. Then `deploy.sh` and the connector's version in the dashboard (*Tunnels → staging-cinemawatch*).
- [ ] 5.6 The test: **no longer a gate** (13 Nov 2026, §9). The testers keep using the site, but nothing waits for
      21 Nov; errors are fixed on the live site. Original plan: (**started 7 Nov 2026**, about 2 weeks to 21 Nov; runs alongside 0.6.0, which does not change the
      poller; daily and weekly checks: `SAAS_INFRA.md` §4.27): 3-5 invited people (possibly fewer, §9), free. Watch:
      requests per hour against the budget (120), answers other than HTTP 200 (403 / 429 / `cf-mitigated` / HTML = a
      block), notification latency (the e-mail against the desktop toast at home for the same seats), spam placement per
      mail provider, errors and events in `/admin`, the Healthchecks checks (heartbeat, backup), memory and disk
      (`docker stats`, `df -h`).
- [ ] 5.7 Write the lessons into §9 and plan MVP 1 (§5.2): creating profiles on the site - wizard and hall map with
      seat selection like the desktop app - is the next product step (confirmed Nov 2026), not an option.
- [ ] 5.8 Updates of every component (discussion with the owner, then a runbook; §10): list everything that must be
      kept up to date and how - Ubuntu and its kernel, Docker, PostgreSQL, .NET in our image, NuGet packages,
      `cloudflared`, the CI tools; which update themselves and which only when we deploy; the order, the checks and
      the way back for each. Safety first: no component left unpatched for long, no update without a way back.

### Stage 6 - MVP 1 (§5.2)
Planned in its own chat while the stage 5 test runs; decided 8 Nov 2026 (§9). Code on branches from `main` once
0.6.0 is merged (8 Nov 2026; desktop 1.5.0 followed the same day, before the `web-v0.6.0` tag). Profile import stays as it is. Two tracks run side by side: the desktop app gets
multi-select on the hall map (1.5.0) and the site's map is built with the same rules from its first version.
- [x] 6.1 Cinema City data on demand (decided 8 Nov 2026): shared cache in memory, a wizard budget of its own next to
      the poller's, limits per account, loading in the background with progress, desktop date ranges (§5.2). Final
      numbers after the stage 5 test (§10).
- [x] 6.2 Interactivity (decided 8 Nov 2026): static pages plus a small own script for the map; the map as HTML
      checkboxes, not SVG; no interactive Blazor; `CinemaWatch.ViewModels` not reused on the site (§5.2, §9).
- [x] 6.3 The wizard (decided 8 Nov 2026): the four desktop steps, clickable; state in the form; saving through the
      import's validation; editing of every profile in MVP 1 (§5.2).
- [x] 6.4 Increments (each with tests; the desktop tests keep passing; a short plan before each):
  - [x] 6.4.1 **Desktop 1.5.0 - multi-select** (done: `v1.5.0`) (`feature/seat-multiselect`): the rules in `CinemaWatch.Core` with
        tests and the shared case file; gestures in `HallMapViewModel` and the WPF map (mouse capture, the rectangle
        drawn on the map). XAML cannot be built in Claude's sandbox: the owner builds and tests the window. Beta
        (draft release) → owner's tests → `v1.5.0`; release notes, README, KB.
  - [x] 6.4.2 **Wizard data** (`feature/saas-wizard`, SaaS 0.7.0; does not wait for 6.4.1): cache, single flight,
        the wizard budget and the limits per account, background loading jobs, the same request guard; the request
        log and the operator's panel tell wizard requests from poller requests and show the new settings; the
        development fake learns the repertoire (captured fixtures). No pages yet. **Built 8 Nov 2026** on the branch
        (decisions in §9): `Wizard/` (`WizardJobs`, `CinemaCityCache`, `LoadingTokens`), `UpstreamBlocks` shared with the
        poller, migration `AddWizard` (`check_log.source`, four wizard overrides in `poller_settings`); merged after the
        `web-v0.6.0` tag (13 Nov), no tag of its own: the first `web-v0.7.0-beta.1` follows the pages (6.4.6).
  - [x] 6.4.3 Steps 1-2: city & dates, film & screenings, the progress page, clickable steps, state in the form.
        **Built 11 Nov 2026** on `feature/saas-wizard` (decisions in §9): `/wizard`, `/wizard/2`,
        `/wizard/loading/<id>`, the form endpoint `/wizard/go`; `WizardState` and `ScreeningChoices` in
        `Server/Wizard/`; the screening texts moved to `CinemaWatch.Core` (`ScreeningText`). *Next* on step 2 only checks
        the selection until 6.4.4. Checked by the owner in the browser (11 Nov 2026).
  - [x] 6.4.4 Step 3, the hall map: geometry as in the desktop map, row labels, copying between screenings with the
        same layout, `seatmap.js` with the rules of 6.4.1 (once merged) and its `node --test` step in CI.
        **Step 3 without JavaScript built 12 Nov 2026** (decisions in §9): the geometry moved to `CinemaWatch.Core`
        (`HallLayout`, used by the desktop map too), `SeatCode`, `SeatsStep.razor`, the hall maps' loading through the
        progress page, `WizardJobs.PeekScreeningsAsync`. **`seatmap.js` built 12 Nov 2026**: painting, the
        rectangle, Esc, row numbers without a reload, live counts; `tests/web/seatmap.test.js` (`node --test`, the
        shared case file) and its step in the Linux CI job. Checked by the owner in the browser (12 Nov 2026).
  - [x] 6.4.5 Step 4, saving and editing: the import's validation and limits, the notification state kept for
        unchanged screenings, a test that a profile made on the site reads in the desktop app's `WatchProfile`.
        **Built 12 Nov 2026** on `feature/saas-wizard` (decisions in §9): `/wizard/4` (`SummaryStep.razor`),
        `WizardProfile` (the desktop's `BuildProfile`, the replay of a stored profile, its seats once the maps are
        known), `ProfileService.SaveAsync` (the import's `Check`, limit and row lock; the notification state trimmed
        to the seats still watched), *Edit* on the profile list (`/wizard/edit/<id>`, `/wizard/seed`). Checked by the
        owner in the browser (12 Nov 2026).
  - [x] 6.4.6 Beta `web-v0.7.0-beta.1` on staging, the owner's check, stable `web-v0.7.0`; documents (§7, §9, §10,
        `SAAS_INFRA.md` state and work log). **Planned 12 Nov 2026, sped up 13 Nov 2026** (§9): no `web-v0.6.0` first
        (`main` is already in the branch, `cloudflared` 2026.10.7 comes with 0.7.0), the beta tag, `deploy.sh`, the
        wizard's budget at 60 an hour to start; the owner checks on the same day and the stable tag follows when
        nothing blocks; no tester days. Runbook `SAAS_INFRA.md` §4.29. **`web-v0.7.0-beta.1` deployed on staging
        and checked by the owner (14 Nov 2026)**; CI green (three jobs). **Done 14 Nov 2026:** pull request #15
        (Squash and merge), tag `web-v0.7.0` on `main`, `deploy.sh 0.7.0` on staging; `cloudflared` 2026.10.7 runs (5.5).

### Stage 7 - The final address (`cinemawatch.damiankowalski.pl`)
Decided 13 Nov 2026 (§9): **no new instance.** The staging site, with its database, accounts and profiles, gets
the final address. The same server, the same containers, the same tunnel and backups; the change is in Cloudflare
(a second route of the tunnel, Access) and one line of `.env` (`SAAS_BASE_URL`). No code change. After it there is no
separate staging: new versions are checked locally with the fake (`Saas:Poller:Source = Fake`) and then with a beta
tag on the live site, as with 0.7.0.
- [x] 7.1 Right after the stable `web-v0.7.0` (6.4.6): runbook `SAAS_INFRA.md` §4.30. Access first for the new host,
      then the tunnel's route, then `SAAS_BASE_URL` and `deploy.sh`; the old address goes **the next day** (owner's
      call, 14 Nov 2026, §9): its route, its DNS record and its Access entries are removed. Everybody signs in again
      once (the cookies belong to the old host name). **Steps 1-4 done 14 Nov 2026** (both hosts in the two Access
      applications, the second route of the tunnel, `302` to Access for `/` and `/admin` on the new host,
      `SAAS_BASE_URL` changed and `web` restarted); step 5 (the owner's check in the browser) and step 6 (testers told)
      done the same day. Step 7 (the old address removed) and step 8 (documents) done on 14 Dec 2026.
- [x] 7.2 Documents (14 Dec 2026): §1 here, `SAAS_INFRA.md` §1, §1.6, §2.4, §3 and the runbooks that name the old host;
      `infra/compose/env.example`. Access stays in front of the whole site on the final address too (§9, 13 Nov 2026).
- [ ] 7.3 READMEs (14 Nov 2026, §9): **written** - `docs/WEB.md`, the readers' page of the web version (what it
      is, features, how it works, responsible use, security and privacy, technology, status, documents); the root
      `README.md` stays the desktop's, with a short note pointing to `docs/WEB.md`, the project table and the
      *Roadmap* updated; `src/CinemaWatch.Web/README.md` is now the developer guide for 0.7.0. No link to the site,
      no instructions for strangers. Left: the owner's screenshots of the four wizard steps
      (`docs/images/web-step1-city-and-dates.png`, `web-step2-film-and-screenings.png`, `web-step3-hall-map.png`,
      `web-step4-summary.png`), then the commented-out table in `docs/WEB.md` is switched on.

### Stage 8 - The operator's dashboard (SaaS 0.8.0) - done 13 Dec 2026
Asked by the owner and planned on 15 Nov 2026 (§9). Branch `feature/saas-operator-dashboard`. No staging
environment (§9): checks locally (the fake, `CINEMAWATCH_TEST_DB`) and as a beta on the live site.
- [x] 8.1 Tabs: the one long `/admin` page becomes pages with their own addresses under a tab bar that stays at the top
      of the screen - *Pulpit* (`/admin`: tiles with the key numbers, the components' state, the pause switch, the
      latest events), *Użytkownicy i limity* (`/admin/usage`, 8.2), *Zapytania* (`/admin/requests`), *Zdarzenia*
      (`/admin/events`), *Ustawienia* (`/admin/settings`), *Konta* (`/admin/users`, the existing page). Still no
      JavaScript and no self-refresh; a reload stays on the tab.
- [x] 8.2 Usage per account: a new table `account_usage` (account, hour; wizard loadings and requests outside the
      cache, "Check now" uses, notifications sent), kept 90 days and deleted with the account; the privacy notice
      says so. `/admin/usage`: every account against its limits (profiles, wizard hour), its usage over 24 hours,
      7 and 30 days, its screenings (own and shared with others); `/admin/usage/<id>`: one account hour by hour and
      day by day.
- [x] 8.3 Finer analysis of the requests: filters on `/admin/requests` (period 1 h / 24 h / 7 / 30 days, source:
      poller, "Check now", wizard; HTTP status) in the address, so a filtered view can be reloaded and kept.
  **8.1-8.3 built 15 Nov 2026** on the branch (SaaS 0.8.0, migration `AddAccountUsage`); the build and the tests
  without a database pass, the database and web tests (`CINEMAWATCH_TEST_DB`) run in CI and on the owner's PC.
- [x] 8.4 Beta `web-v0.8.0-beta.1` on the live site (15 Nov 2026), the owner's check, stable `web-v0.8.0`
      (pull request #16, 13 Dec 2026) deployed and checked by the owner the same day; documents. It also brought
      `cloudflared` 2026.11.2, the Microsoft packages 10.0.16 (GHSA-fq9x-gv3c-8fxr) and Dependabot
      (`SAAS_INFRA.md` §3 *Maintenance*).

### After the MVP (order flexible)
Plans and limits → Stripe test mode → OIDC provider (Keycloak) → queue between poller and notifier → Kubernetes (k3s)
as a learning exercise → Cloudflare Workers experiment → Android app as a client of the SaaS.

---

## 8. Hosting for tests (checked Oct 2026)

### 8.1 Chosen: OVHcloud VPS, range "VPS 2027", model VPS-1 (ordered 1 Nov 2026, Warsaw)

- 2 vCores, 4 GB RAM, 40 GB NVMe, daily automated backup (last 24 h), IPv4 + IPv6, 500 Mbps, unlimited traffic,
  anti-DDoS, KVM console in the panel - enough for MVP 0 (web, worker, PostgreSQL, cloudflared).
- Price (Nov 2026): from 16.32 PLN net per month with a 12-month commitment; 19.20 PLN net (23.62 PLN gross) per
  month without commitment in the cart (June 2026: from €3.81 net). Monthly billing, no hourly billing.
- European provider with a Polish company and a data centre in Warsaw.
- Availability changes quickly: on 1 Nov 2026 the configurator first offered VPS-1 only in Canada (Beauharnois) and
  in Europe only VPS-2 (France, about twice the price); hours later VPS-1 in Warsaw could be ordered.
- Avoid "Local Zone" locations: they do not support Docker.
- Weak points: support reputation.

### 8.2 Alternatives considered

Prices per month excluding VAT, checked Oct-Nov 2026.

| Option | Notes |
| --- | --- |
| Hetzner Cloud | Best price / spec and docs, hourly billing; but the cheap CX / CAX line could not be ordered (Sep-Oct 2026). CX23 (2 vCPU / 4 GB) €5.99 with IPv4 when available; CPX22 €19.99 |
| Netcup | VPS 500 G12 (2 vCPU / 4 GB / 128 GB NVMe) €4.97 with IPv4, but a 12-month minimum term; Germany, Austria, Netherlands |
| Scaleway | Warsaw location and hourly billing; DEV1-S (2 vCPU / 2 GB) about €10-11 with IPv4 - tight for MVP 0 |
| Contabo | Many resources for little money (about €6.60 for 4 vCPU / 8 GB, monthly); weak performance in tests, IP ranges popular with bots (bad for R1) |
| OVHcloud Public Cloud | Hourly billing; d2-4 (2 vCore / 4 GB) 0.09 PLN net per hour, about 66 PLN a month 24/7; OpenStack concepts |
| Webh (Poland, Łódź) | KVM mini from 25 PLN (1-2 vCPU / 2-4 GB), hourly backups kept 21 days; 2 vCPU / 4 GB (KVM PRO) about 80 PLN; network protection is automatic blackholing only |
| cyber_Folks (Poland) | vroot START (1 vCPU / 2 GB) 24.90 PLN, renewal 34 PLN; vroot RUN (2 vCPU / 4 GB / 60 GB NVMe) 49.90 PLN; extended anti-DDoS, backups up to 28 days |
| Hostinger, Cal.pl, LH.pl | From a Polish affiliate ranking (jakwybrachosting.pl); not a fit: weekly backups only (Hostinger), not checked (Cal.pl), managed with DirectAdmin (LH.pl) |
| DigitalOcean, Vultr, Linode | Good docs, hourly billing; about €21 ($18-24) for 2 vCPU / 4 GB |
| Azure | Common in enterprises, free credits; expensive for a 24/7 server |
| PaaS (Render, Railway, Fly.io) | Less server work; pay per component (web, worker, database) |
| Cloudflare Workers / Containers | Possible, but means TypeScript (no `CinemaWatch.Core`) and lock-in; Containers need the $5 Workers Paid plan |

### 8.3 Other services

- E-mail provider: **Resend** (chosen 6 Nov 2026, §9). Compared: Brevo (EU data, 300 e-mails a day, but its logo in every
  e-mail on the free plan and a manual review before transactional sending); Scaleway TEM noted as an EU fallback (free
  300 e-mails a month); Postmark, Amazon SES and Cloudflare Email Sending dropped earlier.
- Heartbeat monitor: Healthchecks.io (Hobbyist, free, 20 checks; 4.2).
- Registrar: OVHcloud (chosen in stage 1, §9). Cloudflare Registrar does not sell `.pl`.

---

## 9. Decision log

| When | Decision | Why |
| --- | --- | --- |
| Oct 2026 | SaaS in this repository (monorepo) | Reuse `CinemaWatch.Core` directly; one fix serves desktop and SaaS |
| Oct 2026 | Full vision kept in this document; build MVP 0 first | Large scope: nothing gets lost, the focus stays small |
| Oct 2026 | MVP 0 = server-side profile proxy (import JSON, check, e-mail); wizard in MVP 1 | Tests the biggest risk (server-side polling) before the biggest UI work |
| Oct 2026 | Hosted infrastructure only; on-prem lab parked | One environment to learn and operate |
| Oct 2026 | Risk test from a datacenter IP before writing the web app | R1 decides the architecture |
| Oct 2026 | One PostgreSQL database, rows owned by `user_id`; profiles stored as JSONB v1 | Standard B2C multi-tenancy; the profile contract stays shared |
| Oct 2026 | Cloudflare in front; server reachable only via Cloudflare Tunnel (+ SSH) | No open web ports, no certificates on the server, staging behind Access |
| Oct 2026 | ASP.NET Core Identity for MVP 0; OIDC provider later | Smallest working auth; standards-based upgrade path |
| Oct 2026 | Payments only in Stripe test mode | Learning value without legal and tax obligations |
| Oct 2026 | Proposed: OVHcloud VPS 1 for tests | Price, EU provider with a Polish location; Hetzner's cheap line not orderable |
| Oct 2026 | Umbrella domain `damiankowalski.pl`: registrar OVHcloud, DNS on Cloudflare (Free) | Neutral personal name that fits any product; `.pl` natural for Polish users with a moderate renewal at OVHcloud (58.99 PLN net per year); one account fewer (OVHcloud is also the VPS provider); Cloudflare Registrar does not sell `.pl` |
| Oct 2026 | DNS zone holds only `TXT v=spf1 -all` until stage 4 | The domain sends no e-mail; makes spoofing of the personal-name domain harder |
| Oct 2026 | DNSSEC on: Cloudflare signs the zone, DS set at the registry via OVHcloud | Integrity of DNS answers, incl. future mail records and certificate checks; free, keys managed by Cloudflare. Rule: remove the DS first before disabling DNSSEC or changing the DNS provider (`SAAS_INFRA.md` §4.3) |
| Oct 2026 | Cloudflare account: Google sign-in only, no Cloudflare password or own 2FA (accepted risk) | Setting a password via "forgot password" did not work; the Google account has 2FA. A Cloudflare password is needed for API tokens; MVP 0 should not need one (§10) |
| Oct 2026 | Cinema City terms (R2): personal and learning use within the guardrails; stage 5 testers invite-only and free; no public launch or payments without written consent from Cinema City; no Cinema City / IMAX logos, state independence | E-services terms (current text in force since Oct 2023): no explicit ban on automated reads; forbid reproducing or distributing site content and data without consent; links only to the home page and without benefit; users are natural persons; access can be withdrawn at any time |
| Oct 2026 | Likely audience: the owner only. Plans, trial and Stripe test-mode payments stay on the roadmap as self-tests | Learning value even without outside users |
| Oct 2026 | Infrastructure as built documented in `SAAS_INFRA.md` (state, work log, runbooks, glossary) | This file stays plan and decisions; the infrastructure log grows with every stage |
| Nov 2026 | VPS ordered: OVHcloud VPS-1 in Warsaw, monthly without commitment | As proposed in §8.1; the R1 test runs from a Polish datacenter IP, data stays in Poland (R3). VPS-1 in Canada (first offered) rejected: R1 not representative, against EU hosting, the location cannot change later |
| Nov 2026 | Ubuntu 26.04 LTS instead of 24.04 | LTS with standard support until 2031; officially supported by Docker; the Probe is self-contained, so no .NET is needed on the server |
| Nov 2026 | SSH: one ed25519 key with a passphrase (backup of the key file in the password manager); key-only login, no root login, port 22 | Bots cannot guess a key; another port would be cosmetic |
| Nov 2026 | Keep the image's `ubuntu` user (passwordless sudo) instead of an own user | It already has the key and sudo; with key-only login a user name protects nothing; moving to a new user only adds lock-out risk. A limited `deploy` user comes in stage 4. Passwordless sudo is an accepted risk (`SAAS_INFRA.md` §1.2) |
| Nov 2026 | Server time zone stays UTC | Server standard, no daylight-saving jumps in logs; the app converts to Europe/Warsaw itself (KB §4) |
| Nov 2026 | `ufw`: incoming SSH only, outgoing open; containers publish no ports | The tunnel and the polling are outbound; ports published by Docker bypass `ufw` |
| Nov 2026 | Automatic security updates with an automatic reboot at 03:30 UTC when needed | Kernel fixes take effect only after a reboot; a test server can reboot at night |
| Nov 2026 | Server IP addresses and host name stay out of the repository | Public repository; with the tunnel the origin stays unknown, so Cloudflare cannot be bypassed |
| Nov 2026 | Ansible playbook at the start of stage 4, in this repository (`infra/ansible/`), real inventory outside git | Most of the configuration comes in stage 4; until then the runbooks in `SAAS_INFRA.md` §4 rebuild the server by hand (about 30 minutes) |
| Nov 2026 | No fail2ban for now | With key-only SSH there is nothing to guess; it mainly reduces log noise. Revisit when services with logins are exposed (§11) |
| Nov 2026 | A game server for another project (e.g. swapDuel) goes on a separate VPS | It needs open UDP ports and anti-DDoS; an attack on it must not take this server down (§4.6) |
| Nov 2026 | Direction confirmed: private tool for the owner and invited friends at `cinemawatch.damiankowalski.pl`, everything behind the login, same features as the desktop (wizard and hall map in MVP 1), profiles in PostgreSQL per user, manual and scheduled checks, e-mail with the booking link; no commercial use | Matches §1 and the R2 decision; built in stages (MVP 0 imports desktop profiles) |
| Nov 2026 | MVP 0 refinements: invitation-only accounts; "check now" with a rate limit; the profile's own interval with a server minimum (about 10 min) instead of a fixed 15; "send a test e-mail" | Closed group (R2); same behaviour as the desktop; delivery can be checked without waiting for free seats |
| Nov 2026 | Booking links in e-mails stay as in the desktop toasts (deep links to the ticketing page) | The terms allow links to the home page only; in a closed, free group the practical risk is low; a public launch would need Cinema City's consent anyway (R2) |
| Nov 2026 | Probe: every 10 min + up to 2 min random delay; one CSV row per request; stop the run at the first 403 / 429 / Cloudflare challenge and keep the response; "would notify" log instead of notifications; repertoire once an hour per watched cinema | Slightly stricter than the MVP 0 interval within KB §3.6; data for the gate; no retry storms; checks the notification logic and the second host (`www.cinema-city.pl`, MVP 1) in the same run |
| Nov 2026 | Probe User-Agent `Mozilla/5.0 (X11; Linux x86_64) CinemaWatch-Probe/<version> (+<repository URL>)` | Honest platform and name with a way to find the project (KB §3.1); the desktop UA would claim Windows |
| Nov 2026 | Probe as a `systemd` service with `DynamicUser` and a timer, not as `ubuntu` | No account to maintain; the process cannot use sudo or touch the system - `ubuntu` has passwordless sudo |
| Nov 2026 | Probe built without ICU (invariant globalization); "now" from `PolishTime` (Europe/Warsaw) | Nothing to install on the server; `Localizer` needs no ICU then; the server clock is UTC (KB §4) |
| Nov 2026 | Control group for R1: the same profiles in the desktop app at home during the test | Separates "the datacenter IP is blocked" from "the API changed" |
| Nov 2026 | R1 gate brought forward: provisionally green after the first runs on 2 Nov; the probe keeps running during stage 3 and the full check with at least 5 days of data moves to the start of stage 4 | Stage 3 runs on the development PC and does not need the server; accounts, profiles and e-mail of MVP 0 are needed even with the residential-poller fallback (§11), so little work is at risk |
| Nov 2026 | Probe 0.1.0 stays unchanged while it measures; the empty `bytes` column (compressed responses) is a known issue | Changing the instrument in the middle of the measurement is worse than one missing column; status, `cf_mitigated`, content type and duration decide R1 |
| Nov 2026 | CI: actions on Node 24 (`checkout@v7`, `setup-dotnet@v6`, also in `release.yml`); the Linux job pinned to `ubuntu-26.04`; `*.service` / `*.timer` always with LF line ends | GitHub retires Node 20 for actions; `ubuntu-latest` moves on its own schedule, the pinned label matches the server; a CR from a Windows checkout would break the systemd units |
| Nov 2026 | Stage 3 in four increments (skeleton, profiles, poller, operator view), each its own branch and pull request | Small reviewable steps; `main` holds unfinished SaaS code but nothing is deployed or tagged |
| Nov 2026 | Front end: Blazor Web App with static server-side rendering, no JavaScript; interactivity only in MVP 1 (hall map) | Plain HTML forms cover MVP 0; C# and the Core texts are shared; no WebSocket circuit to keep alive |
| Nov 2026 | Development database: PostgreSQL 18 from the EDB zip archive (`C:\DEV\CINEMAWATCH\pgsql`, cluster `pgdata`), started by hand; role `cinemawatch` with `CREATEDB` | No installer, no Windows service, undo = delete the folders; the same major version as the stage 4 container (19 was still a release candidate); Docker Desktop would need WSL2 |
| Nov 2026 | One process in MVP 0: the web app hosts the background services; their logic lives in the library `CinemaWatch.Server` | One container in stage 4; a separate worker later is only a new host; "check now" goes through the database, so it survives the split |
| Nov 2026 | E-mail over SMTP (MailKit); smtp4dev as the test inbox on the PC (local tool, in memory, localhost only); provider chosen in stage 4 | Every candidate provider offers SMTP, so the provider is configuration; nothing installed globally |
| Nov 2026 | During development the poller uses a fake Cinema City client with captured responses; the real API only on demand | The home IP already carries the R1 control group; fixtures produce a "freed seat" on demand |
| Nov 2026 | `Localizer.Use` (AsyncLocal) in Core: language per web request and per e-mail next to the process-wide language | A server serves people in different languages at once; the desktop is unchanged (tested) |
| Nov 2026 | Accounts: Identity without roles, owner = `Saas:OwnerEmail` (user secrets / environment); invitation and reset use the same one-time link (24 h) and page; "Forgot your password?" re-sends an invitation to a waiting account; links built from `Saas:BaseUrl` | Smallest model for invitation-only accounts; an expired invitation needs no owner; no host-header injection in e-mail links |
| Nov 2026 | Passwords: at least 12 characters, no character rules; 5 failed sign-ins lock the account for 15 minutes | Length beats composition rules, passwords come from a password manager; slows down guessing |
| Nov 2026 | Database names in snake_case (`users`, `user_tokens`); data-protection keys in the database | No quoting in psql; sign-in cookies and e-mail links survive restarts and redeployments |
| Nov 2026 | Development over `http://localhost:5180`, no development certificate | Nothing to install or trust on the PC; HTTPS comes from Cloudflare in stage 4 |
| Nov 2026 | Profile identity in the SaaS = the profile's `name` within an account: importing a profile with the same name replaces it (id and enabled state stay; later its notification state and history) | Same as the desktop (re-adding overwrites the scheduled task) and the Android concept ("re-import replaces"); no `profileId` needed yet |
| Nov 2026 | Profiles stored normalised: read into `WatchProfile` and written as the desktop saves it (`ProfileStore.Serialize`); a download is that JSON with the desktop's file name | JSONB keeps neither key order nor formatting anyway; the download opens in the desktop app; unknown fields of a newer desktop are dropped, exactly as when desktop 1.4 opens and saves such a file |
| Nov 2026 | One limit: 5 profiles per account, counting enabled, disabled and ended ones; a new profile over the limit is refused ("delete one"), replacing an existing one always works; count and insert under a row lock on the account | Bounds the disk per account (5 × 256 KB at worst); simpler than separate "stored" and "active" limits; two browser tabs cannot both take the last place |
| Nov 2026 | The owner sets an account's own profile limit (1-50, empty = the default) on the users page: the first entitlement; roles stay as they are (owner by e-mail, everyone else a user) | A paid plan would later set the same value; the ceiling stops typos; lowering a limit deletes nothing, it only blocks new profiles |
| Nov 2026 | Uploaded profiles are checked more strictly than the desktop's `Load`: at most 10 files of 256 KB per import (2.6 MB per request, larger requests refused with 400); identifiers letters and digits only (they go into request URLs); seat keys `a_b_c`, 1-500 per screening; booking links https on `cinema-city.pl` or a subdomain (they go into e-mails); texts at most 200 characters without control characters; times without an offset; at least one future screening; all problems of a file reported together | The file comes from a browser, not from the user's own disk; nothing from it can reach a URL, an e-mail header or a link unchecked |
| Nov 2026 | The import is a Blazor form on the profile page (static SSR binds uploaded files); enable / disable / delete are form endpoints with a redirect; someone else's profile id answers 404 | The page can show the full result of every file; a successful import redirects, so a reload does not post the files again |
| Nov 2026 | Page state that must survive a reload lives in the address: `?profile=<id>` opens a profile (after enable / disable), `&confirm=delete` adds the deletion question with "Yes, delete" and "Keep it" | No JavaScript (decision above): an open `<details>` exists only in the browser and cannot be closed by a button; a reload keeps the question; someone else's id opens nothing |
| Nov 2026 | Light / dark theme follows the system (`prefers-color-scheme`), no switch in the web app | Same as the desktop app; nothing to store; can be added later as a per-device cookie |
| Nov 2026 | Poller is global: one queue of unique screenings for all users; a block on the server's IP stops checks for everybody | The block is on the IP, not on an account; profiles decide only which screenings are watched and how often |
| Nov 2026 | Each check asks for the screening details and the free seats (2 requests), as the R1 probe did; reusing the details is a switch, off | R1 measured this pair; whether `seats-status` alone passes from a fresh session is unknown. Halving the requests matters at scale, not for MVP 0 |
| Nov 2026 | Pace: the two requests of a screening back to back; between screenings 3-6 s at random in the background, 1-2 s for "check now"; global budget 120 requests an hour for scheduled and manual checks, refilled steadily; when used up, due screenings wait in order | Gentler than the probe's bursts (12-14 requests in 2.5 s, green); a pause before every request made a "check now" of 5 screenings take about 40 s against a few seconds on the desktop, now about 10 s; the budget, not the pause, caps the volume; waiting in order stretches everybody's interval instead of skipping some |
| Nov 2026 | Server minimum interval stays 10 minutes; it cannot be configured below 5 | 10 minutes is what R1 measured; a freed IMAX seat can be gone within minutes, 15 would delay notifications by 2-3 minutes on average |
| Nov 2026 | Failed check (HTTP 5xx, another 4xx, timeout, network error, unreadable answer): notification state unchanged, no retry, next attempt at the normal time | R1 data: one HTTP 500 in 1,144 requests (3 Nov 2026); retries would only add load to a struggling server |
| Nov 2026 | Block = HTTP 403 / 429, a response marked `cf-mitigated`, or HTML instead of JSON from the API: stop the cycle, drop pending "check now" requests, pause 1 h doubling up to 24 h (a longer `Retry-After` wins, at most 7 days), the pause survives restarts; afterwards the blocked screening is tried first, alone | Cloudflare announces no end of a block; a single request after a growing pause is the cheapest way to find out; HTML on an API endpoint means something stands in the way. The owner's first test showed a stale "blocked" row after the pause and a "checking" button during it: the blocked screening goes first, and the pause, not a pending check, is what the page shows |
| Nov 2026 | Alerts: e-mail to the owner (`Saas:OwnerEmail`) at the start and the end of a block; users see a banner, no e-mails to users about pauses | The owner can act; mass e-mails to friends would be noise and hurt the sender's reputation |
| Nov 2026 | A dead process cannot report its own death: an external heartbeat ("dead man's switch") comes with the operator's panel (code) and stage 4 (service) | The only way to notice that the server, the app or the e-mail is down |
| Nov 2026 | Operator's panel in increment 4 grows: status of the components as a checklist, events, request statistics, poller settings in the database with fixed ranges and a pause switch; increment 3 already records the data (`check_log`, `service_events`, `poller_state`) | The owner wanted one place to see the state of the services; settings without SSH; increment 3 stays reviewable |
| Nov 2026 | "Check now" without a cooldown: greyed out only while the profile's check runs or checks are paused; Cinema City is asked only about screenings checked more than a minute ago, fresher ones answer at once from the stored result; new seats from it are e-mailed like any check (first built with a 2-minute cooldown and 5 minutes, changed after the owner's test) | Waiting for the button was unintuitive; the pause between requests (3-6 s, unchanged) and the global budget already cap what reaches Cinema City however often it is pressed; one shared notification state, so a seat seen on the page is never left out of the e-mails |
| Nov 2026 | The page refreshes itself with `<meta http-equiv="refresh">` every 3 s while "check now" runs (at most 5 minutes), when a pause ends and every 10 s until the first request after it got through; the target is the page's address with a new `refresh=` value each time; results are saved screening by screening, so the rows fill in one by one | Keeps the no-JavaScript decision; a check of 5 screenings takes about half a minute at 3-6 s between requests, so progress matters more than speed. A refresh to the same address does nothing when it ends with `#profile-…` (the browser only jumps to the anchor) - found in the owner's test |
| Nov 2026 | The profile header is a link that opens or closes the profile; the open profiles live in the address (`?profile=` in focus, `?open=` others), forms carry them and the redirects restore them | An open `<details>` exists only in the browser, so every self-refresh closed the profiles the owner had opened; without JavaScript the address is the only place that survives a reload |
| Nov 2026 | With a local mail server (`Mail:Host` = localhost) the account page and the test e-mail's message say the e-mail went to the local test inbox, not to the real mailbox | In the owner's first test the message "check your inbox" suggested a real delivery to Gmail |
| Nov 2026 | Notifications: at most one e-mail per profile per cycle, one line per screening with its own booking link and a link to the profile; state saved only after the e-mail went out; a refused e-mail is recorded in the history and notified again at the next check | Same rule as the desktop (KB §4); e-mails can carry several links, unlike a toast |
| Nov 2026 | `watched_screenings` is derived from the profiles at every cycle (no hooks in the import, enable, disable or delete); all database times UTC | Nothing can get out of step; at this scale reading all profiles every 30 s costs nothing |
| Nov 2026 | Development fake of Cinema City: the real client and pipeline on captured responses (Sadyba hall) steered by files (`free-<id>.txt`, `block.txt`, `error500*.txt`); refused outside the Development environment; the tests use the same fake in a temporary folder | The whole pipeline incl. block detection is exercised; seats can be freed and blocks simulated by hand; the fake can never answer on the real server |
| Nov 2026 | Retention: request log 30 days, notification history and events 90 days, unused layouts 30 days; cleanup once a day by the poller | The log and the history, not the profiles, grow the disk |
| Nov 2026 | Test e-mail on the account page: a sample notification to the own address, at most every 5 minutes, no Cinema City request | Checks delivery and spam placement without waiting for a freed seat |
| Nov 2026 | Operator's panel at `/admin`, open to the owner only by the same rule as the users page (the signed-in account's e-mail equals `Saas:OwnerEmail`, checked on the server for the page and every form); all owner pages and forms under `/admin`; in stage 4 Cloudflare Access on `/admin*` (owner's Google account with 2FA) as a second gate; no own 2FA in the app for now | The e-mail cannot be changed in the app, is unique and accounts exist only by invitation, so the rule is safe here; the named policy can switch to roles later without touching the pages; Access gives a second factor without code |
| Nov 2026 | Poller settings in the database as overrides of the configuration (`poller_settings`, null = configuration); ranges fixed in code (`PollerTuning`, §4.3); a value equal to the configuration is not stored; changes apply from the next cycle and are events with old and new values; "restore" removes them all; infrastructure values (`Enabled`, `Source`, tick, retention) and profile limits stay in the configuration | Settings without SSH; the configuration stays the source of defaults (a later change still applies); a range is a code decision, so a mistyped value cannot overload Cinema City; a separate worker would see the same settings |
| Nov 2026 | The configuration may lie outside the panel's ranges (Development: 2-minute pause after a block): the panel shows such a value and keeps it, but cannot set one | Development and tests need short pauses; the panel's ranges are for the real service |
| Nov 2026 | The owner's pause: until resumed, survives restarts, from the next cycle (a running cycle finishes), drops pending "check now", users see a notice without self-refresh, nobody is e-mailed; no button to end a block's pause early | One switch for "stop everything now"; ending a block's pause by hand would bypass the growing pause that protects against retry storms (KB §3.6) |
| Nov 2026 | Heartbeat: GET to `Saas:Heartbeat:Url` after every finished cycle, at most every 5 minutes, 10 s timeout, outside the request budget; https only; the address is a secret (user secrets / environment), never logged; only its host shown in the panel; empty = off, also on the PC; the service (Healthchecks.io, free plan) in stage 4 | Without it a dead server, process or poller goes unnoticed - the block alerts come from the same process; a cycle that throws sends nothing, so a failing poller is caught too; free, a small class of code |
| Nov 2026 | `component_status` table for the mail server and the heartbeat (last success, last failure), written by a wrapper around the mail sender and by the heartbeat | In the database, not in memory: survives restarts and would work after a split into web and worker, like "check now" |
| Nov 2026 | E-mail addresses are cut out of mail error texts kept for the operator (events, `component_status`) | SMTP replies often quote the recipient; events are kept 90 days and must hold no personal data |
| Nov 2026 | The panel does not reload itself; "Odśwież" reloads it; the database section counts rows exactly | A reload would wipe the settings form; PostgreSQL's statistics lag behind and the tables are small |
| Nov 2026 | Privacy text reviewed against what is stored (owner's view of accounts, request log and events without personal data, heartbeat without user data, retention); stays a draft until stage 4 names the e-mail provider | The notice must describe the real service before anyone else uses it |
| Nov 2026 | R1 gate closed early: green on 5 Nov 2026 with 3.1 days instead of "at least 5 days" | 4,997 requests, no block or challenge, 5xx 0.04% and also seen from home; two more days add little - the probe never measured the SaaS load anyway (§7 stage 2). The probe keeps running until the reinstall, and the poller's `check_log` and its block handling (§4.3) keep measuring on staging |
| Nov 2026 | The R1 control group covered one of the two profiles: only the Diuna profile (5 of 6 screenings) ran in the home Task Scheduler, and only while the PC was on (about 23 h of the 75 h) | Found in the final check; enough for the question "blocked or not", since the control group only had to show that Cinema City answers from home at the same time |
| Nov 2026 | Database migrations are applied by the app at start-up when `Saas:MigrateDatabaseOnStart` is on (the container); off everywhere else, where missing migrations still refuse the start; a `pg_dump` before every deployment | One instance, so no race; an EF Core migration bundle would be a second artefact to build and run |
| Nov 2026 | Web image: build on `sdk:10.0-resolute`, run on `aspnet:10.0-resolute-chiseled-extra` (Ubuntu 26.04 like the server: no shell, non-root `app`, ICU and tzdata), read-only file system with a `/tmp` in memory; GHCR package public; deployments name a version, never `latest` | Smaller attack surface; the repository is public anyway, so a public image needs no token on the server; a named version makes going back exact |
| Nov 2026 | The app refuses to start without tzdata (Europe/Warsaw) or ICU (Polish day names) | A wrong image would otherwise fail at the first check or show dates in the wrong language; the container test in CI catches it before deployment |
| Nov 2026 | Behind the tunnel: `Saas:TrustForwardedHeaders` trusts `X-Forwarded-Proto` / `-For` from any sender in the container network; an https `Saas:BaseUrl` makes the sign-in cookies Secure always; the form (antiforgery) cookie follows the request | Only `cloudflared` can reach the app (no published ports). Forcing Secure on the antiforgery cookie makes ASP.NET Core refuse every form on a non-HTTPS request (found in the tests): a missing header would break all pages instead of dropping one flag |
| Nov 2026 | `GET /healthz`: anonymous, "ok" or 503 (database), nothing else | The container test and the deployment script need a check without a sign-in |
| Nov 2026 | No Docker on the development PC: the image is built and started only in CI (job `container`: postgres + web from `infra/compose/compose.yaml`, throwaway `.env`, no tunnel, no e-mail, poller off) | Docker Desktop needs WSL2 (a system change); CI tests the very compose file the server uses |
| Nov 2026 | Images published by `web-image.yml` on tags `web-v*` (betas allowed, tag must match the project version), as `X.Y.Z` and `sha-<commit>`; no GitHub release for SaaS versions | Betas can be deployed to staging; the desktop's `release.yml` (`v*`) never matches |
| Nov 2026 | Pinned images: `postgres:18-trixie` (major only; minor updates with a pull), `cloudflare/cloudflared:2026.10.3` (the newest release at least two weeks old on 5 Nov) | Data on disk belong to the major version; a fresh release can carry a regression or worse |
| Nov 2026 | Ansible runs on the server itself (local connection, repository cloned there), not from WSL2 or GitHub Actions | No system change on the PC and no SSH key with sudo in GitHub Secrets; the same playbook can later run remotely with another inventory |
| Nov 2026 | Docker from Docker's own repository, added to `unattended-upgrades`; container log limits in the compose file (3 × 10 MB) | Docker's supported route for 26.04; without the origin its updates would not install by themselves; default logs grow without limit on a 38 GB disk |
| Nov 2026 | Deployment by hand first (one script on the server); automation later and only with a key restricted to that script | A user in the `docker` group is root in practice, so "limited rights" means a forced command, not a group |
| Nov 2026 | E-mail from a subdomain used only for mail; the apex keeps `v=spf1 -all`; shortlist Brevo and Resend | A name with the tunnel's CNAME (`cinemawatch.…`) cannot carry other records; mail reputation stays apart from other products |
| Nov 2026 | Cloudflare Access login by one-time PIN e-mailed to the owner or tester (supersedes "owner's Google account" for `/admin*`) | No OAuth client in Google Cloud to maintain; the Gmail inbox has 2FA anyway; Google as identity provider can be added later |
| Nov 2026 | Stage 4 runs staging only; the poller is on in exactly one environment on this server's IP | A second poller would double the traffic to Cinema City from the same address |
| Nov 2026 | E-mail provider: Resend (free plan: 3,000 a month, 100 a day, one domain; SMTP; region Ireland) | No logo in the e-mails and no manual review before sending (Brevo's free plan has both); a sending-only key limited to one domain is the narrowest secret on the server; 100 a day covers MVP 0. Cost: Resend keeps account data (recipients, logs) in the US whatever the region - an exception to R3, named in the privacy notice; switching provider is configuration only |
| Nov 2026 | Sender `CinemaWatch <cinemawatch@mail.damiankowalski.pl>`; the subdomain `mail.` serves all future products (the free plan has one domain); no mailbox, nothing received | One verified domain on the free plan; replies are not part of the product |
| Nov 2026 | DMARC on the apex: `p=none` until a real e-mail passed SPF, DKIM and DMARC, then `p=reject` (6 Nov 2026); no reports (no mailbox) | The apex and every subdomain cannot be spoofed; our mail passes aligned DKIM with `mail.damiankowalski.pl` |
| Nov 2026 | DNS records for providers are typed in Cloudflare by hand, never by a provider's "auto configure" | Auto configure would give the provider access to the whole zone, which carries everything else |
| Nov 2026 | Cloudflare Zero Trust Free with a payment card on file (required even for the free plan); team `damiankowalski` | The tunnel and Access live only in Zero Trust; nothing is charged without a paid plan or add-on; the team name serves future products too |
| Nov 2026 | One tunnel per environment (`staging-cinemawatch`), remotely managed in the dashboard; its route `staging-cinemawatch.damiankowalski.pl` → `http://web:8080` | A leaked token exposes one environment only; no configuration file on the server |
| Nov 2026 | Access: two applications - the whole host (owner and testers, session 1 week) and the path `admin` (owner only, 24 h); login by one-time PIN only, with Instant Auth | The more specific path wins and inherits nothing, so testers never reach `/admin`; a weekly PIN is enough because the app has its own sign-in |
| Nov 2026 | A tester is added to the Access policy before the app invites them (`SAAS_INFRA.md` §4.22) | Otherwise the invitation link stops at Access |
| Nov 2026 | Healthchecks.io check per environment: period 5 min, grace 10 min, e-mail to the owner | The app pings at most every 5 minutes; the nightly reboot (1-2 min) stays below the grace |
| Nov 2026 | Secrets from provider panels (Resend key, tunnel token, ping address) are copied only once, straight into `.env` on the server; never into the chat, the PC or a file in the repository; a temporary test key is deleted right after the test | Each one can be shown again or replaced in its panel; fewer copies, fewer leaks |
| Nov 2026 | MVP 1 (wizard and hall map with seat selection in the browser, profiles created on the site) confirmed as the next product step after the first SaaS test (stage 6) | The owner wants the site to create profiles, not only import them from the desktop app |
| Nov 2026 | Ansible as one playbook (`infra/ansible/site.yml`) with tagged parts and a `files/` folder, no roles | One server and a handful of tasks: a single file reads top to bottom; roles can follow if a second kind of server appears |
| Nov 2026 | Ansible from Ubuntu's own packages on the server (`ansible` 13.1, `ansible-core` 2.20, `python3-debian` for the repository module); CI checks with the same packages | Nothing installed from outside the distribution; CI and the server agree on versions. The GitHub runner brings its own newer Ansible (pipx) earlier on `PATH`, which mixed with Ubuntu's broke `ansible-lint`; the CI job puts `/usr/bin` first |
| Nov 2026 | The inventory (`localhost`, local connection) lives in git (supersedes "the real inventory stays out of git") | It holds no address; a remote inventory with the address would stay private |
| Nov 2026 | Docker's release key is checked against its published fingerprint before the repository is added | A wrong or swapped key stops the run instead of being trusted for root-level packages |
| Nov 2026 | `daemon.json`: default log limits (3 × 10 MB) for every container and `live-restore` | Covers containers started by hand too; an automatic Docker update no longer restarts the app |
| Nov 2026 | Swap file 2 GB with `vm.swappiness=10` | A safety net against out-of-memory kills, not extra memory; RAM stays preferred |
| Nov 2026 | The playbook refuses to switch password login off while the admin user has no key in `authorized_keys` | The one step that could lock the owner out is guarded in code, not only in the runbook |
| Nov 2026 | After a reinstall the `ubuntu` user gets a new password (password manager) for the KVM console | A key-only install leaves no usable console password; the console is the way back when SSH fails |
| Nov 2026 | The privacy notice names OVHcloud, Cloudflare (Access), Resend (USA) and Healthchecks.io and is no longer a draft (SaaS 0.5.1) | Everyone who signs in is told which services see their data before the first deployment |
| Nov 2026 | Deployment script `infra/compose/deploy.sh <version>`: the compose file comes from the tag `web-v<version>` (copied to `/opt/cinemawatch`), the version is written into `.env` | The compose file and the image always belong to the same version; a later `docker compose up -d` or a reboot keeps the deployed version |
| Nov 2026 | A `pg_dump` before every deployment into `/opt/cinemawatch/backups`, the newest 10 kept (off the server in 4.5) | A migration that breaks the database can be undone |
| Nov 2026 | No automatic rollback: on a failed `/healthz` or a stopped service the script prints the log and stops; rollback = the script with the previous version (after `pg_restore` if a migration was the problem) | An automatic rollback across a schema change can do more harm than a deliberate one |
| Nov 2026 | Git in the script runs as the clone's owner (`runuser`) | As root git refuses another user's clone ("dubious ownership") or leaves root-owned files that break the next `git pull` |
| Nov 2026 | The poller is on in staging from the first deployment; no request leaves before a profile is imported | Staging is the only environment on this IP; R1 is green |
| Nov 2026 | Secrets are pasted into `/opt/cinemawatch/.env` with `sudo nano` on the server; the database password is generated there (`openssl rand -hex 32`) and kept in the password manager | Nothing in the shell history, the chat or the PC; the database password is the one secret no panel can show again |
| Nov 2026 | `SAAS_OWNER_EMAIL` = the owner's Gmail, the same address as in the Access policies | The Access gate and the app's owner account are the same person |
| Nov 2026 | CI runs `shellcheck` (Ubuntu 26.04's 0.11) on `infra/compose/*.sh` | The deployment script runs as root on the server; static checks catch quoting and pipe mistakes early |
| Nov 2026 | The connection string in the compose file sets `GSS Encryption Mode=Disable` (SaaS 0.5.2); the container test fails on a `libgssapi` line | Npgsql 10 probes Kerberos encryption by default; the chiseled image has no Kerberos library, so every start printed an error line - harmless, but noise hides real errors |
| Nov 2026 | A secret seen in a screenshot or a pasted output counts as leaked: it is replaced (the first heartbeat check was recreated on 7 Nov 2026) | Same rule as for the repository and the chat; replacing is cheaper than judging who could have seen it |
| Nov 2026 | `cloudflared` follows the two-week rule like every pinned image: 2026.10.3 until 2026.10.7 is two weeks old (13 Nov 2026); the dashboard's "newer release" note is not a reason by itself | The newer releases' fixes concern the metrics server (not published) and HTTP/2 (we use QUIC); the version is changed in the compose file and deployed like the app |
| Nov 2026 | Backups go to Backblaze B2, region EU Central (free up to 10 GB) | Another provider than the server (an OVHcloud account or outage cannot take both), free at our size, data in the EU. OVHcloud Object Storage (same account), a copy pulled to the PC (only while it is on) and Cloudflare R2 (needs an API token, §10) compared and dropped |
| Nov 2026 | Backups are encrypted with `age` before they leave the server: only the public key is on the server, the private key only in the password manager | B2 sees ciphertext only; the database holds e-mail addresses and profiles (R3); losing the private key makes every backup unreadable, hence the password manager |
| Nov 2026 | The server's B2 key may only write into the backup bucket; old backups are removed by the bucket's lifecycle rule after 30 days | Whoever takes over the server still cannot delete the existing backups |
| Nov 2026 | Daily at 02:30 UTC by a systemd timer from the playbook (`Persistent`, up to 5 minutes random delay); the newest 7 encrypted copies also stay on the server; pre-deployment dumps of `deploy.sh` stay as they are | Before the 03:30 reboot window; a missed run is made up at boot; a local copy makes the common restore quick |
| Nov 2026 | A Healthchecks check `cinemawatch-backup` (cron `30 2 * * *`, grace 2 h); the script reports start, success or failure with the reason | A backup that silently stopped would only be noticed on the day it is needed |
| Nov 2026 | `.env` is not backed up | Secrets only; recreated with `SAAS_INFRA.md` §4.23 in about 10 minutes; the database password is in the password manager |
| Nov 2026 | `pg_dump` + `age` + `rclone` (Ubuntu packages) rather than `restic` | `restic` on B2 needs the right to delete (locks), against the write-only key; deduplication buys nothing for a few megabytes |
| Nov 2026 | A restore test (`restore-test.sh`): after the setup, every 3 months and after a schema change, with a temporary read-only B2 key deleted afterwards; it restores into a scratch database and compares every table | A backup that was never restored is only a hope; the live database is only read |
| Nov 2026 | `.gitignore` keeps the Visual Studio template but excludes `infra/backup/` from its `Backup*/` rule | On Windows Git ignores case, so the rule hid the backup scripts from `git add` (found by CI) |
| Nov 2026 | rclone runs with `--config ""` (configuration in memory, from environment variables) | No `rclone.conf` with a key on disk, and no notice about the missing file in every log |
| Nov 2026 | Access model **A** (stage 5.2): Cloudflare Access only on `/admin`; the rest of the site behind the app's own sign-in; Access for the whole host removed only after SaaS 0.6.0's hardening is deployed and checked | Granting access in two places (Access policy and invitation) caused the missing-PIN incident (`SAAS_INFRA.md` §3). B keeps two sign-ins and lets anyone take one of the 50 seats; C needs a Cloudflare API token (no password, §10) and a secret on the server that can open Access |
| Nov 2026 | Rule for everything public: **a visitor without an account can cause no cost and no damage** - no database rows (only the failed-sign-in counter of an existing account), no Cinema City requests, a bounded number of e-mails, no way into `/admin`, nothing that tells whether an address has an account | The sign-in page becomes public with model A; this is the test every public page and form must pass. Accepted rest: a stranger who knows an address can lock that account for 15 minutes; floods are Cloudflare's to absorb |
| Nov 2026 | No public "request an account" form, now or later: new accounts only by the owner's invitation by e-mail | A public form creates data and e-mails for strangers, needs Turnstile (third-party JavaScript) and moves towards a public service (R2); a closed group needs none of it |
| Nov 2026 | The owner deletes accounts in `/admin/users` (with all data, after a confirmation, never the owner's own); an active account's person gets a short e-mail, a withdrawn invitation none; the event in the panel names no e-mail address; sessions are re-checked every minute (was 30) | People should know their data is gone; events keep no personal data (90 days); a deleted account must not stay signed in for half an hour; one check per minute and visitor costs nothing at this size |
| Nov 2026 | Password help e-mails are limited per account and per day and sent in the background; sign-in and password help answer in the same time whether the account exists or not | Resend Free stops at 100 e-mails a day: unlimited password help e-mails could stop every seat notification for a day; the time of an answer must not reveal who has an account |
| Nov 2026 | `/healthz` answers only inside the server (requests through the tunnel get 404); `/admin` answers only in lower case | `deploy.sh` and the container test call it directly; outside it only costs a database query. ASP.NET ignores case in paths; other Cloudflare products match paths case-sensitively and Access is not documented either way: `/ADMIN` must not slip past the admin application |
| Nov 2026 | No exception for `cloudflared` 2026.10.7: it comes with SaaS 0.6.0, tagged on or after 13 Nov 2026 | Its fixes touch nothing we use (metrics server, libraries, HTTP/2 fallback); `cloudflared` sees every request decrypted and holds the tunnel token, the worst place for a bad release; waiting six days also brings the .NET patch of 10 Nov 2026 into the same image |
| Nov 2026 | The stage 5 test starts at once (7 Nov 2026), alongside 0.6.0 | 0.6.0 changes accounts and public pages, not the poller, so the measurements are not disturbed |
| Nov 2026 | Sign-in: unless it succeeds, the same message for an unknown address, a waiting, a locked or an existing account (it mentions the 15-minute pause); the lockout page removed; the answer padded to `Saas:SignInAnswerMilliseconds` (1 s) | The lockout page and the time Identity needs (no hash for an unknown address, none for a locked or waiting one) told who has an account |
| Nov 2026 | Password help through a bounded in-memory queue (100, new requests dropped when full) and limits in memory (1 per account per 15 min, 20 a day); no table | The page does no lookup, so its answer is the same and as fast for every address; one server, so memory is enough and a restart only resets the counters; no migration, so no restore test for 0.6.0 |
| Nov 2026 | A form posted without a valid antiforgery token gets a short plain-text 400 before anything reads it | Reading such a form threw, and the error page, run again for the same post, threw too: an unhandled 500 (found by the 0.6.0 tests; affected every form) |
| Nov 2026 | The switch to access model A is **postponed** (owner's call, 8 Nov 2026): Access keeps guarding the whole site; a tester is still added in the Access policy and invited in the app (`SAAS_INFRA.md` §4.22); the hardening of 0.6.0 stays | Too much new at once (rate limiting rules, Zero Trust applications) next to the test; the current state is safe, only less convenient. Runbook `SAAS_INFRA.md` §4.28 is kept for later (§11) |
| Nov 2026 | The privacy notice names Backblaze B2 (encrypted backups, 31 days) and deletion by the owner; the Access gate is described for the owner's pages, and for the whole site only while testing | The backups of stage 4.5 were missing from the notice; model A changes who meets the gate |
| Nov 2026 | MVP 1 (stage 6) as close to the desktop app as possible: the same four clickable steps, the same date ranges (31 days / 14 for all cities), editing of every profile, saving through the import's validation | One product in two places; a profile made on the site must behave like an imported one and open in the desktop app |
| Nov 2026 | Wizard data: a cache in memory shared by all accounts (repertoire 30 min near / 3 h later, details 1 day, free seats from the poller's result up to 10 min), a wizard budget of its own (proposed 120 an hour, 90 saved up) next to the poller's, one loading and 90 cache misses an hour per account, background loading with progress | The largest desktop search (84 requests) must fit without waiting, without slowing the poller; the repertoire and layouts are the same for everybody; Cloudflare ends a proxied request after 100 s. Numbers confirmed after the stage 5 test |
| Nov 2026 | Static pages plus a small own script for the hall map (HTML checkboxes drawn as circles), not SVG and not interactive Blazor; `CinemaWatch.ViewModels` not reused on the site | Works without JavaScript and with a keyboard; no SignalR circuit that a deployment or the nightly reboot would cut; the view models are WPF-shaped, the logic lives in Core |
| Nov 2026 | Wizard state in the form, not in the database | No migration and no restore test; the server validates everything when saving anyway |
| Nov 2026 | Multi-select on the hall map for the desktop app (1.5.0) and the site together: painting (press on a seat and drag), a rectangle from the background with the row-label rule, no modifier keys, wheelchair spaces only by a single click; the rules once in Core, mirrored by the script, one shared case file tested in C# and in JavaScript | Fewer clicks for whole blocks of seats; the same behaviour in both clients, guarded by CI instead of by memory; cheaper to build into the new web map than to add later |
| Nov 2026 | 6.4.2 stays on `feature/saas-wizard` until the `web-v0.6.0` tag (13 Nov); then squash-merged without a tag of its own (like the stage 3 increments); the first `web-v0.7.0-beta.1` comes with the pages | The 0.6.0 image must not carry the 0.7.0 migration or code; a beta without pages has nothing to test in the browser but the panel |
| Nov 2026 | Wizard and poller share one block state: a block the wizard runs into pauses the poller too (the same doubling pause, event and owner's alert), and the first request that gets through afterwards - the wizard's or the poller's - ends it, recorded once | One server address, one block; Cloudflare does not care which part of the app asked |
| Nov 2026 | Wizard settings in the operator's panel, stored in `poller_settings`: its budget (120 an hour, range 10-300), what can be saved up (90, 10-300), one account's limit (90 cache misses an hour, 10-300), the pause between its requests (1 s, 1-10); the cache times only in the configuration | The numbers are provisional until the stage 5 data (§10) and must be changeable without a deployment; the cache times are a code-level choice |
| Nov 2026 | No account in `check_log`: wizard rows carry only the source and the loading (`wizard-xxxxxxxx`); each account's limit is counted in memory only | No new personal data, the privacy notice stays as it is; the limit only needs the last hour |
| Nov 2026 | The account limit applies to the owner too (no exception); the panel can raise it for everybody | One rule, one code path; the owner changes the number, not the rule |
| Nov 2026 | A wizard loading reserves its estimated requests from the wizard's budget and the account's limit at the start and gives back the rest at the end; a failed item (HTTP 5xx, timeout) is reported and the loading goes on; a block, the owner's pause or a used-up budget during a loading stops it, keeping the items done; loadings and the cache live in memory (a restart forgets them) | A loading that started also finishes, whatever others do; the same partial results as the desktop app; nothing to migrate or back up |
| Nov 2026 | 6.4.3 on the same branch as 6.4.2 (`feature/saas-wizard`); both squash-merged together, without a tag of their own | One review of the wizard's data and its first pages; the first beta comes with the pages anyway (6.4.6) |
| Nov 2026 | The wizard's pages post one form to `/wizard/go`, which answers with a redirect; the state (`city`, `from`, `to`, `film`, `s`, `max`) travels in hidden fields and in the address of the page it redirects to; a loading's page is `/wizard/loading/<id>` and reloads itself every 2 s, then opens step 2 | A reload never posts again (as on the profile page); the progress page needs a GET that keeps the state; the server checks the state at every step |
| Nov 2026 | Step 1 has an optional "To" field (empty = one day) instead of the desktop's range check box; step 2 changes the film with a "Show screenings" button; the filter stays IMAX without dubbing; Enter in a field presses *Next* (the step bar is last in the form, drawn first) | No JavaScript on these pages; the same choices as the desktop app |
| Nov 2026 | Step 2 shows only what the shared cache holds and never loads by itself: missing or expired days (a restart, a long pause) are named, with a "Load again" button; *Next* from step 1 skips the loading when the cache holds every day | Nothing reaches Cinema City without a click; a reload of step 2 costs nothing |
| Nov 2026 | The screening texts (day header, languages, availability) moved from `CinemaWatch.ViewModels` to `CinemaWatch.Core` (`ScreeningText`); the desktop's `Formatting` calls them | The site does not use the view models (§9, 8 Nov), but both clients must show the same texts |
| Nov 2026 | Step 3's selection travels as one bit per seat of the layout, Base64Url (`SeatCode`, Sadyba's 385 seats = 66 characters a screening), per screening in `m`; a code of another length reads as nothing selected | The seat keys of a whole hall are about 3 KB a screening - too long for the address the answers redirect to; the server checks everything when saving |
| Nov 2026 | Step 3 shows one hall map at a time (tabs as form buttons, as in the desktop app); a row number is a form button without JavaScript; occupancy older than 10 minutes is not shown, "Refresh the occupancy" loads only the free seats | The same steps as the desktop; nothing reaches Cinema City without a click |
| Nov 2026 | The hall map's geometry moved from `HallMapViewModel` to `CinemaWatch.Core` (`HallLayout`); the desktop map and the site use it | Both maps must look the same; the desktop's tests guard it |
| Nov 2026 | Node.js 26 LTS (zip, `C:\DEV\CINEMAWATCH\node`, outside PATH) on the owner's PC for `seatmap.js`'s tests; CI runs them on its Ubuntu runner | Quick feedback for the script that mirrors the Core rules, without waiting for CI; remove = delete the folder |
| Nov 2026 | `seatmap.js` is loaded by every page (`App.razor`, deferred, fingerprinted) and acts only where a map is; it keeps the form's check boxes as the truth (a gesture sets them), so the form posts what the page shows | One small file, cached once; no second source of state; without the script nothing is lost |
| Nov 2026 | The sign-in answer's padding checks the time again after waiting (a Windows timer can wake up a fraction of a millisecond early) | "Never faster than the set time" holds exactly; the test was flaky (found in 6.4.4) |
| Nov 2026 | A profile saved from the wizard goes through the same `ProfileImport.Check` and the same limit and row lock as an uploaded file; it is built like the desktop's `BuildProfile` (default name, main cinema, sorted seat keys, screenings without seats skipped), the interval from the desktop's 5/10/15/30/60 minutes, none below the site's minimum | One set of checks for every way into the database; a profile made on the site opens in the desktop app (tested with `ProfileStore.Load`) |
| Nov 2026 | A new profile with the name of an existing one is refused ("Masz już profil o nazwie …"); an edit may rename a profile to a free name. The file import keeps replacing by name | In the wizard it is easy to overwrite another profile by accident; the import's replacing is how an updated file from the desktop comes in |
| Nov 2026 | Editing keeps the profile's id and enabled state; its notification state stays for the screenings still in it, trimmed to the seats still watched; removed screenings lose theirs | No second e-mail about a seat already reported; a seat added back later is reported when it frees up |
| Nov 2026 | *Edit* replays the stored profile as the desktop app does: started screenings drop out (one line says how many), the dates start today, the wizard opens on step 4. The seats come from the stored profile once the hall maps are known (`seed` in the state; missing maps load first, then `/wizard/seed` fills them in) | The edit costs no request when the poller already holds the maps; the seats cannot ride in the address before their layout is known |
| Nov 2026 | Step 4 takes a screening's data (time, hall, booking link) from the cached repertoire or, when editing, from the stored profile; when neither has it, saving asks to load the screenings again | No request at saving; the booking link that goes into e-mails comes from Cinema City, never from the form |
| 12 Nov 2026 | SaaS 0.7.0-beta.1 (the wizard) goes to staging right after `web-v0.6.0`, during the test 5.6 (not after 21 Nov); the beta lasts two days - the owner checks on the first, the testers use it on the second - then the stable `web-v0.7.0` | The request log tells the wizard's requests from the poller's (`check_log.source`), so the test's picture stays readable; a short beta because the pages were checked locally step by step |
| 12 Nov 2026 | The wizard's budget starts at 60 requests an hour on staging (panel setting, default 120), raised when the log is calm | Together with the poller's 120 the server's traffic to Cinema City grows slowly; changed and undone in the panel without a deployment |
| 12 Nov 2026 | The project files keep `<Version>0.7.0</Version>` during the beta; the tag `web-v0.7.0-beta.1` adds the suffix (`web-image.yml` compares the part before the dash) | As with 0.6.0-beta.1; nothing to change between the beta and the stable tag |
| Nov 2026 | Desktop 1.5.0 merged to `main` on 8 Nov 2026, before `web-v0.6.0`; the stable 0.6.0 image (tag on or after 13 Nov) is built from a `main` that already holds it | Only `CinemaWatch.Core` gains a class the server does not use; Web and Server keep version 0.6.0; CI on the merge result (database tests, container smoke test) was green |
| Nov 2026 | The server's configuration (`infra/ansible`) and its documentation (domain, DNS, the VPS, runbooks, glossary) move to the private repository `damiankowalski/VPS-1` (stage 7b, 11-12 Nov 2026; decision F-017 of the Finanse project); `SAAS_INFRA.md` keeps CinemaWatch's own parts and points to VPS-1 for the rest | The server is shared with a second application (Finanse): one source of truth for it, outside either application; each application keeps its image, compose file, deploy and backup scripts. The move changed nothing on the server (second Ansible run `changed=0`) |
| 13 Nov 2026 | Faster to the final site: no separate stable `web-v0.6.0` (`cloudflared` 2026.10.7 goes into 0.7.0); the 0.7.0 beta is checked by the owner on the day it is deployed and the stable tag follows without tester days; the stage 5 test no longer gates anything; errors are fixed on the live site | The owner waited only for the `cloudflared` two-week rule (met on 13 Nov); a hobby project for the owner and a few friends, so a short way back (`deploy.sh` with the previous version and the dump) is enough |
| 13 Nov 2026 | The final address `cinemawatch.damiankowalski.pl` is the staging site moved, not a new instance (stage 7): a second route of the same tunnel, the Access applications extended to the new host, `SAAS_BASE_URL` changed; the old host goes the day after the move (14 Nov 2026: not after a week as first planned). No staging environment after that | One instance fits VPS-1 and the backups as they are; the accounts and profiles stay; checks of new versions run locally with the fake and as a beta on the live site |
| 14 Nov 2026 | The old address `staging-cinemawatch.damiankowalski.pl` is removed the day after the move, not after a week; no use is kept for it | The links in the app's e-mails expire within 24 hours and the notification e-mails link to Cinema City, so no old link needs it; a staging environment, if ever needed again, is a new route of the same runbook |
| 15 Nov 2026 | The operator's panel becomes a dashboard with tabs, each its own page under a tab bar fixed at the top (stage 8) | The one long page meant scrolling back up for every section; separate addresses keep a reload on its tab and need no JavaScript |
| 15 Nov 2026 | Usage is recorded per account and hour in `account_usage` (wizard, "Check now", notifications), 90 days, deleted with the account; the privacy notice names it. This replaces the earlier rule "no account in the wizard's records" for usage counts only - `check_log` still names no account | The owner wants to see how each account uses its limits over time; counters per hour are enough for that and hold no request details |
| 15 Nov 2026 | No staging environment for now: the old staging address was the live site itself (stage 7), and a separate stack on the VPS is not built; new versions are checked locally (the fake, the test database) and as a beta on the live site | Owner's call; a separate staging stack (own database, the fake, a test inbox) stays possible later at no cost but about 250 MiB of memory |
| 14 Nov 2026 | License changed from MIT to **PolyForm Noncommercial 1.0.0** (`LICENSE` with a `Required Notice`); commercial use needs the owner's written permission. Versions published before (desktop up to `v1.5.0`, SaaS up to `web-v0.7.0`) stay MIT for whoever has a copy | The owner may offer the project to Cinema City; the code stays readable on GitHub for anyone, but nobody may sell or run it commercially without permission. A license cannot be withdrawn for copies already published; recorded in `KNOWLEDGE_BASE.md` §9 too; the image label follows with the next `web-v*` tag |
| 13 Dec 2026 | Dependabot proposes the images of `infra/compose/compose.yaml` weekly with a 14-day cooldown, as VPS-1 does for its overview page; `cloudflared` goes to 2026.11.2. Image updates reach the server with the next `web-v*` tag, after a fresh off-server backup when the database container is recreated | The VPS overview page flags due updates, but nothing in this repository proposed them; the tag carries the compose file to the server (`deploy.sh`), so an image update is released and rolled back like any version |
| 14 Nov 2026 | The web version gets its own readers' page `docs/WEB.md`; the root `README.md` stays the desktop's with a pointer to it (owner's choice) | GitHub shows only one README on the repository's front page (no tabs for several); the desktop is the downloadable product and its README with screenshots and anchors stays as it is, while the web version gets a page of equal weight one click away |
| 14 Nov 2026 | The repository's READMEs describe the web version (stage 7.3) but never link to the site or explain how to get in; the address stays in the planning documents only | The site is invitation-only behind Access and the app's sign-in, so a link brings nobody useful; security does not rest on hiding the address (it is in `docs/` and in DNS anyway), but there is no reason to advertise it |
| 13 Nov 2026 | Cloudflare Access stays in front of the whole site on the final address (not only `/admin`); access model A stays in §11 as a later option. The privacy notice no longer calls the gate a testing measure | Owner's call: two gates for a private site of a few people is the safer default; a tester is still added in the Access policy and invited in the app (`SAAS_INFRA.md` §4.22) |

---

## 10. Open questions

| Question | Options / notes |
| --- | --- |
| Check interval | MVP 0: the profile's interval with a server minimum of 10 minutes (decided Nov 2026); the adaptive rules (§4.3) tuned with the stage 4 data |
| One request per check | `ReuseScreeningDetails` (details reused for a day) halves the requests; measure in stage 4 whether `seats-status` alone passes from a fresh session before switching it on |
| Cloudflare password | Needed only for API tokens and Cloudflare's own 2FA; "forgot password" did not work. Revisit with Cloudflare support if a token is ever needed (e.g. DNS-01 certificates for a TURN server, §4.6) |
| Wizard budget numbers (stage 6) | Proposed: 120 requests an hour, 90 saved up, 90 cache misses an hour per account (§5.2); confirm or change with the request log of the live site (requests per hour against 120); the wizard starts at 60 an hour (§9, 12 Nov 2026) and no longer waits for 21 Nov (§9, 13 Nov 2026). (Reuse of `CinemaWatch.ViewModels` closed 8 Nov 2026: not on the site, §9) |
| Updates of every component (stage 5.8) | Some parts update themselves (Ubuntu packages and kernel with the 03:30 reboot, Docker from its repository), others only when we deploy: PostgreSQL minor versions (pulled by `deploy.sh` only), .NET and the base image (only when a tag builds a new image), NuGet packages, `cloudflared` (pinned, two-week rule), CI tools. To decide: a regular cadence (e.g. a monthly release after the .NET patch Tuesday), how to notice security fixes, checks and the way back |

---

## 11. Backlog and parked ideas

- **On-prem lab (parked):** a laptop with Windows 11 Home → WSL2 + Docker, k3s, Cloudflare Tunnel or Tailscale for
  access; or a used mini PC with Proxmox. A MacBook works too (containers run in a Linux VM; Apple Silicon needs
  ARM64 images). Revisit after MVP 0.
- **Residential pollers:** the cloud keeps accounts, profiles and e-mail; agents on home IPs (a PC, possibly the
  Android app) fetch check jobs. Fallback if R1 fails. Downside: a block hits the owner's home IP.
- **Cloudflare Workers experiment:** one component (e.g. the notifier) on Workers to compare serverless with
  containers.
- **More channels:** web push, Telegram / Signal bots.
- **Users e-mailed about long pauses:** e.g. when a block lasts longer than a few hours; today only the owner is
  e-mailed and users see a banner.
- **`profileId`** in the profile format for sync between desktop, Android and SaaS (KB §5.3).
- **Own 2FA (TOTP) for the owner's account** if the operator's panel is ever reachable without Cloudflare Access in
  front of it (needs a QR code page and recovery codes).
- **Learning items:** Kubernetes (k3s), RabbitMQ, Keycloak, Row-Level Security, monitoring (Prometheus / Grafana),
  Ansible (planned for stage 4).
- **SSH brute-force noise:** not a risk with key-only login. If the log noise bothers: `ufw limit 22/tcp` first;
  fail2ban when services with password logins are exposed.
- **Second SSH key** on another device as a further way in (today: one key plus the KVM console).
- **Ubuntu Pro (ESM):** extra security updates for packages outside the main repository; not needed now.
- **Game server for swapDuel:** separate small VPS in Poland with real anti-DDoS, or a managed TURN service (§4.6).
- **Deployment from GitHub Actions** (stage 4.6, skipped on purpose): a `deploy` user whose SSH key may only run
  `deploy.sh` (`command=` in `authorized_keys`), never the `docker` group (equals root); the key in GitHub Secrets.
- **Private repository:** the server clones the public repository without credentials (`deploy.sh`, Ansible). If the
  repository ever becomes private, the server needs a read-only deploy key for this repository only.
- **Access model A** (postponed 8 Nov 2026; Access kept for the final address 13 Nov 2026, §9): today two gates stand in front of the site - Cloudflare Access (a
  one-time PIN by e-mail) and the app's own password - so a tester is added in two places. Model A removes the
  Access gate for everything except the owner's `/admin`, so a tester is only invited in the app; one Cloudflare rate
  limiting rule then stops a single IP address from trying the account forms more than 10 times in 10 seconds. The
  app is ready for it (SaaS 0.6.0); the steps, the checks and the way back are in `SAAS_INFRA.md` §4.28.
- **Turnstile on the sign-in and password-help forms** only if the rate limiting rule and the app's own limits prove
  not enough; it means a third-party script and a secret key on the server. (A public account request form was
  dropped for good, §9.)

---

## 12. Glossary (SaaS terms)

Infrastructure terms (domains, DNS, DNSSEC, e-mail authentication, accounts) are in
[`SAAS_INFRA.md`](SAAS_INFRA.md) §6.

| Term | Meaning |
| --- | --- |
| VPS | Virtual private server: a rented Linux machine you manage yourself |
| PaaS | Platform as a service: you hand over code or a container, the provider runs it |
| Container / image | An app with its dependencies packaged as an image (like a package); a container is a running instance |
| Registry | Store of images (GHCR) - like a distribution point |
| Docker Compose | One YAML file describing several containers started together |
| Reverse proxy / tunnel | Routes incoming HTTPS to the right container; Cloudflare Tunnel does it without open ports |
| OAuth 2.0 / OIDC | Standards for delegated access and login (Entra ID speaks them too) |
| Multi-tenancy | Many customers in one system; here one database with rows owned by `user_id` |
| Row-Level Security | PostgreSQL rules that filter rows per user inside the database |
| Entitlements | What a user's plan allows (limits), checked on the server |
| Webhook | HTTP call from a service (e.g. Stripe) to our app when something happens |
| Idempotency | Processing the same event twice has the same effect as processing it once |
| Merchant of Record | A company that legally sells on your behalf and handles VAT and consumer law |
| SPF / DKIM / DMARC | DNS records that prove e-mails from a domain are genuine |
| Kubernetes | Orchestrator that keeps a declared state of containers across machines |
| Microservices | Independently deployed services with their own data; mainly solves a many-teams problem |
