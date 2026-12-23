<div align="center">

# 🚗 RideNow — Integrated Car Rental & Fleet Management System

**Enterprise Classic 3-Tier `.NET 8` Platform with PostgreSQL 18, Redis, RabbitMQ, Elasticsearch 8.3.2, FastAPI AI + NVIDIA NIM, Live Gmail OTP & Rule 46 GST PDF Tax Invoices**

[![.NET 8.0.404](https://img.shields.io/badge/.NET_SDK-8.0.404-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![PostgreSQL 18.6](https://img.shields.io/badge/PostgreSQL-18.6-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)](https://www.postgresql.org/)
[![Redis](https://img.shields.io/badge/Redis-StackExchange_2.8.16-DC382D?style=for-the-badge&logo=redis&logoColor=white)](https://redis.io/)
[![RabbitMQ](https://img.shields.io/badge/RabbitMQ-Client_6.8.1-FF6600?style=for-the-badge&logo=rabbitmq&logoColor=white)](https://www.rabbitmq.com/)
[![Elasticsearch 8.3.2](https://img.shields.io/badge/Elasticsearch-8.3.2-005571?style=for-the-badge&logo=elasticsearch&logoColor=white)](https://www.elastic.co/)
[![FastAPI](https://img.shields.io/badge/FastAPI-0.165.0-009688?style=for-the-badge&logo=fastapi&logoColor=white)](https://fastapi.tiangolo.com/)
[![NVIDIA NIM](https://img.shields.io/badge/NVIDIA_NIM-nemotron--3.5--bolt--e4b-76B900?style=for-the-badge&logo=nvidia&logoColor=white)](https://build.nvidia.com/)
[![QuestPDF](https://img.shields.io/badge/QuestPDF-2026.9.2_Community-2F5A47?style=for-the-badge)](https://www.questpdf.com/)
[![xUnit Tests](https://img.shields.io/badge/xUnit_Tests-33%2F33_Passing-5E7F4A?style=for-the-badge&logo=xunit&logoColor=white)](#9-verification-build--xunit-test-suite)
[![OWASP Hardened](https://img.shields.io/badge/Security-OWASP_Top_10_%2B_LLM01-A8402F?style=for-the-badge)](Docs/Security_Checklist.md)
[![Coding Standards](https://img.shields.io/badge/Standards-Layered_Naming_%26_Messages-B9892B?style=for-the-badge)](#10-engineering-standards--security-highlights)

</div>

---

## Table of Contents
1. [Executive Overview & Problem Solved](#1-executive-overview--problem-solved)
2. [System Design Charts (Architecture & Live Event Flow)](#2-system-design-charts-architecture--live-event-flow)
3. [Panels Overview (Customer Storefront & Admin Command)](#3-panels-overview-customer-storefront--admin-command)
4. [Practical Hands-On Demo Labs (Customer & Admin)](#4-practical-hands-on-demo-labs-customer--admin)
5. [Technology Stack & Locked Versions](#5-technology-stack--locked-versions)
6. [Micro Step-by-Step Developer Setup Guide](#6-micro-step-by-step-developer-setup-guide)
7. [Fixed Ports & Seeded Demo Accounts](#7-fixed-ports--seeded-demo-accounts)
8. [Design System & WCAG 2.1 Contrast Ledger](#8-design-system--wcag-21-contrast-ledger)
9. [Verification, Build & xUnit Test Suite](#9-verification-build--xunit-test-suite)
10. [Engineering Standards, Agile Sprints & Documentation Index](#10-engineering-standards-agile-sprints--documentation-index)

---

## 1. Executive Overview & Problem Solved

**RideNow** is an end-to-end **Car Rental & Fleet Management Platform** tailored for a 10-hub Gujarat highway network (Surat, Ahmedabad, Vadodara, Rajkot, Gandhinagar, Bharuch, and Vapi) serving 40+ Indian-market vehicles across 5 tiers (`Economy`, `Sedan`, `SUV`, `Luxury`, `Van`).

| Industry Pain Point | RideNow Engineering Solution |
|---|---|
| **Fragmented search & slow comparison** | Elasticsearch 8.3.2 `d_vehicles` index with `multi_match` typo tolerance (`fuzziness: AUTO`), live facet counts, autocomplete, and PostgreSQL `tstzrange` availability cross-checks. |
| **Double-booking race conditions** | Dual lock: 10-minute Redis `SET NX` checkout hold + PostgreSQL `btree_gist` exclusion constraint (`ex_booking_no_overlap`) on stored `c_blockend` (return + 60m turnaround buffer). |
| **Static pricing ignoring peak demand** | Dynamic SQL `fn_price_quote` engine (hourly/daily/weekly tiers, weekend/festival multipliers, promo codes, 9% CGST + 9% SGST) paired with a Python FastAPI 14-day forecaster and NVIDIA NIM dynamic rate recommender. |
| **Reactive maintenance & blind fleets** | Automated `vw_maintenancedue` mileage/day alerts + `MaintenanceDueWorker`, `spr_maintenance_schedule` booking blocker, GIN-indexed JSONB check-out/check-in damage logs, and a 5-second simulated Leaflet GPS telemetry map. |
| **Unverified accounts & manual billing** | Live Gmail SMTP 6-digit SHA-256 OTP verification (`OTP-1`) across Sign-Up, Forgot Password, and Change Password, plus instant **QuestPDF Rule 46 GST Tax Invoices (`PDF-3`)** emailed automatically as PDF attachments. |

> **Honest Local Simplifications:** GPS coordinates are simulated along 4 real Gujarat highway corridors (`FleetSimulatorWorker`), and payments run behind `IPaymentGatewayService` with 3 mock gateways (UPI, Card with in-memory Luhn check and zero PAN/CVV persistence, Wallet).

---

## 2. System Design Charts (Architecture & Live Event Flow)

### 2.1 High-Level 3-Tier & Distributed Services System Design

```mermaid
flowchart TB
    subgraph Client["Browser Client (100% Local Assets — Zero CDN)"]
        UI["Razor Views + jQuery 3.7.1 + Kendo UI 2022.1.119<br/>Bootstrap 5.3.3 | Leaflet 1.9.4 | Chart.js 4.4.1 | GSAP 3.12.5"]
    end

    subgraph Presentation["Presentation Tier — MVC (https://localhost:7201)"]
        MVC["15 Thin MVC Controllers + 23 Razor Views<br/>Per-Request CSP Nonce | NoStore Cache Headers<br/>Zero DB Access | Zero Business Rules"]
    end

    subgraph Business["Business Tier — API (https://localhost:7101)"]
        MW["OWASP Pipeline: ExceptionHandling -> SecurityHeaders<br/>CORS -> RateLimiter -> JWT Bearer -> AuditLogFilter"]
        CTRL["19 REST Controllers (ApiResponse&lt;T&gt; + Swagger Bearer)"]
        SVC["Business Services (BAL):<br/>JwtToken | Email | Otp | PdfInvoice (QuestPDF)<br/>Pricing | Availability | Booking | PaymentGateway<br/>Maintenance | FleetSimulation | AiInsight"]
        WRK["4 Background Workers:<br/>SearchIndexSyncWorker | MaintenanceDueWorker<br/>NotificationConsumerWorker | FleetSimulatorWorker"]
    end

    subgraph Data["Data Access Tier — Repositories (Raw Parameterized ADO.NET)"]
        REPO["20 Repository Interfaces &amp; Implementations<br/>Raw NpgsqlConnection / NpgsqlCommand / NpgsqlDataReader<br/>Zero Entity Framework | Zero DataTable"]
    end

    subgraph Infra["Local Infrastructure &amp; Microservices"]
        PG[("PostgreSQL 18.6 (5432)<br/>21 Tables | btree_gist | JSONB GIN<br/>Range-Partitioned t_telemetry<br/>4 Views | 4 spr_ | fn_price_quote")]
        RD[("Redis (6379)<br/>5m Cache-Aside | 10m SET NX Holds<br/>5m SHA-256 OTPs | INCR Limits<br/>ZSET Leaderboard | GPS Hashes")]
        MQ[("RabbitMQ (5672 / 15672)<br/>Topic: ridenow.events<br/>DLX: ridenow.dlx (ridenow.dlq)<br/>6 Durable Event Queues")]
        ES[("Elasticsearch 8.3.2 (9200 HTTPS)<br/>Index: d_vehicles<br/>Fuzzy multi_match + Facet aggs<br/>Kibana Dev Tools (5601)")]
        AI["Python FastAPI AI (127.0.0.1:8001)<br/>pandas/NumPy 14-Day Forecast<br/>Clamped [0.80–1.60] Pricing<br/>fallback.py Deterministic Rules"]
        NIM["NVIDIA NIM Cloud<br/>nvidia/nemotron-3.5-bolt-e4b"]
        SMTP["Gmail SMTP (smtp.gmail.com:587)<br/>6-Digit OTPs + Branded HTML Alerts<br/>Attached Rule 46 GST PDF Invoices"]
    end

    UI -->|"Page Requests (HTTPS)"| MVC
    UI -->|"AJAX + Bearer JWT (sessionStorage)"| MW
    MW --> CTRL --> SVC --> REPO
    WRK --> SVC
    WRK --> REPO

    REPO --> PG
    REPO --> RD
    REPO --> MQ
    REPO --> ES
    REPO --> AI
    AI --> NIM
    SVC --> SMTP
    WRK --> SMTP
```

### 2.2 End-to-End Booking, Luhn/UPI Payment, RabbitMQ & Live Gmail PDF Sequence

```mermaid
sequenceDiagram
    autonumber
    actor C as Customer Browser
    participant API as RideNow API (7101)
    participant RD as Redis (6379)
    participant PG as PostgreSQL 18.6
    participant MQ as RabbitMQ (ridenow.events)
    participant W as NotificationConsumerWorker
    participant PDF as QuestPDF Engine
    participant GM as Gmail SMTP (587)

    C->>API: POST /api/booking (JWT Claim UserId)
    API->>RD: INCR rate:booking:{userId} & SET NX hold:vehicle:{id}:{slot} (10m TTL)
    API->>PG: CALL spr_booking_create(...) [checks ex_booking_no_overlap GiST]
    PG-->>API: BookingId + BookingReference + c_blockend
    API->>MQ: Publish booking.created
    API-->>C: 201 Created + 10-Min Hold Timer

    C->>API: POST /api/payment/process (IdempotencyKey + UPI/Card Luhn/Wallet)
    API->>PG: ACID Tx: INSERT t_payment (masked instrument) + Confirm t_booking
    API->>RD: DEL hold:vehicle:{id}:{slot}
    API->>MQ: Publish payment.completed (bookingId, invoiceNumber)
    API-->>C: 200 OK -> Redirect /Booking/Receipt/{bookingId}

    MQ-->>W: Deliver payment.completed (manual ACK)
    W->>PG: INSERT t_notification + Fetch Receipt Details
    W->>PDF: GenerateGstInvoicePdf(receipt) -> Rule 46 A4 PDF byte[]
    W->>GM: SendNotificationEmailAsync(..., INV-RN-YYYYMM-xxxxx.pdf)
    W-->>MQ: BasicAck(deliveryTag)
```

---

## 3. Panels Overview (Customer Storefront & Admin Command)

### 3.1 Customer Storefront Panel (`_Layout.cshtml`)

| Screen | Route | Key Features & Technologies |
|---|---|---|
| **Editorial Landing Page** | `/Home/Index` | Golden-hour Sanzo Wada hero, animated dashed road divider, CountUp fleet stats, quick search ticket (`kendoCityLocationPicker` + `kendoDateTimePicker`), 5 category cards, Redis popular vehicles, verified reviews. |
| **Smart Fleet Catalog** | `/Catalog/Index` | Elasticsearch `multi_match` typo-tolerant search, debounced autocomplete, live facet counts (Category, Transmission, Fuel), `kendoRangeSlider` daily budget filter, skeleton loaders, perforated ticket cards. |
| **Vehicle Details & Live Quote** | `/Catalog/Details/{id}` | Local Swiper.js gallery, JSONB spec chips & feature badges, verified ratings, real-time `fn_price_quote` GST calculator (Hourly / Daily / Long-Term + promo codes). |
| **4-Step Booking Wizard** | `/Booking/Wizard` | Responsive 4/2/1-col progress bar, GSAP transitions, add-on extras (`Zero-Dep Shield`, `ISOFIX Child Seat`, `Highway Concierge`), driver age/license validation, 10-min Redis hold timer, UPI / Luhn Card / Wallet checkout. |
| **Rule 46 GST Tax Invoice** | `/Booking/Receipt/{id}` | Itemized Base, Extras, Promo Discount, Taxable Value, 9% CGST, 9% SGST, Exempt Deposit, one-click **Download PDF Invoice** (`QuestPDF`), and print-ready voucher stylesheet. |
| **My Reservations** | `/Booking/MyBookings` | Status filter, **Extend Return** (re-checked against `ex_booking_no_overlap`), **Policy Cancellation** with SweetAlert2 fee preview, and **Rate Trip** review modal for completed bookings. |
| **Auth, OTP & Driver Profile** | `/Account/Login`, `/Account/Register`, `/Account/ForgotPassword`, `/Profile/Index` | 6-digit Gmail OTP verification on Sign-Up, Forgot Password, and Change Password; 5 MB magic-byte-verified profile photo upload; live navbar avatar & 15s unread notification bell (`/Notification/Index`). |

### 3.2 Admin Fleet Command Panel (`_AdminLayout.cshtml`, `[Authorize(Roles = "Admin")]`)

| Screen | Route | Key Features & Technologies |
|---|---|---|
| **Executive KPI Dashboard** | `/Dashboard/Index` | Single parallel `Task.WhenAll` `/api/dashboard/summary` load, CountUp KPIs, Chart.js 12-month Revenue vs. Maintenance Cost bar-line chart, Category Share doughnut (live Dark Mode recoloring), Redis top-booked list, server-paged `t_auditlog` Kendo Grid. |
| **Vehicle Inventory Control** | `/Inventory/Index` | Server-paged & whitelist-sorted `#dgridVehicleList` Kendo Grid, Kendo Window popup with custom cascading `kendoCityLocationPicker`, Dedupe plate check, JSONB specs/features editor, `FormData` photo upload, live Elasticsearch sync. |
| **Booking Management Desk** | `/ManageBooking/Index` | Server-paged `#dgridBookings` Kendo Grid filtered by reference/driver/plate/hub/status, one-click `Confirmed -> Active -> Completed` dispatch transitions, direct GST Receipt viewer. |
| **Live Gujarat Fleet GPS Map** | `/Fleet/Index` | Leaflet 1.9.4 + OpenStreetMap raster tiles (zero API key), 5s Redis hash polling (`vehicle:pos:*`), smooth `requestAnimationFrame` marker interpolation, dashed route trails, and **Trigger Demo Alert** (Overspeed / Low Fuel / Geofence -> RabbitMQ `fleet.alert`). |
| **Preventative Maintenance** | `/Maintenance/Index` | Automated `vw_maintenancedue` 90%+ mileage/time alert grid, one-click `spr_maintenance_schedule` (blocks vehicle from booking + logs `tr_vehicle_logstatuschange`), workshop job completion restoring `'Available'`. |
| **Damage & Inspection Logs** | `/Inspection/Index` | Check-Out & Check-In forms, GIN-indexed JSONB `@>` severity filter (`Minor`/`Major`/`Critical`), dynamic damage-row builder, multi-photo evidence upload, side-by-side comparison modal, auto-scheduled repair job on Major/Critical Check-In. |
| **Pricing, Rules & Policies** | `/Pricing/Index` | 4 Kendo Grids + 4 Kendo Window popups managing `t_ratecard`, `t_pricingrule` (`0.50x–2.50x`), `t_promotion` codes, and live `t_policy` thresholds. |
| **AI Pricing & Forecast Console** | `/Ai/Index` | Chart.js 14-day demand & booking forecast, holdout MAPE %, NVIDIA NIM vs. Deterministic Rules source badge, clamped `[0.80x–1.60x]` proposal cards with **Accept & Apply Rate Rule** writing directly to `t_pricingrule`. |
| **OLAP Reports & CSV Export** | `/Report/Index` | 3 PostgreSQL analytical grids (`GROUP BY ROLLUP`, `GROUP BY CUBE`, `GROUP BY GROUPING SETS`) + Bearer-authenticated formula-injection-safe RFC-4180 CSV download. |

---

## 4. Practical Hands-On Demo Labs (Customer & Admin)

### Practical Lab A — Customer Panel End-to-End Flow (~5 Minutes)
1. **Register or Recover via Live Gmail OTP:**
   * Open `/Account/Register`, enter a real Gmail address, click **Send 6-digit OTP**, check Gmail for the branded Cossack Green verification code, enter it and click **Verify code**, then create your account (or test `/Account/ForgotPassword` with any active account).
2. **Typo-Tolerant Search & Facet Filtering:**
   * Go to `/Catalog/Index`, type **`Hyndai Creta`** (intentional typo) -> verify Elasticsearch returns **Hyundai Creta SX(O) Diesel AT** with live category/fuel facet counts. Adjust the daily price `kendoRangeSlider` and pick a Gujarat city/hub.
3. **Live GST Quote & 4-Step Booking Wizard:**
   * Open `/Catalog/Details/17`, enter promo code **`GUJARAT10`**, click **Apply**, observe instant 10% discount + 9% CGST + 9% SGST + refundable deposit recalculation, then click **Continue to 4-step booking wizard**.
   * Sign in as `aarav.patel@ridenow.in` / `Customer@RideNow2026` if prompted.
   * Complete Steps 1–3 (select **Zero-Dep Shield** + `GUJARAT10`), click **Acquire 10-Min Hold & Proceed to Payment** -> verify the **10:00 countdown timer** appears in the header.
4. **Luhn Negative Test, Payment & Auto-Emailed PDF Invoice:**
   * Select **Card (Luhn Verified)**, enter **`4111111111111112`** (bad checksum) -> confirm coding standards validation rejects it immediately.
   * Switch to **`4111111111111111`** (valid Luhn Visa, expiry `08/29`, CVV `123`) OR **Instant UPI** (`aarav.patel@okaxis`) -> click **Confirm Payment & Generate GST Receipt**.
   * On `/Booking/Receipt/{id}`, click **Download PDF Invoice** to download `INV-RN-YYYYMM-xxxxx.pdf`, and open your Gmail inbox to see the **automatically emailed confirmation with the exact PDF invoice attached**.
5. **Post-Booking Self-Service (`/Booking/MyBookings` & `/Profile/Index`):**
   * Visit `/Booking/MyBookings` to test **Extend** (verifies `ex_booking_no_overlap` GiST turnaround buffer), **Cancel** (applies `t_policy` 24-hour free-cancellation vs. 15% fee rule), and **Rate Trip** (for completed bookings).
   * Visit `/Profile/Index` to upload a `.jpg`/`.png`/`.webp` profile photo (magic-byte verified) and test OTP-protected **Change Account Password**.

### Practical Lab B — Admin Command Panel End-to-End Flow (~6 Minutes)
1. **Executive KPI Dashboard & Theme Engine (`/Dashboard/Index`):**
   * Sign in as **`admin@ridenow.in`** / **`Admin@RideNow2026`** -> lands on `/Dashboard/Index`.
   * Observe the single parallel `Task.WhenAll` load: CountUp KPIs (Revenue, Utilization %, Reservations, Maintenance Due), Chart.js 12-month Revenue vs. Maintenance Cost, Category Revenue Share doughnut, Redis Top-Booked leaderboard, and server-paged `t_auditlog` Kendo Grid.
   * Click the **Light / Dark Theme Toggle** (moon/sun icon) -> confirm every CSS token, Kendo Grid, and Chart.js canvas recolors live.
2. **AI Dynamic Pricing & 14-Day Demand Forecast (`/Ai/Index`):**
   * Select **SUV** -> inspect the 14-day Chart.js utilization/booking forecast and holdout **MAPE %**.
   * Click **Recommend price** -> review the clamped `[0.80x–1.60x]` multiplier, **Source Badge** (`NVIDIA NIM` or `Deterministic Rules Fallback`), executive rationale, and Gujarat hub advice.
   * Click **Accept & Apply Rate Rule** -> confirm `t_pricingrule` receives an active `AiRecommended` rule and customer quotes on `/Catalog/Details/17` update immediately.
3. **Live Gujarat Fleet GPS Map & RabbitMQ Anomaly Alert (`/Fleet/Index`):**
   * Watch moving Gujarat highway vehicle markers update every 5 seconds from Redis hashes (`vehicle:pos:*`).
   * Click any moving vehicle marker to open its telemetry inspector & dashed route trail, choose **`Overspeed (128.5 km/h)`**, and click **Trigger Alert** -> verify the pulsing red marker, Kendo toast, and navbar bell unread count incrementing from RabbitMQ `fleet.alert`.
4. **Inventory, Maintenance Blocking & Damage Inspections (`/Inventory/Index`, `/Maintenance/Index`, `/Inspection/Index`):**
   * On `/Inventory/Index`, click **Add new vehicle**, use the custom cascading **`kendoCityLocationPicker`** (City -> Gujarat Hub), configure JSONB specs, and verify Dedupe plate rejection on duplicates.
   * On `/Maintenance/Index`, click **Schedule** on a due vehicle from `vw_maintenancedue` -> vehicle transitions to `'Maintenance'` (blocked from customer booking, audited by `tr_vehicle_logstatuschange`), then click **Complete** to restore `'Available'`.
   * On `/Inspection/Index`, filter by **`Major`/`Critical`** (PostgreSQL GIN `@>` JSONB query) and click **Compare** to view side-by-side Check-Out vs. Check-In accountability photos and damage logs.
5. **OLAP Reports & Safe CSV Export (`/Report/Index`):**
   * Inspect the three Kendo Grids backed by PostgreSQL **`GROUP BY ROLLUP`**, **`GROUP BY CUBE`**, and **`GROUP BY GROUPING SETS`**, select a dataset, and click **Export CSV** to download an RFC-4180 formula-injection-safe `.csv`.

---

## 5. Technology Stack & Locked Versions

### Backend & Data Access (`.NET 8`)
| Package / Component | Exact Locked Version | Project | Role |
|---|---|---|---|
| **.NET SDK** | `8.0.404` (`global.json`, `rollForward: disable`) | Solution Root | Runtime & build reproducibility |
| **Npgsql** | `10.0.3` | `Repositories` | Raw parameterized ADO.NET PostgreSQL 18 driver |
| **Microsoft.AspNetCore.Authentication.JwtBearer** | `8.0.31` | `API` | Stateless JWT Bearer authentication |
| **Microsoft.IdentityModel.Tokens** / **Jwt** | `7.7.3` | `API` | HMAC-SHA256 access token generation & validation |
| **BCrypt.Net-Next** | `4.2.0` | `API`, `Repositories` | Work-factor-12 password hashing |
| **QuestPDF** | `2026.9.2` (`LicenseType.Community`) | `API` | Vector A4 Rule 46 GST Tax Invoice PDF engine |
| **Swashbuckle.AspNetCore** | `6.6.2` | `API` | Swagger OpenAPI UI with Bearer Authorize dialog |
| **StackExchange.Redis** | `2.8.16` | `Repositories` | Singleton multiplexer (cache, holds, OTP, GPS, leaderboard) |
| **RabbitMQ.Client** | `6.8.1` | `Repositories` | Topic exchange `ridenow.events` + DLX `ridenow.dlx` |
| **Elastic.Clients.Elasticsearch** | `8.15.10` | `Repositories` | Elasticsearch `8.3.2` HTTPS search & indexing client |
| **xUnit / Microsoft.NET.Test.Sdk** | `net8.0` xUnit Template | `Tests` | 33 automated `[Fact]` & `[Theory]` unit tests |

### Infrastructure & AI Microservice
| Component | Exact Locked Version | Role |
|---|---|---|
| **PostgreSQL** | `18.6` (`btree_gist 1.8`, `pgcrypto 1.4`) | 3NF relational store, GiST exclusion, JSONB GIN, partitioned telemetry |
| **Elasticsearch & Kibana** | `8.3.2` (`https://localhost:9200`, `5601`) | Full-text fuzzy search, autocomplete, facet aggregations |
| **Redis & RabbitMQ** | Native Windows Services (`6379`, `5672`/`15672`) | Caching, distributed locks, OTP TTL, durable async events |
| **Python AI Service** | Python `3.15.2`, `fastapi 0.165.0`, `uvicorn 0.54.0`, `pydantic 2.14.4`, `pandas 3.1.1`, `numpy 2.5.4`, `httpx 0.28.1`, `python-dotenv 1.2.4` | 14-day demand forecasting, `[0.80–1.60]` dynamic pricing, NVIDIA NIM (`nvidia/nemotron-3.5-bolt-e4b`) + `fallback.py` |

### Frontend Stack (`MVC/wwwroot/lib/` — 100% Local Files, Zero CDN)
| Library | Exact Version | Purpose |
|---|---|---|
| **Kendo UI** | `2022.1.119` (Local `kendo.all.min.js` & `kendo.default-v2.min.css`) | Admin Grids, Windows, DropDownList, Date/DateTimePickers, RangeSlider, Notification, Custom `kendoCityLocationPicker` |
| **Bootstrap & Bootstrap Icons** | `5.3.3` / `1.11.3` | Responsive 12-column grid, utilities, vector icons (zero emoji UI icons) |
| **jQuery & jQuery Validation** | `3.7.1` / `1.19.5` (+ unobtrusive `4.0.0`) | AJAX calls, DOM binding, inline coding standards validation (jQuery loads before Kendo) |
| **Leaflet** | `1.9.4` | Live Gujarat OpenStreetMap GPS fleet map |
| **Chart.js** | `4.4.1` | 12-month Revenue/Cost trend, Category Share doughnut, 14-day AI forecast |
| **GSAP + ScrollTrigger** | `3.12.5` | Hero/scroll/wizard animations respecting `prefers-reduced-motion` |
| **Swiper / SweetAlert2 / CountUp.js** | `11.0.5` / `11.10.5` / `2.8.0` | Vehicle photo gallery, confirmations/toasts, animated KPI counters |
| **Self-Hosted Fonts** | `Fraunces-Bold.woff2`, `Manrope-Regular/SemiBold.woff2` | Display serif + clean UI sans (`font-display: swap`) |

---

## 6. Micro Step-by-Step Developer Setup Guide

Follow every micro-step below on a clean Windows machine (PowerShell 5.1+):

### Step 6.1 — Clone Repository & Verify `.NET 8.0.404`
1. Clone and enter the project folder:

       git clone <YOUR_REPOSITORY_URL> RideNow
       Set-Location RideNow

2. Verify `global.json` pins SDK `8.0.404`:

       dotnet --version

   *Expected output:* `8.0.404` (install .NET SDK `8.0.404` if missing).

### Step 6.2 — Install & Verify Infrastructure Services
1. **PostgreSQL 18 (`localhost:5432`):** Ensure Windows service `postgresql-x64-18` is `Running` and `psql` is on `PATH`.
2. **Redis (`localhost:6379`) & RabbitMQ (`localhost:5672` / `15672`):**
   * *Option A (Native Windows Services — Recommended):* Confirm `Redis` and `RabbitMQ` services are `Running`:

         Get-Service | Where-Object { $_.Name -match 'postgres|rabbit|redis' } | Format-Table Name, Status, StartType -AutoSize

   * *Option B (Docker Compose):* If not installed natively, run `docker compose up -d` using `docker-compose.yml` (never run both native and Docker RabbitMQ simultaneously on port `5672`).
3. **Elasticsearch 8.3.2 & Kibana 8.3.2:** Unzipped under `C:\Elastic\elasticsearch-8.3.2` and `C:\Elastic\kibana-8.3.2`, with `elastic` user password known.

### Step 6.3 — Configure All 6 `.NET User Secrets` (Never Committed to Git)
Run from the repository root (`API/API.csproj` maps to `ridenow-enterprise-api-secrets-2026`):

    $jwtBytes = New-Object byte[] 48
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($jwtBytes)
    $rng.Dispose()
    $jwtKey = [Convert]::ToBase64String($jwtBytes)

    dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=ridenow;Username=postgres;Password=<YOUR_PG_PASSWORD>" --project API
    dotnet user-secrets set "Jwt:Key" $jwtKey --project API
    dotnet user-secrets set "Elasticsearch:Password" "<YOUR_ELASTIC_PASSWORD>" --project API
    dotnet user-secrets set "RabbitMQ:Password" "<YOUR_RABBITMQ_PASSWORD>" --project API
    dotnet user-secrets set "Smtp:Username" "<YOUR_GMAIL_ADDRESS>" --project API
    dotnet user-secrets set "Smtp:AppPassword" "<YOUR_16_CHAR_GOOGLE_APP_PASSWORD>" --project API

    dotnet user-secrets list --project API

* **Gmail App Password Note:** Enable 2-Step Verification on your Google account, create a 16-character App Password, and paste it without spaces into `Smtp:AppPassword`. (If omitted, `EmailService` degrades gracefully and logs emails offline.)

### Step 6.4 — Set Up Python AI Virtual Environment & `.env`
1. Create `AI\.venv` and install pinned packages:

       Set-Location AI
       python -m venv .venv
       .\.venv\Scripts\pip.exe install -r requirements.txt
       Copy-Item .env.example .env
       Set-Location ..

2. Open `AI\.env` (gitignored) and set `NVIDIA_API_KEY=<YOUR_FREE_NVIDIA_API_KEY>` from [build.nvidia.com](https://build.nvidia.com/) — or keep `REPLACE_WITH_YOUR_NVIDIA_API_KEY` to run in 100% offline deterministic `source: "rules"` fallback mode.

### Step 6.5 — Create, Migrate & Seed PostgreSQL Database (`ridenow`)
Run each SQL script in exact order from the repository root:

    psql -U postgres -h localhost -c "CREATE DATABASE ridenow;"
    psql -U postgres -h localhost -d ridenow -f DB\01_Create_Schema.sql
    psql -U postgres -h localhost -d ridenow -f DB\02_Indexes_Views_Functions.sql
    psql -U postgres -h localhost -d ridenow -f DB\03_Insert_Master_Data.sql
    .\AI\.venv\Scripts\python.exe AI\app\seed_generator.py
    psql -U postgres -h localhost -d ridenow -f DB\04_Seed_History.sql
    psql -U postgres -h localhost -d ridenow -c "ANALYZE;"

* *What this loads:* 5 categories, 10 Gujarat hubs, 10 policies, 40 Indian-market vehicles, 6 BCrypt-12 accounts, 5 maintenance plans, **5,375 historical bookings**, **5,375 payments**, **3,650 daily demand rows (24 months)**, and **57 reviews**.
* *Fast Clean Reset Anytime:* `psql -U postgres -h localhost -d ridenow -f DB\99_Reset.sql`.

### Step 6.6 — Verify Local Front-End Assets (`MVC/wwwroot/lib/`)
1. Verify all 12 libraries exist locally under `MVC\wwwroot\lib\`.
2. If you cloned without `lib/`, install `libman` and restore the 11 open-source libraries, then copy your licensed Kendo UI `2022.1.119` files (`kendo.all.min.js`, `kendo.default-v2.min.css`) into `MVC\wwwroot\lib\kendo\js\` and `MVC\wwwroot\lib\kendo\styles\`:

       dotnet tool install -g Microsoft.Web.LibraryManager.Cli
       Set-Location MVC
       libman restore
       Set-Location ..

### Step 6.7 — Trust HTTPS Dev Certificate, Build & Run All 33 Unit Tests

    dotnet dev-certs https --clean
    dotnet dev-certs https --trust
    dotnet build RideNowSolution.sln --nologo
    dotnet test RideNowSolution.sln --nologo

*Expected output:* `Build succeeded. 0 Warning(s), 0 Error(s)` and `Passed! - Failed: 0, Passed: 33, Skipped: 0, Total: 33`.

### Step 6.8 — Launch All 5 Services (5 PowerShell Terminals in Order)

    # Terminal 1 — Elasticsearch 8.3.2 (https://localhost:9200)
    cd C:\Elastic\elasticsearch-8.3.2\bin ; .\elasticsearch

    # Terminal 2 — Kibana 8.3.2 (http://localhost:5601)
    cd C:\Elastic\kibana-8.3.2\bin ; .\kibana

    # Terminal 3 — Python FastAPI AI Microservice (http://127.0.0.1:8001)
    cd <REPO_PATH>\AI ; .\.venv\Scripts\Activate.ps1 ; uvicorn app.main:app --host 127.0.0.1 --port 8001

    # Terminal 4 — RideNow Web API (https://localhost:7101)
    cd <REPO_PATH>\API ; dotnet run --launch-profile https

    # Terminal 5 — RideNow MVC Storefront & Admin Console (https://localhost:7201)
    cd <REPO_PATH>\MVC ; dotnet run --launch-profile https

### Step 6.9 — Quick Troubleshooting
| Symptom | Root Cause & Fix |
|---|---|
| `curl` / browser TLS error on `7101` or `7201` | Run `dotnet dev-certs https --clean` then `dotnet dev-certs https --trust` inside the `global.json`-pinned repo folder. |
| RabbitMQ events not arriving in UI | Confirm only ONE RabbitMQ broker runs on `5672` (stop duplicate Docker container if native Windows `RabbitMQ` service is active) and `RabbitMQ:Password` is set in `dotnet user-secrets`. |
| AI Console shows `Deterministic Rules Fallback` | Normal when `NVIDIA_API_KEY` is placeholder or offline; set a valid NVIDIA API Catalog key in `AI\.env` and restart Terminal 3 for `source: "nvidia-nim"`. |
| Emails not arriving in Gmail | Verify `Smtp:Username` and 16-char `Smtp:AppPassword` in `dotnet user-secrets list --project API`. |

---

## 7. Fixed Ports & Seeded Demo Accounts

### Fixed Local Ports
| Service | URL | Notes |
|---|---|---|
| **MVC Storefront & Admin** | `https://localhost:7201` (`http://localhost:5201`) | Main browser entry point |
| **Web API & Swagger UI** | `https://localhost:7101/swagger` (`http://localhost:5101`) | Bearer JWT **Authorize** enabled in Development |
| **Python FastAPI AI** | `http://127.0.0.1:8001/health` | Forecast & Dynamic Pricing |
| **PostgreSQL 18.6** | `localhost:5432` (`ridenow`) | Raw Npgsql data tier |
| **Redis** | `localhost:6379` | Cache, holds, OTPs, live GPS |
| **RabbitMQ Management** | `http://localhost:15672` (AMQP `5672`) | `ridenow.events` + `ridenow.dlx` |
| **Elasticsearch / Kibana** | `https://localhost:9200` / `http://localhost:5601` | Index `d_vehicles` (40+ vehicles) |

### Seeded Local Demo Accounts (`DB/03_Insert_Master_Data.sql`, BCrypt Work Factor 12)
| Role | Email Address | Password | Default Landing Route |
|---|---|---|---|
| **Admin** | `admin@ridenow.in` | `Admin@RideNow2026` | `/Dashboard/Index` |
| **Customer** | `aarav.patel@ridenow.in` | `Customer@RideNow2026` | `/Catalog/Index` |
| **Customer** | `diya.desai@ridenow.in` | `Customer@RideNow2026` | `/Catalog/Index` |
| **Customer** | `rohan.mehta@ridenow.in` | `Customer@RideNow2026` | `/Catalog/Index` |
| **Customer** | `kavya.shah@ridenow.in` | `Customer@RideNow2026` | `/Catalog/Index` |
| **Customer** | `vikram.solanki@ridenow.in` | `Customer@RideNow2026` | `/Catalog/Index` |

---

## 8. Design System & WCAG 2.1 Contrast Ledger

RideNow uses a frozen **Sanzo Wada Cossack Green + Olive Buff** palette (`MVC/wwwroot/css/Tokens.css`) with `color-mix(in oklch, ...)` tonal ramps, ink-tinted directional shadows, and a live Light/Dark theme toggle remembered in `localStorage`.

| Token Role | Light Hex | Measured WCAG 2.1 Ratio | Usage Guardrail |
|---|---|---|---|
| **Paper / Surface** | `#EFEBDC` / `#E2DCC4` | Base 60% ground | Editorial archival paper surfaces |
| **Ink / Ink-2** | `#1F2A23` / `#4C5A4F` | `12.44:1` (AAA) / `6.10:1` (AA) on Paper | Primary & muted typography |
| **Primary (Cossack Green)** | `#2F5A47` | `6.58:1` (AA+) with Paper text | Primary actions, active wizard steps, PDF invoice banner |
| **Accent (Olive Buff)** | `#B9892B` | `4.72:1` (AA) with `#1F2A23` Ink text | Surface/badge fills ONLY (never text on Paper) |
| **Warning** | `#C97F20` | `4.63:1` (AA) with `#1F2A23` Ink text | Alert fills paired strictly with `#1F2A23` text |
| **Success / Danger / Border** | `#5E7F4A` / `#A8402F` / `#CFC8AA` | `5.11:1` (AA) Danger with Paper text | Status badges, validation errors, perforated dividers |

---

## 9. Verification, Build & xUnit Test Suite

| Quality Gate | Measured Status |
|---|---|
| **Full Solution Build (`4/4` Projects)** | `0 Warning(s)`, `0 Error(s)` |
| **xUnit Automated Tests (`Tests/RideNow.Tests.csproj`)** | **33 / 33 Passed** (`PricingServiceTests`, `BookingRuleTests`, `PaymentGatewayTests`, QuestPDF `%PDF-` bytes, `OtpService` 3-attempt `429` lockout, Luhn `[Theory]`) |
| **coding standards Code Audit (`158` C#, `24` JS, `5` SQL)** | `0` real comments, `0` `SELECT *`, `0` `DataTable`, `0` forbidden message words, `24/24` JS files pass `node --check` |
| **OWASP Supply-Chain & Live Negative Tests** | `0` vulnerable NuGet packages, `0` direct `NpgsqlConnection` in API controllers, `0` DOM XSS / `#=` templates, `0` external CDNs; live BOLA (`404`), RBAC (`403`), SQLi sort whitelist (`200`), spoofed `.jpg` magic-byte (`400`) verified |

---

## 10. Engineering Standards, Agile Sprints & Documentation Index

### Engineering Standards & Security Highlights
* **Project coding standards:** One type per `.cs` file, strict `#region` ordering, zero comments, `t_`/`c_`/`vw_`/`spr_`/`fn_`/`tr_`/`ix_` PostgreSQL naming, coding standards UI control prefixes (`btn`, `txt`, `cmb`, `dgrid`, `lbl`, `lst`, `rdo`, `chk`, `img`, `lnk`), and centralized friendly messages in `MessageConstants.cs` & `Messages.js`.
* **Zero-Credential Repository:** Zero hardcoded passwords (`HARDCODED_GUEST_IN_ALL_CS=0`), recursive `[REDACTED]` audit scrubbing in `AuditLogFilter.cs`, and `.gitignore` guarding `AI/.env`, `AI/.venv/`, uploads, and dumps.

### Agile / Scrum Sprint Mapping
| Sprint | Phases | Core Deliverables |
|---|---|---|
| **Foundation `[F]`** | Phases 0–8 | 3-tier scaffold, 3NF PostgreSQL schema + `ex_booking_no_overlap`, views/procedures/triggers + `EXPLAIN ANALYZE`, 24-month history seed, OWASP API pipeline, JWT + rotating refresh tokens, Sanzo Wada design system, Auth & Profile |
| **Sprint 1 `[S1]`** | Phases 9–15 | **User Story #1:** Inventory CRUD + custom `kendoCityLocationPicker`, Redis caching & 10m holds, Elasticsearch fuzzy search & facets, `fn_price_quote` GST pricing, 4-step Booking Wizard, My Bookings, multi-gateway Luhn checkout & GST Receipt, Maintenance alerts |
| **Sprint 2 `[S2]`** | Phases 16–22 | **User Stories #2 & #3:** RabbitMQ 6-queue notifications, simulated Leaflet GPS map, JSONB Damage Inspections, FastAPI AI 14-day forecast + NVIDIA NIM pricing console, parallel `Task.WhenAll` KPI Dashboard, OLAP `ROLLUP`/`CUBE`/`GROUPING SETS` Reports + CSV, Landing & Reviews |
| **Hardening `[X]`** | Phases 22A–26A | Gmail SMTP 6-digit OTP (`OTP-1`), QuestPDF Rule 46 GST PDF invoices + auto-emailed attachments (`PDF-3`), responsive Kendo/Wizard overhaul, WCAG AA & motion pass, OWASP Top 10 / API / LLM audit, 33 xUnit tests, zero-credential Git reset & full Docs |

### Git Branching & Secret Hygiene
* **Branches:** `main` holds verified milestone builds; feature work uses `feature/<sprint>-<module>`; bug fixes use `fix/<issue>`.
* **Strict Secret Separation:** All 6 `.NET` runtime secrets live in `dotnet user-secrets` (`ridenow-enterprise-api-secrets-2026`); `NVIDIA_API_KEY` lives exclusively in gitignored `AI/.env`.

### Project Documentation Index
| Document | Contents |
|---|---|
| [`Docs/Database_Dictionary.md`](Docs/Database_Dictionary.md) | Text ERD, 3NF proof, `c_blockend` GiST exclusion design, 21-table column dictionary, 12-index matrix, 3 live PostgreSQL 18.6 `EXPLAIN ANALYZE` proofs, `pg_dump` backup commands |
| [`Docs/Api_Endpoints.md`](Docs/Api_Endpoints.md) | Complete 19-controller REST API reference, Phase 22A OTP/PDF routes, Python AI routes, `ApiResponse<T>` envelope, Kibana Dev Tools & Redis CLI snippets |
| [`Docs/Security_Checklist.md`](Docs/Security_Checklist.md) | OWASP Top 10:2021/2025, OWASP API Top 10:2023 & LLM01 matrix, module threat notes, Kendo CSP `unsafe-eval` & `sessionStorage` trade-offs, CSRF rationale |
| [`Docs/Demo_Script.md`](Docs/Demo_Script.md) | Timed 15-minute live evaluation walkthrough mapped to all 3 User Stories |