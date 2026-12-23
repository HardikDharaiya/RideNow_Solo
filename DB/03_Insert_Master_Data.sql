SET client_encoding = 'UTF8';
SET timezone = 'UTC';
SET client_min_messages = WARNING;

TRUNCATE TABLE
    t_telemetry,
    t_demandhistory,
    t_aiinsight,
    t_auditlog,
    t_review,
    t_notification,
    t_inspection,
    t_maintenancejob,
    t_maintenanceplan,
    t_payment,
    t_booking,
    t_policy,
    t_promotion,
    t_pricingrule,
    t_ratecard,
    t_vehicleimage,
    t_vehicle,
    t_location,
    t_category,
    t_refreshtoken,
    t_user
RESTART IDENTITY CASCADE;

SET client_min_messages = NOTICE;

INSERT INTO t_policy
(
    c_policykey,
    c_policyvalue,
    c_description
)
VALUES
    ('MIN_DRIVER_AGE', '21', 'Minimum driver age in years required at pickup time'),
    ('FREE_CANCEL_HOURS', '24', 'Hours prior to pickup eligible for zero cancellation fee'),
    ('CANCEL_FEE_PERCENT', '15.00', 'Percentage of rental base and extras charged when cancelled inside window'),
    ('BUFFER_MINUTES', '60', 'Mandatory vehicle cleaning and turnaround buffer minutes between bookings'),
    ('GST_PERCENT', '18.00', 'Goods and Services Tax percentage split equally into 9 percent CGST and SGST'),
    ('DEPOSIT_PERCENT', '15.00', 'Default refundable security deposit percentage of adjusted base rental'),
    ('LATE_FEE_PER_HOUR', '350.00', 'Late return penalty in INR per hour beyond scheduled return timestamp'),
    ('MAX_RENTAL_DAYS', '90', 'Maximum allowed duration in days for a single reservation'),
    ('SPEED_ALERT_KMH', '110.00', 'Simulated telemetry speed threshold in km/h triggering fleet.alert'),
    ('LOW_FUEL_ALERT_PERCENT', '15', 'Simulated fuel level percentage threshold triggering fleet.alert');

INSERT INTO t_category
(
    c_categoryname,
    c_description,
    c_depositpercent,
    c_isactive
)
VALUES
    ('Economy', 'Fuel-efficient city hatchbacks engineered for effortless urban commuting and tight parking.', 12.00, TRUE),
    ('Sedan', 'Refined three-box saloons offering generous rear legroom and highway cruising comfort.', 15.00, TRUE),
    ('SUV', 'High-ground-clearance sport utility vehicles built for family road trips and rugged terrain.', 18.00, TRUE),
    ('Luxury', 'Executive flagship saloons and touring SUVs with acoustic cabins and chauffeur-grade appointments.', 25.00, TRUE),
    ('Van', 'Multi-purpose 7-to-8 passenger people-movers with modular luggage space for group travel.', 20.00, TRUE);

INSERT INTO t_ratecard
(
    c_categoryid,
    c_hourlyrate,
    c_dailyrate,
    c_weeklyrate,
    c_extrakmrate,
    c_includedkmperday
)
VALUES
    (1, 140.00, 1350.00, 8200.00, 9.00, 240),
    (2, 195.00, 1950.00, 11800.00, 12.00, 250),
    (3, 275.00, 2750.00, 16800.00, 15.00, 260),
    (4, 580.00, 5800.00, 35500.00, 28.00, 250),
    (5, 320.00, 3200.00, 19500.00, 17.00, 280);

