import os
from pathlib import Path
from typing import Dict
from dotenv import load_dotenv
from fastapi import FastAPI
from app.demand import forecast_category_demand
from app.nim_client import generate_ai_pricing_advice
from app.pricing import compute_dynamic_price
from app.schemas import (
    ForecastRequest,
    ForecastResponse,
    PricingRecommendRequest,
    PricingRecommendResponse,
)

ENV_PATH = Path(__file__).resolve().parents[1] / ".env"
load_dotenv(dotenv_path=ENV_PATH)

app = FastAPI(
    title="RideNow AI Forecasting & Dynamic Pricing Service",
    version="1.0.0",
)


@app.get("/health")
async def health_check() -> Dict[str, object]:
    api_key = os.getenv("NVIDIA_API_KEY", "").strip()
    return {
        "status": "ok",
        "service": "RideNow.AI",
        "model": os.getenv("NVIDIA_MODEL", "nvidia/nemotron-3.5-bolt-e4b"),
        "apiKeyConfigured": bool(api_key) and "REPLACE_WITH" not in api_key,
    }


@app.post("/demand/forecast", response_model=ForecastResponse)
async def forecast_demand(request: ForecastRequest) -> ForecastResponse:
    forecast_points, holdout_mape, avg_demand_score, _ = forecast_category_demand(
        request.history,
        request.horizon_days,
    )

    return ForecastResponse(
        category_id=request.category_id,
        category_name=request.category_name,
        horizon_days=request.horizon_days,
        holdout_mape_percent=holdout_mape,
        average_predicted_demand_score=avg_demand_score,
        forecast=forecast_points,
    )


@app.post("/price/recommend", response_model=PricingRecommendResponse)
async def recommend_price(request: PricingRecommendRequest) -> PricingRecommendResponse:
    forecast_points, holdout_mape, avg_demand_score, festival_days_ahead = forecast_category_demand(
        request.history,
        14,
    )

    pricing_metrics = compute_dynamic_price(
        current_daily_rate=request.current_daily_rate,
        current_hourly_rate=request.current_hourly_rate,
        total_fleet_count=request.total_fleet_count,
        available_fleet_count=request.available_fleet_count,
        predicted_demand_score=avg_demand_score,
        festival_days_ahead=festival_days_ahead,
    )

    clamped_multiplier = round(min(max(pricing_metrics["recommended_multiplier"], 0.80), 1.60), 2)

    advice = await generate_ai_pricing_advice(
        category_name=request.category_name,
        current_daily_rate=request.current_daily_rate,
        recommended_daily_rate=pricing_metrics["recommended_daily_rate"],
        multiplier=clamped_multiplier,
        demand_score=avg_demand_score,
        availability_ratio=pricing_metrics["availability_ratio"],
        festival_days_ahead=festival_days_ahead,
        holdout_mape_percent=holdout_mape,
        force_fallback=request.force_fallback,
    )

    return PricingRecommendResponse(
        category_id=request.category_id,
        category_name=request.category_name,
        current_daily_rate=request.current_daily_rate,
        recommended_multiplier=clamped_multiplier,
        recommended_daily_rate=pricing_metrics["recommended_daily_rate"],
        recommended_hourly_rate=pricing_metrics["recommended_hourly_rate"],
        predicted_demand_score=avg_demand_score,
        availability_ratio=pricing_metrics["availability_ratio"],
        holdout_mape_percent=holdout_mape,
        rationale=advice["rationale"],
        allocation_advice=advice["allocation_advice"],
        source=advice["source"],
        model_name=advice["model_name"],
        forecast=forecast_points,
    )