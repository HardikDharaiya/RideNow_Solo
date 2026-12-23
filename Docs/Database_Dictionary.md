# RideNow — PostgreSQL 18 Database Dictionary & 3NF Design Specification

**Database Name:** `ridenow`  
**Engine:** PostgreSQL 18.6 (`x86_64-windows`)  
**Required Extension:** `btree_gist` (v1.8)  
**Standards Authority:** Project SQL naming standards

---

## 1. Text Entity-Relationship Diagram (ERD)

    +-------------------+       1:N       +-----------------------+
    |      t_user       |---------------->|    t_refreshtoken     |
    | (pk_user:         |                 | (fk_refreshtoken_user)|
    |  c_userid)        |                 +-----------------------+
    +-------------------+
      |        |        |
      | 1:N    | 1:N    +---------------------------+
      |        +------------------------+           |
      v                                 v           v 1:N
    +-------------------+       1:N   +---------------+   +-------------------+
    |     t_booking     |------------>|   t_payment   |   |  t_notification   |
    | (pk_booking:      |             +---------------+   +-------------------+
    |  c_bookingid)     |
    |  EXCLUDE gist     |       1:N   +---------------+   +-------------------+
    |  (c_vehicleid,    |------------>| t_inspection  |   |    t_auditlog     |
    |   tstzrange(      |             +---------------+   +-------------------+
    |   c_pickuptimestamp,
    |   c_blockend))    |       1:1   +---------------+
    +-------------------+------------>|   t_review    |
      ^        ^                      +---------------+
      | N:1    | N:1
      |        +------------------------+
      |                                 |
    +-------------------+       N:1   +-------------------+
    |     t_vehicle     |------------>|    t_location     |
    | (pk_vehicle:      |             | (pk_location:     |
    |  c_vehicleid)     |             |  c_locationid)    |
    |  JSONB: c_specs,  |             +-------------------+
    |         c_features|
    +-------------------+
      |        |        |
      | 1:N    | 1:N    | 1:N
      v        v        v
    +----------------+ +-------------------+ +-------------------+
    |t_vehicleimage  | | t_maintenancejob  | |    t_telemetry    |
    +----------------+ +-------------------+ | (Range Partitioned|
                                ^            |  by c_recordedat) |
                                | N:1        +-------------------+
                       +-------------------+
                       | t_maintenanceplan |
                       +-------------------+
                                ^
                                | N:1
    +-------------------+-------+
    |    t_category     |
    | (pk_category:     |---- 1:N ---> t_ratecard
    |  c_categoryid)    |---- 1:N ---> t_pricingrule
    |                   |---- 1:N ---> t_aiinsight
    |                   |---- 1:N ---> t_demandhistory
    +-------------------+

    Standalone / Reference Tables:
    - t_promotion (pk_promotion: c_promotionid; referenced optionally by t_booking)
    - t_policy    (pk_policy:    c_policyid;    unique key-value system parameters)

---

## 2. Third Normal Form (3NF) Normalization Justification

1. **First Normal Form (1NF — Atomic Values & Primary Keys):**
   - Every table defines a surrogate primary key (`GENERATED ALWAYS AS IDENTITY`) named `c_<entity>id` with constraint `pk_<entity>`.
   - Repeating groups of vehicle photographs are extracted into `t_vehicleimage` (`1:N` from `t_vehicle`).
   - Semi-structured, category-dependent vehicle attributes (`c_specs` and `c_features` on `t_vehicle`) and inspection damage checklists (`c_damagelist` on `t_inspection`) use native PostgreSQL `JSONB` columns indexed with GIN, avoiding sparse nullable columns while supporting typed containment (`@>`) queries.
2. **Second Normal Form (2NF — Full Functional Dependency):**
   - Every non-key attribute depends on the whole primary key.
   - Category-level base rates are separated into `t_ratecard` (`c_categoryid`) rather than duplicated across individual vehicles in `t_vehicle`.
   - Pickup/return city, address, and GPS coordinates are stored once in `t_location` and referenced via foreign keys (`c_locationid`, `c_pickuplocationid`, `c_returnlocationid`).
3. **Third Normal Form (3NF — No Transitive Dependencies):**
   - Non-key columns never depend on other non-key columns. Customer name, email, mobile number, and driving license reside solely in `t_user`, referenced by `c_userid` in `t_booking`.
   - In `t_booking` and `t_payment`, financial snapshot columns (`c_baserate`, `c_discountamount`, `c_gstamount`, `c_depositamount`, `c_totalamount`, and `c_blockend`) are intentionally persisted as **point-in-time historical facts** so that later edits to `t_ratecard`, `t_promotion`, or `t_policy` never corrupt historical tax invoices or active GiST exclusion ranges.

