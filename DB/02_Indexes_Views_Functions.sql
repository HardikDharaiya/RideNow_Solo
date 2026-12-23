SET client_encoding = 'UTF8';
SET timezone = 'UTC';
SET client_min_messages = WARNING;

DROP TRIGGER IF EXISTS tr_vehicle_logstatuschange ON t_vehicle;
DROP FUNCTION IF EXISTS fn_vehicle_logstatuschange() CASCADE;
DROP PROCEDURE IF EXISTS spr_demandhistory_upsert(INTEGER, DATE, INTEGER, NUMERIC, NUMERIC, BOOLEAN, BOOLEAN) CASCADE;
DROP PROCEDURE IF EXISTS spr_maintenance_schedule(INTEGER, INTEGER, VARCHAR, VARCHAR, DATE, VARCHAR, INTEGER) CASCADE;
DROP PROCEDURE IF EXISTS spr_booking_cancel(INTEGER, INTEGER, VARCHAR, NUMERIC, NUMERIC) CASCADE;
DROP PROCEDURE IF EXISTS spr_booking_create(INTEGER, INTEGER, INTEGER, INTEGER, VARCHAR, TIMESTAMPTZ, TIMESTAMPTZ, VARCHAR, NUMERIC, JSONB, INTEGER, VARCHAR, TIMESTAMPTZ) CASCADE;
DROP FUNCTION IF EXISTS fn_price_quote(INTEGER, TIMESTAMPTZ, TIMESTAMPTZ, VARCHAR, VARCHAR, NUMERIC) CASCADE;

DROP VIEW IF EXISTS vw_maintenancedue CASCADE;
DROP VIEW IF EXISTS vw_fleetutilization CASCADE;
DROP VIEW IF EXISTS vw_dailyrevenue CASCADE;
DROP VIEW IF EXISTS vw_vehicleavailability CASCADE;

DROP TABLE IF EXISTS t_telemetry CASCADE;

DROP INDEX IF EXISTS ix_user_email_lower;
DROP INDEX IF EXISTS ix_vehicle_plate;
DROP INDEX IF EXISTS ix_vehicle_specs_gin;
DROP INDEX IF EXISTS ix_vehicle_features_gin;
DROP INDEX IF EXISTS ix_vehicle_available;
DROP INDEX IF EXISTS ix_booking_user_dates;
DROP INDEX IF EXISTS ix_booking_vehicle_status;
DROP INDEX IF EXISTS ix_inspection_damagelist_gin;
DROP INDEX IF EXISTS ix_notification_user_unread;
DROP INDEX IF EXISTS ix_auditlog_entity_createdat;

SET client_min_messages = NOTICE;

CREATE TABLE t_telemetry
(
    c_telemetryid BIGINT GENERATED ALWAYS AS IDENTITY,
    c_vehicleid INTEGER NOT NULL,
    c_bookingid INTEGER NULL,
    c_latitude NUMERIC(9,6) NOT NULL,
    c_longitude NUMERIC(9,6) NOT NULL,
    c_speedkmh NUMERIC(6,2) NOT NULL DEFAULT 0.00,
    c_headingdegrees INTEGER NOT NULL DEFAULT 0,
    c_fuelpercent INTEGER NOT NULL DEFAULT 100,
    c_odometerkm INTEGER NOT NULL DEFAULT 0,
    c_statusflag VARCHAR(30) NOT NULL DEFAULT 'Normal',
    c_recordedat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_telemetry PRIMARY KEY (c_telemetryid, c_recordedat),
    CONSTRAINT fk_telemetry_vehicle FOREIGN KEY (c_vehicleid)
        REFERENCES t_vehicle (c_vehicleid) ON DELETE CASCADE,
    CONSTRAINT fk_telemetry_booking FOREIGN KEY (c_bookingid)
        REFERENCES t_booking (c_bookingid) ON DELETE SET NULL,
    CONSTRAINT ck_telemetry_lat CHECK ((c_latitude >= -90.000000 AND c_latitude <= 90.000000)),
    CONSTRAINT ck_telemetry_lng CHECK ((c_longitude >= -180.000000 AND c_longitude <= 180.000000)),
    CONSTRAINT ck_telemetry_speed CHECK ((c_speedkmh >= 0.00 AND c_speedkmh <= 300.00)),
    CONSTRAINT ck_telemetry_heading CHECK ((c_headingdegrees >= 0 AND c_headingdegrees <= 360)),
    CONSTRAINT ck_telemetry_fuel CHECK ((c_fuelpercent >= 0 AND c_fuelpercent <= 100)),
    CONSTRAINT ck_telemetry_odometer CHECK ((c_odometerkm >= 0))
)
PARTITION BY RANGE (c_recordedat);

