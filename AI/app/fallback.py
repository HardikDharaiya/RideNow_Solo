from typing import Dict


def build_deterministic_advice(
    category_name: str,
    multiplier: float,
    demand_score: float,
    availability_ratio: float,
    festival_days_ahead: int,
) -> Dict[str, str]:
    clamped_multiplier = round(min(max(multiplier, 0.80), 1.60), 2)
    avail_pct = round(availability_ratio * 100.0, 1)

    if clamped_multiplier >= 1.20:
        rationale = (
            f"Projected 14-day demand for {category_name} is elevated at {demand_score:.1f}/100 "
            f"with {avail_pct:.1f}% immediate fleet availability and {festival_days_ahead} peak calendar day(s) ahead. "
            f"Applying a {clamped_multiplier:.2f}x rate multiplier protects yield during peak utilization."
        )
        allocation_advice = (
            f"Rebalance idle {category_name} units toward Surat Airport and Ahmedabad SG Highway hubs "
            f"48 hours before the weekend peak and expedite preventative workshop handovers."
        )
    elif clamped_multiplier >= 1.05:
        rationale = (
            f"Steady demand momentum ({demand_score:.1f}/100) and moderate {avail_pct:.1f}% fleet availability "
            f"for {category_name} support a measured {clamped_multiplier:.2f}x pricing adjustment."
        )
        allocation_advice = (
            f"Maintain current hub distribution across Surat, Ahmedabad, and Vadodara while holding "
            f"2 reserve {category_name} vehicles for short-notice corporate bookings."
        )
    elif clamped_multiplier <= 0.92:
        rationale = (
            f"Forecasted {category_name} demand is softer at {demand_score:.1f}/100 with high {avail_pct:.1f}% "
            f"open inventory. A promotional {clamped_multiplier:.2f}x rate adjustment stimulates multi-day bookings."
        )
        allocation_advice = (
            f"Schedule pending periodic maintenance for {category_name} units during this low-demand window "
            f"and feature weekly saver offers on the customer catalog."
        )
    else:
        rationale = (
            f"Forecasted {category_name} demand ({demand_score:.1f}/100) and {avail_pct:.1f}% availability "
            f"are balanced. Keeping rates near {clamped_multiplier:.2f}x preserves competitive conversion."
        )
        allocation_advice = (
            f"Keep existing Gujarat hub allocations steady and monitor weekend booking velocity across Surat and Rajkot."
        )

    return {
        "rationale": rationale,
        "allocation_advice": allocation_advice,
        "source": "rules",
        "model_name": "deterministic-rules-v1",
    }