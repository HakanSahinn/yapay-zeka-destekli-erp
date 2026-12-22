import csv
import tempfile
import unittest
from datetime import date, timedelta
from pathlib import Path
from unittest.mock import patch

import pandas as pd
from evaluate_history import load_history, rolling_evaluation

TENANT = "00000000-0000-0000-0000-000000000001"
PRODUCT = "00000000-0000-0000-0000-000000000002"
AS_OF = date(2026, 11, 20)


class EvaluationChecks(unittest.TestCase):
    def rows(self):
        return [[TENANT, PRODUCT, (AS_OF - timedelta(days=i)).isoformat(), "10"]
                for i in range(210, 0, -1)]

    def load(self, rows, header=None):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "data.csv"
            with path.open("w", newline="", encoding="utf-8") as stream:
                writer = csv.writer(stream)
                writer.writerow(header or ["tenant_id", "product_id", "date", "quantity"])
                writer.writerows(rows)
            return load_history(path, TENANT, AS_OF)

    def test_unsorted_rows_are_sorted_and_explicit_zero_preserved(self):
        rows = self.rows()[::-1]
        rows[0][-1] = "0"
        series = self.load(rows)[PRODUCT]
        self.assertEqual(series.iloc[-1], 0)
        self.assertEqual(series.index[-1], AS_OF - timedelta(days=1))

    def test_cross_tenant_rejected(self):
        rows = self.rows()
        rows[0][0] = PRODUCT
        with self.assertRaisesRegex(ValueError, "tenant"): self.load(rows)

    def test_duplicate_rejected(self):
        rows = self.rows()
        with self.assertRaisesRegex(ValueError, "Duplicate"): self.load(rows + [rows[0]])

    def test_missing_day_rejected(self):
        rows = self.rows()
        rows[50][2] = (AS_OF - timedelta(days=211)).isoformat()
        with self.assertRaisesRegex(ValueError, "Missing"): self.load(rows)

    def test_nonfinite_negative_rejected(self):
        for value in ["nan", "inf", "-1", "text"]:
            with self.subTest(value=value):
                rows = self.rows()
                rows[0][-1] = value
                with self.assertRaises(ValueError): self.load(rows)

    def test_partial_today_rejected(self):
        rows = self.rows()
        rows[-1][2] = AS_OF.isoformat()
        with self.assertRaisesRegex(ValueError, "completed"): self.load(rows)

    def test_empty_schema_short_and_stale_rejected(self):
        with self.assertRaises(ValueError): self.load([])
        with self.assertRaises(ValueError): self.load(self.rows(), ["wrong"])
        with self.assertRaises(ValueError): self.load(self.rows()[:100])
        rows = self.rows()
        for row in rows: row[2] = (date.fromisoformat(row[2]) - timedelta(days=1)).isoformat()
        with self.assertRaisesRegex(ValueError, "last completed"): self.load(rows)

    def test_rolling_windows_require_enough_history(self):
        with self.assertRaises(ValueError): rolling_evaluation(pd.Series([0] * 210), 3)
        for value in [0, 13, True, 1.5]:
            with self.assertRaises(ValueError): rolling_evaluation(pd.Series([0] * 730), value)

    def test_outer_truth_never_passed_to_forecaster_and_pooled_metrics(self):
        days = [AS_OF - timedelta(days=i) for i in range(270, 0, -1)]
        series = pd.Series([10.] * 270, index=days)
        seen = []
        def fake(prefix):
            seen.append(prefix.copy())
            return {"daily_forecast": [{"quantity": 12.}] * 30,
                    "selected_model": "xgboost", "validation_folds": []}
        with patch("evaluate_history.forecast", side_effect=fake):
            report = rolling_evaluation(series, 3)
        self.assertEqual([len(s) for s in seen], [180, 210, 240])
        self.assertEqual(report["pooled_selected_metrics"]["mae"], 2.)
        self.assertEqual(report["pooled_baseline_metrics"]["mae"], 0.)
        self.assertTrue(all(f["underperformed_baseline"] for f in report["folds"]))
        self.assertLess(report["folds"][0]["test_end"], report["folds"][1]["test_start"])

    def test_actual_forecaster_zero_series_and_null_percentages(self):
        days = [AS_OF - timedelta(days=i) for i in range(210, 0, -1)]
        result = rolling_evaluation(pd.Series([0.] * 210, index=days), 1)
        self.assertEqual(result["folds"][0]["selected_model"], "seasonal_naive")
        self.assertIsNone(result["pooled_selected_metrics"]["wape_percent"])
        self.assertEqual(result["pooled_selected_metrics"]["mape_excluded_zero_days"], 30)
