import io
import json
import unittest
import zipfile
from datetime import date
from pathlib import Path

import numpy as np

import Demand_Forecasting as production
from experiments import bias_check
from experiments import demand_data as data
from experiments import evaluation as ev
from experiments import inventory as inv
from experiments import models
from experiments import new_products
from experiments import summary


def product(values, behaviour="deneme"):
    start = date(2025, 1, 1)
    return data.Product("P", "sentetik", behaviour, start, np.asarray(values, float))


def sheet_xml(rows):
    cells = []
    for number, row in enumerate(rows, 1):
        line = "".join(f'<c r="{chr(65+i)}{number}" t="inlineStr"><is><t>{v}</t></is></c>' if isinstance(v, str)
                       else f'<c r="{chr(65+i)}{number}"><v>{v}</v></c>' for i, v in enumerate(row) if v is not None)
        cells.append(f'<row r="{number}">{line}</row>')
    return ('<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>'
            + "".join(cells) + "</sheetData></worksheet>")


def workbook(*sheets):
    """Online Retail II ile aynı sütunlara sahip küçük bir xlsx."""
    stream = io.BytesIO()
    with zipfile.ZipFile(stream, "w") as archive:
        for number, rows in enumerate(sheets, 1):
            archive.writestr(f"xl/worksheets/sheet{number}.xml", sheet_xml(rows))
    return stream.getvalue()


class DemandDataChecks(unittest.TestCase):
    def test_demand_classes_follow_published_cutoffs(self):
        self.assertEqual(data.classify([5, 6, 5, 6] * 20), "düzenli")
        self.assertEqual(data.classify([1, 1, 1, 30] * 20), "dalgalı")
        self.assertEqual(data.classify([0, 0, 5, 0] * 20), "seyrek")
        self.assertEqual(data.classify([0, 0, 1, 0, 0, 0, 40, 0, 0, 1] * 20), "düzensiz-seyrek")
        with self.assertRaises(ValueError): data.classify([0, 0, 0])

    def test_synthetic_set_is_reproducible_and_covers_every_class(self):
        first, again = data.synthetic_products(), data.synthetic_products()
        self.assertEqual(len(first), len(data.BEHAVIOURS) * data.PER_BEHAVIOUR)
        for a, b in zip(first, again, strict=True):
            np.testing.assert_array_equal(a.values, b.values)
        self.assertEqual({p.demand_class for p in first}, set(data.CLASSES))
        for p in first:
            self.assertTrue(np.isfinite(p.values).all() and (p.values >= 0).all() and p.values[0] > 0)
            self.assertGreaterEqual(len(p.values), data.DAYS - 30)

    def test_class_and_eligibility_ignore_the_test_period(self):
        rng = np.random.default_rng(1)
        values = rng.poisson(8, data.DAYS).astype(float)
        changed = values.copy()
        changed[-data.HELD_OUT:] = 0
        self.assertTrue(data.eligible(values) and data.eligible(changed))
        self.assertEqual(product(values).demand_class, product(changed).demand_class)
        stopped = values.copy()
        stopped[-data.HELD_OUT - 90:] = 0
        self.assertFalse(data.eligible(stopped))

    def test_sample_is_balanced_and_reproducible(self):
        products = [data.Product(f"{c}{i}", "m5", c, date(2025, 1, 1), np.ones(3)) for c in "ab" for i in range(40)]
        chosen = data.sample(products, 5, key=lambda p: p.behaviour)
        self.assertEqual([p.behaviour for p in chosen].count("a"), 5)
        self.assertEqual([p.key for p in chosen], [p.key for p in data.sample(products[::-1], 5, key=lambda p: p.behaviour)])

    def test_online_retail_drops_cancelled_sales_like_the_erp(self):
        day = 40148.5  # 1 Aralık 2009, 12.00
        header = ["Invoice", "StockCode", "Description", "Quantity", "InvoiceDate", "Price", "Customer ID", "Country"]
        rows = [header, [489434, 85048, "x", 12, day, 6.95, 13085, "UK"], ["489435", "85123A", "x", 6, day, 2.5, 13085, "UK"],
                [489436, 85048, "x", 100, day, 6.95, 13085, "UK"], ["C489440", 85048, "x", -100, day + 1, 6.95, 13085, "UK"],
                [489441, 85048, "x", 5, day + 1, 0, None, "UK"], [489442, "POST", "x", 3, day, 18, 13085, "UK"]]
        totals = data.online_retail_daily(data.read_workbook(io.BytesIO(workbook(rows))))
        self.assertEqual(totals, {"85048": {date(2009, 12, 1): 12.0}, "85123A": {date(2009, 12, 1): 6.0}})

    def test_days_repeated_in_both_sheets_are_counted_once(self):
        header = ["Invoice", "StockCode", "Description", "Quantity", "InvoiceDate", "Price", "Customer ID", "Country"]
        sale = lambda day, quantity: [1, 85048, "x", quantity, day, 2, 13085, "UK"]
        book = workbook([header, sale(40148, 4), sale(40149, 7)], [header, sale(40149, 7), sale(40150, 9)])
        totals = data.online_retail_daily(data.read_workbook(io.BytesIO(book)))
        self.assertEqual(totals, {"85048": {date(2009, 12, 1): 4.0, date(2009, 12, 2): 7.0, date(2009, 12, 3): 9.0}})