INSERT INTO t_pricingrule
(
    c_categoryid,
    c_rulename,
    c_ruletype,
    c_multiplier,
    c_startdate,
    c_enddate,
    c_mindurationdays,
    c_priority,
    c_isactive
)
VALUES
    (NULL, 'Weekend Highway Surge', 'Weekend', 1.12, NULL, NULL, NULL, 1, TRUE),
    (NULL, 'Diwali & New Year Festive Peak', 'Festival', 1.25, '2026-10-25', '2026-11-18', NULL, 2, TRUE),
    (NULL, 'Uttarayan Kite Festival Surge', 'Festival', 1.18, '2027-01-10', '2027-01-18', NULL, 2, TRUE),
    (3, 'Winter Wedding SUV Demand', 'Demand', 1.15, '2026-11-15', '2027-02-15', NULL, 3, TRUE),
    (NULL, 'Weekly Touring Saver (7+ Days)', 'LongDuration', 0.92, NULL, NULL, 7, 4, TRUE),
    (NULL, 'Monthly Corporate Fleet Saver (21+ Days)', 'LongDuration', 0.85, NULL, NULL, 21, 5, TRUE);

INSERT INTO t_promotion
(
    c_promocode,
    c_description,
    c_discountpercent,
    c_maxdiscountamount,
    c_minbookingamount,
    c_validfrom,
    c_validto,
    c_usagelimit,
    c_usedcount,
    c_isactive
)
VALUES
    ('GUJARAT10', 'Flat 10 percent off up to INR 1,500 on Gujarat intercity bookings above INR 2,500.', 10.00, 1500.00, 2500.00, '2025-01-01 00:00:00+00', '2027-12-31 23:59:59+00', 2000, 18, TRUE),
    ('SURATFIRST', 'Welcome 15 percent discount up to INR 1,200 on your first rental from any Surat hub.', 15.00, 1200.00, 1800.00, '2025-01-01 00:00:00+00', '2027-12-31 23:59:59+00', 1000, 42, TRUE),
    ('WEEKENDDRIVE', 'Save 12 percent up to INR 2,000 on SUV and Van road trips.', 12.00, 2000.00, 4000.00, '2025-06-01 00:00:00+00', '2027-12-31 23:59:59+00', 800, 25, TRUE),
    ('LONGSTAY20', 'Save 20 percent up to INR 5,000 on bookings of INR 15,000 or more.', 20.00, 5000.00, 15000.00, '2025-01-01 00:00:00+00', '2027-12-31 23:59:59+00', 500, 9, TRUE);

INSERT INTO t_location
(
    c_locationname,
    c_city,
    c_address,
    c_pincode,
    c_latitude,
    c_longitude,
    c_contactphone,
    c_isactive
)
VALUES
    ('Surat International Airport Hub', 'Surat', 'Terminal Arrival Forecourt, Dumas Road, Surat', '394550', 21.114100, 72.741800, '02612701101', TRUE),
    ('Surat Vesu VIP Road Hub', 'Surat', 'Ground Floor, Sovereign Shoppers, VIP Road, Vesu, Surat', '395007', 21.141800, 72.770900, '02612701102', TRUE),
    ('Surat Adajan Riverfront Hub', 'Surat', 'Opposite Star Bazaar, Pal-Adajan Road, Surat', '395009', 21.192600, 72.789700, '02612701103', TRUE),
    ('Ahmedabad SVPI Airport Hub', 'Ahmedabad', 'Domestic Terminal Parking Bay 4, Hansol, Ahmedabad', '382475', 23.073400, 72.626600, '07922861201', TRUE),
    ('Ahmedabad SG Highway Corporate Hub', 'Ahmedabad', 'Prahlad Nagar Crossroads, Sarkhej-Gandhinagar Highway, Ahmedabad', '380015', 23.012000, 72.510800, '07922861202', TRUE),
    ('Vadodara Alkapuri Station Hub', 'Vadodara', 'RC Dutt Road, Near Vadodara Junction, Alkapuri, Vadodara', '390007', 22.310600, 73.172600, '02652341301', TRUE),
    ('Rajkot Race Course Ring Road Hub', 'Rajkot', 'Imperial Heights Arcade, Race Course Ring Road, Rajkot', '360001', 22.296900, 70.788000, '02812451401', TRUE),
    ('Gandhinagar GIFT City Tower Hub', 'Gandhinagar', 'Zone 1 Multi-Level Car Park, GIFT City, Gandhinagar', '382355', 23.159400, 72.683600, '07923241501', TRUE),
    ('Bharuch Golden Bridge Station Hub', 'Bharuch', 'Station Road, Near Bharuch Railway Junction, Bharuch', '392001', 21.705100, 72.995900, '02642261601', TRUE),
    ('Vapi GIDC Highway Plaza Hub', 'Vapi', 'NH-48 Service Road, Char Rasta, GIDC, Vapi', '396195', 20.371700, 72.928800, '02602421701', TRUE);