---

## 3. Double-Booking Exclusion Design (`btree_gist`)

PostgreSQL `EXCLUDE USING gist` requires every expression inside the index definition to be `IMMUTABLE`. Because adding an `interval` to a `timestamptz` depends on timezone rules and is `STABLE` rather than `IMMUTABLE`, `t_booking` stores an explicit `TIMESTAMPTZ` column `c_blockend` (populated by `spr_booking_create` and booking extension routines as `c_returntimestamp + turnaround_buffer`).

    CONSTRAINT ex_booking_no_overlap EXCLUDE USING gist
    (
        c_vehicleid WITH =,
        tstzrange(c_pickuptimestamp, c_blockend, '[)') WITH &&
    )
    WHERE (c_status IN ('Pending', 'Confirmed', 'Active'))

This guarantees at the storage engine level that two active bookings for the same vehicle can never overlap, even under concurrent transactions.

---

## 4. Complete Table, Column, Constraint & Default Dictionary

*(Note: PostgreSQL does not support named `DEFAULT` constraints (`df_`), so every column default is documented in the **Default Value** column below per Section 6.3.)*

### 4.1 `t_user` (Customer and Admin Accounts)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_userid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_user` |
| `c_fullname` | `VARCHAR(100)` | `NOT NULL` | None | Full legal name |
| `c_email` | `VARCHAR(150)` | `NOT NULL` | None | `uq_user_email`; expression index `LOWER(c_email)` |
| `c_passwordhash` | `VARCHAR(255)` | `NOT NULL` | None | BCrypt work factor 12 hash |
| `c_mobile` | `VARCHAR(15)` | `NOT NULL` | None | Indian 10-digit mobile |
| `c_role` | `VARCHAR(20)` | `NOT NULL` | `'Customer'` | `ck_user_role`: `IN ('Customer', 'Admin')` |
| `c_dateofbirth` | `DATE` | `NULL` | `NULL` | Verified for minimum age policy |
| `c_drivinglicensenumber` | `VARCHAR(30)` | `NULL` | `NULL` | Format `GJ0520180012345` |
| `c_licenseexpiry` | `DATE` | `NULL` | `NULL` | Must be `>= c_returntimestamp::date` |
| `c_address` | `VARCHAR(300)` | `NULL` | `NULL` | Residential address |
| `c_profileimage` | `VARCHAR(255)` | `NULL` | `NULL` | GUID filename in `/uploads` |
| `c_failedloginattempts` | `INTEGER` | `NOT NULL` | `0` | `ck_user_failedattempts`: `>= 0` |
| `c_lockoutend` | `TIMESTAMPTZ` | `NULL` | `NULL` | Set to `NOW() + 15 min` on 5th failed login |
| `c_isactive` | `BOOLEAN` | `NOT NULL` | `TRUE` | Account active flag |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC creation timestamp |
| `c_updatedat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC update timestamp |

### 4.2 `t_refreshtoken` (Rotating JWT Refresh Tokens)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_refreshtokenid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_refreshtoken` |
| `c_userid` | `INTEGER` | `NOT NULL` | None | `fk_refreshtoken_user` -> `t_user(c_userid)` |
| `c_tokenhash` | `VARCHAR(128)` | `NOT NULL` | None | `uq_refreshtoken_hash` (SHA-256 hex/Base64) |
| `c_expiresat` | `TIMESTAMPTZ` | `NOT NULL` | None | 7-day expiration |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | Token issue time |
| `c_revokedat` | `TIMESTAMPTZ` | `NULL` | `NULL` | Populated when consumed or revoked |
| `c_replacedbytokenhash` | `VARCHAR(128)` | `NULL` | `NULL` | Tracks rotation chain for reuse detection |
| `c_createdbyip` | `VARCHAR(45)` | `NULL` | `NULL` | Client IPv4/IPv6 |

### 4.3 `t_category` (Vehicle Categories)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_categoryid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_category` |
| `c_categoryname` | `VARCHAR(50)` | `NOT NULL` | None | `uq_category_name` (`Economy`, `Sedan`, `SUV`, `Luxury`, `Van`) |
| `c_description` | `VARCHAR(300)` | `NOT NULL` | None | Editorial category summary |
| `c_depositpercent` | `NUMERIC(5,2)` | `NOT NULL` | `15.00` | `ck_category_deposit`: `BETWEEN 0 AND 100` |
| `c_isactive` | `BOOLEAN` | `NOT NULL` | `TRUE` | Active flag |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC creation timestamp |

