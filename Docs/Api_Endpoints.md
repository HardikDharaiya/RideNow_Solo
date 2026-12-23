# RideNow — Complete REST API Endpoints & Verification Reference

**API Base URL:** `https://localhost:7101` (Fallback HTTP: `http://localhost:5101`)  
**Swagger UI (Development Only):** `https://localhost:7101/swagger`  
**Python AI Microservice:** `http://127.0.0.1:8001`  
**Standard Envelope:** Every JSON endpoint returns `ApiResponse<T>` (`success`, `message`, `data`, `errors`). Paged list endpoints return `{ data, total, page, pageSize }` for Kendo UI `serverPaging`.

---

## 1. Complete 19-Controller REST Route Inventory

| Controller | Method & Route | Auth / Role | Purpose |
|---|---|---|---|
| **Lookup** | `GET /api/lookup/health`, `/cities`, `/popular-vehicles` | Anonymous | DB health ping, Redis-cached Gujarat cities (5m TTL), Redis `ZRANGE` most-booked vehicles |
| **Auth** | `POST /api/auth/send-otp`, `/verify-otp`, `/forgot-password` | Anonymous (`AuthPolicy`) | Gmail SMTP 6-digit SHA-256 OTP (5m TTL, max 3 attempts) for Sign-Up, Forgot Password, and Change Password |
| **Auth** | `POST /api/auth/register`, `/login`, `/refresh`, `/logout` | Anonymous / `[Authorize]` | BCrypt-12 auth, 5-attempt / 15m lockout (`423` + `security.alert`), 15m JWT + 7d rotating refresh token with reuse revocation |
| **Profile** | `GET /api/profile`, `PUT /api/profile`, `POST /send-password-otp`, `POST /password`, `POST /photo` | `[Authorize]` | BOLA-safe JWT claim profile CRUD, OTP-verified password change, 5 MB magic-byte GUID photo upload |
| **Category** | `GET /api/category`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | Public Read / `Admin` Write | Vehicle categories with Redis cache-aside (`cache:categories:all`) and write invalidation |
| **Location** | `GET /api/location`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | Public Read / `Admin` Write | 10 Gujarat hubs (`?city=` cascade filter for custom `kendoCityLocationPicker`), Redis cached |
| **Vehicle** | `GET /api/vehicle`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST {id}/images` | Public Read / `Admin` Write | Server-paged & whitelist-sorted inventory, Dedupe plate check, JSONB `c_specs`/`c_features`, Elasticsearch real-time sync |
| **Search** | `GET /api/search/vehicles`, `GET /suggest`, `POST /reindex` | Public (`SearchPolicy`) / `Admin` | Elasticsearch `d_vehicles` `bool` + `multi_match` (`fuzziness: AUTO`) + facet `aggs` + PostgreSQL `tstzrange` date filter |
| **Pricing** | `POST /api/pricing/quote`, `GET/PUT /ratecards`, `GET/POST/PUT /rules`, `GET/POST/PUT /promotions` | Public Quote / `Admin` Write | Live `fn_price_quote` GST & deposit calculator, seasonal/AI multiplier rules, promo validation |
| **Policy** | `GET /api/policy`, `GET {key}`, `PUT {key}` | Public Read / `Admin` Write | Live system parameters (`MIN_DRIVER_AGE`, `FREE_CANCEL_HOURS`, `CANCEL_FEE_PERCENT`, `BUFFER_MINUTES`, `GST_PERCENT`, `MAX_RENTAL_DAYS`) |
| **Booking** | `POST /api/booking/hold`, `POST /`, `GET /my`, `GET {id}`, `POST {id}/cancel`, `POST {id}/extend`, `GET /all`, `PUT {id}/status` | `[Authorize]` / `Admin` | 10-minute Redis `SET NX` hold, `spr_booking_create` ACID + `ex_booking_no_overlap` (`409`), `spr_booking_cancel` fee policy, extension, RabbitMQ events |
| **Payment** | `POST /api/payment/process`, `GET /receipt/{bookingId}`, `GET /receipt/{bookingId}/pdf`, `POST /{bookingId}/refund` | `[Authorize]` / `Admin` | UPI/Card (Luhn)/Wallet mock gateways, `c_idempotencykey` deduplication, BOLA-safe QuestPDF Rule 46 GST invoice PDF + Gmail attachment |
| **Maintenance** | `GET/POST/PUT /api/maintenance/plans`, `GET /due`, `GET/POST /jobs`, `PUT /jobs/{id}/complete` | `Admin` | `vw_maintenancedue` alerts, `spr_maintenance_schedule` vehicle blocking, workshop completion restoring `'Available'` |
| **Inspection** | `GET /api/inspection`, `GET /booking/{bookingId}`, `POST /` | `Admin` | Check-Out/Check-In logs, GIN JSONB `@>` severity filtering, multi-photo evidence, auto-repair job on Major/Critical Check-In |
| **Fleet** | `GET /api/fleet/live`, `GET /{vehicleId}/trail`, `POST /{vehicleId}/simulate-alert` | `Admin` | 5s Redis hash live coordinates (`vehicle:pos:*`), 30s partitioned `t_telemetry` trail, demo `fleet.alert` trigger |
| **Notification** | `GET /api/notification`, `GET /unread-count`, `PUT /{id}/read`, `PUT /read-all` | `[Authorize]` | BOLA-safe user & Admin broadcast alerts consumed from 6 RabbitMQ queues (`ridenow.events` + `ridenow.dlx`) |
| **Review** | `GET /api/review/vehicle/{id}`, `GET /recent`, `POST /` | Public Read / `[Authorize]` Write | Verified completed-booking-only 1–5 star ratings with duplicate `409` guard |
| **Dashboard** | `GET /api/dashboard/summary`, `GET /audit-logs` | `Admin` | Parallel `Task.WhenAll` executive KPIs, 12-month trend, category share, Redis top vehicles, server-paged `t_auditlog` |
| **Report** | `GET /api/report/revenue`, `/utilization`, `/operating-cost`, `/export-csv` | `Admin` | PostgreSQL `ROLLUP`, `CUBE`, `GROUPING SETS`, `RANK()` analytics + formula-injection-safe RFC-4180 CSV download |
| **AI** | `GET /api/ai/forecast/{categoryId}`, `POST /recommend/{categoryId}`, `GET /insights`, `POST /insights/{id}/decision` | `Admin` | 30m Redis-cached 14-day demand forecast, clamped `[0.80, 1.60]` pricing insight, Accept/Reject rule governance |

### Python FastAPI AI Microservice (`http://127.0.0.1:8001`)
* `GET /health` — Service status and active NVIDIA NIM model (`nvidia/nemotron-3.5-bolt-e4b`).
* `POST /demand/forecast` — 14-day category demand & utilization forecast with holdout MAPE.
* `POST /price/recommend` — Dynamic multiplier (`[0.80, 1.60]`), recommended rates, NVIDIA NIM JSON rationale (`source: "nvidia-nim"`), and deterministic `fallback.py` (`source: "rules"`).

