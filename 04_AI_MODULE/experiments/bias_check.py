"""XGBoost'un seyrek satışta fazla tahmin yapmasının nedeni: takvim konumu özellikleri çıkarılıp tahminler yinelenir."""
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from xgboost import XGBRegressor

from Demand_Forecasting import features, fit, predict
from experiments import evaluation as ev

# features() sırası: haftanın günü, yılın günü (sin, cos), gün sayısı, dört gecikme, iki ortalama
VARIANTS = {"tüm özellikler": (0, 1, 2, 3, 4, 5, 6, 7, 8, 9), "gün sayısı yok": (0, 1, 2, 4, 5, 6, 7, 8, 9),
            "yılın günü yok": (0, 3, 4, 5, 6, 7, 8, 9), "ikisi de yok": (0, 4, 5, 6, 7, 8, 9)}
VALIDATION = tuple(b for b in ev.WINDOWS if b not in ev.TESTS)


class Subset:
    """Aynı ayarlarla, yalnızca seçilen özelliklerle eğitilen XGBoost."""

    def __init__(self, columns, settings):
        self.columns, self.model = list(columns), XGBRegressor(**settings)

    def fit(self, x, y):
        self.model.fit(x[:, self.columns], y)
        return self

    def predict(self, x):
        return self.model.predict(x[:, self.columns])


def variant_forecasts(product, origins=ev.ORIGINS):
    """Dizi: başlangıç × özellik seçeneği × 30 gün."""
    values, result = product.values, []
    settings = fit(product.days[:60], values[:60]).get_params()
    for back in origins:
        cut = len(values) - back
        days, history = product.days[:cut], values[:cut]
        x = np.asarray([features(days[i], history[:i], days[0]) for i in range(28, cut)])
        result.append([predict(days, history, Subset(columns, settings).fit(x, history[28:])) for columns in VARIANTS.values()])
    return np.array(result, float)


def run(products, workers):
    with ProcessPoolExecutor(workers) as pool:
        return np.array(list(pool.map(variant_forecasts, products, chunksize=4)))
