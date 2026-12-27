"""Karşılaştırılan on tahmin yöntemi. Hepsi yalnızca kendisine verilen geçmişi görür ve 30 günlük günlük tahmin üretir.

XGBoost ve haftalık referans, tahmin servisindeki kodun kendisidir. Diğer öğrenen modeller aynı on özelliği kullanır;
böylece fark özelliklerden değil algoritmadan gelir. Hiçbir yöntem için test verisine bakılarak ayar yapılmamıştır.
"""
import warnings

import numpy as np
from sklearn.ensemble import HistGradientBoostingRegressor, RandomForestRegressor
from sklearn.linear_model import Ridge
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler

from Demand_Forecasting import HORIZON, features, fit, predict

LABELS = {"seasonal_naive": "Haftalık referans", "moving_average": "Hareketli ortalama (28 gün)", "ses": "Üstel düzeltme",
          "holt_winters": "Holt-Winters", "sba": "Croston-SBA", "sarima": "SARIMA", "ridge": "Ridge regresyonu",
          "random_forest": "Random Forest", "hist_gradient_boosting": "Histogram gradyan artırma", "xgboost": "XGBoost"}
NAMES = tuple(LABELS)
LEARNERS = {
    "ridge": lambda: make_pipeline(StandardScaler(), Ridge(alpha=1.)),
    "random_forest": lambda: RandomForestRegressor(n_estimators=160, min_samples_leaf=5, n_jobs=1, random_state=42),
    "hist_gradient_boosting": lambda: HistGradientBoostingRegressor(max_iter=160, max_depth=3, learning_rate=.05,
                                                                    early_stopping=False, random_state=42),
}


def moving_average(values, horizon):
    return np.full(horizon, np.mean(values[-28:]))


def sba(values, horizon, alpha=.1):
    """Croston yöntemi, Syntetos-Boylan düzeltmesiyle: satış miktarı ve satışlar arası süre ayrı ayrı düzeltilir."""
    size = interval = None
    elapsed = 1
    for value in values:
        if value > 0:
            if size is None:
                size, interval = float(value), float(elapsed)
            else:
                size += alpha * (value - size)
                interval += alpha * (elapsed - interval)
            elapsed = 1
        else:
            elapsed += 1
    return np.zeros(horizon) if size is None else np.full(horizon, (1 - alpha / 2) * size / interval)


def ses(values, horizon):
    from statsmodels.tsa.holtwinters import SimpleExpSmoothing
    return SimpleExpSmoothing(np.asarray(values, float), initialization_method="estimated").fit().forecast(horizon)


def holt_winters(values, horizon):
    """Sönümlü eğilim ve yedi günlük toplamsal mevsim."""
    from statsmodels.tsa.holtwinters import ExponentialSmoothing
    return ExponentialSmoothing(np.asarray(values, float), trend="add", damped_trend=True, seasonal="add",
                                seasonal_periods=7, initialization_method="estimated").fit().forecast(horizon)


def sarima(values, horizon):
    """SARIMA(1,0,1)(0,1,1)₇: haftalık fark alınır, kısa süreli bağımlılık ARMA ile modellenir."""
    from statsmodels.tsa.statespace.sarimax import SARIMAX
    model = SARIMAX(np.asarray(values, float), order=(1, 0, 1), seasonal_order=(0, 1, 1, 7))
    return model.fit(disp=False, maxiter=50).forecast(horizon)


STATISTICAL = {"moving_average": moving_average, "ses": ses, "holt_winters": holt_winters, "sba": sba, "sarima": sarima}


def forecast(name, days, values, horizon=HORIZON):
    values = np.asarray(values, float)
    if name == "seasonal_naive":
        result = predict(days, values, horizon=horizon)
    elif name == "xgboost":
        result = predict(days, values, fit(days, values), horizon)
    elif name in LEARNERS:
        x = np.asarray([features(days[i], values[:i], days[0]) for i in range(28, len(values))])
        result = predict(days, values, LEARNERS[name]().fit(x, values[28:]), horizon)
    else:
        with warnings.catch_warnings():
            warnings.simplefilter("ignore")
            result = STATISTICAL[name](values, horizon)
    result = np.maximum(np.asarray(result, float), 0)
    if result.shape != (horizon,) or not np.isfinite(result).all():
        raise ValueError(f"{name} geçersiz tahmin üretti")
    return result
