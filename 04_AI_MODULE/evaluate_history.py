"""Offline, tenant-explicit CSV quality gate and nested rolling evaluation. Never writes SQL."""
import argparse
import csv
import hashlib
import json
import math
from datetime import date, timedelta
from pathlib import Path
from uuid import UUID

import pandas as pd
from Demand_Forecasting import forecast, metrics, MIN_DAYS, HORIZON


def load_history(path, tenant_id, as_of):
    """Require explicit daily observations; a missing day is not evidence of zero sales."""
    tenant = UUID(str(tenant_id))
    groups = {}
    with Path(path).open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if reader.fieldnames != ["tenant_id", "product_id", "date", "quantity"]:
            raise ValueError("Expected columns: tenant_id,product_id,date,quantity")
        for number, row in enumerate(reader, 2):
            try:
                if None in row or any(value is None for value in row.values()):
                    raise ValueError("Malformed columns")
                if UUID(row["tenant_id"]) != tenant:
                    raise ValueError("Mixed or unauthorized tenant")
                product = str(UUID(row["product_id"]))
                day = date.fromisoformat(row["date"])
                if row["date"] != day.isoformat() or day >= as_of:
                    raise ValueError("Only completed ISO business days (Europe/Istanbul) before as-of are accepted")
                quantity = float(row["quantity"])
                if not math.isfinite(quantity) or quantity < 0:
                    raise ValueError("Quantity must be finite and nonnegative")
                observations = groups.setdefault(product, {})
                if day in observations:
                    raise ValueError("Duplicate product/day")
                observations[day] = quantity
            except (ValueError, TypeError) as error:
                raise ValueError(f"CSV row {number}: {error}") from None
    if not groups:
        raise ValueError("Empty dataset")
    result = {}
    for product, observations in sorted(groups.items()):
        days = sorted(observations)
        if len(days) > 730 or len(days) < MIN_DAYS + HORIZON:
            raise ValueError("Each product requires 210..730 daily observations")
        if days[-1] != as_of - timedelta(days=1):
            raise ValueError("History must end on the last completed business day")
        if any(b - a != timedelta(days=1) for a, b in zip(days, days[1:])):
            raise ValueError("Missing daily rows; explicitly supply zero only for confirmed no-sale days")
        result[product] = pd.Series([observations[d] for d in days], index=days)
    return result


def rolling_evaluation(series, windows=3):
    if isinstance(windows, bool) or not isinstance(windows, int) or not 1 <= windows <= 12:
        raise ValueError("Windows must be an integer in 1..12")
    if len(series) < MIN_DAYS + windows * HORIZON:
        raise ValueError("Insufficient history for requested disjoint outer windows")
    folds = []
    actual_all, selected_all, baseline_all = [], [], []
    for cut in range(len(series) - windows * HORIZON, len(series), HORIZON):
        result = forecast(series.iloc[:cut])
        actual = series.iloc[cut:cut + HORIZON].to_numpy(dtype=float).tolist()
        selected = [row["quantity"] for row in result["daily_forecast"]]
        history = series.iloc[:cut].to_numpy(dtype=float).tolist()
        baseline = [history[-7 + i % 7] for i in range(HORIZON)]
        chosen_metrics = metrics(actual, selected)
        base_metrics = metrics(actual, baseline)
        folds.append({"train_through": series.index[cut - 1].isoformat(),
                      "test_start": series.index[cut].isoformat(),
                      "test_end": series.index[cut + HORIZON - 1].isoformat(),
                      "selected_model": result["selected_model"],
                      "validation_folds": result["validation_folds"],
                      "selected_metrics": chosen_metrics, "baseline_metrics": base_metrics,
                      "underperformed_baseline": chosen_metrics["mae"] > base_metrics["mae"]})
        actual_all.extend(actual)
        selected_all.extend(selected)
        baseline_all.extend(baseline)
    return {"observations": len(series), "zero_days": int((series == 0).sum()),
            "folds": folds, "pooled_selected_metrics": metrics(actual_all, selected_all),
            "pooled_baseline_metrics": metrics(actual_all, baseline_all)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input", required=True, type=Path)
    parser.add_argument("--tenant", required=True, type=UUID)
    parser.add_argument("--as-of", required=True, type=date.fromisoformat)
    parser.add_argument("--source", required=True, choices=["synthetic", "real"])
    parser.add_argument("--windows", type=int, default=3)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    if args.input.resolve() == args.output.resolve():
        parser.error("Output must differ from input")
    if args.output.exists():
        parser.error("Output already exists; choose a new report path")
    histories = load_history(args.input, args.tenant, args.as_of)
    report = {"schema_version": 1, "source": args.source,
              "source_sha256": hashlib.sha256(args.input.read_bytes()).hexdigest(),
              "tenant_id": str(args.tenant), "as_of_exclusive": args.as_of.isoformat(),
              "window_days": HORIZON, "windows": args.windows,
              "limitations": ["Sales are not unconstrained demand; stockouts are unobserved.",
                              "Source label is supplied by the operator, not independently verified.",
                              "Offline evaluation does not change production models or write SQL."],
              "products": {key: rolling_evaluation(value, args.windows) for key, value in histories.items()}}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("x", encoding="utf-8") as stream:
        json.dump(report, stream, ensure_ascii=False, indent=2, allow_nan=False)
    print(f"Evaluated {len(histories)} products; report: {args.output}")


if __name__ == "__main__":
    main()