### 4.4 `t_location` (Gujarat Pickup & Dropoff Hubs)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_locationid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_location` |
| `c_locationname` | `VARCHAR(100)` | `NOT NULL` | None | `uq_location_name` (e.g., `Surat Airport Hub`) |
| `c_city` | `VARCHAR(60)` | `NOT NULL` | None | City (`Surat`, `Ahmedabad`, `Vadodara`, `Rajkot`, etc.) |
| `c_address` | `VARCHAR(250)` | `NOT NULL` | None | Full hub street address |
| `c_pincode` | `VARCHAR(10)` | `NOT NULL` | None | 6-digit Gujarat PIN code |
| `c_latitude` | `NUMERIC(9,6)` | `NOT NULL` | None | `ck_location_lat`: `BETWEEN -90 AND 90` |
| `c_longitude` | `NUMERIC(9,6)` | `NOT NULL` | None | `ck_location_lng`: `BETWEEN -180 AND 180` |
| `c_contactphone` | `VARCHAR(20)` | `NOT NULL` | None | Hub desk phone number |
| `c_isactive` | `BOOLEAN` | `NOT NULL` | `TRUE` | Active flag |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC creation timestamp |

### 4.5 `t_vehicle` (Fleet Inventory & JSONB Specifications)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_vehicleid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_vehicle` |
| `c_categoryid` | `INTEGER` | `NOT NULL` | None | `fk_vehicle_category` -> `t_category(c_categoryid)` |
| `c_locationid` | `INTEGER` | `NOT NULL` | None | `fk_vehicle_location` -> `t_location(c_locationid)` |
| `c_registrationnumber` | `VARCHAR(20)` | `NOT NULL` | None | `uq_vehicle_plate` (`GJ-05-AB-1234`) |
| `c_brand` | `VARCHAR(60)` | `NOT NULL` | None | Manufacturer (`Maruti Suzuki`, `Hyundai`, `Tata`, `Toyota`, `Mahindra`) |
| `c_modelname` | `VARCHAR(80)` | `NOT NULL` | None | Model name |
| `c_manufactureyear` | `INTEGER` | `NOT NULL` | None | `ck_vehicle_year`: `BETWEEN 2018 AND 2030` |
| `c_color` | `VARCHAR(40)` | `NOT NULL` | None | Exterior paint finish |
| `c_status` | `VARCHAR(20)` | `NOT NULL` | `'Available'` | `ck_vehicle_status`: `IN ('Available', 'Rented', 'Maintenance', 'Retired')` |
| `c_mileagekm` | `INTEGER` | `NOT NULL` | `0` | `ck_vehicle_mileage`: `>= 0` |
| `c_lastservicemileagekm` | `INTEGER` | `NOT NULL` | `0` | `ck_vehicle_lastservicemileage`: `>= 0` |
| `c_lastservicedate` | `DATE` | `NOT NULL` | `CURRENT_DATE` | Date of last completed service |
| `c_fuelpercent` | `INTEGER` | `NOT NULL` | `100` | `ck_vehicle_fuel`: `BETWEEN 0 AND 100` |
| `c_primaryimage` | `VARCHAR(255)` | `NULL` | `NULL` | Primary photo path or placeholder |
| `c_specs` | `JSONB` | `NOT NULL` | `'{}'::jsonb` | `{ "transmission", "fuelType", "seats", "luggageBags", "mileageKmpl", "horsepower" }` |
| `c_features` | `JSONB` | `NOT NULL` | `'[]'::jsonb` | JSON array of feature strings |
| `c_isactive` | `BOOLEAN` | `NOT NULL` | `TRUE` | Soft-delete / active inventory flag |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC creation timestamp |
| `c_updatedat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC update timestamp |

### 4.6 `t_vehicleimage` (Vehicle Gallery Images)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_vehicleimageid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_vehicleimage` |
| `c_vehicleid` | `INTEGER` | `NOT NULL` | None | `fk_vehicleimage_vehicle` -> `t_vehicle(c_vehicleid)` |
| `c_imagepath` | `VARCHAR(255)` | `NOT NULL` | None | GUID filename under `/uploads` or `/assets/vehicles` |
| `c_caption` | `VARCHAR(120)` | `NULL` | `NULL` | Accessible alt text caption |
| `c_sortorder` | `INTEGER` | `NOT NULL` | `1` | Gallery display order |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC creation timestamp |

