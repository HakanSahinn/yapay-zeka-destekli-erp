"""Deneyi beş adımda çalıştırır: prepare (ürün seçimi), forecast (tahminler), explain (XGBoost yanlılığının nedeni),
confirm (önerilen seçimin yeni ürünlerde sınanması), summarize (hata, sipariş ve stok sonuçları).

Kullanım, 04_AI_MODULE içinden: python -m experiments.run_experiments prepare forecast explain confirm summarize
Ara dosyalar .local/deney altında kalır; yalnızca özet artifacts/Experiment_Results.json dosyasına yazılır.
"""
import os

for variable in ("OMP_NUM_THREADS", "OPENBLAS_NUM_THREADS", "MKL_NUM_THREADS"):
    os.environ.setdefault(variable, "1")  # paralellik süreç düzeyindedir

import argparse
import hashlib
import json
import time
from concurrent.futures import ProcessPoolExecutor
from datetime import date
from pathlib import Path

import numpy as np

from Demand_Forecasting import HORIZON
from experiments import demand_data as data
from experiments import evaluation as ev
from experiments import models

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT.parent / ".local/deney"
FILES = {"uci": WORK / "indirilen/uci/online_retail_ii.zip", "m5": WORK / "indirilen/m5/m5.zip"}
SOURCES = ("yapay", "uci", "m5")


def real_products(source):
    return (data.online_retail_products if source == "uci" else data.m5_products)(FILES[source])


def prepare(source):
    started = time.time()
    record = {"source": source}
    if source == "yapay":
        products = data.synthetic_products()
        record["candidates"] = len(products)
    else:
        record["sha256"] = hashlib.sha256(FILES[source].read_bytes()).hexdigest()
        candidates = real_products(source)
        record["candidates"] = len(candidates)
        record["candidates_by_class"] = {c: sum(p.demand_class == c for p in candidates) for c in data.CLASSES}
        products = data.sample(candidates, data.PER_CLASS)
    record["products"] = [{"key": p.key, "behaviour": p.behaviour, "start": p.start.isoformat(),
                           "values": p.values.tolist()} for p in products]
    (WORK / f"urunler_{source}.json").write_text(json.dumps(record, ensure_ascii=False), encoding="utf-8")
    print(f"{source}: {record['candidates']} uygun ürün, {len(products)} seçildi "
          f"{ {c: sum(p.demand_class == c for p in products) for c in data.CLASSES} } ({time.time() - started:.0f} sn)", flush=True)


def load(source):
    record = json.loads((WORK / f"urunler_{source}.json").read_text(encoding="utf-8"))
    return record, [data.Product(p["key"], source, p["behaviour"], date.fromisoformat(p["start"]),
                                 np.array(p["values"], float)) for p in record["products"]]


def _forecast(product):
    result = ev.forecast_product(product)
    return np.array([[result[back][name] for name in models.NAMES] for back in ev.ORIGINS])


def forecast(source, workers):
    started = time.time()
    _, products = load(source)
    with ProcessPoolExecutor(workers) as pool:
        result = np.array(list(pool.map(_forecast, products)))
    assert result.shape == (len(products), len(ev.ORIGINS), len(models.NAMES), HORIZON)
    np.savez_compressed(WORK / f"tahminler_{source}.npz", forecasts=result, keys=[p.key for p in products],
                        origins=ev.ORIGINS, names=models.NAMES)
    print(f"{source}: {result.size // HORIZON} tahmin ({time.time() - started:.0f} sn)", flush=True)


def explain(source, workers):
    """XGBoost'u takvim konumu özelliklerini çıkararak yeniden çalıştırır."""
    from experiments import bias_check
    started = time.time()
    _, products = load(source)
    np.savez_compressed(WORK / f"yanlilik_{source}.npz", forecasts=bias_check.run(products, workers),
                        keys=[p.key for p in products], origins=ev.ORIGINS, names=list(bias_check.VARIANTS))
    print(f"{source}: yanlılık denemesi ({time.time() - started:.0f} sn)", flush=True)


def confirm(source, workers):
    """Önerilen seçimi, ilk deneyde yer almayan ürünlerde ERP'deki seçimle karşılaştırır."""
    from experiments import new_products
    started = time.time()
    used = {p.key for p in load(source)[1]}
    products = (data.synthetic_products(seed=new_products.SEED) if source == "yapay"
                else new_products.unseen(real_products(source), used, source))
    (WORK / f"yeni_urunler_{source}.json").write_text(json.dumps(new_products.run(products, workers), ensure_ascii=False), encoding="utf-8")
    print(f"{source}: {len(products)} yeni ürün ({time.time() - started:.0f} sn)", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("steps", nargs="+", choices=["prepare", "forecast", "explain", "confirm", "summarize"])
    parser.add_argument("--sources", nargs="+", choices=SOURCES, default=SOURCES)
    parser.add_argument("--workers", type=int, default=max(1, (os.cpu_count() or 2) - 2))
    args = parser.parse_args()
    for step in args.steps:
        if step == "summarize":
            from experiments.summary import summarize
            summarize()
            continue
        for name in args.sources:
            prepare(name) if step == "prepare" else {"forecast": forecast, "explain": explain, "confirm": confirm}[step](name, args.workers)
