"""statsmodels gerektiren üç yöntemin denetimi; yalnızca deney ortamında çalışır: python -m experiments.check_statistical_models"""
import unittest

import numpy as np

from experiments import demand_data as data
from experiments import models


class StatisticalModelChecks(unittest.TestCase):
    def test_weekly_pattern_is_repeated(self):
        pattern = np.array([10, 12, 14, 16, 18, 4, 2.])
        values = np.tile(pattern, 40) + np.random.default_rng(1).normal(0, .2, 280)
        for name in ("holt_winters", "sarima"):
            with self.subTest(name):
                np.testing.assert_allclose(models.forecast(name, None, values), np.tile(pattern, 5)[:30], atol=.6)

    def test_smoothing_matches_recursive_definition(self):
        from statsmodels.tsa.holtwinters import SimpleExpSmoothing
        values = np.random.default_rng(2).poisson(9, 200).astype(float)
        fitted = SimpleExpSmoothing(values, initialization_method="estimated").fit()
        level, alpha = fitted.params["initial_level"], fitted.params["smoothing_level"]
        for value in values:
            level += alpha * (value - level)
        np.testing.assert_allclose(models.forecast("ses", None, values), np.full(30, level))

    def test_every_demand_behaviour_gives_finite_nonnegative_forecasts(self):
        for product in data.synthetic_products(per_behaviour=1):
            for name in ("ses", "holt_winters", "sarima"):
                with self.subTest(product=product.key, model=name):
                    result = models.forecast(name, product.days, product.values)
                    self.assertTrue(np.isfinite(result).all() and (result >= 0).all())


if __name__ == "__main__":
    unittest.main()