### 4.7 `t_ratecard` (Category Base Rates)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_ratecardid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_ratecard` |
| `c_categoryid` | `INTEGER` | `NOT NULL` | None | `fk_ratecard_category`, `uq_ratecard_category` |
| `c_hourlyrate` | `NUMERIC(12,2)` | `NOT NULL` | None | `ck_ratecard_hourly`: `> 0` |
| `c_dailyrate` | `NUMERIC(12,2)` | `NOT NULL` | None | `ck_ratecard_daily`: `> 0` |
| `c_weeklyrate` | `NUMERIC(12,2)` | `NOT NULL` | None | `ck_ratecard_weekly`: `> 0` |
| `c_extrakmrate` | `NUMERIC(12,2)` | `NOT NULL` | `12.00` | `ck_ratecard_extrakm`: `>= 0` |
| `c_includedkmperday` | `INTEGER` | `NOT NULL` | `250` | `ck_ratecard_includedkm`: `> 0` |
| `c_updatedat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC update timestamp |

### 4.8 `t_pricingrule` (Dynamic, Seasonal, Weekend & AI Multipliers)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_pricingruleid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_pricingrule` |
| `c_categoryid` | `INTEGER` | `NULL` | `NULL` | `fk_pricingrule_category` (`NULL` = applies to all categories) |
| `c_rulename` | `VARCHAR(100)` | `NOT NULL` | None | Descriptive rule name |
| `c_ruletype` | `VARCHAR(30)` | `NOT NULL` | None | `ck_pricingrule_type`: `IN ('Weekend', 'Festival', 'Demand', 'LongDuration', 'AiRecommended')` |
| `c_multiplier` | `NUMERIC(5,2)` | `NOT NULL` | `1.00` | `ck_pricingrule_multiplier`: `BETWEEN 0.50 AND 2.50` |
| `c_startdate` | `DATE` | `NULL` | `NULL` | Optional seasonal start date |
| `c_enddate` | `DATE` | `NULL` | `NULL` | `ck_pricingrule_dates`: `c_enddate IS NULL OR c_enddate >= c_startdate` |
| `c_mindurationdays` | `INTEGER` | `NULL` | `NULL` | Optional threshold for long-term discount |
| `c_priority` | `INTEGER` | `NOT NULL` | `1` | Rule evaluation priority |
| `c_isactive` | `BOOLEAN` | `NOT NULL` | `TRUE` | Active flag |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC creation timestamp |