CREATE TABLE t_telemetry_2026_10 PARTITION OF t_telemetry
    FOR VALUES FROM ('2026-10-01 00:00:00+00') TO ('2026-11-01 00:00:00+00');

CREATE TABLE t_telemetry_2026_11 PARTITION OF t_telemetry
    FOR VALUES FROM ('2026-11-01 00:00:00+00') TO ('2026-12-01 00:00:00+00');

CREATE TABLE t_telemetry_2026_12 PARTITION OF t_telemetry
    FOR VALUES FROM ('2026-12-01 00:00:00+00') TO ('2027-01-01 00:00:00+00');

CREATE TABLE t_telemetry_2027_01 PARTITION OF t_telemetry
    FOR VALUES FROM ('2027-01-01 00:00:00+00') TO ('2027-02-01 00:00:00+00');

CREATE TABLE t_telemetry_2027_02 PARTITION OF t_telemetry
    FOR VALUES FROM ('2027-02-01 00:00:00+00') TO ('2027-03-01 00:00:00+00');

CREATE TABLE t_telemetry_2027_03 PARTITION OF t_telemetry
    FOR VALUES FROM ('2027-03-01 00:00:00+00') TO ('2027-04-01 00:00:00+00');

CREATE TABLE t_telemetry_default PARTITION OF t_telemetry DEFAULT;

CREATE UNIQUE INDEX ix_user_email_lower
    ON t_user (LOWER(c_email));

CREATE UNIQUE INDEX ix_vehicle_plate
    ON t_vehicle (UPPER(c_registrationnumber));

CREATE INDEX ix_vehicle_specs_gin
    ON t_vehicle USING gin (c_specs jsonb_path_ops);

CREATE INDEX ix_vehicle_features_gin
    ON t_vehicle USING gin (c_features);

CREATE INDEX ix_vehicle_available
    ON t_vehicle (c_categoryid, c_locationid, c_vehicleid)
    WHERE ((c_status = 'Available' AND c_isactive = TRUE));

CREATE INDEX ix_booking_user_dates
    ON t_booking (c_userid, c_pickuptimestamp DESC, c_status);

CREATE INDEX ix_booking_vehicle_status
    ON t_booking (c_vehicleid, c_status, c_pickuptimestamp, c_blockend);

CREATE INDEX ix_inspection_damagelist_gin
    ON t_inspection USING gin (c_damagelist);

CREATE INDEX ix_notification_user_unread
    ON t_notification (c_userid, c_createdat DESC)
    WHERE ((c_isread = FALSE));

CREATE INDEX ix_auditlog_entity_createdat
    ON t_auditlog (c_entityname, c_createdat DESC);

CREATE INDEX ix_telemetry_recordedat_brin
    ON t_telemetry USING brin (c_recordedat);

CREATE INDEX ix_telemetry_vehicle_recordedat
    ON t_telemetry (c_vehicleid, c_recordedat DESC);

CREATE OR REPLACE VIEW vw_vehicleavailability
AS
SELECT
    v.c_vehicleid,
    v.c_registrationnumber,
    v.c_brand,
    v.c_modelname,
    v.c_manufactureyear,
    v.c_color,
    v.c_status,
    v.c_mileagekm,
    v.c_fuelpercent,
    v.c_primaryimage,
    v.c_specs,
    v.c_features,
    c.c_categoryid,
    c.c_categoryname,
    c.c_depositpercent,
    l.c_locationid,
    l.c_locationname,
    l.c_city,
    l.c_latitude,
    l.c_longitude,
    r.c_hourlyrate,
    r.c_dailyrate,
    r.c_weeklyrate,
    r.c_extrakmrate,
    r.c_includedkmperday,
    COALESCE(rv.c_avgrating, 0.00)::NUMERIC(4,2) AS c_avgrating,
    COALESCE(rv.c_reviewcount, 0)::INTEGER AS c_reviewcount
FROM t_vehicle AS v
INNER JOIN t_category AS c
    ON v.c_categoryid = c.c_categoryid
INNER JOIN t_location AS l
    ON v.c_locationid = l.c_locationid
