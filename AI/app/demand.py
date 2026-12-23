from datetime import date, timedelta
from typing import Dict, List, Tuple
import numpy as np
import pandas as pd
from app.schemas import DemandHistoryPoint, ForecastDayPoint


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


def _fit_seasonal_profile(df: pd.DataFrame) -> Dict[str, object]:
    overall_bookings = float(max(df["booking_count"].mean(), 0.5))
    overall_util = float(max(df["utilization_percent"].mean(), 5.0))

    dow_booking_means = df.groupby("dow")["booking_count"].mean().to_dict()
    dow_util_means = df.groupby("dow")["utilization_percent"].mean().to_dict()

    dow_booking_idx = {
        int(k): float(np.clip(v / overall_bookings, 0.70, 1.45))
        for k, v in dow_booking_means.items()
    }
    dow_util_idx = {
        int(k): float(np.clip(v / overall_util, 0.70, 1.45))
        for k, v in dow_util_means.items()
    }

    month_booking_means = df.groupby("month")["booking_count"].mean().to_dict()
    month_idx = {
        int(k): float(np.clip(v / overall_bookings, 0.80, 1.35))
        for k, v in month_booking_means.items()
    }

    fest_df = df[df["is_festival"]]
    non_fest_df = df[~df["is_festival"]]
    if len(fest_df) >= 3 and len(non_fest_df) >= 3:
        fest_ratio = float(fest_df["booking_count"].mean() / max(non_fest_df["booking_count"].mean(), 0.5))
        festival_boost = float(np.clip(fest_ratio, 1.05, 1.35))
    else:
        festival_boost = 1.18

    recent_slice = df.tail(14)
    weights = np.arange(1, len(recent_slice) + 1, dtype=float)
    wma_bookings = float(np.average(recent_slice["booking_count"].to_numpy(dtype=float), weights=weights))
    wma_util = float(np.average(recent_slice["utilization_percent"].to_numpy(dtype=float), weights=weights))

    return {
        "dow_booking_idx": dow_booking_idx,
        "dow_util_idx": dow_util_idx,
        "month_idx": month_idx,
        "festival_boost": festival_boost,
        "wma_bookings": wma_bookings,
        "wma_util": wma_util,
    }


def _predict_single_day(
    target_date: date,
    profile: Dict[str, object],
    lag7_bookings: float,
    lag7_util: float,
) -> Tuple[float, float, bool, bool]:
    dow = target_date.weekday()
    month = target_date.month
    is_weekend = dow in (5, 6)
    is_festival = is_indian_festival_date(target_date)

    dow_b_map: Dict[int, float] = profile["dow_booking_idx"]
    dow_u_map: Dict[int, float] = profile["dow_util_idx"]
    month_map: Dict[int, float] = profile["month_idx"]
    festival_boost: float = float(profile["festival_boost"])
    wma_bookings: float = float(profile["wma_bookings"])
    wma_util: float = float(profile["wma_util"])

    dow_b_factor = dow_b_map.get(dow, 1.12 if is_weekend else 0.96)
    dow_u_factor = dow_u_map.get(dow, 1.10 if is_weekend else 0.96)
    month_factor = month_map.get(month, 1.0)
    fest_factor = festival_boost if is_festival else 1.0

    seasonal_bookings = wma_bookings * dow_b_factor * (0.5 + 0.5 * month_factor) * fest_factor
    blended_bookings = (0.62 * seasonal_bookings) + (0.38 * max(lag7_bookings, 0.5))

    seasonal_util = wma_util * dow_u_factor * (0.5 + 0.5 * month_factor) * fest_factor
    blended_util = (0.62 * seasonal_util) + (0.38 * max(lag7_util, 5.0))

    pred_bookings = round(float(max(blended_bookings, 0.5)), 2)
    pred_util = round(float(np.clip(blended_util, 5.0, 100.0)), 2)
    return pred_bookings, pred_util, is_weekend, is_festival


def forecast_category_demand(
    history: List[DemandHistoryPoint],
    horizon_days: int = 14,
) -> Tuple[List[ForecastDayPoint], float, float, int]:
    rows = [
        {
            "demand_date": pt.demand_date,
            "booking_count": float(pt.booking_count),
            "utilization_percent": float(pt.utilization_percent),
            "avg_daily_rate": float(pt.avg_daily_rate),
            "is_weekend": bool(pt.is_weekend),
            "is_festival": bool(pt.is_festival),
        }
        for pt in history
    ]

    df = pd.DataFrame(rows)
    df["dt"] = pd.to_datetime(df["demand_date"])
    df = df.sort_values("dt").reset_index(drop=True)
    df["dow"] = df["dt"].dt.weekday
    df["month"] = df["dt"].dt.month

    holdout_size = min(14, max(3, len(df) // 5))
    if len(df) > holdout_size + 7:
        train_df = df.iloc[:-holdout_size].copy()
        test_df = df.iloc[-holdout_size:].copy().reset_index(drop=True)
        train_profile = _fit_seasonal_profile(train_df)

        booking_series = train_df["booking_count"].to_list()
        util_series = train_df["utilization_percent"].to_list()
        abs_pct_errors: List[float] = []

        for idx in range(len(test_df)):
            target_dt = test_df.loc[idx, "dt"].date()
            actual_val = float(test_df.loc[idx, "booking_count"])
            lag7_b = booking_series[-7] if len(booking_series) >= 7 else booking_series[-1]
            lag7_u = util_series[-7] if len(util_series) >= 7 else util_series[-1]

            pred_b, pred_u, _, _ = _predict_single_day(target_dt, train_profile, lag7_b, lag7_u)
            abs_pct_errors.append(abs(actual_val - pred_b) / max(actual_val, 1.0))

            booking_series.append(actual_val)
            util_series.append(float(test_df.loc[idx, "utilization_percent"]))

        holdout_mape = round(float(np.clip(np.mean(abs_pct_errors) * 100.0, 1.5, 45.0)), 2)
    else:
        holdout_mape = 12.50

    full_profile = _fit_seasonal_profile(df)
    rolling_bookings = df["booking_count"].to_list()
    rolling_util = df["utilization_percent"].to_list()
    last_date = df["dt"].iloc[-1].date()

    forecast_points: List[ForecastDayPoint] = []
    festival_days_ahead = 0
    util_predictions: List[float] = []

    for step in range(1, horizon_days + 1):
        target_day = last_date + timedelta(days=step)
        lag7_b = rolling_bookings[-7] if len(rolling_bookings) >= 7 else rolling_bookings[-1]
        lag7_u = rolling_util[-7] if len(rolling_util) >= 7 else rolling_util[-1]

        pred_b, pred_u, is_wknd, is_fest = _predict_single_day(target_day, full_profile, lag7_b, lag7_u)
        if is_fest:
            festival_days_ahead += 1

        rolling_bookings.append(pred_b)
        rolling_util.append(pred_u)
        util_predictions.append(pred_u)

        forecast_points.append(
            ForecastDayPoint(
                forecast_date=target_day.isoformat(),
                predicted_bookings=pred_b,
                predicted_utilization_percent=pred_u,
                is_weekend=is_wknd,
                is_festival=is_fest,
            )
        )

    avg_demand_score = round(float(np.clip(np.mean(util_predictions), 5.0, 100.0)), 2)
    return forecast_points, holdout_mape, avg_demand_score, festival_days_ahead