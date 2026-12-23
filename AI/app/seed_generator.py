from datetime import date, datetime, time, timedelta, timezone
from pathlib import Path
import numpy as np
import pandas as pd


def is_indian_festival_date(target_date: date) -> bool:
    month_day = (target_date.month, target_date.day)
    if (1, 10) <= month_day <= (1, 18):
        return True
    if (3, 12) <= month_day <= (3, 18):
        return True
    if (10, 15) <= month_day <= (11, 18):
        return True
    if (12, 20) <= month_day <= (12, 31):
        return True
    return False


def get_seasonal_multiplier(target_date: date, category_id: int) -> float:
    multiplier = 1.00
    if target_date.weekday() in (5, 6):
        multiplier *= 1.12
    if is_indian_festival_date(target_date):
        multiplier *= 1.25
    elif target_date.month in (5, 6):
        multiplier *= 1.14
    elif target_date.month in (11, 12, 1, 2) and category_id in (3, 4, 5):
        multiplier *= 1.15
    return round(min(max(multiplier, 0.80), 1.60), 2)


def generate_seed_files() -> None:
    rng = np.random.default_rng(20261114)
    base_dir = Path(__file__).resolve().parents[2] / "DB"
    base_dir.mkdir(parents=True, exist_ok=True)

    categories = {
        1: {"name": "Economy", "daily_rate": 1350.00, "deposit_pct": 0.12, "vehicles": list(range(1, 9))},
        2: {"name": "Sedan", "daily_rate": 1950.00, "deposit_pct": 0.15, "vehicles": list(range(9, 17))},
        3: {"name": "SUV", "daily_rate": 2750.00, "deposit_pct": 0.18, "vehicles": list(range(17, 27))},
        4: {"name": "Luxury", "daily_rate": 5800.00, "deposit_pct": 0.25, "vehicles": list(range(27, 33))},
        5: {"name": "Van", "daily_rate": 3200.00, "deposit_pct": 0.20, "vehicles": list(range(33, 41))},
    }

    customer_ids = [2, 3, 4, 5, 6]
    location_ids = list(range(1, 11))
    gateways = [
        ("UPI", "aarav.patel@okaxis"),
        ("Card", "Visa •••• 1111"),
        ("Card", "Mastercard •••• 4444"),
        ("Card", "RuPay •••• 8888"),
        ("Wallet", "RideNow Pay Wallet"),
    ]

    start_date = date(2024, 11, 1)
    end_date = date(2026, 10, 31)
    total_days = (end_date - start_date).days + 1

    vehicle_next_free_day = {vid: start_date for vid in range(1, 41)}
    daily_active_counts = {(cid, start_date + timedelta(days=offset)): 0 for cid in categories for offset in range(total_days)}
    daily_booking_starts = {(cid, start_date + timedelta(days=offset)): 0 for cid in categories for offset in range(total_days)}

    bookings_rows = []
    payments_rows = []
    booking_seq = 1

    for offset in range(total_days):
        current_day = start_date + timedelta(days=offset)
        is_weekend = current_day.weekday() in (5, 6)
        is_festival = is_indian_festival_date(current_day)

        for cid, meta in categories.items():
            fleet_size = len(meta["vehicles"])
            base_prob = 0.24 if cid != 4 else 0.18
            if is_weekend:
                base_prob += 0.14
            if is_festival:
                base_prob += 0.18
            elif current_day.month in (5, 6, 11, 12, 1, 2):
                base_prob += 0.08

            for vid in meta["vehicles"]:
                if vehicle_next_free_day[vid] > current_day:
                    continue
                if rng.random() > base_prob:
                    continue

                duration_days = int(rng.choice([1, 2, 3, 4, 5, 7], p=[0.28, 0.32, 0.18, 0.10, 0.07, 0.05]))
                if current_day + timedelta(days=duration_days) > end_date:
                    duration_days = max(1, (end_date - current_day).days)
                if duration_days <= 0:
                    continue

                pickup_hour = int(rng.choice([8, 9, 10, 11, 14, 16]))
                pickup_dt = datetime.combine(current_day, time(pickup_hour, 0), tzinfo=timezone.utc)
                return_dt = pickup_dt + timedelta(days=duration_days)
                blockend_dt = return_dt + timedelta(hours=1)
                actual_return_dt = return_dt - timedelta(minutes=int(rng.integers(5, 25)))

                seasonal_mult = get_seasonal_multiplier(current_day, cid)
                raw_base = round(meta["daily_rate"] * duration_days * seasonal_mult, 2)
                extras_amt = float(rng.choice([0.00, 250.00, 500.00, 750.00], p=[0.50, 0.25, 0.15, 0.10]))

                promo_id = ""
                discount_amt = 0.00
                if raw_base >= 2500.00 and rng.random() < 0.22:
                    promo_id = "1"
                    discount_amt = min(round(raw_base * 0.10, 2), 1500.00)

                taxable_amt = max((raw_base + extras_amt) - discount_amt, 0.00)
                gst_amt = round(taxable_amt * 0.18, 2)
                cgst_amt = round(gst_amt / 2.0, 2)
                sgst_amt = round(gst_amt - cgst_amt, 2)
                deposit_amt = round(raw_base * meta["deposit_pct"], 2)
                total_amt = round(taxable_amt + gst_amt + deposit_amt, 2)

                user_id = int(rng.choice(customer_ids))
                pickup_loc = int(rng.choice(location_ids))
                return_loc = pickup_loc if rng.random() < 0.80 else int(rng.choice(location_ids))
                rental_type = "LongTerm" if duration_days >= 7 else "Daily"
                created_dt = pickup_dt - timedelta(days=int(rng.integers(1, 10)))

                is_cancelled = rng.random() < 0.06
                status = "Cancelled" if is_cancelled else "Completed"
                cancel_fee = round(taxable_amt * 0.15, 2) if is_cancelled else 0.00
                refund_amt = round(total_amt - cancel_fee, 2) if is_cancelled else deposit_amt
                cancel_reason = "Customer travel schedule changed" if is_cancelled else ""
                actual_ret_str = "" if is_cancelled else actual_return_dt.strftime("%Y-%m-%d %H:%M:%S+00")

                booking_ref = f"RN-{current_day.strftime('%Y%m%d')}-{booking_seq:05d}"

                bookings_rows.append(
                    {
                        "c_bookingreference": booking_ref,
                        "c_userid": user_id,
                        "c_vehicleid": vid,
                        "c_pickuplocationid": pickup_loc,
                        "c_returnlocationid": return_loc,
                        "c_promotionid": promo_id,
                        "c_rentaltype": rental_type,
                        "c_pickuptimestamp": pickup_dt.strftime("%Y-%m-%d %H:%M:%S+00"),
                        "c_returntimestamp": return_dt.strftime("%Y-%m-%d %H:%M:%S+00"),
                        "c_blockend": blockend_dt.strftime("%Y-%m-%d %H:%M:%S+00"),
                        "c_actualreturntimestamp": actual_ret_str,
                        "c_baserate": f"{raw_base:.2f}",
                        "c_extrasamount": f"{extras_amt:.2f}",
                        "c_discountamount": f"{discount_amt:.2f}",
                        "c_gstamount": f"{gst_amt:.2f}",
                        "c_depositamount": f"{deposit_amt:.2f}",
                        "c_totalamount": f"{total_amt:.2f}",
                        "c_cancellationfee": f"{cancel_fee:.2f}",
                        "c_refundamount": f"{refund_amt:.2f}",
                        "c_extrasjson": "[]",
                        "c_status": status,
                        "c_cancellationreason": cancel_reason,
                        "c_createdat": created_dt.strftime("%Y-%m-%d %H:%M:%S+00"),
                        "c_updatedat": return_dt.strftime("%Y-%m-%d %H:%M:%S+00"),
                    }
                )

                gw_name, gw_detail = gateways[int(rng.integers(0, len(gateways)))]
                payments_rows.append(
                    {
                        "c_bookingid": booking_seq,
                        "c_idempotencykey": f"IDEMP-SEED-{booking_seq:06d}",
                        "c_invoicenumber": f"INV-RN-{current_day.strftime('%Y%m')}-{booking_seq:05d}",
                        "c_gateway": gw_name,
                        "c_paymentmethoddetail": gw_detail,
                        "c_gatewaytoken": f"TOK-{gw_name.upper()}-{booking_seq:06d}",
                        "c_amount": f"{total_amt:.2f}",
                        "c_cgstamount": f"{cgst_amt:.2f}",
                        "c_sgstamount": f"{sgst_amt:.2f}",
                        "c_status": "Refunded" if is_cancelled else "Completed",
                        "c_paidat": (created_dt + timedelta(minutes=5)).strftime("%Y-%m-%d %H:%M:%S+00"),
                    }
                )

                if not is_cancelled:
                    vehicle_next_free_day[vid] = current_day + timedelta(days=duration_days + 1)
                    daily_booking_starts[(cid, current_day)] += 1
                    for d_idx in range(duration_days):
                        active_day = current_day + timedelta(days=d_idx)
                        if active_day <= end_date:
                            daily_active_counts[(cid, active_day)] += 1

                booking_seq += 1

    demand_rows = []
    for offset in range(total_days):
        current_day = start_date + timedelta(days=offset)
        is_weekend = current_day.weekday() in (5, 6)
        is_festival = is_indian_festival_date(current_day)
        for cid, meta in categories.items():
            fleet_size = len(meta["vehicles"])
            active_cnt = min(daily_active_counts[(cid, current_day)], fleet_size)
            starts_cnt = daily_booking_starts[(cid, current_day)]
            utilization_pct = round((active_cnt / float(fleet_size)) * 100.0, 2)
            seasonal_mult = get_seasonal_multiplier(current_day, cid)
            avg_rate = round(meta["daily_rate"] * seasonal_mult, 2)
            demand_rows.append(
                {
                    "c_categoryid": cid,
                    "c_demanddate": current_day.strftime("%Y-%m-%d"),
                    "c_bookingcount": max(starts_cnt, active_cnt),
                    "c_utilizationpercent": f"{utilization_pct:.2f}",
                    "c_avgdailyrate": f"{avg_rate:.2f}",
                    "c_isweekend": "true" if is_weekend else "false",
                    "c_isfestival": "true" if is_festival else "false",
                }
            )

    df_bookings = pd.DataFrame(bookings_rows)
    df_payments = pd.DataFrame(payments_rows)
    df_demand = pd.DataFrame(demand_rows)

    bookings_csv = base_dir / "t_booking_history.csv"
    payments_csv = base_dir / "t_payment_history.csv"
    demand_csv = base_dir / "t_demandhistory.csv"

    df_bookings.to_csv(bookings_csv, index=False, encoding="utf-8")
    df_payments.to_csv(payments_csv, index=False, encoding="utf-8")
    df_demand.to_csv(demand_csv, index=False, encoding="utf-8")

    print(f"SEED_GENERATED: bookings={len(df_bookings)}, payments={len(df_payments)}, demand_rows={len(df_demand)}")


if __name__ == "__main__":
    generate_seed_files()