from typing import Dict


def compute_dynamic_price(
    current_daily_rate: float,
    current_hourly_rate: float,
    total_fleet_count: int,
    available_fleet_count: int,
    predicted_demand_score: float,
    festival_days_ahead: int,
) -> Dict[str, float]:
    safe_total = max(int(total_fleet_count), 1)
    safe_available = min(max(int(available_fleet_count), 0), safe_total)

    availability_ratio = round(safe_available / float(safe_total), 4)
    scarcity_factor = 1.0 - availability_ratio

    demand_delta = ((predicted_demand_score - 50.0) / 100.0) * 0.45
    scarcity_delta = (scarcity_factor - 0.45) * 0.40
    festival_boost = min(max(festival_days_ahead, 0) * 0.025, 0.15)

    raw_multiplier = 1.00 + demand_delta + scarcity_delta + festival_boost
    clamped_multiplier = round(min(max(raw_multiplier, 0.80), 1.60), 2)

    recommended_daily = round(current_daily_rate * clamped_multiplier, 2)
    recommended_hourly = round(current_hourly_rate * clamped_multiplier, 2)

    return {
        "recommended_multiplier": clamped_multiplier,
        "recommended_daily_rate": recommended_daily,
        "recommended_hourly_rate": recommended_hourly,
        "availability_ratio": availability_ratio,
    }