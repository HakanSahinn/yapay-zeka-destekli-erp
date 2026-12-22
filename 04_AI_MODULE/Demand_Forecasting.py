"""Daily 30-step recursive forecasting with strictly chronological evaluation."""
from datetime import date, timedelta
import numpy as np
import pandas as pd
from sklearn.metrics import mean_absolute_error, mean_squared_error
from xgboost import XGBRegressor

HORIZON = 30
MIN_DAYS = 180


def metrics(actual, predicted):
    a, p = np.asarray(actual, dtype=float), np.asarray(predicted, dtype=float)
    if a.shape != p.shape or not len(a) or not np.isfinite(a).all() or not np.isfinite(p).all():
        raise ValueError("Invalid metric inputs")
    nz = a != 0
    return {
        "mae": float(mean_absolute_error(a, p)),
        "rmse": float(mean_squared_error(a, p) ** .5),
        "mape_percent": float(np.mean(np.abs((a[nz] - p[nz]) / a[nz])) * 100) if nz.any() else None,
        "mape_excluded_zero_days": int((~nz).sum()),
        "wape_percent": float(np.abs(a - p).sum() / np.abs(a).sum() * 100) if np.abs(a).sum() else None,
    }


def features(day, values, start):
    angle = 2 * np.pi * day.timetuple().tm_yday / 365.25
    return [day.weekday(), np.sin(angle), np.cos(angle), (day - start).days,
            values[-1], values[-7], values[-14], values[-28],
            float(np.mean(values[-7:])), float(np.mean(values[-28:]))]


def fit(days, values):
    x = [features(days[i], values[:i], days[0]) for i in range(28, len(values))]
    model = XGBRegressor(n_estimators=160, max_depth=3, learning_rate=.05,
                         objective="reg:squarederror", n_jobs=1, random_state=42,
                         subsample=1, colsample_bytree=1, tree_method="hist")
    model.fit(np.asarray(x), np.asarray(values[28:]))
    return model


def predict(days, values, model=None, horizon=HORIZON):
    history = list(map(float, values))
    predictions = []
    for offset in range(1, horizon + 1):
        day = days[-1] + timedelta(days=offset)
        y = history[-7] if model is None else float(model.predict(np.asarray([features(day, history, days[0])]))[0])
        y = max(0., y)
        if not np.isfinite(y):
            raise ValueError("Non-finite forecast")
        predictions.append(y)
        history.append(y)
    return predictions


def forecast(series: pd.Series):
    if len(series) < MIN_DAYS:
        raise ValueError(f"At least {MIN_DAYS} complete daily observations are required")
    days = list(series.index)
    values = series.to_numpy(dtype=float)
    if not np.isfinite(values).all() or (values < 0).any():
        raise ValueError("Sales must be finite and nonnegative")
    if any(b - a != timedelta(days=1) for a, b in zip(days, days[1:])):
        raise ValueError("Daily observations must be contiguous and ordered")
    folds = []
    for cut in (len(values) - 90, len(values) - 60):
        model = fit(days[:cut], values[:cut])
        truth = values[cut:cut + HORIZON]
        folds.append({"train_through": days[cut - 1].isoformat(),
                      "validation_start": days[cut].isoformat(),
                      "xgboost": metrics(truth, predict(days[:cut], values[:cut], model)),
                      "seasonal_naive": metrics(truth, predict(days[:cut], values[:cut]))})
    selected = min(("seasonal_naive", "xgboost"), key=lambda k: np.mean([f[k]["mae"] for f in folds]))
    cut = len(values) - HORIZON
    model = fit(days[:cut], values[:cut])
    test = {"xgboost": metrics(values[cut:], predict(days[:cut], values[:cut], model)),
            "seasonal_naive": metrics(values[cut:], predict(days[:cut], values[:cut]))}
    future = predict(days, values, fit(days, values) if selected == "xgboost" else None)
    return {"schema_version": 1, "selected_model": selected,
            "trained_through": days[-1].isoformat(), "horizon_days": HORIZON,
            "validation_folds": folds, "test_start": days[cut].isoformat(),
            "test_metrics": test, "metrics": test[selected],
            "total_predicted_quantity": float(sum(future)),
            "daily_forecast": [{"date": (days[-1] + timedelta(days=i+1)).isoformat(),
                                "quantity": float(y)} for i, y in enumerate(future)]}
