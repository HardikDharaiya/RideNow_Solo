SET client_encoding = 'UTF8';
SET timezone = 'UTC';
SET client_min_messages = WARNING;

CREATE EXTENSION IF NOT EXISTS btree_gist;

DROP TABLE IF EXISTS t_demandhistory CASCADE;
DROP TABLE IF EXISTS t_aiinsight CASCADE;
DROP TABLE IF EXISTS t_auditlog CASCADE;
DROP TABLE IF EXISTS t_review CASCADE;
DROP TABLE IF EXISTS t_notification CASCADE;
DROP TABLE IF EXISTS t_inspection CASCADE;
DROP TABLE IF EXISTS t_maintenancejob CASCADE;
DROP TABLE IF EXISTS t_maintenanceplan CASCADE;
DROP TABLE IF EXISTS t_payment CASCADE;
DROP TABLE IF EXISTS t_booking CASCADE;
DROP TABLE IF EXISTS t_policy CASCADE;
DROP TABLE IF EXISTS t_promotion CASCADE;
DROP TABLE IF EXISTS t_pricingrule CASCADE;
DROP TABLE IF EXISTS t_ratecard CASCADE;
DROP TABLE IF EXISTS t_vehicleimage CASCADE;
DROP TABLE IF EXISTS t_vehicle CASCADE;
DROP TABLE IF EXISTS t_location CASCADE;
DROP TABLE IF EXISTS t_category CASCADE;
DROP TABLE IF EXISTS t_refreshtoken CASCADE;
DROP TABLE IF EXISTS t_user CASCADE;

SET client_min_messages = NOTICE;

CREATE TABLE t_user
(
    c_userid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_fullname VARCHAR(100) NOT NULL,
    c_email VARCHAR(150) NOT NULL,
    c_passwordhash VARCHAR(255) NOT NULL,
    c_mobile VARCHAR(15) NOT NULL,
    c_role VARCHAR(20) NOT NULL DEFAULT 'Customer',
    c_dateofbirth DATE NULL,
    c_drivinglicensenumber VARCHAR(30) NULL,
    c_licenseexpiry DATE NULL,
    c_address VARCHAR(300) NULL,
    c_profileimage VARCHAR(255) NULL,
    c_failedloginattempts INTEGER NOT NULL DEFAULT 0,
    c_lockoutend TIMESTAMPTZ NULL,
    c_isactive BOOLEAN NOT NULL DEFAULT TRUE,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    c_updatedat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_user PRIMARY KEY (c_userid),
    CONSTRAINT uq_user_email UNIQUE (c_email),
    CONSTRAINT ck_user_role CHECK ((c_role IN ('Customer', 'Admin'))),
    CONSTRAINT ck_user_failedattempts CHECK ((c_failedloginattempts >= 0))
);

CREATE TABLE t_refreshtoken
(
    c_refreshtokenid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_userid INTEGER NOT NULL,
    c_tokenhash VARCHAR(128) NOT NULL,
    c_expiresat TIMESTAMPTZ NOT NULL,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    c_revokedat TIMESTAMPTZ NULL,
    c_replacedbytokenhash VARCHAR(128) NULL,
    c_createdbyip VARCHAR(45) NULL,
    CONSTRAINT pk_refreshtoken PRIMARY KEY (c_refreshtokenid),
    CONSTRAINT uq_refreshtoken_hash UNIQUE (c_tokenhash),
    CONSTRAINT fk_refreshtoken_user FOREIGN KEY (c_userid)
        REFERENCES t_user (c_userid) ON DELETE CASCADE,
    CONSTRAINT ck_refreshtoken_dates CHECK ((c_expiresat > c_createdat))
);