### 4.9 `t_promotion` (Promotional Offer Codes)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_promotionid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_promotion` |
| `c_promocode` | `VARCHAR(30)` | `NOT NULL` | None | `uq_promotion_code` (uppercase code, e.g., `GUJARAT10`) |
| `c_description` | `VARCHAR(200)` | `NOT NULL` | None | Offer terms description |
| `c_discountpercent` | `NUMERIC(5,2)` | `NOT NULL` | None | `ck_promotion_percent`: `BETWEEN 1.00 AND 50.00` |
| `c_maxdiscountamount` | `NUMERIC(12,2)` | `NOT NULL` | None | `ck_promotion_maxdiscount`: `>= 0` |
| `c_minbookingamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `ck_promotion_minbooking`: `>= 0` |
| `c_validfrom` | `TIMESTAMPTZ` | `NOT NULL` | None | Start of validity |
| `c_validto` | `TIMESTAMPTZ` | `NOT NULL` | None | `ck_promotion_dates`: `c_validto > c_validfrom` |
| `c_usagelimit` | `INTEGER` | `NOT NULL` | `500` | `ck_promotion_limit`: `> 0` |
| `c_usedcount` | `INTEGER` | `NOT NULL` | `0` | `ck_promotion_used`: `>= 0` |
| `c_isactive` | `BOOLEAN` | `NOT NULL` | `TRUE` | Active flag |

### 4.10 `t_policy` (System Rental Policy Parameters)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_policyid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_policy` |
| `c_policykey` | `VARCHAR(60)` | `NOT NULL` | None | `uq_policy_key` (`MIN_DRIVER_AGE`, `FREE_CANCEL_HOURS`, `CANCEL_FEE_PERCENT`, `BUFFER_MINUTES`, `GST_PERCENT`, `LATE_FEE_PER_HOUR`, `MAX_RENTAL_DAYS`) |
| `c_policyvalue` | `VARCHAR(100)` | `NOT NULL` | None | Configured value string |
| `c_description` | `VARCHAR(250)` | `NOT NULL` | None | Admin guidance text |
| `c_updatedat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC update timestamp |

### 4.11 `t_booking` (Customer Reservations with GiST Exclusion)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_bookingid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_booking` |
| `c_bookingreference` | `VARCHAR(30)` | `NOT NULL` | None | `uq_booking_reference` (`RN-2026-00001`) |
| `c_userid` | `INTEGER` | `NOT NULL` | None | `fk_booking_user` -> `t_user(c_userid)` |
| `c_vehicleid` | `INTEGER` | `NOT NULL` | None | `fk_booking_vehicle` -> `t_vehicle(c_vehicleid)` |
| `c_pickuplocationid` | `INTEGER` | `NOT NULL` | None | `fk_booking_pickuplocation` -> `t_location(c_locationid)` |
| `c_returnlocationid` | `INTEGER` | `NOT NULL` | None | `fk_booking_returnlocation` -> `t_location(c_locationid)` |
| `c_promotionid` | `INTEGER` | `NULL` | `NULL` | `fk_booking_promotion` -> `t_promotion(c_promotionid)` |
| `c_rentaltype` | `VARCHAR(20)` | `NOT NULL` | `'Daily'` | `ck_booking_rentaltype`: `IN ('Hourly', 'Daily', 'LongTerm')` |
| `c_pickuptimestamp` | `TIMESTAMPTZ` | `NOT NULL` | None | Reservation start UTC |
| `c_returntimestamp` | `TIMESTAMPTZ` | `NOT NULL` | None | `ck_booking_dates`: `c_returntimestamp > c_pickuptimestamp` |
| `c_blockend` | `TIMESTAMPTZ` | `NOT NULL` | None | `ck_booking_blockend`: `c_blockend >= c_returntimestamp`; used in `ex_booking_no_overlap` |
| `c_actualreturntimestamp` | `TIMESTAMPTZ` | `NULL` | `NULL` | Populated on Check-In |
| `c_baserate` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` |
| `c_extrasamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` |
| `c_discountamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` |
| `c_gstamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` (18% GST) |
| `c_depositamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` (refundable deposit) |
| `c_totalamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` |
| `c_cancellationfee` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` |
| `c_refundamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` |
| `c_extrasjson` | `JSONB` | `NOT NULL` | `'[]'::jsonb` | Selected add-on extras |
| `c_status` | `VARCHAR(20)` | `NOT NULL` | `'Pending'` | `ck_booking_status`: `IN ('Pending', 'Confirmed', 'Active', 'Completed', 'Cancelled')` |
| `c_cancellationreason` | `VARCHAR(250)` | `NULL` | `NULL` | Optional reason on cancel |
| `c_createdat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC creation timestamp |
| `c_updatedat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | UTC update timestamp |

### 4.12 `t_payment` (Simulated Multi-Gateway Transactions & GST Invoices)
| Column | Data Type | Nullable | Default Value | Constraints & Notes |
|---|---|---|---|---|
| `c_paymentid` | `INTEGER` | `NOT NULL` | `GENERATED ALWAYS AS IDENTITY` | `pk_payment` |
| `c_bookingid` | `INTEGER` | `NOT NULL` | None | `fk_payment_booking` -> `t_booking(c_bookingid)` |
| `c_idempotencykey` | `VARCHAR(80)` | `NOT NULL` | None | `uq_payment_idempotency` |
| `c_invoicenumber` | `VARCHAR(40)` | `NOT NULL` | None | `uq_payment_invoice` (`INV-RN-2026-00001`) |
| `c_gateway` | `VARCHAR(20)` | `NOT NULL` | None | `ck_payment_gateway`: `IN ('UPI', 'Card', 'Wallet')` |
| `c_paymentmethoddetail` | `VARCHAR(80)` | `NOT NULL` | None | Masked detail (`Visa •••• 1111` or `user@upi`; never full PAN) |
| `c_gatewaytoken` | `VARCHAR(100)` | `NOT NULL` | None | Simulated gateway transaction token |
| `c_amount` | `NUMERIC(12,2)` | `NOT NULL` | None | `ck_payment_amount`: `>= 0` |
| `c_cgstamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` (9% CGST) |
| `c_sgstamount` | `NUMERIC(12,2)` | `NOT NULL` | `0.00` | `>= 0` (9% SGST) |
| `c_status` | `VARCHAR(20)` | `NOT NULL` | `'Completed'` | `ck_payment_status`: `IN ('Pending', 'Completed', 'Refunded')` |
| `c_paidat` | `TIMESTAMPTZ` | `NOT NULL` | `CURRENT_TIMESTAMP` | Payment timestamp |

