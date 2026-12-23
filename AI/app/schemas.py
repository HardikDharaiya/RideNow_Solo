from typing import List
from pydantic import BaseModel, Field


class DemandHistoryPoint(BaseModel):
    demand_date: str = Field(..., min_length=10, max_length=10)
    booking_count: int = Field(..., ge=0, le=10000)
    utilization_percent: float = Field(..., ge=0.0, le=100.0)
    avg_daily_rate: float = Field(..., ge=0.0, le=500000.0)
    is_weekend: bool = False
    is_festival: bool = False


class ForecastRequest(BaseModel):
    category_id: int = Field(..., ge=1)
    category_name: str = Field(..., min_length=2, max_length=50)
    horizon_days: int = Field(default=14, ge=1, le=30)
    history: List[DemandHistoryPoint] = Field(..., min_length=7)


class ForecastDayPoint(BaseModel):
    forecast_date: str
    predicted_bookings: float
    predicted_utilization_percent: float
    is_weekend: bool
    is_festival: bool


class ForecastResponse(BaseModel):
    category_id: int
    category_name: str
    horizon_days: int
    holdout_mape_percent: float
    average_predicted_demand_score: float
    forecast: List[ForecastDayPoint]


class PricingRecommendRequest(BaseModel):
    category_id: int = Field(..., ge=1)
    category_name: str = Field(..., min_length=2, max_length=50)
    current_daily_rate: float = Field(..., gt=0.0, le=500000.0)
    current_hourly_rate: float = Field(..., gt=0.0, le=100000.0)
    total_fleet_count: int = Field(..., ge=1, le=5000)
    available_fleet_count: int = Field(..., ge=0, le=5000)
    history: List[DemandHistoryPoint] = Field(..., min_length=7)
    force_fallback: bool = False


class PricingRecommendResponse(BaseModel):
    category_id: int
    category_name: str
    current_daily_rate: float
    recommended_multiplier: float = Field(..., ge=0.80, le=1.60)
    recommended_daily_rate: float
    recommended_hourly_rate: float
    predicted_demand_score: float = Field(..., ge=0.0, le=100.0)
    availability_ratio: float = Field(..., ge=0.0, le=1.0)
    holdout_mape_percent: float = Field(..., ge=0.0, le=100.0)
    rationale: str
    allocation_advice: str
    source: str
    model_name: str
    forecast: List[ForecastDayPoint]