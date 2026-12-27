"""Kayıtlı tahminlerden hata, sipariş ve stok sonuçlarını hesaplar; model eğitmez."""
import json
import math
import zlib
from datetime import datetime, timezone

import numpy as np
from scipy.stats import friedmanchisquare, rankdata, spearmanr, wilcoxon

from Demand_Forecasting import HORIZON
from experiments import bias_check, models
from experiments import demand_data as data
from experiments import evaluation as ev
from experiments import inventory as inv

ERP, WIDE, PROPOSED, REDUCED, PERFECT = "erp_selection", "wide_selection", "proposed_selection", "xgboost_reduced", "perfect"
STRATEGIES = {ERP: ("seasonal_naive", "xgboost"), WIDE: models.NAMES, PROPOSED: ("seasonal_naive", "xgboost", REDUCED)}
ALL = (*models.NAMES, REDUCED, *STRATEGIES)
VARIANTS = tuple(bias_check.VARIANTS)
LEAD, CRITICAL_DAYS = 7, 5
# tedarik süresi, ekrana yazılan süre, kritik stok (gün)
SCENARIOS = {"ana": (7, 14, 5), "tedarik_3": (3, 10, 5), "tedarik_14": (14, 21, 5),
             "kritik_0": (7, 14, 0), "kritik_10": (7, 14, 10), "aralik_yazilmadi": (7, 7, 5)}
CURVE_DAYS = (0, 2, 5, 10, 15, 20)
ERROR_KINDS, ERROR_SIZES, REPEATS = ("eksik", "fazla", "rastgele"), (0., .1, .2, .3, .5), 10
RESPONSE_SCENARIOS = ("ana", "kritik_0")
STOCK_MEASURES = ("fill_rate", "stockout_share", "stock_days")


def holm(p_values):
    order, adjusted, running = np.argsort(p_values), np.empty(len(p_values)), 0.
    for rank, i in enumerate(order):
        running = max(running, min(1., p_values[i] * (len(p_values) - rank)))
        adjusted[i] = running
    return adjusted


def with_strategies(raw, values, reduced):
    """Ham tahminlere seçim kurallarını, indirgenmiş XGBoost'u ve hatasız tahmini ekler."""
    actual = ev.actuals(values)
    forecasts = {back: dict(zip(models.NAMES, raw[i])) | {REDUCED: reduced[i]} for i, back in enumerate(ev.ORIGINS)}
    chosen = {back: {s: ev.select(forecasts, actual, back, c) for s, c in STRATEGIES.items()} for back in ev.TESTS}
    for back in {*ev.TESTS, *ev.REVIEWS}:
        block = min(b for b in ev.TESTS if b >= back)   # seçim ayda bir yapılır, haftalık planlar onu kullanır
        for strategy in STRATEGIES:
            forecasts[back][strategy] = forecasts[back][chosen[block][strategy]]
        future = values[len(values) - back:][:HORIZON]
        forecasts[back][PERFECT] = np.append(future, np.full(HORIZON - len(future), values[-28:].mean()))
    return forecasts, actual, chosen


def outcome(result, daily):
    """Benzetim sonucunun ürünler arasında karşılaştırılabilir hâli."""
    return {"fill_rate": result["fill_rate"], "stockout_share": result["stockout_days"] / result["days"],
            "stock_days": result["average_stock"] / daily}


def error_response(key, values, perfect, daily, scenario, critical, initial):
    """Yöntemden bağımsız deney: hatasız tahmine denetimli hata eklenip siparişin sonucu ölçülür."""
    lead, coverage, _ = SCENARIOS[scenario]
    rng, found = np.random.default_rng([data.SEED, zlib.crc32(key.encode())]), {kind: {} for kind in ERROR_KINDS}
    for size in ERROR_SIZES:
        runs = {kind: [] for kind in ERROR_KINDS}
        for repeat in range(REPEATS if size else 1):
            paths = {day: inv.controlled_errors(future, daily, size, rng) for day, future in perfect.items()}
            for kind in ERROR_KINDS if repeat == 0 else ("rastgele",):
                runs[kind].append(outcome(inv.simulate(values[-90:], {d: e[kind] for d, e in paths.items()},
                                                       lead, coverage, critical, initial), daily))
        for kind, results in runs.items():
            found[kind][str(size)] = {k: None if results[0][k] is None else float(np.mean([r[k] for r in results])) for k in STOCK_MEASURES}
    return found