### 4.13 `t_maintenanceplan` & 4.14 `t_maintenancejob`
* **`t_maintenanceplan`:** `c_maintenanceplanid` (`pk_maintenanceplan`), `c_categoryid` (`fk_maintenanceplan_category`), `c_planname`, `c_intervalkm` (`> 0`), `c_intervaldays` (`> 0`), `c_estimatedcost` (`NUMERIC(12,2) >= 0`), `c_checklistjson` (`JSONB`), `c_isactive` (`DEFAULT TRUE`).
* **`t_maintenancejob`:** `c_maintenancejobid` (`pk_maintenancejob`), `c_vehicleid` (`fk_maintenancejob_vehicle`), `c_maintenanceplanid` (`fk_maintenancejob_plan`, nullable), `c_jobtype` (`IN ('Preventative', 'InspectionRepair', 'Emergency')`), `c_description`, `c_scheduleddate`, `c_completeddate` (nullable), `c_odometeratservice` (`>= 0`), `c_actualcost` (`NUMERIC(12,2) DEFAULT 0.00`), `c_workshopname`, `c_status` (`IN ('Scheduled', 'InProgress', 'Completed', 'Cancelled')`), `c_createdat` (`DEFAULT CURRENT_TIMESTAMP`).

### 4.15 `t_inspection`, 4.16 `t_notification`, 4.17 `t_review`, 4.18 `t_auditlog`, 4.19 `t_aiinsight`, 4.20 `t_demandhistory`, 4.21 `t_telemetry`
* **`t_inspection`:** `c_inspectionid` (`pk_inspection`), `c_bookingid` (`fk_inspection_booking`), `c_vehicleid` (`fk_inspection_vehicle`), `c_inspectedbyuserid` (`fk_inspection_user`), `c_inspectiontype` (`IN ('CheckOut', 'CheckIn')`), `c_odometerkm` (`>= 0`), `c_fuelpercent` (`BETWEEN 0 AND 100`), `c_damagelist` (`JSONB DEFAULT '[]'::jsonb`), `c_photofiles` (`JSONB DEFAULT '[]'::jsonb`), `c_estimatedrepairtotal` (`NUMERIC(12,2) DEFAULT 0.00`), `c_notes`, `c_createdat` (`DEFAULT CURRENT_TIMESTAMP`).
* **`t_notification`:** `c_notificationid` (`pk_notification`), `c_userid` (`fk_notification_user`, nullable for broadcast admin alerts), `c_targetrole` (`VARCHAR(20)`), `c_eventtype` (`VARCHAR(40)`), `c_title`, `c_message`, `c_isread` (`BOOLEAN DEFAULT FALSE`), `c_createdat` (`DEFAULT CURRENT_TIMESTAMP`).
* **`t_review`:** `c_reviewid` (`pk_review`), `c_bookingid` (`fk_review_booking`, `uq_review_booking`), `c_userid` (`fk_review_user`), `c_vehicleid` (`fk_review_vehicle`), `c_rating` (`ck_review_rating`: `BETWEEN 1 AND 5`), `c_comment` (`VARCHAR(600)`), `c_createdat` (`DEFAULT CURRENT_TIMESTAMP`).
* **`t_auditlog`:** `c_auditlogid` (`pk_auditlog`), `c_userid` (nullable), `c_action` (`VARCHAR(80)`), `c_entityname` (`VARCHAR(60)`), `c_entityid` (`VARCHAR(40)`), `c_oldvalues` (`JSONB`), `c_newvalues` (`JSONB`), `c_ipaddress` (`VARCHAR(45)`), `c_correlationid` (`VARCHAR(64)`), `c_createdat` (`DEFAULT CURRENT_TIMESTAMP`).
* **`t_aiinsight`:** `c_aiinsightid` (`pk_aiinsight`), `c_categoryid` (`fk_aiinsight_category`), `c_insighttype` (`IN ('DynamicPricing', 'DemandForecast')`), `c_recommendedmultiplier` (`NUMERIC(5,2)` `BETWEEN 0.80 AND 1.60`), `c_recommendeddailyrate` (`NUMERIC(12,2)`), `c_predicteddemandscore` (`NUMERIC(5,2)`), `c_mapepercent` (`NUMERIC(5,2)`), `c_rationale` (`TEXT`), `c_allocationadvice` (`TEXT`), `c_source` (`IN ('nvidia-nim', 'rules')`), `c_payloadjson` (`JSONB`), `c_status` (`IN ('Pending', 'Accepted', 'Rejected')`), `c_decidedbyuserid` (`fk_aiinsight_user`, nullable), `c_decidedat` (nullable), `c_createdat` (`DEFAULT CURRENT_TIMESTAMP`).
* **`t_demandhistory`:** `c_demandhistoryid` (`pk_demandhistory`), `c_categoryid` (`fk_demandhistory_category`), `c_demanddate` (`DATE`), `c_bookingcount` (`INTEGER >= 0`), `c_utilizationpercent` (`NUMERIC(5,2)`), `c_avgdailyrate` (`NUMERIC(12,2)`), `c_isweekend` (`BOOLEAN`), `c_isfestival` (`BOOLEAN`), with unique composite constraint `uq_demandhistory_cat_date (c_categoryid, c_demanddate)`.
* **`t_telemetry` (Created in `DB/02_Indexes_Views_Functions.sql` as Monthly Range-Partitioned Table):** `c_telemetryid` (`BIGINT GENERATED ALWAYS AS IDENTITY`), `c_vehicleid`, `c_bookingid` (nullable), `c_latitude` (`NUMERIC(9,6)`), `c_longitude` (`NUMERIC(9,6)`), `c_speedkmh` (`NUMERIC(6,2)`), `c_headingdegrees` (`INTEGER`), `c_fuelpercent` (`INTEGER`), `c_odometerkm` (`INTEGER`), `c_statusflag` (`VARCHAR(30)`), `c_recordedat` (`TIMESTAMPTZ NOT NULL`), primary key `(c_telemetryid, c_recordedat)` partitioned by `RANGE (c_recordedat)`.