INNER JOIN t_ratecard AS r
    ON c.c_categoryid = r.c_categoryid
LEFT JOIN
(
    SELECT
        rev.c_vehicleid,
        AVG(rev.c_rating)::NUMERIC(4,2) AS c_avgrating,
        COUNT(rev.c_reviewid)::INTEGER AS c_reviewcount
    FROM t_review AS rev
    GROUP BY rev.c_vehicleid
) AS rv
    ON v.c_vehicleid = rv.c_vehicleid
WHERE (v.c_isactive = TRUE AND c.c_isactive = TRUE);

CREATE OR REPLACE VIEW vw_dailyrevenue
AS
WITH cte_daily AS
(
    SELECT
        DATE_TRUNC('day', b.c_pickuptimestamp)::DATE AS c_revenuedate,
        c.c_categoryid,
        c.c_categoryname,
        l.c_city,
        COUNT(b.c_bookingid)::INTEGER AS c_bookingcount,
        SUM(b.c_baserate)::NUMERIC(12,2) AS c_baserevenue,
        SUM(b.c_extrasamount)::NUMERIC(12,2) AS c_extrasrevenue,
        SUM(b.c_discountamount)::NUMERIC(12,2) AS c_totaldiscounts,
        SUM(b.c_gstamount)::NUMERIC(12,2) AS c_totalgst,
        SUM(b.c_totalamount - b.c_depositamount)::NUMERIC(12,2) AS c_netrevenue
    FROM t_booking AS b
    INNER JOIN t_vehicle AS v
        ON b.c_vehicleid = v.c_vehicleid
    INNER JOIN t_category AS c
        ON v.c_categoryid = c.c_categoryid
    INNER JOIN t_location AS l
        ON b.c_pickuplocationid = l.c_locationid
    WHERE (b.c_status IN ('Confirmed', 'Active', 'Completed'))
    GROUP BY
        DATE_TRUNC('day', b.c_pickuptimestamp)::DATE,
        c.c_categoryid,
        c.c_categoryname,
        l.c_city
)
SELECT
    d.c_revenuedate,
    d.c_categoryid,
    d.c_categoryname,
    d.c_city,
    d.c_bookingcount,
    d.c_baserevenue,
    d.c_extrasrevenue,
    d.c_totaldiscounts,
    d.c_totalgst,
    d.c_netrevenue,
    RANK() OVER (PARTITION BY d.c_revenuedate ORDER BY d.c_netrevenue DESC)::INTEGER AS c_dailycategoryrank
FROM cte_daily AS d;

CREATE OR REPLACE VIEW vw_fleetutilization
AS
WITH cte_vehiclestats AS
(
    SELECT
        v.c_vehicleid,
        v.c_registrationnumber,
        v.c_brand,
        v.c_modelname,
        v.c_status,
        c.c_categoryid,
        c.c_categoryname,
        l.c_city,
        COUNT(b.c_bookingid)::INTEGER AS c_completedbookings,
        COALESCE(SUM(EXTRACT(EPOCH FROM (b.c_returntimestamp - b.c_pickuptimestamp)) / 3600.0), 0.00)::NUMERIC(10,2) AS c_rentedhours,
        COALESCE(SUM(b.c_totalamount - b.c_depositamount), 0.00)::NUMERIC(12,2) AS c_lifetimegrossrevenue,
        COALESCE(m.c_totalmaintenancecost, 0.00)::NUMERIC(12,2) AS c_totalmaintenancecost
    FROM t_vehicle AS v
    INNER JOIN t_category AS c
        ON v.c_categoryid = c.c_categoryid
    INNER JOIN t_location AS l
        ON v.c_locationid = l.c_locationid
    LEFT JOIN t_booking AS b
        ON v.c_vehicleid = b.c_vehicleid
        AND b.c_status IN ('Confirmed', 'Active', 'Completed')
    LEFT JOIN
    (
        SELECT
            mj.c_vehicleid,
            SUM(mj.c_actualcost)::NUMERIC(12,2) AS c_totalmaintenancecost
        FROM t_maintenancejob AS mj
        WHERE (mj.c_status = 'Completed')
        GROUP BY mj.c_vehicleid
    ) AS m
        ON v.c_vehicleid = m.c_vehicleid
    WHERE (v.c_isactive = TRUE)
    GROUP BY
        v.c_vehicleid,
        v.c_registrationnumber,
        v.c_brand,
        v.c_modelname,
        v.c_status,
        c.c_categoryid,
        c.c_categoryname,
        l.c_city,
        m.c_totalmaintenancecost
)
SELECT
    s.c_vehicleid,
    s.c_registrationnumber,
    s.c_brand,
    s.c_modelname,
    s.c_status,
    s.c_categoryid,
    s.c_categoryname,
    s.c_city,
    s.c_completedbookings,
    s.c_rentedhours,
    s.c_lifetimegrossrevenue,
    s.c_totalmaintenancecost,
    (s.c_lifetimegrossrevenue - s.c_totalmaintenancecost)::NUMERIC(12,2) AS c_netcontribution,
    ROW_NUMBER() OVER (PARTITION BY s.c_categoryid ORDER BY s.c_lifetimegrossrevenue DESC, s.c_vehicleid ASC)::INTEGER AS c_categoryperformancerow
