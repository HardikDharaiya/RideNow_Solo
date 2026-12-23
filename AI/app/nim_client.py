import asyncio
import json
import os
import re
from pathlib import Path
from typing import Dict
import httpx
from dotenv import load_dotenv
from app.fallback import build_deterministic_advice

ENV_PATH = Path(__file__).resolve().parents[1] / ".env"
load_dotenv(dotenv_path=ENV_PATH)


def _sanitize_category_label(raw_name: str) -> str:
    cleaned = re.sub(r"[^A-Za-z0-9\s\-]", "", raw_name or "").strip()
    return cleaned[:40] if cleaned else "Fleet Category"


def _extract_json_object(raw_text: str) -> Dict[str, str]:
    text = (raw_text or "").strip()
    if text.startswith("```"):
        text = re.sub(r"^```[a-zA-Z]*\s*", "", text)
        text = re.sub(r"\s*```$", "", text)
    start_idx = text.find("{")
    end_idx = text.rfind("}")
    if start_idx == -1 or end_idx == -1 or end_idx <= start_idx:
        raise ValueError("JSON object boundary missing in model output.")
    parsed = json.loads(text[start_idx : end_idx + 1])
    if not isinstance(parsed, dict):
        raise ValueError("Model output root is not a JSON object.")
    rationale = str(parsed.get("rationale", "")).strip()
    advice = str(parsed.get("allocation_advice", "")).strip()
    if len(rationale) < 15 or len(advice) < 15:
        raise ValueError("Model output fields are incomplete.")
    return {
        "rationale": rationale[:500],
        "allocation_advice": advice[:500],
    }


async def generate_ai_pricing_advice(
    category_name: str,
    current_daily_rate: float,
    recommended_daily_rate: float,
    multiplier: float,
    demand_score: float,
    availability_ratio: float,
    festival_days_ahead: int,
    holdout_mape_percent: float,
    force_fallback: bool = False,
) -> Dict[str, str]:
    if force_fallback:
        return build_deterministic_advice(
            category_name,
            multiplier,
            demand_score,
            availability_ratio,
            festival_days_ahead,
        )

    api_key = os.getenv("NVIDIA_API_KEY", "").strip()
    base_url = os.getenv("NVIDIA_BASE_URL", "https://integrate.api.nvidia.com/v1").strip().rstrip("/")
    model_name = os.getenv("NVIDIA_MODEL", "nvidia/nemotron-3.5-bolt-e4b").strip()

    if not api_key or "REPLACE_WITH" in api_key:
        return build_deterministic_advice(
            category_name,
            multiplier,
            demand_score,
            availability_ratio,
            festival_days_ahead,
        )

    safe_cat = _sanitize_category_label(category_name)
    avail_pct = round(availability_ratio * 100.0, 1)

    system_prompt = (
        "You are a senior car rental revenue and fleet operations analyst for RideNow Gujarat. "
        "Reply with ONLY a single valid JSON object containing exactly two keys: "
        "\"rationale\" (2 concise sentences explaining the pricing multiplier) and "
        "\"allocation_advice\" (1-2 concise sentences advising fleet hub allocation across Gujarat cities). "
        "Use professional American English and avoid markdown fences."
    )

    user_prompt = (
        f"Numeric telemetry summary only: category={safe_cat}, "
        f"current_daily_rate_inr={current_daily_rate:.2f}, "
        f"recommended_daily_rate_inr={recommended_daily_rate:.2f}, "
        f"multiplier={multiplier:.2f}, "
        f"predicted_14d_demand_score={demand_score:.1f}/100, "
        f"immediate_availability_percent={avail_pct:.1f}%, "
        f"upcoming_festival_days={festival_days_ahead}, "
        f"forecast_holdout_mape_percent={holdout_mape_percent:.2f}%."
    )

    payload = {
        "model": model_name,
        "messages": [
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_prompt},
        ],
        "temperature": 0.2,
        "max_tokens": 280,
        "stream": False,
        "chat_template_kwargs": {
            "enable_thinking": False,
        },
    }

    headers = {
        "Authorization": f"Bearer {api_key}",
        "Content-Type": "application/json",
    }

    endpoint = f"{base_url}/chat/completions"

    for attempt in range(2):
        try:
            async with httpx.AsyncClient(timeout=25.0) as client:
                response = await client.post(endpoint, headers=headers, json=payload)
                if response.status_code == 200:
                    data = response.json()
                    content = data["choices"][0]["message"]["content"]
                    parsed = _extract_json_object(content)
                    return {
                        "rationale": parsed["rationale"],
                        "allocation_advice": parsed["allocation_advice"],
                        "source": "nvidia-nim",
                        "model_name": model_name,
                    }
                if response.status_code in (429, 500, 502, 503, 504) and attempt == 0:
                    await asyncio.sleep(1.2)
                    continue
                break
        except Exception:
            if attempt == 0:
                await asyncio.sleep(1.0)
                continue
            break

    return build_deterministic_advice(
        category_name,
        multiplier,
        demand_score,
        availability_ratio,
        festival_days_ahead,
    )