---

## 5. Specialized Indexes & Verified `EXPLAIN ANALYZE` Proofs (PostgreSQL 18.6)

### 5.1 Index Justification Matrix

| Index Name | Table | Index Type & Definition | Engineering Justification |
|---|---|---|---|
| `ex_booking_no_overlap` | `t_booking` | **GiST Exclusion** `(c_vehicleid WITH =, tstzrange(c_pickuptimestamp, c_blockend, '[)') WITH &&) WHERE (c_status IN ('Pending', 'Confirmed', 'Active'))` | Prevents overlapping vehicle reservations at the database storage engine level and accelerates date-range availability conflict checks. |
| `ix_vehicle_specs_gin` | `t_vehicle` | **GIN (`jsonb_path_ops`)** `(c_specs jsonb_path_ops)` | Accelerates JSONB `@>` containment queries filtering vehicles by transmission, fuel type, and seating capacity. |
| `ix_vehicle_features_gin` | `t_vehicle` | **GIN** `(c_features)` | Accelerates JSONB array containment filtering on vehicle feature lists. |
| `ix_vehicle_available` | `t_vehicle` | **Partial B-Tree** `(c_categoryid, c_locationid, c_vehicleid) WHERE (c_status = 'Available' AND c_isactive = TRUE)` | Indexes only bookable vehicles, shrinking index footprint and speeding up catalog availability queries by hub and category. |
| `ix_user_email_lower` | `t_user` | **Unique Expression B-Tree** `(LOWER(c_email))` | Enforces case-insensitive email uniqueness and provides O(log N) login lookup on `LOWER(c_email) = LOWER(@email)`. |
| `ix_vehicle_plate` | `t_vehicle` | **Unique Expression B-Tree** `(UPPER(c_registrationnumber))` | Guarantees case-insensitive uniqueness of Indian RTO registration plates. |
| `ix_booking_user_dates` | `t_booking` | **Composite B-Tree** `(c_userid, c_pickuptimestamp DESC, c_status)` | Supports customer "My Bookings" sorted chronologically without an explicit sort step. |
| `ix_booking_vehicle_status` | `t_booking` | **Composite B-Tree** `(c_vehicleid, c_status, c_pickuptimestamp, c_blockend)` | Covers vehicle schedule lookups and turnaround checks. |
| `ix_inspection_damagelist_gin` | `t_inspection` | **GIN** `(c_damagelist)` | Enables fast JSONB filtering of inspections by damage severity (`@> '[{"severity":"Critical"}]'`). |
| `ix_notification_user_unread` | `t_notification` | **Partial B-Tree** `(c_userid, c_createdat DESC) WHERE (c_isread = FALSE)` | Powers the 15-second navbar unread badge poll (`COUNT(*)`) with near-zero I/O. |
| `ix_auditlog_entity_createdat` | `t_auditlog` | **Composite B-Tree** `(c_entityname, c_createdat DESC)` | Supports Admin Audit Log filtering by entity and timestamp. |
| `ix_telemetry_recordedat_brin` | `t_telemetry` | **BRIN (Block Range Index)** `(c_recordedat)` | Ultra-compact time-series index across append-only monthly telemetry partitions. |