INSERT INTO t_user
(
    c_fullname,
    c_email,
    c_passwordhash,
    c_mobile,
    c_role,
    c_dateofbirth,
    c_drivinglicensenumber,
    c_licenseexpiry,
    c_address,
    c_profileimage,
    c_isactive
)
VALUES
    ('Hardik Dharaiya', 'admin@ridenow.in', '$2a$12$t7C6DI5r06JefuqBfHDDUuQ6NIEC8UiZNiFVZ3K1163zgCFGgKmlW', '9876543210', 'Admin', '1998-05-14', 'GJ0520170045123', '2035-05-13', 'RideNow Fleet HQ, VIP Road, Vesu, Surat 395007', NULL, TRUE),
    ('Aarav Patel', 'aarav.patel@ridenow.in', '$2a$12$aCdPhfZfy6odXQz/ujoz3OoO9LyfWNr78.YMWN47ynOdQo2aVmqqW', '9825011223', 'Customer', '1996-08-22', 'GJ0520160088412', '2034-08-21', '402 Green Valley Residency, Adajan, Surat 395009', NULL, TRUE),
    ('Diya Desai', 'diya.desai@ridenow.in', '$2a$12$aCdPhfZfy6odXQz/ujoz3OoO9LyfWNr78.YMWN47ynOdQo2aVmqqW', '9825044556', 'Customer', '1999-11-03', 'GJ0120190033190', '2036-11-02', '12 Shivalik Bungalows, Prahlad Nagar, Ahmedabad 380015', NULL, TRUE),
    ('Rohan Mehta', 'rohan.mehta@ridenow.in', '$2a$12$aCdPhfZfy6odXQz/ujoz3OoO9LyfWNr78.YMWN47ynOdQo2aVmqqW', '9898077889', 'Customer', '1993-02-19', 'GJ0620130071234', '2032-02-18', '78 Sampatrao Colony, Alkapuri, Vadodara 390007', NULL, TRUE),
    ('Kavya Shah', 'kavya.shah@ridenow.in', '$2a$12$aCdPhfZfy6odXQz/ujoz3OoO9LyfWNr78.YMWN47ynOdQo2aVmqqW', '9727033445', 'Customer', '2000-07-30', 'GJ0320200019876', '2038-07-29', '204 Imperial Heights, Race Course Road, Rajkot 360001', NULL, TRUE),
    ('Vikram Solanki', 'vikram.solanki@ridenow.in', '$2a$12$aCdPhfZfy6odXQz/ujoz3OoO9LyfWNr78.YMWN47ynOdQo2aVmqqW', '9909066778', 'Customer', '1991-12-11', 'GJ1820110055432', '2031-12-10', 'Tower B, Infocity Residences, Gandhinagar 382007', NULL, TRUE);