CREATE TABLE t_category
(
    c_categoryid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_categoryname VARCHAR(50) NOT NULL,
    c_description VARCHAR(300) NOT NULL,
    c_depositpercent NUMERIC(5,2) NOT NULL DEFAULT 15.00,
    c_isactive BOOLEAN NOT NULL DEFAULT TRUE,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_category PRIMARY KEY (c_categoryid),
    CONSTRAINT uq_category_name UNIQUE (c_categoryname),
    CONSTRAINT ck_category_deposit CHECK ((c_depositpercent >= 0.00 AND c_depositpercent <= 100.00))
);

CREATE TABLE t_location
(
    c_locationid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_locationname VARCHAR(100) NOT NULL,
    c_city VARCHAR(60) NOT NULL,
    c_address VARCHAR(250) NOT NULL,
    c_pincode VARCHAR(10) NOT NULL,
    c_latitude NUMERIC(9,6) NOT NULL,
    c_longitude NUMERIC(9,6) NOT NULL,
    c_contactphone VARCHAR(20) NOT NULL,
    c_isactive BOOLEAN NOT NULL DEFAULT TRUE,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_location PRIMARY KEY (c_locationid),
    CONSTRAINT uq_location_name UNIQUE (c_locationname),
    CONSTRAINT ck_location_lat CHECK ((c_latitude >= -90.000000 AND c_latitude <= 90.000000)),
    CONSTRAINT ck_location_lng CHECK ((c_longitude >= -180.000000 AND c_longitude <= 180.000000))
);

CREATE TABLE t_vehicle
(
    c_vehicleid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_categoryid INTEGER NOT NULL,
    c_locationid INTEGER NOT NULL,
    c_registrationnumber VARCHAR(20) NOT NULL,
    c_brand VARCHAR(60) NOT NULL,
    c_modelname VARCHAR(80) NOT NULL,
    c_manufactureyear INTEGER NOT NULL,
    c_color VARCHAR(40) NOT NULL,
    c_status VARCHAR(20) NOT NULL DEFAULT 'Available',
    c_mileagekm INTEGER NOT NULL DEFAULT 0,
    c_lastservicemileagekm INTEGER NOT NULL DEFAULT 0,
    c_lastservicedate DATE NOT NULL DEFAULT CURRENT_DATE,
    c_fuelpercent INTEGER NOT NULL DEFAULT 100,
    c_primaryimage VARCHAR(255) NULL,
    c_specs JSONB NOT NULL DEFAULT '{}'::jsonb,
    c_features JSONB NOT NULL DEFAULT '[]'::jsonb,
    c_isactive BOOLEAN NOT NULL DEFAULT TRUE,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    c_updatedat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_vehicle PRIMARY KEY (c_vehicleid),
    CONSTRAINT uq_vehicle_plate UNIQUE (c_registrationnumber),
    CONSTRAINT fk_vehicle_category FOREIGN KEY (c_categoryid)
        REFERENCES t_category (c_categoryid) ON DELETE RESTRICT,
    CONSTRAINT fk_vehicle_location FOREIGN KEY (c_locationid)
        REFERENCES t_location (c_locationid) ON DELETE RESTRICT,
    CONSTRAINT ck_vehicle_year CHECK ((c_manufactureyear >= 2018 AND c_manufactureyear <= 2030)),
    CONSTRAINT ck_vehicle_status CHECK ((c_status IN ('Available', 'Rented', 'Maintenance', 'Retired'))),
    CONSTRAINT ck_vehicle_mileage CHECK ((c_mileagekm >= 0)),
    CONSTRAINT ck_vehicle_lastservicemileage CHECK ((c_lastservicemileagekm >= 0 AND c_lastservicemileagekm <= c_mileagekm)),
    CONSTRAINT ck_vehicle_fuel CHECK ((c_fuelpercent >= 0 AND c_fuelpercent <= 100))
);