FROM cte_vehiclestats AS s;

CREATE OR REPLACE VIEW vw_maintenancedue
AS
SELECT
    v.c_vehicleid,
    v.c_registrationnumber,
    v.c_brand,
    v.c_modelname,
    v.c_status,
    c.c_categoryid,
    c.c_categoryname,
    l.c_locationname,
    l.c_city,
    v.c_mileagekm,
    v.c_lastservicemileagekm,
    (v.c_mileagekm - v.c_lastservicemileagekm)::INTEGER AS c_kmsincelastservice,
    mp.c_maintenanceplanid,
    mp.c_planname,
    mp.c_intervalkm,
    v.c_lastservicedate,
    (CURRENT_DATE - v.c_lastservicedate)::INTEGER AS c_dayssincelastservice,
    mp.c_intervaldays,
    mp.c_estimatedcost,
    CASE
        WHEN ((v.c_mileagekm - v.c_lastservicemileagekm) >= mp.c_intervalkm) THEN 'MileageThresholdExceeded'
        WHEN ((CURRENT_DATE - v.c_lastservicedate) >= mp.c_intervaldays) THEN 'TimeIntervalExceeded'
        ELSE 'ApproachingService'
    END AS c_duereason
FROM t_vehicle AS v
INNER JOIN t_category AS c
    ON v.c_categoryid = c.c_categoryid
INNER JOIN t_location AS l
    ON v.c_locationid = l.c_locationid
INNER JOIN t_maintenanceplan AS mp
    ON c.c_categoryid = mp.c_categoryid
WHERE
(
    v.c_isactive = TRUE
    AND mp.c_isactive = TRUE
    AND
    (
        (v.c_mileagekm - v.c_lastservicemileagekm) >= (mp.c_intervalkm * 0.90)
        OR (CURRENT_DATE - v.c_lastservicedate) >= (mp.c_intervaldays * 0.90)
    )
);