INSERT INTO t_maintenanceplan
(
    c_categoryid,
    c_planname,
    c_intervalkm,
    c_intervaldays,
    c_estimatedcost,
    c_checklistjson,
    c_isactive
)
VALUES
    (1, 'Economy 10,000 km Periodic Service', 10000, 180, 4200.00, '["Synthetic engine oil and filter replacement", "Front and rear brake pad thickness check", "Cabin AC filter cleaning", "Wheel alignment and balancing"]'::jsonb, TRUE),
    (2, 'Sedan 10,000 km Comprehensive Care', 10000, 180, 5800.00, '["Synthetic oil and oil filter change", "Brake fluid and coolant top-up", "Suspension bush and strut inspection", "OBD diagnostic scan"]'::jsonb, TRUE),
    (3, 'SUV 12,000 km Heavy-Duty Inspection', 12000, 180, 8400.00, '["Full drivetrain and differential fluid check", "Four-wheel disc brake service", "Turbocharger and intercooler hose inspection", "All-terrain tire rotation"]'::jsonb, TRUE),
    (4, 'Luxury 8,000 km Executive Service', 8000, 150, 16500.00, '["OEM specification synthetic fluid service", "Adaptive air suspension calibration", "ADAS sensor alignment check", "Interior leather and acoustic seal conditioning"]'::jsonb, TRUE),
    (5, 'Van 10,000 km Commercial Fleet Service', 10000, 150, 7600.00, '["Heavy-load brake rotor and pad replacement check", "Dual-zone rear AC evaporator cleaning", "Clutch plate and transmission linkage check", "High-load tire pressure and tread audit"]'::jsonb, TRUE);