CREATE TABLE t_vehicleimage
(
    c_vehicleimageid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_vehicleid INTEGER NOT NULL,
    c_imagepath VARCHAR(255) NOT NULL,
    c_caption VARCHAR(120) NULL,
    c_sortorder INTEGER NOT NULL DEFAULT 1,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_vehicleimage PRIMARY KEY (c_vehicleimageid),
    CONSTRAINT fk_vehicleimage_vehicle FOREIGN KEY (c_vehicleid)
        REFERENCES t_vehicle (c_vehicleid) ON DELETE CASCADE,
    CONSTRAINT ck_vehicleimage_sort CHECK ((c_sortorder >= 1))
);

CREATE TABLE t_ratecard
(
    c_ratecardid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_categoryid INTEGER NOT NULL,
    c_hourlyrate NUMERIC(12,2) NOT NULL,
    c_dailyrate NUMERIC(12,2) NOT NULL,
    c_weeklyrate NUMERIC(12,2) NOT NULL,
    c_extrakmrate NUMERIC(12,2) NOT NULL DEFAULT 12.00,
    c_includedkmperday INTEGER NOT NULL DEFAULT 250,
    c_updatedat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_ratecard PRIMARY KEY (c_ratecardid),
    CONSTRAINT uq_ratecard_category UNIQUE (c_categoryid),
    CONSTRAINT fk_ratecard_category FOREIGN KEY (c_categoryid)
        REFERENCES t_category (c_categoryid) ON DELETE RESTRICT,
    CONSTRAINT ck_ratecard_hourly CHECK ((c_hourlyrate > 0.00)),
    CONSTRAINT ck_ratecard_daily CHECK ((c_dailyrate > 0.00)),
    CONSTRAINT ck_ratecard_weekly CHECK ((c_weeklyrate > 0.00)),
    CONSTRAINT ck_ratecard_extrakm CHECK ((c_extrakmrate >= 0.00)),
    CONSTRAINT ck_ratecard_includedkm CHECK ((c_includedkmperday > 0))
);

CREATE TABLE t_pricingrule
(
    c_pricingruleid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_categoryid INTEGER NULL,
    c_rulename VARCHAR(100) NOT NULL,
    c_ruletype VARCHAR(30) NOT NULL,
    c_multiplier NUMERIC(5,2) NOT NULL DEFAULT 1.00,
    c_startdate DATE NULL,
    c_enddate DATE NULL,
    c_mindurationdays INTEGER NULL,
    c_priority INTEGER NOT NULL DEFAULT 1,
    c_isactive BOOLEAN NOT NULL DEFAULT TRUE,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_pricingrule PRIMARY KEY (c_pricingruleid),
    CONSTRAINT fk_pricingrule_category FOREIGN KEY (c_categoryid)
        REFERENCES t_category (c_categoryid) ON DELETE CASCADE,
    CONSTRAINT ck_pricingrule_type CHECK ((c_ruletype IN ('Weekend', 'Festival', 'Demand', 'LongDuration', 'AiRecommended'))),
    CONSTRAINT ck_pricingrule_multiplier CHECK ((c_multiplier >= 0.50 AND c_multiplier <= 2.50)),
    CONSTRAINT ck_pricingrule_dates CHECK ((c_enddate IS NULL OR c_startdate IS NULL OR c_enddate >= c_startdate)),
    CONSTRAINT ck_pricingrule_minduration CHECK ((c_mindurationdays IS NULL OR c_mindurationdays >= 1))
);

CREATE TABLE t_promotion
(
    c_promotionid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_promocode VARCHAR(30) NOT NULL,
    c_description VARCHAR(200) NOT NULL,
    c_discountpercent NUMERIC(5,2) NOT NULL,
    c_maxdiscountamount NUMERIC(12,2) NOT NULL,
    c_minbookingamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_validfrom TIMESTAMPTZ NOT NULL,
    c_validto TIMESTAMPTZ NOT NULL,
    c_usagelimit INTEGER NOT NULL DEFAULT 500,
    c_usedcount INTEGER NOT NULL DEFAULT 0,
    c_isactive BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT pk_promotion PRIMARY KEY (c_promotionid),
    CONSTRAINT uq_promotion_code UNIQUE (c_promocode),
    CONSTRAINT ck_promotion_percent CHECK ((c_discountpercent >= 1.00 AND c_discountpercent <= 50.00)),
    CONSTRAINT ck_promotion_maxdiscount CHECK ((c_maxdiscountamount >= 0.00)),
    CONSTRAINT ck_promotion_minbooking CHECK ((c_minbookingamount >= 0.00)),
    CONSTRAINT ck_promotion_dates CHECK ((c_validto > c_validfrom)),
    CONSTRAINT ck_promotion_limit CHECK ((c_usagelimit > 0)),
    CONSTRAINT ck_promotion_used CHECK ((c_usedcount >= 0 AND c_usedcount <= c_usagelimit))
);

