# RideNow — 15-Minute Live Evaluation & Demo Script

**Context:** Live evaluation walkthrough.  
**Demo Accounts (BCrypt Work Factor 12):**
* **Admin:** `admin@ridenow.in` / `Admin@RideNow2026`
* **Customer:** `aarav.patel@ridenow.in` / `Customer@RideNow2026`

---

## Pre-Demo Reset & Launch Checklist (Run 5 Minutes Before Evaluation)

1. Verify native Windows Services (`postgresql-x64-18`, `Redis`, `RabbitMQ`) are `Running`.
2. Optional clean DB reset:

       Set-Location <REPO_PATH>
       psql -U postgres -h localhost -d ridenow -f DB\99_Reset.sql

3. Start the 5 local terminals in order:
   * Terminal 1 (Elasticsearch): `cd C:\Elastic\elasticsearch-8.3.2\bin ; .\elasticsearch`
   * Terminal 2 (Kibana): `cd C:\Elastic\kibana-8.3.2\bin ; .\kibana`
   * Terminal 3 (Python AI): `cd <REPO_PATH>\AI ; .\.venv\Scripts\Activate.ps1 ; uvicorn app.main:app --host 127.0.0.1 --port 8001`
   * Terminal 4 (API): `cd <REPO_PATH>\API ; dotnet run --launch-profile https`
   * Terminal 5 (MVC): `cd <REPO_PATH>\MVC ; dotnet run --launch-profile https`
4. Open browser tabs: `https://localhost:7201`, `https://localhost:7101/swagger`, `http://localhost:15672`, and Gmail inbox.

---

## Timed 15-Minute Walkthrough

### Minute 00:00–02:00 — Architecture, Editorial Design & Landing Page
* Open `https://localhost:7201` (Landing Page): highlight the **Sanzo Wada Cossack Green + Olive Buff** palette, self-hosted Fraunces/Manrope typography, golden-hour hero, animated dashed road-line divider, CountUp fleet KPIs, Redis popular vehicles, and Light/Dark theme toggle.
* Point out **User Story Coverage** across strict 3-tier `.NET 8` (`MVC` -> `API` + Services + Workers -> `Repositories` raw `Npgsql`), zero EF, zero external CDNs.

### Minute 02:00–06:00 — User Story #1: Smart Search, Live GST Quote, 4-Step Booking Wizard, Luhn Payment & Gmail PDF Invoice
* Navigate to `/Catalog/Index`:
  * Type a typo **`Hyndai Creta`** in the Elasticsearch search box -> demonstrate typo-tolerant `multi_match` + live facet counts + autocomplete + custom `kendoCityLocationPicker` + `kendoRangeSlider`.
* Click **Inspect specs & live quote** -> `/Catalog/Details/17`:
  * Show Swiper gallery, JSONB specification chips, and live `fn_price_quote` calculator. Enter promo code **`GUJARAT10`** and switch between Daily / Weekly to show instant 9% CGST + 9% SGST + refundable deposit recalculation.
* Sign in at `/Account/Login` as `aarav.patel@ridenow.in` (mention `/Account/Register` & `/Account/ForgotPassword` 6-digit Gmail OTP protection).
* Complete the **4-Step Booking Wizard** (`/Booking/Wizard`):
  * Step 1: Confirm dates & Gujarat hub -> Step 2: Select **Zero-Dep Shield** + `GUJARAT10` -> Step 3: Verify Driver DOB & Indian license -> Step 4: Show **10-minute Redis `SET NX` Hold countdown timer**.
  * Select **Card** and type invalid Luhn card `4111111111111112` -> rejected immediately with coding standards message. Enter valid Luhn card `4111111111111111` (or UPI `aarav.patel@okaxis`) -> confirms booking with zero PAN/CVV saved.
* Land on `/Booking/Receipt/{id}`: click **Download PDF Invoice** (`QuestPDF` Rule 46 GST PDF) and show the **live Gmail confirmation email with the PDF invoice attached**.
* Visit `/Booking/MyBookings`: highlight Extension (`ex_booking_no_overlap` check), Policy Cancellation preview, and Completed-Trip Reviews.

### Minute 06:00–09:00 — User Story #2: AI Dynamic Pricing & 14-Day Demand Forecast Console
* Sign out and sign in as **Admin** (`admin@ridenow.in` / `Admin@RideNow2026`) -> lands on `/Dashboard/Index`.
* Open `/Ai/Index`:
  * Select **SUV**, show the **Chart.js 14-day demand forecast**, holdout **MAPE %**, and **Source Badge** (`NVIDIA NIM: nemotron-3.5-bolt-e4b` vs. `Deterministic Rules Fallback`).
  * Click **Recommend price** -> inspect the clamped `[0.80x–1.60x]` multiplier, executive rationale, and Gujarat hub allocation advice.
  * Click **Accept & Apply Rate Rule** -> explain that `AiInsightService` writes an active `AiRecommended` rule into `t_pricingrule`, invalidates Redis pricing caches, logs `t_auditlog`, and updates customer quotes immediately.

### Minute 09:00–13:00 — User Story #3: Executive KPI Dashboard, Live Gujarat GPS Map, Maintenance, Inspections & OLAP Reports
* **KPI Dashboard (`/Dashboard/Index`):** Highlight single parallel `Task.WhenAll` summary call, CountUp KPIs, Chart.js 12-month Revenue vs. Maintenance Cost, Category Revenue Share doughnut (toggle Dark Mode to show live Chart & Kendo recoloring!), Redis leaderboard, and server-paged `t_auditlog` grid.
* **Live Fleet GPS Map (`/Fleet/Index`):** Show Leaflet + OpenStreetMap Gujarat highway corridors with markers moving smoothly every 5s from Redis hashes (`vehicle:pos:*`). Click **Trigger Alert** -> show instant RabbitMQ `fleet.alert` toast, pulsing marker, and navbar bell unread badge incrementing.
* **Inventory & Maintenance (`/Inventory/Index`, `/Maintenance/Index`):** Highlight server-paged Kendo Grids, custom `kendoCityLocationPicker` popup, automated `vw_maintenancedue` alerts, and `spr_maintenance_schedule` blocking vehicles from booking.
* **Damage Inspections (`/Inspection/Index`):** Show Check-Out vs. Check-In side-by-side comparison modal and GIN JSONB severity filtering.
* **OLAP Reports (`/Report/Index`):** Show PostgreSQL `GROUP BY ROLLUP`, `CUBE`, and `GROUPING SETS` grids and click **Export CSV** to download a formula-injection-safe `.csv`.

### Minute 13:00–15:00 — Security, Automated Tests & Q&A Proof
* Show `/swagger` (Bearer Authorize button + all 19 controllers), RabbitMQ Management UI (`http://localhost:15672` showing `ridenow.events`, `ridenow.dlx`, and 7 durable queues), and mention `Docs/Security_Checklist.md`, `Docs/Database_Dictionary.md` (`EXPLAIN ANALYZE` proofs), and `dotnet test` (33/33 xUnit tests passing).