class ModelChecks(unittest.TestCase):
    def test_sba_matches_hand_calculation(self):
        # Düzey 2 → 2+0,1·(4−2)=2,2; aralık 2 → 2+0,1·(3−2)=2,1; düzeltme (1−0,1/2).
        forecast = models.sba([0, 2, 0, 0, 4, 0], 3)
        np.testing.assert_allclose(forecast, [.95 * 2.2 / 2.1] * 3)

    def test_moving_average_uses_last_four_weeks(self):
        np.testing.assert_allclose(models.moving_average([100] * 50 + [3] * 28, 2), [3, 3])

    def test_production_model_is_used_unchanged(self):
        p = data.synthetic_products()[0]
        days, values = p.days[:400], p.values[:400]
        expected = production.predict(days, values, production.fit(days, values))
        np.testing.assert_allclose(models.forecast("xgboost", days, values), expected)
        np.testing.assert_allclose(models.forecast("seasonal_naive", days, values), production.predict(days, values))

    def test_learners_are_finite_nonnegative_and_repeatable(self):
        p = data.synthetic_products()[-1]
        for name in ("ridge", "random_forest", "hist_gradient_boosting", "sba", "moving_average"):
            with self.subTest(name):
                first = models.forecast(name, p.days[:300], p.values[:300])
                self.assertEqual(first.shape, (production.HORIZON,))
                self.assertTrue(np.isfinite(first).all() and (first >= 0).all())
                np.testing.assert_array_equal(first, models.forecast(name, p.days[:300], p.values[:300]))


class EvaluationChecks(unittest.TestCase):
    def test_forecasts_never_see_the_future(self):
        values = np.random.default_rng(3).poisson(6, data.DAYS).astype(float)
        values[0] = 5
        seen = []
        ev.forecast_product(product(values), names=("a",),
                            forecaster=lambda name, days, history: seen.append(len(history)) or np.zeros(production.HORIZON))
        self.assertEqual(sorted(seen), sorted(len(values) - b for b in ev.ORIGINS))
        self.assertLessEqual(max(seen), len(values) - min(ev.ORIGINS))

    def test_scaled_errors_match_hand_calculation(self):
        history = np.array([1, 1, 1, 1, 1, 1, 1, 3, 3, 3, 3, 3, 3, 3], float)  # yedi günlük fark hep 2
        result = ev.scaled_errors(history, np.array([2., 2.]), np.array([3., 5.]))
        self.assertAlmostEqual(result["mase"], (1 + 3) / 2 / 2)
        self.assertAlmostEqual(result["rmsse"], (((1 + 9) / 2) / 4) ** .5)
        self.assertAlmostEqual(result["bias"], 2 / history.mean())

    def test_selection_uses_only_earlier_windows_and_prefers_reference_on_tie(self):
        actual = {b: np.zeros(30) for b in ev.WINDOWS}
        good, bad = np.zeros(30), np.ones(30)
        forecasts = {b: {"seasonal_naive": bad, "xgboost": good} for b in ev.WINDOWS}
        forecasts[90] = {"seasonal_naive": good, "xgboost": bad}   # test penceresi seçimi etkilememeli
        forecasts[120] = {"seasonal_naive": good, "xgboost": bad}  # üretimde ayrılan son 30 gün de etkilememeli
        self.assertEqual(ev.select(forecasts, actual, 90, ("seasonal_naive", "xgboost")), "xgboost")
        same = {b: {"seasonal_naive": bad, "xgboost": bad} for b in ev.WINDOWS}
        self.assertEqual(ev.select(same, actual, 90, ("seasonal_naive", "xgboost")), "seasonal_naive")