CREATE TABLE t_policy
(
    c_policyid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_policykey VARCHAR(60) NOT NULL,
    c_policyvalue VARCHAR(100) NOT NULL,
    c_description VARCHAR(250) NOT NULL,
    c_updatedat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_policy PRIMARY KEY (c_policyid),
    CONSTRAINT uq_policy_key UNIQUE (c_policykey)
);

CREATE TABLE t_booking
(
    c_bookingid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_bookingreference VARCHAR(30) NOT NULL,
    c_userid INTEGER NOT NULL,
    c_vehicleid INTEGER NOT NULL,
    c_pickuplocationid INTEGER NOT NULL,
    c_returnlocationid INTEGER NOT NULL,
    c_promotionid INTEGER NULL,
    c_rentaltype VARCHAR(20) NOT NULL DEFAULT 'Daily',
    c_pickuptimestamp TIMESTAMPTZ NOT NULL,
    c_returntimestamp TIMESTAMPTZ NOT NULL,
    c_blockend TIMESTAMPTZ NOT NULL,
    c_actualreturntimestamp TIMESTAMPTZ NULL,
    c_baserate NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_extrasamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_discountamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_gstamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_depositamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_totalamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_cancellationfee NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_refundamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_extrasjson JSONB NOT NULL DEFAULT '[]'::jsonb,
    c_status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    c_cancellationreason VARCHAR(250) NULL,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    c_updatedat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_booking PRIMARY KEY (c_bookingid),
    CONSTRAINT uq_booking_reference UNIQUE (c_bookingreference),
    CONSTRAINT fk_booking_user FOREIGN KEY (c_userid)
        REFERENCES t_user (c_userid) ON DELETE RESTRICT,
    CONSTRAINT fk_booking_vehicle FOREIGN KEY (c_vehicleid)
        REFERENCES t_vehicle (c_vehicleid) ON DELETE RESTRICT,
    CONSTRAINT fk_booking_pickuplocation FOREIGN KEY (c_pickuplocationid)
        REFERENCES t_location (c_locationid) ON DELETE RESTRICT,
    CONSTRAINT fk_booking_returnlocation FOREIGN KEY (c_returnlocationid)
        REFERENCES t_location (c_locationid) ON DELETE RESTRICT,
    CONSTRAINT fk_booking_promotion FOREIGN KEY (c_promotionid)
        REFERENCES t_promotion (c_promotionid) ON DELETE SET NULL,
    CONSTRAINT ck_booking_rentaltype CHECK ((c_rentaltype IN ('Hourly', 'Daily', 'LongTerm'))),
    CONSTRAINT ck_booking_dates CHECK ((c_returntimestamp > c_pickuptimestamp)),
    CONSTRAINT ck_booking_blockend CHECK ((c_blockend >= c_returntimestamp)),
    CONSTRAINT ck_booking_money CHECK ((c_baserate >= 0.00 AND c_extrasamount >= 0.00 AND c_discountamount >= 0.00 AND c_gstamount >= 0.00 AND c_depositamount >= 0.00 AND c_totalamount >= 0.00 AND c_cancellationfee >= 0.00 AND c_refundamount >= 0.00)),
    CONSTRAINT ck_booking_status CHECK ((c_status IN ('Pending', 'Confirmed', 'Active', 'Completed', 'Cancelled'))),
    CONSTRAINT ex_booking_no_overlap EXCLUDE USING gist
    (
        c_vehicleid WITH =,
        tstzrange(c_pickuptimestamp, c_blockend, '[)') WITH &&
    )
    WHERE ((c_status IN ('Pending', 'Confirmed', 'Active')))
);