def mean_errors(values, actual, predicted, windows):
    folds = [ev.scaled_errors(values[:len(values) - b], actual[b], predicted[b]) for b in windows]
    return {k: float(np.mean([f[k] for f in folds])) for k in folds[0]}


def analyse(product, raw, variants):
    values, n = product.values, len(product.values)
    forecasts, actual, chosen = with_strategies(raw, values, variants[:, VARIANTS.index("ikisi de yok")])
    past = values[:n - 90]
    daily = past[-365:].mean()
    row = {"key": product.key, "source": product.source, "class": product.demand_class, "behaviour": product.behaviour,
           "daily_mean": float(daily), "zero_share": float((past == 0).mean()), "chosen": {s: [chosen[b][s] for b in ev.TESTS] for s in STRATEGIES},
           "orders": {}, "stock": {s: {} for s in SCENARIOS}, "curve": {}, "response": {}}
    row["accuracy"] = {name: mean_errors(values, actual, {b: forecasts[b][name] for b in ev.TESTS}, ev.TESTS) for name in ALL}
    row["variants"] = {stage: {v: mean_errors(values, actual, {b: variants[ev.ORIGINS.index(b), i] for b in windows}, windows)
                               for i, v in enumerate(VARIANTS)} for stage, windows in (("doğrulama", bias_check.VALIDATION), ("test", ev.TESTS))}
    coverage = LEAD + inv.REVIEW_DAYS
    paths = {name: {90 - b: forecasts[b][name] for b in ev.REVIEWS} for name in (*ALL, PERFECT)}
    for name in ALL:
        gaps = np.array([forecasts[b][name][:coverage].sum() - values[n - b:n - b + coverage].sum() for b in ev.REVIEWS if b >= coverage])
        row["orders"][name] = {"over": float(np.maximum(gaps, 0).mean() / (daily * coverage)),
                               "under": float(np.maximum(-gaps, 0).mean() / (daily * coverage))}

    def run(name, lead, written, critical_days):
        critical = math.ceil(daily * critical_days)
        return outcome(inv.simulate(values[n - 90:], paths[name], lead, written, critical,
                                    critical + math.ceil(daily * (lead + inv.REVIEW_DAYS))), daily)

    for name in (*ALL, PERFECT):
        for scenario, settings in SCENARIOS.items():
            row["stock"][scenario][name] = run(name, *settings)
        row["curve"][name] = {str(c): run(name, LEAD, coverage, c) for c in CURVE_DAYS}
    for scenario in RESPONSE_SCENARIOS:
        lead, _, critical_days = SCENARIOS[scenario]
        critical = math.ceil(daily * critical_days)
        row["response"][scenario] = error_response(product.key, values, paths[PERFECT], daily, scenario, critical,
                                                   critical + math.ceil(daily * (lead + inv.REVIEW_DAYS)))
    return row


def pick(rows, *path):
    picked = []
    for row in rows:
        for step in path:
            row = row[step]
        if row is not None:
            picked.append(row)
    return picked


def mean(rows, *path):
    return float(np.mean(pick(rows, *path)))


def median(rows, *path):
    return float(np.median(pick(rows, *path)))


def accuracy_table(rows):
    ranks = {m: np.mean([rankdata([r["accuracy"][n][m] for n in models.NAMES]) for r in rows], axis=0) for m in ("mase", "rmsse")}
    table = {name: {m: mean(rows, "accuracy", name, m) for m in ("mase", "rmsse", "bias")}
             | {f"{m}_median": median(rows, "accuracy", name, m) for m in ("mase", "rmsse", "bias")}
             | {side: median(rows, "orders", name, side) for side in ("under", "over")} for name in ALL}
    for i, name in enumerate(models.NAMES):
        table[name] |= {"rank_mase": float(ranks["mase"][i]), "rank_rmsse": float(ranks["rmsse"][i])}
    return table


def stock_of(rows, *path):
    """Karşılanan talep ve stoksuz gün ortalamadır; stok, çok yavaş satan ürünler ortalamayı bozduğu için ortancadır."""
    return {"fill_rate": mean(rows, *path, "fill_rate"), "stockout_share": mean(rows, *path, "stockout_share"),
            "stock_days": median(rows, *path, "stock_days"), "stock_days_mean": mean(rows, *path, "stock_days")}


def stock_table(rows, scenario):
    return {name: stock_of(rows, "stock", scenario, name) for name in (*ALL, PERFECT)}


