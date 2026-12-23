SET client_encoding = 'UTF8';
SET timezone = 'UTC';
SET client_min_messages = WARNING;

TRUNCATE TABLE
    t_payment,
    t_booking,
    t_demandhistory,
    t_review,
    t_inspection
RESTART IDENTITY CASCADE;

SET client_min_messages = NOTICE;

\copy t_booking (c_bookingreference, c_userid, c_vehicleid, c_pickuplocationid, c_returnlocationid, c_promotionid, c_rentaltype, c_pickuptimestamp, c_returntimestamp, c_blockend, c_actualreturntimestamp, c_baserate, c_extrasamount, c_discountamount, c_gstamount, c_depositamount, c_totalamount, c_cancellationfee, c_refundamount, c_extrasjson, c_status, c_cancellationreason, c_createdat, c_updatedat) FROM 'DB/t_booking_history.csv' WITH (FORMAT csv, HEADER true, NULL '');

\copy t_payment (c_bookingid, c_idempotencykey, c_invoicenumber, c_gateway, c_paymentmethoddetail, c_gatewaytoken, c_amount, c_cgstamount, c_sgstamount, c_status, c_paidat) FROM 'DB/t_payment_history.csv' WITH (FORMAT csv, HEADER true, NULL '');

\copy t_demandhistory (c_categoryid, c_demanddate, c_bookingcount, c_utilizationpercent, c_avgdailyrate, c_isweekend, c_isfestival) FROM 'DB/t_demandhistory.csv' WITH (FORMAT csv, HEADER true, NULL '');

INSERT INTO t_review
(
    c_bookingid,
    c_userid,
    c_vehicleid,
    c_rating,
    c_comment,
    c_createdat
)
SELECT
    b.c_bookingid,
    b.c_userid,
    b.c_vehicleid,
    CASE
        WHEN (b.c_bookingid % 5 = 0) THEN 4
        ELSE 5
    END,
    ' Impeccable cabin cleanliness, smooth pickup at the Gujarat hub, and transparent GST billing.',
    b.c_returntimestamp + INTERVAL '1 day'
FROM t_booking AS b
WHERE (b.c_status = 'Completed' AND b.c_bookingid <= 60);

SELECT SETVAL(PG_GET_SERIAL_SEQUENCE('t_booking', 'c_bookingid'), COALESCE((SELECT MAX(c_bookingid) FROM t_booking), 1), TRUE);
SELECT SETVAL(PG_GET_SERIAL_SEQUENCE('t_payment', 'c_paymentid'), COALESCE((SELECT MAX(c_paymentid) FROM t_payment), 1), TRUE);
SELECT SETVAL(PG_GET_SERIAL_SEQUENCE('t_demandhistory', 'c_demandhistoryid'), COALESCE((SELECT MAX(c_demandhistoryid) FROM t_demandhistory), 1), TRUE);
SELECT SETVAL(PG_GET_SERIAL_SEQUENCE('t_review', 'c_reviewid'), COALESCE((SELECT MAX(c_reviewid) FROM t_review), 1), TRUE);