CREATE TABLE t_payment
(
    c_paymentid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_bookingid INTEGER NOT NULL,
    c_idempotencykey VARCHAR(80) NOT NULL,
    c_invoicenumber VARCHAR(40) NOT NULL,
    c_gateway VARCHAR(20) NOT NULL,
    c_paymentmethoddetail VARCHAR(80) NOT NULL,
    c_gatewaytoken VARCHAR(100) NOT NULL,
    c_amount NUMERIC(12,2) NOT NULL,
    c_cgstamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_sgstamount NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_status VARCHAR(20) NOT NULL DEFAULT 'Completed',
    c_paidat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_payment PRIMARY KEY (c_paymentid),
    CONSTRAINT uq_payment_idempotency UNIQUE (c_idempotencykey),
    CONSTRAINT uq_payment_invoice UNIQUE (c_invoicenumber),
    CONSTRAINT fk_payment_booking FOREIGN KEY (c_bookingid)
        REFERENCES t_booking (c_bookingid) ON DELETE RESTRICT,
    CONSTRAINT ck_payment_gateway CHECK ((c_gateway IN ('UPI', 'Card', 'Wallet'))),
    CONSTRAINT ck_payment_amount CHECK ((c_amount >= 0.00 AND c_cgstamount >= 0.00 AND c_sgstamount >= 0.00)),
    CONSTRAINT ck_payment_status CHECK ((c_status IN ('Pending', 'Completed', 'Refunded')))
);

CREATE TABLE t_maintenanceplan
(
    c_maintenanceplanid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_categoryid INTEGER NOT NULL,
    c_planname VARCHAR(100) NOT NULL,
    c_intervalkm INTEGER NOT NULL,
    c_intervaldays INTEGER NOT NULL,
    c_estimatedcost NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_checklistjson JSONB NOT NULL DEFAULT '[]'::jsonb,
    c_isactive BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT pk_maintenanceplan PRIMARY KEY (c_maintenanceplanid),
    CONSTRAINT fk_maintenanceplan_category FOREIGN KEY (c_categoryid)
        REFERENCES t_category (c_categoryid) ON DELETE RESTRICT,
    CONSTRAINT ck_maintenanceplan_intervals CHECK ((c_intervalkm > 0 AND c_intervaldays > 0)),
    CONSTRAINT ck_maintenanceplan_cost CHECK ((c_estimatedcost >= 0.00))
);

CREATE TABLE t_maintenancejob
(
    c_maintenancejobid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_vehicleid INTEGER NOT NULL,
    c_maintenanceplanid INTEGER NULL,
    c_jobtype VARCHAR(30) NOT NULL DEFAULT 'Preventative',
    c_description VARCHAR(300) NOT NULL,
    c_scheduleddate DATE NOT NULL,
    c_completeddate DATE NULL,
    c_odometeratservice INTEGER NOT NULL DEFAULT 0,
    c_actualcost NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_workshopname VARCHAR(120) NOT NULL,
    c_status VARCHAR(20) NOT NULL DEFAULT 'Scheduled',
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_maintenancejob PRIMARY KEY (c_maintenancejobid),
    CONSTRAINT fk_maintenancejob_vehicle FOREIGN KEY (c_vehicleid)
        REFERENCES t_vehicle (c_vehicleid) ON DELETE RESTRICT,
    CONSTRAINT fk_maintenancejob_plan FOREIGN KEY (c_maintenanceplanid)
        REFERENCES t_maintenanceplan (c_maintenanceplanid) ON DELETE SET NULL,
    CONSTRAINT ck_maintenancejob_type CHECK ((c_jobtype IN ('Preventative', 'InspectionRepair', 'Emergency'))),
    CONSTRAINT ck_maintenancejob_odometer CHECK ((c_odometeratservice >= 0)),
    CONSTRAINT ck_maintenancejob_cost CHECK ((c_actualcost >= 0.00)),
    CONSTRAINT ck_maintenancejob_status CHECK ((c_status IN ('Scheduled', 'InProgress', 'Completed', 'Cancelled')))
);