def compare(rows, metric, baseline="xgboost"):
    """Aynı ürünlerde eşleştirilmiş Wilcoxon testi; çoklu karşılaştırma Holm ile düzeltilir."""
    others = [n for n in models.NAMES if n != baseline]
    own = np.array([r["accuracy"][baseline][metric] for r in rows])
    p_values, result = [], {}
    for name in others:
        other = np.array([r["accuracy"][name][metric] for r in rows])
        p_values.append(wilcoxon(own, other).pvalue)
        result[name] = {"median_difference": float(np.median(own - other)), "xgboost_better_share": float((own < other).mean())}
    for name, p in zip(others, holm(p_values)):
        result[name]["p_holm"] = float(p)
    columns = [[r["accuracy"][n][metric] for r in rows] for n in models.NAMES]
    return {"friedman_p": float(friedmanchisquare(*columns).pvalue), "pairs": result}


def error_to_stock(rows, scenario="ana"):
    """Ürün içinde on yöntem sıralandığında hata ölçüsünün sipariş sonucuyla ilişkisi (Spearman, ürün ortalaması)."""
    result = {}
    for metric in ("mase", "rmsse", "bias"):
        for target in ("fill_rate", "stock_days"):
            scores = []
            for r in rows:
                pair = [r["accuracy"][n][metric] for n in models.NAMES], [r["stock"][scenario][n][target] for n in models.NAMES]
                if None not in pair[1] and min(map(np.ptp, pair)) > 1e-12:
                    scores.append(spearmanr(*pair).statistic)
            result[f"{metric}_{target}"] = {"mean_spearman": float(np.mean(scores)), "products": len(scores)}
    return result


def variant_table(rows):
    return {stage: {v: {m: mean(rows, "variants", stage, v, m) for m in ("mase", "rmsse", "bias")}
                    | {"mase_median": median(rows, "variants", stage, v, "mase")} for v in VARIANTS} for stage in ("doğrulama", "test")}


def equal_stock(rows, name, critical_days=CURVE_DAYS[:4]):
    """Yöntemin, aynı üründe XGBoost'un tuttuğu stokla karşılayacağı talep farkı; eğriler örtüşmüyorsa ürün sayılmaz."""
    found = {}
    for critical in map(str, critical_days):
        gaps = []
        for row in rows:
            reference, points = row["curve"]["xgboost"][critical], sorted((c["stock_days"], c["fill_rate"]) for c in row["curve"][name].values())
            if reference["fill_rate"] is not None and points[0][0] <= reference["stock_days"] <= points[-1][0]:
                gaps.append(float(np.interp(reference["stock_days"], *zip(*points))) - reference["fill_rate"])
        better, worse = sum(g > 1e-9 for g in gaps), sum(g < -1e-9 for g in gaps)
        found[critical] = {"products": len(gaps), "difference": float(np.mean(gaps)) if gaps else None, "better": better, "worse": worse,
                           "p": float(wilcoxon(gaps).pvalue) if better + worse else 1.}
    return found


def analyse_all(sources=None):
    from experiments.run_experiments import SOURCES, WORK, load
    rows, records = [], {}
    for source in sources or SOURCES:
        record, products = load(source)
        stored, extra = np.load(WORK / f"tahminler_{source}.npz"), np.load(WORK / f"yanlilik_{source}.npz")
        assert list(stored["keys"]) == list(extra["keys"]) == [p.key for p in products]
        assert tuple(stored["origins"]) == tuple(extra["origins"]) == ev.ORIGINS
        assert tuple(stored["names"]) == models.NAMES and tuple(extra["names"]) == VARIANTS
        # tüm özelliklerle kurulan deneme modeli, tahmin servisinin XGBoost'uyla aynı sonucu vermelidir
        np.testing.assert_allclose(extra["forecasts"][:, :, 0], stored["forecasts"][:, :, models.NAMES.index("xgboost")], rtol=1e-4, atol=1e-3)
        rows += [analyse(p, *raw) for p, *raw in zip(products, stored["forecasts"], extra["forecasts"], strict=True)]
        records[source] = {k: v for k, v in record.items() if k != "products"}
        records[source] |= {"first_day": min(p.days[0] for p in products).isoformat(), "last_day": products[0].days[-1].isoformat()}
    return rows, records


