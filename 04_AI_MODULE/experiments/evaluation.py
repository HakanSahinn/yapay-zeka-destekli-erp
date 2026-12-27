"""Kayan başlangıçlı değerlendirme: her tahmin, yalnızca o günden önceki satışlarla üretilir."""
import numpy as np

from Demand_Forecasting import HORIZON
from experiments import models

TESTS = (90, 60, 30)                        # test pencerelerinin serinin sonuna uzaklığı
WINDOWS = (180, 150, 120, 90, 60, 30)       # testler ve seçimde kullanılan önceki pencereler
REVIEWS = tuple(range(90, 0, -7))           # stok benzetiminde haftalık planlama günleri
ORIGINS = tuple(sorted({*WINDOWS, *REVIEWS}, reverse=True))


def forecast_product(product, names=models.NAMES, forecaster=models.forecast):
    """Ürünün bütün başlangıçlardaki tahminleri: {uzaklık: {yöntem: 30 gün}}."""
    n = len(product.values)
    return {back: {name: forecaster(name, product.days[:n - back], product.values[:n - back]) for name in names}
            for back in ORIGINS}


def actuals(values):
    return {back: values[len(values) - back:len(values) - back + HORIZON] for back in WINDOWS}


def scaled_errors(history, actual, predicted):
    """Ürünler arasında karşılaştırılabilir hatalar; bölen, geçmişte yedi gün önceki satışı kullanmanın hatasıdır."""
    difference = history[7:] - history[:-7]
    error = np.asarray(predicted) - np.asarray(actual)
    return {"mase": float(np.abs(error).mean() / np.abs(difference).mean()),
            "rmsse": float((np.square(error).mean() / np.square(difference).mean()) ** .5),
            "bias": float(error.mean() / history.mean())}


def select(forecasts, actual, back, candidates):
    """Tahmin servisinin kuralı: testten önceki 30 gün boş bırakılır, daha önceki iki pencerede MAE'si düşük olan seçilir."""
    def error(name):
        return np.mean([np.abs(forecasts[b][name] - actual[b]).mean() for b in (back + 90, back + 60)])
    return min(candidates, key=error)