CREATE TABLE t_inspection
(
    c_inspectionid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_bookingid INTEGER NOT NULL,
    c_vehicleid INTEGER NOT NULL,
    c_inspectedbyuserid INTEGER NOT NULL,
    c_inspectiontype VARCHAR(20) NOT NULL,
    c_odometerkm INTEGER NOT NULL,
    c_fuelpercent INTEGER NOT NULL,
    c_damagelist JSONB NOT NULL DEFAULT '[]'::jsonb,
    c_photofiles JSONB NOT NULL DEFAULT '[]'::jsonb,
    c_estimatedrepairtotal NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_notes VARCHAR(400) NULL,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_inspection PRIMARY KEY (c_inspectionid),
    CONSTRAINT fk_inspection_booking FOREIGN KEY (c_bookingid)
        REFERENCES t_booking (c_bookingid) ON DELETE RESTRICT,
    CONSTRAINT fk_inspection_vehicle FOREIGN KEY (c_vehicleid)
        REFERENCES t_vehicle (c_vehicleid) ON DELETE RESTRICT,
    CONSTRAINT fk_inspection_user FOREIGN KEY (c_inspectedbyuserid)
        REFERENCES t_user (c_userid) ON DELETE RESTRICT,
    CONSTRAINT ck_inspection_type CHECK ((c_inspectiontype IN ('CheckOut', 'CheckIn'))),
    CONSTRAINT ck_inspection_odometer CHECK ((c_odometerkm >= 0)),
    CONSTRAINT ck_inspection_fuel CHECK ((c_fuelpercent >= 0 AND c_fuelpercent <= 100)),
    CONSTRAINT ck_inspection_cost CHECK ((c_estimatedrepairtotal >= 0.00))
);

CREATE TABLE t_notification
(
    c_notificationid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_userid INTEGER NULL,
    c_targetrole VARCHAR(20) NOT NULL DEFAULT 'Customer',
    c_eventtype VARCHAR(40) NOT NULL,
    c_title VARCHAR(120) NOT NULL,
    c_message VARCHAR(400) NOT NULL,
    c_isread BOOLEAN NOT NULL DEFAULT FALSE,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_notification PRIMARY KEY (c_notificationid),
    CONSTRAINT fk_notification_user FOREIGN KEY (c_userid)
        REFERENCES t_user (c_userid) ON DELETE CASCADE,
    CONSTRAINT ck_notification_role CHECK ((c_targetrole IN ('Customer', 'Admin', 'All')))
);

CREATE TABLE t_review
(
    c_reviewid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_bookingid INTEGER NOT NULL,
    c_userid INTEGER NOT NULL,
    c_vehicleid INTEGER NOT NULL,
    c_rating INTEGER NOT NULL,
    c_comment VARCHAR(600) NOT NULL,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_review PRIMARY KEY (c_reviewid),
    CONSTRAINT uq_review_booking UNIQUE (c_bookingid),
    CONSTRAINT fk_review_booking FOREIGN KEY (c_bookingid)
        REFERENCES t_booking (c_bookingid) ON DELETE CASCADE,
    CONSTRAINT fk_review_user FOREIGN KEY (c_userid)
        REFERENCES t_user (c_userid) ON DELETE RESTRICT,
    CONSTRAINT fk_review_vehicle FOREIGN KEY (c_vehicleid)
        REFERENCES t_vehicle (c_vehicleid) ON DELETE RESTRICT,
    CONSTRAINT ck_review_rating CHECK ((c_rating >= 1 AND c_rating <= 5))
);