---

## 2. Standard `ApiResponse<T>` Sample

    {
      "success": true,
      "message": "The rental price quote and GST breakdown were calculated successfully.",
      "data": {
        "cDurationDays": 2,
        "cAdjustedBaseRate": 6325.00,
        "cDiscountAmount": 632.50,
        "cCgstAmount": 557.33,
        "cSgstAmount": 557.32,
        "cDepositAmount": 1138.50,
        "cTotalAmount": 8445.65
      },
      "errors": []
    }

---

## 3. Kibana Dev Tools & Redis Verification Snippets

### Kibana (`http://localhost:5601/app/dev_tools#/console`)

    GET /d_vehicles/_count

    POST /d_vehicles/_search
    {
      "size": 5,
      "query": {
        "bool": {
          "must": [
            {
              "multi_match": {
                "query": "Hyndai Creta",
                "fields": ["brand^3", "modelName^3", "searchTitle^2", "city^2"],
                "fuzziness": "AUTO"
              }
            }
          ],
          "filter": [
            { "term": { "status": "Available" } }
          ]
        }
      },
      "aggs": {
        "by_category": { "terms": { "field": "categoryName", "size": 10 } },
        "by_fuel": { "terms": { "field": "fuelType", "size": 10 } }
      }
    }

### Native Windows Redis CLI Checks

    redis-cli KEYS "*"
    redis-cli TTL cache:categories:all
    redis-cli ZREVRANGE leaderboard:vehicles:booked 0 4 WITHSCORES
    redis-cli HGETALL vehicle:pos:1