CREATE OR REPLACE FUNCTION fn_price_quote
(
    p_vehicleid INTEGER,
    p_pickuptimestamp TIMESTAMPTZ,
    p_returntimestamp TIMESTAMPTZ,
    p_rentaltype VARCHAR(20),
    p_promocode VARCHAR(30) DEFAULT NULL,
    p_extrasamount NUMERIC(12,2) DEFAULT 0.00
)
RETURNS TABLE
(
    c_durationhours NUMERIC(10,2),
    c_durationdays INTEGER,
    c_baserate NUMERIC(12,2),
    c_appliedmultiplier NUMERIC(5,2),
    c_adjustedbaserate NUMERIC(12,2),
    c_extrasamount NUMERIC(12,2),
    c_promotionid INTEGER,
    c_discountamount NUMERIC(12,2),
    c_taxableamount NUMERIC(12,2),
    c_cgstamount NUMERIC(12,2),
    c_sgstamount NUMERIC(12,2),
    c_gstamount NUMERIC(12,2),
    c_depositamount NUMERIC(12,2),
    c_totalamount NUMERIC(12,2),
    c_blockend TIMESTAMPTZ
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_categoryid INTEGER;
    v_depositpercent NUMERIC(5,2);
    v_hourlyrate NUMERIC(12,2);
    v_dailyrate NUMERIC(12,2);
    v_weeklyrate NUMERIC(12,2);
    v_hours NUMERIC(10,2);
    v_days INTEGER;
    v_weeks INTEGER;
    v_remdays INTEGER;
    v_rawbase NUMERIC(12,2);
    v_multiplier NUMERIC(5,2);
    v_adjustedbase NUMERIC(12,2);
    v_promoid INTEGER;
    v_promopercent NUMERIC(5,2);
    v_promomax NUMERIC(12,2);
    v_promomin NUMERIC(12,2);
    v_discount NUMERIC(12,2);
    v_taxable NUMERIC(12,2);
    v_gstpercent NUMERIC(5,2);
    v_gst NUMERIC(12,2);
    v_cgst NUMERIC(12,2);
    v_sgst NUMERIC(12,2);
    v_deposit NUMERIC(12,2);
    v_buffermins INTEGER;
BEGIN
    SELECT
        v.c_categoryid,
        c.c_depositpercent,
        r.c_hourlyrate,
        r.c_dailyrate,
        r.c_weeklyrate
    INTO
        v_categoryid,
        v_depositpercent,
        v_hourlyrate,
        v_dailyrate,
        v_weeklyrate
    FROM t_vehicle AS v
    INNER JOIN t_category AS c
        ON v.c_categoryid = c.c_categoryid
    INNER JOIN t_ratecard AS r
        ON c.c_categoryid = r.c_categoryid
    WHERE (v.c_vehicleid = p_vehicleid);

    IF (v_categoryid IS NULL) THEN
        RAISE EXCEPTION 'Vehicle record not found for pricing calculation.';
    END IF;

    v_hours := GREATEST(CEIL(EXTRACT(EPOCH FROM (p_returntimestamp - p_pickuptimestamp)) / 3600.0), 1.0);
    v_days := GREATEST(CEIL(v_hours / 24.0)::INTEGER, 1);

    IF (p_rentaltype = 'Hourly' AND v_hours < 24.0) THEN
        v_rawbase := ROUND(v_hours * v_hourlyrate, 2);
    ELSIF (p_rentaltype = 'LongTerm' OR v_days >= 7) THEN
        v_weeks := v_days / 7;
        v_remdays := v_days % 7;
        v_rawbase := ROUND((v_weeks * v_weeklyrate) + (v_remdays * v_dailyrate), 2);
    ELSE
        v_rawbase := ROUND(v_days * v_dailyrate, 2);
    END IF;

    SELECT
        COALESCE(EXP(SUM(LN(pr.c_multiplier))), 1.00)::NUMERIC(5,2)
    INTO v_multiplier
    FROM t_pricingrule AS pr
    WHERE
    (
        pr.c_isactive = TRUE
        AND (pr.c_categoryid IS NULL OR pr.c_categoryid = v_categoryid)
        AND
        (
            (pr.c_ruletype = 'Weekend' AND EXTRACT(ISODOW FROM p_pickuptimestamp) IN (6, 7))
            OR (pr.c_ruletype IN ('Festival', 'Demand', 'AiRecommended') AND (pr.c_startdate IS NULL OR p_pickuptimestamp::DATE >= pr.c_startdate) AND (pr.c_enddate IS NULL OR p_pickuptimestamp::DATE <= pr.c_enddate))
            OR (pr.c_ruletype = 'LongDuration' AND pr.c_mindurationdays IS NOT NULL AND v_days >= pr.c_mindurationdays)
        )
    );

    v_multiplier := LEAST(GREATEST(COALESCE(v_multiplier, 1.00), 0.50), 2.50);
    v_adjustedbase := ROUND(v_rawbase * v_multiplier, 2);

    v_promoid := NULL;
    v_discount := 0.00;

    IF (p_promocode IS NOT NULL AND LENGTH(TRIM(p_promocode)) > 0) THEN
        SELECT
            pm.c_promotionid,
            pm.c_discountpercent,
            pm.c_maxdiscountamount,
            pm.c_minbookingamount
        INTO
            v_promoid,
            v_promopercent,
            v_promomax,
            v_promomin
        FROM t_promotion AS pm
        WHERE
        (
            UPPER(pm.c_promocode) = UPPER(TRIM(p_promocode))
            AND pm.c_isactive = TRUE
            AND CURRENT_TIMESTAMP >= pm.c_validfrom
            AND CURRENT_TIMESTAMP <= pm.c_validto
            AND pm.c_usedcount < pm.c_usagelimit
        );

        IF (v_promoid IS NOT NULL AND v_adjustedbase >= v_promomin) THEN
            v_discount := LEAST(ROUND(v_adjustedbase * (v_promopercent / 100.0), 2), v_promomax);
        ELSE
            v_promoid := NULL;
        END IF;
    END IF;

    v_taxable := GREATEST((v_adjustedbase + COALESCE(p_extrasamount, 0.00)) - v_discount, 0.00);

    SELECT
        COALESCE(NULLIF(pol.c_policyvalue, '')::NUMERIC(5,2), 18.00)
    INTO v_gstpercent
    FROM t_policy AS pol
    WHERE (pol.c_policykey = 'GST_PERCENT');

    IF (v_gstpercent IS NULL) THEN
        v_gstpercent := 18.00;
    END IF;

    v_gst := ROUND(v_taxable * (v_gstpercent / 100.0), 2);
    v_cgst := ROUND(v_gst / 2.0, 2);
    v_sgst := v_gst - v_cgst;
    v_deposit := ROUND(v_adjustedbase * (v_depositpercent / 100.0), 2);

    SELECT
        COALESCE(NULLIF(pol.c_policyvalue, '')::INTEGER, 60)
    INTO v_buffermins
    FROM t_policy AS pol
    WHERE (pol.c_policykey = 'BUFFER_MINUTES');

    IF (v_buffermins IS NULL) THEN
        v_buffermins := 60;
    END IF;

    c_durationhours := v_hours;
    c_durationdays := v_days;
    c_baserate := v_rawbase;
    c_appliedmultiplier := v_multiplier;
    c_adjustedbaserate := v_adjustedbase;
    c_extrasamount := COALESCE(p_extrasamount, 0.00);
    c_promotionid := v_promoid;
    c_discountamount := v_discount;
    c_taxableamount := v_taxable;
    c_cgstamount := v_cgst;
    c_sgstamount := v_sgst;
    c_gstamount := v_gst;
    c_depositamount := v_deposit;
    c_totalamount := v_taxable + v_gst + v_deposit;
    c_blockend := p_returntimestamp + make_interval(mins => v_buffermins);

    RETURN NEXT;
END;
$$;

CREATE OR REPLACE PROCEDURE spr_booking_create
(
    IN p_userid INTEGER,
    IN p_vehicleid INTEGER,
    IN p_pickuplocationid INTEGER,
    IN p_returnlocationid INTEGER,
    IN p_rentaltype VARCHAR(20),
    IN p_pickuptimestamp TIMESTAMPTZ,
    IN p_returntimestamp TIMESTAMPTZ,
    IN p_promocode VARCHAR(30),
    IN p_extrasamount NUMERIC(12,2),
    IN p_extrasjson JSONB,
    INOUT p_bookingid INTEGER DEFAULT NULL,
    INOUT p_bookingreference VARCHAR(30) DEFAULT NULL,
    INOUT p_blockend TIMESTAMPTZ DEFAULT NULL
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_quote RECORD;
    v_vehiclestatus VARCHAR(20);
BEGIN
    SELECT
        v.c_status
    INTO v_vehiclestatus
    FROM t_vehicle AS v
    WHERE (v.c_vehicleid = p_vehicleid AND v.c_isactive = TRUE)
    FOR UPDATE;

    IF (v_vehiclestatus IS NULL OR v_vehiclestatus <> 'Available') THEN
        RAISE EXCEPTION 'Selected vehicle is not available for reservation.';
    END IF;

    SELECT
        q.c_adjustedbaserate,
        q.c_extrasamount,
        q.c_promotionid,
        q.c_discountamount,
        q.c_gstamount,
        q.c_depositamount,
        q.c_totalamount,
        q.c_blockend
    INTO v_quote
    FROM fn_price_quote(p_vehicleid, p_pickuptimestamp, p_returntimestamp, p_rentaltype, p_promocode, p_extrasamount) AS q;

    p_blockend := v_quote.c_blockend;
    p_bookingreference := 'RN-' || TO_CHAR(CURRENT_TIMESTAMP, 'YYYYMMDD') || '-' || LPAD((FLOOR(RANDOM() * 90000) + 10000)::TEXT, 5, '0');

    INSERT INTO t_booking
    (
        c_bookingreference,
        c_userid,
        c_vehicleid,
        c_pickuplocationid,
        c_returnlocationid,
        c_promotionid,
        c_rentaltype,
        c_pickuptimestamp,
        c_returntimestamp,
        c_blockend,
        c_baserate,
        c_extrasamount,
        c_discountamount,
        c_gstamount,
        c_depositamount,
        c_totalamount,
        c_extrasjson,
        c_status
    )
    VALUES
    (
        p_bookingreference,
        p_userid,
        p_vehicleid,
        p_pickuplocationid,
        p_returnlocationid,
        v_quote.c_promotionid,
        p_rentaltype,
        p_pickuptimestamp,
        p_returntimestamp,
        p_blockend,
        v_quote.c_adjustedbaserate,
        v_quote.c_extrasamount,
        v_quote.c_discountamount,
        v_quote.c_gstamount,
        v_quote.c_depositamount,
        v_quote.c_totalamount,
        COALESCE(p_extrasjson, '[]'::jsonb),
        'Pending'
    )
    RETURNING c_bookingid INTO p_bookingid;

    IF (v_quote.c_promotionid IS NOT NULL) THEN
        UPDATE t_promotion
        SET c_usedcount = c_usedcount + 1
        WHERE (c_promotionid = v_quote.c_promotionid);
    END IF;
END;
$$;

CREATE OR REPLACE PROCEDURE spr_booking_cancel
(
    IN p_bookingid INTEGER,
    IN p_userid INTEGER,
    IN p_cancellationreason VARCHAR(250),
    INOUT p_cancellationfee NUMERIC(12,2) DEFAULT 0.00,
    INOUT p_refundamount NUMERIC(12,2) DEFAULT 0.00
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_pickuptimestamp TIMESTAMPTZ;
    v_totalamount NUMERIC(12,2);
    v_depositamount NUMERIC(12,2);
    v_status VARCHAR(20);
    v_vehicleid INTEGER;
    v_freecancelhours NUMERIC(10,2);
    v_cancelfeepercent NUMERIC(5,2);
    v_hoursuntilpickup NUMERIC(10,2);
BEGIN
    SELECT
        b.c_pickuptimestamp,
        b.c_totalamount,
        b.c_depositamount,
        b.c_status,
        b.c_vehicleid
    INTO
        v_pickuptimestamp,
        v_totalamount,
        v_depositamount,
        v_status,
        v_vehicleid
    FROM t_booking AS b
    WHERE (b.c_bookingid = p_bookingid AND b.c_userid = p_userid)
    FOR UPDATE;

    IF (v_status IS NULL) THEN
        RAISE EXCEPTION 'Booking record was not found for cancellation.';
    END IF;

    IF (v_status NOT IN ('Pending', 'Confirmed')) THEN
        RAISE EXCEPTION 'Only pending or confirmed bookings can be cancelled.';
    END IF;

    SELECT
        COALESCE(NULLIF(pol.c_policyvalue, '')::NUMERIC(10,2), 24.00)
    INTO v_freecancelhours
    FROM t_policy AS pol
    WHERE (pol.c_policykey = 'FREE_CANCEL_HOURS');

    SELECT
        COALESCE(NULLIF(pol.c_policyvalue, '')::NUMERIC(5,2), 15.00)
    INTO v_cancelfeepercent
    FROM t_policy AS pol
    WHERE (pol.c_policykey = 'CANCEL_FEE_PERCENT');

    v_freecancelhours := COALESCE(v_freecancelhours, 24.00);
    v_cancelfeepercent := COALESCE(v_cancelfeepercent, 15.00);
    v_hoursuntilpickup := EXTRACT(EPOCH FROM (v_pickuptimestamp - CURRENT_TIMESTAMP)) / 3600.0;

    IF (v_hoursuntilpickup >= v_freecancelhours) THEN
        p_cancellationfee := 0.00;
    ELSE
        p_cancellationfee := ROUND((v_totalamount - v_depositamount) * (v_cancelfeepercent / 100.0), 2);
    END IF;

    p_refundamount := GREATEST(v_totalamount - p_cancellationfee, 0.00);

    UPDATE t_booking
    SET
        c_status = 'Cancelled',
        c_cancellationreason = p_cancellationreason,
        c_cancellationfee = p_cancellationfee,
        c_refundamount = p_refundamount,
        c_updatedat = CURRENT_TIMESTAMP
    WHERE (c_bookingid = p_bookingid);

    UPDATE t_payment
    SET c_status = 'Refunded'
    WHERE (c_bookingid = p_bookingid AND c_status = 'Completed');
END;
$$;

CREATE OR REPLACE PROCEDURE spr_maintenance_schedule
(
    IN p_vehicleid INTEGER,
    IN p_maintenanceplanid INTEGER,
    IN p_jobtype VARCHAR(30),
    IN p_description VARCHAR(300),
    IN p_scheduleddate DATE,
    IN p_workshopname VARCHAR(120),
    INOUT p_maintenancejobid INTEGER DEFAULT NULL
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_mileagekm INTEGER;
BEGIN
    SELECT
        v.c_mileagekm
    INTO v_mileagekm
    FROM t_vehicle AS v
    WHERE (v.c_vehicleid = p_vehicleid)
    FOR UPDATE;

    IF (v_mileagekm IS NULL) THEN
        RAISE EXCEPTION 'Vehicle record was not found for maintenance scheduling.';
    END IF;

    INSERT INTO t_maintenancejob
    (
        c_vehicleid,
        c_maintenanceplanid,
        c_jobtype,
        c_description,
        c_scheduleddate,
        c_odometeratservice,
        c_workshopname,
        c_status
    )
    VALUES
    (
        p_vehicleid,
        p_maintenanceplanid,
        p_jobtype,
        p_description,
        p_scheduleddate,
        v_mileagekm,
        p_workshopname,
        'Scheduled'
    )
    RETURNING c_maintenancejobid INTO p_maintenancejobid;

    UPDATE t_vehicle
    SET
        c_status = 'Maintenance',
        c_updatedat = CURRENT_TIMESTAMP
    WHERE (c_vehicleid = p_vehicleid AND c_status <> 'Maintenance');
END;
$$;

CREATE OR REPLACE PROCEDURE spr_demandhistory_upsert
(
    IN p_categoryid INTEGER,
    IN p_demanddate DATE,
    IN p_bookingcount INTEGER,
    IN p_utilizationpercent NUMERIC(5,2),
    IN p_avgdailyrate NUMERIC(12,2),
    IN p_isweekend BOOLEAN,
    IN p_isfestival BOOLEAN
)
LANGUAGE plpgsql
AS $$
BEGIN
    MERGE INTO t_demandhistory AS target
    USING
    (
        SELECT
            p_categoryid AS c_categoryid,
            p_demanddate AS c_demanddate,
            p_bookingcount AS c_bookingcount,
            p_utilizationpercent AS c_utilizationpercent,
            p_avgdailyrate AS c_avgdailyrate,
            p_isweekend AS c_isweekend,
            p_isfestival AS c_isfestival
    ) AS src
        ON (target.c_categoryid = src.c_categoryid AND target.c_demanddate = src.c_demanddate)
    WHEN MATCHED THEN
        UPDATE SET
            c_bookingcount = src.c_bookingcount,
            c_utilizationpercent = src.c_utilizationpercent,
            c_avgdailyrate = src.c_avgdailyrate,
            c_isweekend = src.c_isweekend,
            c_isfestival = src.c_isfestival
    WHEN NOT MATCHED THEN
        INSERT
        (
            c_categoryid,
            c_demanddate,
            c_bookingcount,
            c_utilizationpercent,
            c_avgdailyrate,
            c_isweekend,
            c_isfestival
        )
        VALUES
        (
            src.c_categoryid,
            src.c_demanddate,
            src.c_bookingcount,
            src.c_utilizationpercent,
            src.c_avgdailyrate,
            src.c_isweekend,
            src.c_isfestival
        );
END;
$$;

CREATE OR REPLACE FUNCTION fn_vehicle_logstatuschange()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    IF (OLD.c_status IS DISTINCT FROM NEW.c_status) THEN
        INSERT INTO t_auditlog
        (
            c_userid,
            c_action,
            c_entityname,
            c_entityid,
            c_oldvalues,
            c_newvalues,
            c_createdat
        )
        VALUES
        (
            NULL,
            'VEHICLE_STATUS_CHANGED',
            't_vehicle',
            NEW.c_vehicleid::VARCHAR(40),
            jsonb_build_object('c_status', OLD.c_status, 'c_mileagekm', OLD.c_mileagekm),
            jsonb_build_object('c_status', NEW.c_status, 'c_mileagekm', NEW.c_mileagekm),
            CURRENT_TIMESTAMP
        );
    END IF;

    RETURN NEW;
END;
$$;

CREATE TRIGGER tr_vehicle_logstatuschange
    AFTER UPDATE OF c_status ON t_vehicle
    FOR EACH ROW
    EXECUTE FUNCTION fn_vehicle_logstatuschange();