CREATE TABLE t_auditlog
(
    c_auditlogid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_userid INTEGER NULL,
    c_action VARCHAR(80) NOT NULL,
    c_entityname VARCHAR(60) NOT NULL,
    c_entityid VARCHAR(40) NULL,
    c_oldvalues JSONB NULL,
    c_newvalues JSONB NULL,
    c_ipaddress VARCHAR(45) NULL,
    c_correlationid VARCHAR(64) NULL,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_auditlog PRIMARY KEY (c_auditlogid),
    CONSTRAINT fk_auditlog_user FOREIGN KEY (c_userid)
        REFERENCES t_user (c_userid) ON DELETE SET NULL
);

CREATE TABLE t_aiinsight
(
    c_aiinsightid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_categoryid INTEGER NOT NULL,
    c_insighttype VARCHAR(30) NOT NULL,
    c_recommendedmultiplier NUMERIC(5,2) NOT NULL DEFAULT 1.00,
    c_recommendeddailyrate NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_predicteddemandscore NUMERIC(5,2) NOT NULL DEFAULT 0.00,
    c_mapepercent NUMERIC(5,2) NOT NULL DEFAULT 0.00,
    c_rationale TEXT NOT NULL,
    c_allocationadvice TEXT NOT NULL,
    c_source VARCHAR(20) NOT NULL DEFAULT 'nvidia-nim',
    c_payloadjson JSONB NOT NULL DEFAULT '{}'::jsonb,
    c_status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    c_decidedbyuserid INTEGER NULL,
    c_decidedat TIMESTAMPTZ NULL,
    c_createdat TIMESTAMPTZ NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT pk_aiinsight PRIMARY KEY (c_aiinsightid),
    CONSTRAINT fk_aiinsight_category FOREIGN KEY (c_categoryid)
        REFERENCES t_category (c_categoryid) ON DELETE CASCADE,
    CONSTRAINT fk_aiinsight_user FOREIGN KEY (c_decidedbyuserid)
        REFERENCES t_user (c_userid) ON DELETE SET NULL,
    CONSTRAINT ck_aiinsight_type CHECK ((c_insighttype IN ('DynamicPricing', 'DemandForecast'))),
    CONSTRAINT ck_aiinsight_multiplier CHECK ((c_recommendedmultiplier >= 0.80 AND c_recommendedmultiplier <= 1.60)),
    CONSTRAINT ck_aiinsight_source CHECK ((c_source IN ('nvidia-nim', 'rules'))),
    CONSTRAINT ck_aiinsight_status CHECK ((c_status IN ('Pending', 'Accepted', 'Rejected')))
);

CREATE TABLE t_demandhistory
(
    c_demandhistoryid INTEGER GENERATED ALWAYS AS IDENTITY,
    c_categoryid INTEGER NOT NULL,
    c_demanddate DATE NOT NULL,
    c_bookingcount INTEGER NOT NULL DEFAULT 0,
    c_utilizationpercent NUMERIC(5,2) NOT NULL DEFAULT 0.00,
    c_avgdailyrate NUMERIC(12,2) NOT NULL DEFAULT 0.00,
    c_isweekend BOOLEAN NOT NULL DEFAULT FALSE,
    c_isfestival BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT pk_demandhistory PRIMARY KEY (c_demandhistoryid),
    CONSTRAINT uq_demandhistory_cat_date UNIQUE (c_categoryid, c_demanddate),
    CONSTRAINT fk_demandhistory_category FOREIGN KEY (c_categoryid)
        REFERENCES t_category (c_categoryid) ON DELETE CASCADE,
    CONSTRAINT ck_demandhistory_counts CHECK ((c_bookingcount >= 0 AND c_utilizationpercent >= 0.00 AND c_utilizationpercent <= 100.00 AND c_avgdailyrate >= 0.00))
);