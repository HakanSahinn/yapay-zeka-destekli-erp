"""Önerilen seçim kuralını, ilk deneyde hiç kullanılmamış ürünlerde sınar.

Kural ilk deneyin test sonuçları görüldükten sonra belirlendiği için aynı ürünler kanıt sayılmaz. Karşılaştırma
çalıştırılmadan önce sabitlendi: önerilen seçim ile ERP'deki seçim, üç test penceresinin ortalama MASE değeriyle karşılaştırılır.
"""
from concurrent.futures import ProcessPoolExecutor

import numpy as np

from Demand_Forecasting import features, fit, predict
from experiments import bias_check
from experiments import demand_data as data
from experiments import evaluation as ev

SEED = data.SEED + 1
PER_CLASS = {"uci": 25, "m5": 50}
REDUCED = "xgboost_reduced"
STRATEGIES = {"erp_selection": ("seasonal_naive", "xgboost"), "proposed_selection": ("seasonal_naive", "xgboost", REDUCED)}


def unseen(candidates, used, source):
    """İlk deneyde seçilmemiş ürünlerden sınıf başına eşit sayıda ürün."""
    return data.sample([p for p in candidates if p.key not in used], PER_CLASS[source], seed=SEED)


def score(product):
    """Üç test penceresinin ortalama hataları; seçim tahmin servisinin doğrulama kuralıyla yapılır."""
    values, actual, forecasts = product.values, ev.actuals(product.values), {}
    settings = fit(product.days[:60], values[:60]).get_params()
    for back in ev.WINDOWS:
        cut = len(values) - back
        days, history = product.days[:cut], values[:cut]
        x = np.asarray([features(days[i], history[:i], days[0]) for i in range(28, cut)])
        train = lambda variant: predict(days, history, bias_check.Subset(bias_check.VARIANTS[variant], settings).fit(x, history[28:]))
        forecasts[back] = {"seasonal_naive": predict(days, history), "xgboost": train("tüm özellikler"), REDUCED: train("ikisi de yok")}
    names = {n: (lambda back, n=n: n) for n in forecasts[ev.TESTS[0]]}
    names |= {s: (lambda back, c=c: ev.select(forecasts, actual, back, c)) for s, c in STRATEGIES.items()}
    folds = {n: [ev.scaled_errors(values[:len(values) - b], actual[b], forecasts[b][choose(b)]) for b in ev.TESTS] for n, choose in names.items()}
    return {"key": product.key, "source": product.source, "class": product.demand_class, "behaviour": product.behaviour,
            "accuracy": {n: {k: float(np.mean([f[k] for f in fs])) for k in fs[0]} for n, fs in folds.items()}}


def run(products, workers):
    with ProcessPoolExecutor(workers) as pool:
        return list(pool.map(score, products, chunksize=4))