def new_product_table(rows):
    """İlk deneyde yer almayan ürünlerde önerilen seçim ile ERP'deki seçim."""
    own, other = (np.array([r["accuracy"][n]["mase"] for r in rows]) for n in (PROPOSED, ERP))
    names = rows[0]["accuracy"]
    return {"count": len(rows), "better": int((own < other - 1e-9).sum()), "worse": int((own > other + 1e-9).sum()), "p": float(wilcoxon(own, other).pvalue),
            "accuracy": {n: {"mase": mean(rows, "accuracy", n, "mase"), "mase_median": median(rows, "accuracy", n, "mase"),
                             "bias": mean(rows, "accuracy", n, "bias")} for n in names}}


def summarize():
    from experiments.run_experiments import ROOT, WORK
    rows, records = analyse_all()
    groups = {"tümü": rows, "gerçek": [r for r in rows if r["source"] != "yapay"]}
    groups |= {s: [r for r in rows if r["source"] == s] for s in records}
    groups |= {c: [r for r in rows if r["class"] == c] for c in data.CLASSES}
    behaviours = {b: [r for r in rows if r["behaviour"] == b and r["source"] == "yapay"] for b in data.BEHAVIOURS}
    fresh = [r for s in records for r in json.loads((WORK / f"yeni_urunler_{s}.json").read_text(encoding="utf-8"))]
    assert not {r["key"] for r in fresh if r["source"] != "yapay"} & {r["key"] for r in rows}
    fresh_groups = {"tümü": fresh, "gerçek": [r for r in fresh if r["source"] != "yapay"]}
    fresh_groups |= {k: [r for r in fresh if k in (r["source"], r["class"])] for k in (*records, *data.CLASSES)}
    fresh_groups |= {f"yapay: {b}": [r for r in fresh if r["behaviour"] == b and r["source"] == "yapay"] for b in data.BEHAVIOURS}
    item = lambda key: key.rsplit("_", 2)[0]    # M5 anahtarı: kalem_eyalet_mağaza
    known = {item(r["key"]) for r in rows if r["source"] == "m5"}
    fresh_groups["m5: yeni kalem"] = [r for r in fresh_groups["m5"] if item(r["key"]) not in known]
    named = groups | {f"yapay: {b}": rs for b, rs in behaviours.items()}
    chosen = {s: [c for r in rows for c in r["chosen"][s]] for s in STRATEGIES}
    report = {
        "schema_version": 1, "generated_at": datetime.now(timezone.utc).isoformat(), "seed": data.SEED, "sources": records,
        "simulation": {"review_days": inv.REVIEW_DAYS, "measured_days": inv.MEASURED, "scenarios": SCENARIOS, "curve_critical_days": CURVE_DAYS},
        "products": {g: {"count": len(rs), "with_measured_demand": len(pick(rs, "stock", "ana", PERFECT, "fill_rate")),
                         "daily_mean_median": median(rs, "daily_mean"), "zero_share": mean(rs, "zero_share")}
                     | {c: sum(r["class"] == c for r in rs) for c in data.CLASSES} for g, rs in groups.items()},
        "accuracy": {g: accuracy_table(rs) for g, rs in named.items()},
        "tests": {g: {m: compare(rs, m) for m in ("mase", "rmsse")} for g, rs in groups.items()},
        "selection_share": {s: {n: chosen[s].count(n) / len(chosen[s]) for n in STRATEGIES[s]} for s in STRATEGIES},
        "xgboost_variants": {g: variant_table(rs) for g, rs in named.items()},
        "new_products": {g: new_product_table(rs) for g, rs in fresh_groups.items()},
        "stock": {s: {g: stock_table(rs, s) for g, rs in groups.items()} for s in SCENARIOS},
        "equal_stock": {g: {n: equal_stock(rs, n) for n in ALL if n != "xgboost"} for g, rs in groups.items()},
        "error_to_stock": {g: error_to_stock(rs) for g, rs in groups.items()},
        "error_response": {s: {g: {k: {str(z): stock_of(rs, "response", s, k, str(z)) for z in ERROR_SIZES} for k in ERROR_KINDS}
                               for g, rs in groups.items()} for s in RESPONSE_SCENARIOS}}
    path = ROOT / "artifacts/Experiment_Results.json"
    path.write_text(json.dumps(report, ensure_ascii=False, indent=1, allow_nan=False), encoding="utf-8")
    print(f"{len(rows)} ürün özetlendi: {path}")