INSERT INTO t_vehicle
(
    c_categoryid,
    c_locationid,
    c_registrationnumber,
    c_brand,
    c_modelname,
    c_manufactureyear,
    c_color,
    c_status,
    c_mileagekm,
    c_lastservicemileagekm,
    c_lastservicedate,
    c_fuelpercent,
    c_primaryimage,
    c_specs,
    c_features,
    c_isactive
)
VALUES
    (1, 1, 'GJ-05-RN-1001', 'Maruti Suzuki', 'Swift ZXi+', 2024, 'Pearl Arctic White', 'Available', 14200, 10000, '2026-08-15', 92, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Manual","fuelType":"Petrol","seats":5,"luggageBags":2,"mileageKmpl":22.3,"horsepower":89}'::jsonb, '["Apple CarPlay","Reverse Camera","Automatic Climate Control","LED Projector Headlamps"]'::jsonb, TRUE),
    (1, 2, 'GJ-05-RN-1002', 'Maruti Suzuki', 'Baleno Alpha AMT', 2024, 'Nexa Blue', 'Available', 18600, 10000, '2026-06-10', 85, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":3,"mileageKmpl":22.9,"horsepower":89}'::jsonb, '["360 Degree Camera","Heads-Up Display","6 Airbags","Rear AC Vents"]'::jsonb, TRUE),
    (1, 3, 'GJ-05-RN-1003', 'Hyundai', 'Grand i10 Nios Asta', 2023, 'Titan Grey', 'Available', 26400, 20000, '2026-07-20', 78, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":2,"mileageKmpl":20.7,"horsepower":82}'::jsonb, '["Wireless Phone Charger","Cruise Control","8-inch Touchscreen","ESC"]'::jsonb, TRUE),
    (1, 4, 'GJ-01-RN-1004', 'Tata', 'Tiago EV XZ+ Tech Lux', 2024, 'Teal Blue', 'Available', 11500, 10000, '2026-09-01', 96, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Electric","seats":5,"luggageBags":2,"mileageKmpl":315.0,"horsepower":74}'::jsonb, '["Fast DC Charging","Multi-Mode Regen","Harman 8-Speaker Audio","Connected Car Telemetry"]'::jsonb, TRUE),
    (1, 5, 'GJ-01-RN-1005', 'Hyundai', 'i20 Sportz IVT', 2024, 'Fiery Red', 'Available', 15800, 10000, '2026-08-05', 88, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":3,"mileageKmpl":19.6,"horsepower":87}'::jsonb, '["Sunroof","Bose Premium Audio","Digital Instrument Cluster","6 Airbags"]'::jsonb, TRUE),
    (1, 6, 'GJ-06-RN-1006', 'Tata', 'Altroz XZ+ iCNG', 2024, 'Opera Blue', 'Available', 19300, 10000, '2026-05-12', 90, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Manual","fuelType":"CNG","seats":5,"luggageBags":2,"mileageKmpl":26.2,"horsepower":73}'::jsonb, '["Twin-Cylinder CNG","Voice-Assisted Sunroof","5-Star Global NCAP","Air Purifier"]'::jsonb, TRUE),
    (1, 7, 'GJ-03-RN-1007', 'Maruti Suzuki', 'WagonR ZXi+ AGS', 2023, 'Magma Grey', 'Available', 28900, 20000, '2026-07-01', 80, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":3,"mileageKmpl":24.4,"horsepower":89}'::jsonb, '["Tall-Boy Cabin","SmartPlay Studio","Hill Hold Assist","Dual Airbags"]'::jsonb, TRUE),
    (1, 8, 'GJ-18-RN-1008', 'Tata', 'Punch Accomplished Dazzle', 2024, 'Tropical Mist', 'Available', 9400, 0, '2026-04-20', 95, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":3,"mileageKmpl":18.8,"horsepower":87}'::jsonb, '["90-Degree Opening Doors","Projector Headlamps","Traction Pro Mode","5-Star Safety"]'::jsonb, TRUE),
    (2, 1, 'GJ-05-RN-2001', 'Honda', 'City ZX CVT', 2024, 'Obsidian Blue Pearl', 'Available', 16400, 10000, '2026-08-18', 94, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":18.4,"horsepower":119}'::jsonb, '["Honda Sensing ADAS","LaneWatch Camera","Electric Sunroof","Leather Upholstery"]'::jsonb, TRUE),
    (2, 2, 'GJ-05-RN-2002', 'Hyundai', 'Verna SX(O) Turbo DCT', 2024, 'Abyss Black', 'Available', 12900, 10000, '2026-09-10', 89, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":20.0,"horsepower":158}'::jsonb, '["Ventilated Front Seats","Level 2 ADAS","Bose 8-Speaker Sound","Dual 10.25-inch Screens"]'::jsonb, TRUE),
    (2, 3, 'GJ-05-RN-2003', 'Volkswagen', 'Virtus GT Plus DSG', 2024, 'Wild Cherry Red', 'Available', 14700, 10000, '2026-08-22', 91, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":19.6,"horsepower":148}'::jsonb, '["1.5L TSI EVO Engine","Ventilated Leather Seats","Electric Sunroof","5-Star Global NCAP"]'::jsonb, TRUE),
    (2, 4, 'GJ-01-RN-2004', 'Skoda', 'Slavia Style 1.5 TSI', 2024, 'Crystal Blue', 'Available', 17200, 10000, '2026-07-14', 86, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":19.4,"horsepower":148}'::jsonb, '["521L Boot Capacity","Subwoofer Audio","Wireless Android Auto","6 Airbags"]'::jsonb, TRUE),
    (2, 5, 'GJ-01-RN-2005', 'Maruti Suzuki', 'Ciaz Alpha AT', 2023, 'Dignity Brown', 'Available', 31200, 30000, '2026-09-25', 84, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":20.0,"horsepower":103}'::jsonb, '["Rear Sunshade","Cruise Control","Smart Hybrid Tech","Spacious Rear Lounge"]'::jsonb, TRUE),
    (2, 6, 'GJ-06-RN-2006', 'Honda', 'City e:HEV Strong Hybrid', 2024, 'Platinum White Pearl', 'Available', 11800, 10000, '2026-09-12', 97, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Hybrid","seats":5,"luggageBags":3,"mileageKmpl":27.1,"horsepower":124}'::jsonb, '["Self-Charging Strong Hybrid","Electronic Parking Brake","Adaptive Cruise Control","6 Airbags"]'::jsonb, TRUE),
    (2, 9, 'GJ-16-RN-2007', 'Maruti Suzuki', 'Dzire ZXi+ AGS', 2024, 'Oxford Blue', 'Available', 21400, 12000, '2026-06-02', 82, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":3,"mileageKmpl":22.6,"horsepower":89}'::jsonb, '["Auto Folding ORVMs","Rear AC Vents","Cruise Control","ESC with Hill Hold"]'::jsonb, TRUE),
    (2, 10, 'GJ-15-RN-2008', 'Hyundai', 'Aura SX+ AMT', 2023, 'Starry Night', 'Available', 24800, 20000, '2026-08-01', 79, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":3,"mileageKmpl":20.5,"horsepower":82}'::jsonb, '["Wireless Charging","Rear Camera","Smart Key Push Start","6 Airbags"]'::jsonb, TRUE),
    (3, 1, 'GJ-05-RN-3001', 'Hyundai', 'Creta SX(O) Diesel AT', 2024, 'Robust Emerald Pearl', 'Available', 15600, 12000, '2026-08-29', 93, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":5,"luggageBags":4,"mileageKmpl":19.1,"horsepower":114}'::jsonb, '["Panoramic Sunroof","Ventilated Seats","360 Camera","Level 2 ADAS"]'::jsonb, TRUE),
    (3, 2, 'GJ-05-RN-3002', 'Mahindra', 'XUV700 AX7 Luxury AWD', 2024, 'Midnight Black', 'Available', 23800, 12000, '2026-05-15', 88, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":7,"luggageBags":4,"mileageKmpl":16.5,"horsepower":182}'::jsonb, '["Skyroof","Sony 12-Speaker 3D Audio","All-Wheel Drive","ADAS with Smart Pilot"]'::jsonb, TRUE),
    (3, 3, 'GJ-05-RN-3003', 'Tata', 'Harrier Fearless+ Dark AT', 2024, 'Oberon Black', 'Available', 14100, 12000, '2026-09-05', 90, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":5,"luggageBags":4,"mileageKmpl":16.8,"horsepower":168}'::jsonb, '["Gesture Powered Tailgate","7 Airbags","JBL 10-Speaker Modes","Panoramic Sunroof"]'::jsonb, TRUE),
    (3, 4, 'GJ-01-RN-3004', 'Kia', 'Seltos GTX+ Turbo DCT', 2024, 'Pewter Olive', 'Available', 16900, 12000, '2026-08-11', 91, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":17.9,"horsepower":158}'::jsonb, '["Dual-Pane Sunroof","Heads-Up Display","Blind View Monitor","Dual-Zone Climate"]'::jsonb, TRUE),
    (3, 5, 'GJ-01-RN-3005', 'Toyota', 'Urban Cruiser Hyryder V Hybrid', 2024, 'Cave Black', 'Available', 13200, 12000, '2026-09-18', 95, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Hybrid","seats":5,"luggageBags":3,"mileageKmpl":27.9,"horsepower":114}'::jsonb, '["Strong Hybrid EV Mode","Ventilated Leather Seats","Panoramic Sunroof","360 Camera"]'::jsonb, TRUE),
    (3, 6, 'GJ-06-RN-3006', 'Mahindra', 'Scorpio-N Z8L Diesel 4WD', 2024, 'Deep Forest Green', 'Available', 19800, 12000, '2026-07-09', 87, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":7,"luggageBags":4,"mileageKmpl":15.4,"horsepower":172}'::jsonb, '["4XPLOR Terrain Management","Sony 3D Audio","Captain Seats","Front & Rear Cameras"]'::jsonb, TRUE),
    (3, 7, 'GJ-03-RN-3007', 'Tata', 'Nexon.ev Empowered+ LR', 2024, 'Empowered Oxide', 'Available', 10800, 0, '2026-06-22', 98, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Electric","seats":5,"luggageBags":3,"mileageKmpl":465.0,"horsepower":142}'::jsonb, '["40.5 kWh Battery","Vehicle-to-Load (V2L)","12.3-inch Cinematic Screen","360 Camera"]'::jsonb, TRUE),
    (3, 8, 'GJ-18-RN-3008', 'Maruti Suzuki', 'Grand Vitara Alpha+ AWD', 2024, 'Celestial Blue', 'Available', 17500, 12000, '2026-08-14', 86, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Manual","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":19.3,"horsepower":102}'::jsonb, '["AllGrip Select 4WD","Panoramic Sunroof","Wireless Charger","Hill Descent Control"]'::jsonb, TRUE),
    (3, 9, 'GJ-16-RN-3009', 'Mahindra', 'Thar Roxx AX7L 4WD', 2024, 'Stealth Black', 'Available', 8900, 0, '2026-08-30', 92, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":5,"luggageBags":4,"mileageKmpl":15.2,"horsepower":172}'::jsonb, '["Panoramic Skyroof","Harman Kardon 9-Speaker Audio","CrawlSmart 4WD","Ventilated Seats"]'::jsonb, TRUE),
    (3, 10, 'GJ-15-RN-3010', 'Tata', 'Safari Accomplished+ 6S AT', 2024, 'Cosmic Gold', 'Available', 22100, 12000, '2026-06-18', 84, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":6,"luggageBags":4,"mileageKmpl":16.3,"horsepower":168}'::jsonb, '["2nd Row Ventilated Captain Seats","Boss Mode","5-Star Bharat NCAP","ADAS Suite"]'::jsonb, TRUE),
    (4, 1, 'GJ-05-RN-4001', 'Toyota', 'Fortuner Legender 4x4 AT', 2024, 'Platinum White Pearl', 'Available', 14800, 8000, '2026-08-03', 96, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":7,"luggageBags":5,"mileageKmpl":14.2,"horsepower":201}'::jsonb, '["Quad-LED Headlamps","JBL 11-Speaker Audio","Kick-Sensor Tailgate","4x4 Low Range"]'::jsonb, TRUE),
    (4, 2, 'GJ-05-RN-4002', 'Mercedes-Benz', 'C-Class C220d Avantgarde', 2024, 'Selenite Grey', 'Available', 9200, 8000, '2026-09-20', 94, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":5,"luggageBags":4,"mileageKmpl":19.8,"horsepower":197}'::jsonb, '["MBUX 11.9-inch Portrait Display","64-Color Ambient Lighting","Burmester 3D Sound","Memory Seats"]'::jsonb, TRUE),
    (4, 4, 'GJ-01-RN-4003', 'BMW', '3 Series Gran Limousine 330Li', 2024, 'Mineral White', 'Available', 11400, 8000, '2026-08-25', 91, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":15.3,"horsepower":255}'::jsonb, '["Extended Executive Wheelbase","Curved iDrive 8 Display","Harman Kardon Surround","Panoramic Glass Roof"]'::jsonb, TRUE),
    (4, 5, 'GJ-01-RN-4004', 'Audi', 'A4 Technology 40 TFSI', 2024, 'Navarra Blue', 'Available', 13600, 8000, '2026-07-19', 89, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":5,"luggageBags":4,"mileageKmpl":17.4,"horsepower":201}'::jsonb, '["Audi Virtual Cockpit Plus","Bang & Olufsen 19-Speaker 3D","3-Zone Climate Control","Matrix LED"]'::jsonb, TRUE),
    (4, 6, 'GJ-06-RN-4005', 'Skoda', 'Kodiaq Laurin & Klement 4x4', 2024, 'Lava Blue Metallic', 'Available', 15200, 8000, '2026-06-14', 90, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":7,"luggageBags":5,"mileageKmpl":13.3,"horsepower":188}'::jsonb, '["Dynamic Chassis Control (DCC)","Canton 12-Speaker Sound","Heating & Cooling Seats","9 Airbags"]'::jsonb, TRUE),
    (4, 8, 'GJ-18-RN-4006', 'BYD', 'Seal Premium Extended Range', 2024, 'Atlantis Grey', 'Available', 7400, 0, '2026-07-10', 99, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Electric","seats":5,"luggageBags":4,"mileageKmpl":650.0,"horsepower":308}'::jsonb, '["82.5 kWh Blade Battery","15.6-inch Rotating Screen","Dynaudio 12-Speaker","Silver-Plated Panoramic Roof"]'::jsonb, TRUE),
    (5, 1, 'GJ-05-RN-5001', 'Toyota', 'Innova Hycross ZX(O) Hybrid', 2024, 'Blackish Ageha Glass Flake', 'Available', 18400, 10000, '2026-07-28', 93, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Hybrid","seats":7,"luggageBags":5,"mileageKmpl":23.2,"horsepower":183}'::jsonb, '["Powered Ottoman Captain Seats","Toyota Safety Sense 3.0","JBL 9-Speaker Audio","Panoramic Sunroof"]'::jsonb, TRUE),
    (5, 2, 'GJ-05-RN-5002', 'Toyota', 'Innova Crysta ZX 2.4 Diesel', 2024, 'Super White', 'Available', 24600, 20000, '2026-08-09', 88, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Manual","fuelType":"Diesel","seats":7,"luggageBags":5,"mileageKmpl":15.6,"horsepower":148}'::jsonb, '["Captain Seats with Foldable Tables","7 Airbags","Rear Auto AC","Cruise Control"]'::jsonb, TRUE),
    (5, 3, 'GJ-05-RN-5003', 'Kia', 'Carens X-Line 1.5 Turbo DCT', 2024, 'Matte Graphite', 'Available', 14900, 10000, '2026-08-19', 90, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":6,"luggageBags":4,"mileageKmpl":16.5,"horsepower":158}'::jsonb, '["Rear Seat Entertainment Screen","One-Touch Electric Tumble","Ventilated Front Seats","Bose 8-Speaker"]'::jsonb, TRUE),
    (5, 4, 'GJ-01-RN-5004', 'Maruti Suzuki', 'Invicto Alpha+ Strong Hybrid', 2024, 'Mystic White', 'Available', 16100, 10000, '2026-08-02', 91, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Hybrid","seats":7,"luggageBags":5,"mileageKmpl":23.2,"horsepower":183}'::jsonb, '["Panoramic Sunroof","360 View Camera","Ventilated Seats","Power Tailgate"]'::jsonb, TRUE),
    (5, 5, 'GJ-01-RN-5005', 'Maruti Suzuki', 'XL6 Alpha+ AT', 2024, 'Brave Khaki', 'Available', 21800, 12000, '2026-06-05', 85, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Petrol","seats":6,"luggageBags":4,"mileageKmpl":20.2,"horsepower":102}'::jsonb, '["Ventilated Front Seats","Captain 2nd Row","360 Camera","UV-Cut Glass"]'::jsonb, TRUE),
    (5, 6, 'GJ-06-RN-5006', 'Maruti Suzuki', 'Ertiga ZXi+ CNG', 2024, 'Auburn Red', 'Available', 23500, 20000, '2026-08-27', 87, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Manual","fuelType":"CNG","seats":7,"luggageBags":4,"mileageKmpl":26.1,"horsepower":87}'::jsonb, '["Factory S-CNG","Roof-Mounted Rear AC","Reclining 3rd Row","4 Airbags"]'::jsonb, TRUE),
    (5, 7, 'GJ-03-RN-5007', 'Toyota', 'Innova Hycross VX 8-Seater', 2024, 'Silver Metallic', 'Available', 19700, 10000, '2026-06-11', 89, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Hybrid","seats":8,"luggageBags":5,"mileageKmpl":23.2,"horsepower":183}'::jsonb, '["8-Passenger Bench Layout","360 Camera","Dual-Zone AC","LED Headlamps"]'::jsonb, TRUE),
    (5, 8, 'GJ-18-RN-5008', 'Kia', 'Carnival Limousine+ AT', 2024, 'Glacier White Pearl', 'Available', 10500, 10000, '2026-09-22', 95, '/assets/vehicles/placeholder-car.svg', '{"transmission":"Automatic","fuelType":"Diesel","seats":7,"luggageBags":6,"mileageKmpl":14.8,"horsepower":190}'::jsonb, '["VIP Lounge Relaxation Seats","Dual Electric Sunroof","Powered Sliding Doors","Bose 12-Speaker"]'::jsonb, TRUE);

INSERT INTO t_vehicleimage
(
    c_vehicleid,
    c_imagepath,
    c_caption,
    c_sortorder
)
SELECT
    v.c_vehicleid,
    v.c_primaryimage,
    v.c_brand || ' ' || v.c_modelname || ' (' || v.c_color || ') exterior view',
    1
FROM t_vehicle AS v
ORDER BY v.c_vehicleid ASC;