### 5.2 Proof 1 — GIN Index (`ix_vehicle_specs_gin`) on `JSONB` `@>` Containment
Query:
    EXPLAIN (ANALYZE, COSTS ON)
    SELECT c_vehicleid, c_registrationnumber, c_modelname
    FROM t_vehicle
    WHERE (c_specs @> jsonb_build_object('transmission', 'Automatic', 'fuelType', 'Electric'));

Measured PostgreSQL 18.6 Output:
    Bitmap Heap Scan on t_vehicle  (cost=30.63..46.50 rows=125 width=27) (actual time=0.075..0.181 rows=125.00 loops=1)
      Recheck Cond: (c_specs @> jsonb_build_object('transmission', 'Automatic', 'fuelType', 'Electric'))
      Heap Blocks: exact=14
      Buffers: shared hit=21
      ->  Bitmap Index Scan on ix_vehicle_specs_gin  (cost=0.00..30.60 rows=125 width=0) (actual time=0.060..0.060 rows=125.00 loops=1)
            Index Cond: (c_specs @> jsonb_build_object('transmission', 'Automatic', 'fuelType', 'Electric'))
            Index Searches: 1
            Buffers: shared hit=7
    Planning Time: 3.933 ms
    Execution Time: 0.409 ms

### 5.3 Proof 2 — Partial Index (`ix_vehicle_available`) on Active Available Fleet
Query:
    EXPLAIN (ANALYZE, COSTS ON)
    SELECT c_vehicleid, c_registrationnumber, c_modelname
    FROM t_vehicle
    WHERE (c_categoryid = 1 AND c_locationid = 1 AND c_status = 'Available' AND c_isactive = TRUE);

Measured PostgreSQL 18.6 Output:
    Bitmap Heap Scan on t_vehicle  (cost=9.64..25.96 rows=133 width=27) (actual time=0.018..0.037 rows=133.00 loops=1)
      Recheck Cond: ((c_categoryid = 1) AND (c_locationid = 1) AND ((c_status)::text = 'Available'::text) AND c_isactive)
      Heap Blocks: exact=14
      Buffers: shared hit=16
      ->  Bitmap Index Scan on ix_vehicle_available  (cost=0.00..9.60 rows=133 width=0) (actual time=0.009..0.009 rows=133.00 loops=1)
            Index Cond: ((c_categoryid = 1) AND (c_locationid = 1))
            Index Searches: 1
            Buffers: shared hit=2
    Planning Time: 0.101 ms
    Execution Time: 0.047 ms

### 5.4 Proof 3 — GiST Exclusion Index (`ex_booking_no_overlap`) on `tstzrange` Overlap (`&&`)
Query:
    EXPLAIN (ANALYZE, COSTS ON)
    SELECT c_bookingid, c_bookingreference, c_pickuptimestamp, c_blockend
    FROM t_booking
    WHERE (c_vehicleid = 10 AND tstzrange(c_pickuptimestamp, c_blockend, '[)') && tstzrange('2026-10-11 09:00:00+00'::timestamptz, '2026-10-11 20:00:00+00'::timestamptz, '[)') AND c_status IN ('Pending', 'Confirmed', 'Active'));

Measured PostgreSQL 18.6 Output:
    Index Scan using ex_booking_no_overlap on t_booking  (cost=0.14..8.16 rows=1 width=33) (actual time=0.021..0.021 rows=0.00 loops=1)
      Index Cond: ((c_vehicleid = 10) AND (tstzrange(c_pickuptimestamp, c_blockend, '[)'::text) && '["2026-10-11 14:30:00+05:30","2026-10-12 01:30:00+05:30")'::tstzrange))
      Index Searches: 1
      Buffers: shared hit=2
    Planning Time: 3.262 ms
    Execution Time: 0.028 ms

---

## 6. Database Backup & Restore Commands (`pg_dump` / `pg_restore`)

* **Create Custom-Format Compressed Backup (`DB/ridenow_backup.dump`):**
      pg_dump -h localhost -p 5432 -U postgres -d ridenow -F c -f DB/ridenow_backup.dump
* **Restore from Custom-Format Backup:**
      pg_restore -h localhost -p 5432 -U postgres -d ridenow --clean --if-exists DB/ridenow_backup.dump