class InventoryChecks(unittest.TestCase):
    def test_suggestion_matches_erp_formula(self):
        self.assertEqual(inv.suggestion([2.5] * 30, 4, critical=10, stock=6, incoming=5), 9)
        self.assertEqual(inv.suggestion([2.55] * 30, 4, critical=10, stock=6, incoming=5), 10)
        self.assertEqual(inv.suggestion([1] * 30, 4, critical=0, stock=50, incoming=0), 0)

    def test_suggestion_matches_the_real_application_output(self):
        path = Path(__file__).resolve().parents[1] / "artifacts/Mrp_E2E_Result.json"
        rows = json.loads(path.read_text(encoding="utf-8"))["Suggestions"]
        self.assertGreater(len(rows), 0)
        for row in rows:
            forecast = [x["Quantity"] for x in row["DailyForecast"]]
            self.assertEqual(inv.suggestion(forecast, row["LeadTimeDays"], row["SafetyStock"], row["CurrentStock"],
                                            row["ConfirmedIncomingQuantity"]), row["SuggestedPurchaseQuantity"])

    def test_perfect_forecast_with_review_in_coverage_never_runs_out(self):
        demand = np.random.default_rng(5).poisson(9, 90).astype(float)
        paths = {t: np.append(demand[t:], np.full(30, 9.))[:30] for t in range(0, 90, 7)}
        result = inv.simulate(demand, paths, lead=7, coverage=14, critical=0, initial=200)
        self.assertEqual(result["lost"], 0)
        self.assertEqual(result["stockout_days"], 0)

    def test_order_arrives_after_lead_time_and_lost_sales_are_counted(self):
        demand = np.full(90, 10.)
        paths = {t: np.zeros(30) for t in range(0, 90, 7)}
        result = inv.simulate(demand, paths, lead=7, coverage=7, critical=0, initial=0)
        self.assertEqual(result["fill_rate"], 0)
        self.assertEqual(result["stockout_days"], result["days"])
        better = inv.simulate(demand, {t: np.full(30, 10.) for t in paths}, lead=7, coverage=14, critical=0, initial=0)
        self.assertGreater(better["fill_rate"], .9)

    def test_same_size_errors_differ_only_in_direction(self):
        future = np.arange(30, dtype=float)
        errors = inv.controlled_errors(future, mean=10., size=.3, rng=np.random.default_rng(1))
        np.testing.assert_allclose(errors["eksik"] - future, -3.)
        np.testing.assert_allclose(errors["fazla"] - future, 3.)
        many = inv.controlled_errors(np.zeros(200_000), mean=10., size=.3, rng=np.random.default_rng(1))["rastgele"]
        self.assertAlmostEqual(np.abs(many).mean(), 3., delta=.05)
        self.assertAlmostEqual(many.mean(), 0., delta=.05)


class SummaryChecks(unittest.TestCase):
    def test_holm_matches_hand_calculation(self):
        np.testing.assert_allclose(summary.holm([.01, .04, .03]), [.03, .06, .06])

    def test_monthly_selection_and_perfect_forecast(self):
        values = np.arange(400, dtype=float)
        raw = np.zeros((len(ev.ORIGINS), len(models.NAMES), 30))
        actual = ev.actuals(values)
        for i, back in enumerate(ev.ORIGINS):
            raw[i] = back
            if back in (180, 150):      # yalnızca 90 günlük testin doğrulama pencerelerinde XGBoost hatasızdır
                raw[i, models.NAMES.index("xgboost")] = actual[back]
            if back == 120:
                raw[i, models.NAMES.index("seasonal_naive")] = actual[back]
        forecasts, _, chosen = summary.with_strategies(raw, values, np.zeros((len(ev.ORIGINS), 30)))
        self.assertEqual(chosen[90][summary.ERP], "xgboost")
        self.assertEqual(chosen[30][summary.ERP], "seasonal_naive")
        np.testing.assert_array_equal(forecasts[90][summary.PERFECT], values[-90:-60])
        np.testing.assert_array_equal(forecasts[6][summary.PERFECT][:6], values[-6:])

    def test_feature_trial_with_all_features_equals_production_model(self):
        p = product(np.random.default_rng(8).poisson(4, 420))
        cut = len(p.values) - 30
        result = bias_check.variant_forecasts(p, (30,))[0]
        expected = production.predict(p.days[:cut], p.values[:cut], production.fit(p.days[:cut], p.values[:cut]))
        np.testing.assert_allclose(result[0], expected, rtol=1e-6)
        self.assertGreater(np.abs(result[3] - result[0]).max(), 0)
        self.assertFalse(set(bias_check.VALIDATION) & set(ev.TESTS))

    def test_random_errors_are_repeatable_and_differ_between_products(self):
        values = np.random.default_rng(5).poisson(6, 200).astype(float)
        perfect = {90 - b: np.resize(values[len(values) - b:], 30) for b in ev.REVIEWS}
        trial = lambda key: summary.error_response(key, values, perfect, 6., "kritik_0", 0, 84)["rastgele"]["0.5"]
        self.assertEqual(trial("A"), trial("A"))
        self.assertNotEqual(trial("A"), trial("B"))

    def test_equal_stock_comparison_uses_only_overlapping_stock_levels(self):
        curve = lambda *points: {str(c): {"stock_days": s, "fill_rate": f} for c, (s, f) in zip((0, 5), points)}
        rows = [{"curve": {"xgboost": curve((4., .80), (6., .90)), "sarima": curve((2., .70), (6., .94))}},   # 4 günde SARIMA .82
                {"curve": {"xgboost": curve((9., .80), (12., .99)), "sarima": curve((2., .70), (6., .94))}},  # aralık dışı
                {"curve": {"xgboost": curve((4., None), (6., None)), "sarima": curve((2., None), (6., None))}}]
        found = summary.equal_stock(rows, "sarima", (0, 5))
        self.assertEqual([found[c]["products"] for c in ("0", "5")], [1, 1])
        self.assertAlmostEqual(found["0"]["difference"], .02)
        self.assertAlmostEqual(found["5"]["difference"], .04)
        self.assertEqual((found["0"]["better"], found["0"]["worse"]), (1, 0))

    def test_new_products_exclude_the_first_sample_and_follow_the_service_rule(self):
        rng = np.random.default_rng(3)
        products = [data.Product(f"P{i}", "m5", "", date(2025, 1, 1), rng.poisson(5, 420).astype(float)) for i in range(4)]
        fresh = new_products.unseen(products, {"P0", "P2"}, "m5")
        self.assertEqual({p.key for p in fresh}, {"P1", "P3"})
        values, days = fresh[0].values, fresh[0].days
        actual, expected = ev.actuals(values), {}
        for back in ev.WINDOWS:     # tahmin servisinin kendi koduyla bağımsız hesap
            past = days[:-back], values[:-back]
            expected[back] = {"seasonal_naive": production.predict(*past), "xgboost": production.predict(*past, production.fit(*past))}
        folds = [ev.scaled_errors(values[:-b], actual[b], expected[b][ev.select(expected, actual, b, ("seasonal_naive", "xgboost"))])["mase"]
                 for b in ev.TESTS]
        self.assertAlmostEqual(new_products.score(fresh[0])["accuracy"]["erp_selection"]["mase"], np.mean(folds), places=4)


if __name__ == "__main__":
    unittest.main()
