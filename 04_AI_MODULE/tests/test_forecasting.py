import unittest
from datetime import date, timedelta
import numpy as np
import pandas as pd
from Demand_Forecasting import metrics, features, forecast, predict
from seed_synthetic_data import synthetic_history


class ForecastChecks(unittest.TestCase):
    def test_metrics_zero_policy(self):
        result=metrics([0,0],[1,2])
        self.assertIsNone(result["mape_percent"])
        self.assertIsNone(result["wape_percent"])
        self.assertEqual(result["mape_excluded_zero_days"],2)
        self.assertAlmostEqual(metrics([0,10],[2,8])["mape_percent"],20.)

    def test_negative_and_missing_history_rejected(self):
        s=synthetic_history(date(2026,11,20))[0]
        with self.assertRaises(ValueError): forecast(s.iloc[:100])
        s.iloc[100]=-1
        with self.assertRaises(ValueError): forecast(s)

    def test_gaps_rejected(self):
        s=synthetic_history(date(2026,11,20))[0]
        with self.assertRaises(ValueError): forecast(s.drop(s.index[100]))

    def test_reproducible_weekends_and_campaigns(self):
        a=synthetic_history(date(2026,11,20))[0]
        b=synthetic_history(date(2026,11,20))[0]
        self.assertTrue(a.equals(b))
        self.assertEqual(len(a),730)
        self.assertTrue((a>=0).all())
        self.assertLess(a[[d.weekday()>=5 for d in a.index]].mean(),a[[d.weekday()<5 for d in a.index]].mean())

    def test_recursive_forecast_uses_predictions(self):
        days=[date(2025,1,1)+timedelta(days=i) for i in range(60)]
        class FakeModel:
            def predict(self,x): return [x[0,4]+1]                    
        values=np.ones(60)
        self.assertEqual(predict(days,values,FakeModel(),3),[2.,3.,4.])
        row=features(days[-1]+timedelta(days=1),values,days[0])
        self.assertEqual(row[4:], [1.,1.,1.,1.,1.,1.])

    def test_holdout_not_used_for_model_selection(self):
        s=synthetic_history(date(2026,11,20))[0]
        a=forecast(s)
        altered=s.copy()
        altered.iloc[-30:]=altered.iloc[-30:]*5
        b=forecast(altered)
        self.assertEqual(a["validation_folds"],b["validation_folds"])
        self.assertEqual(a["selected_model"],b["selected_model"])
        self.assertNotEqual(a["test_metrics"],b["test_metrics"])
        self.assertEqual(a["daily_forecast"][0]["date"],"2026-11-20")
        self.assertEqual(len(a["daily_forecast"]),30)
        self.assertTrue(all(x["quantity"]>=0 for x in a["daily_forecast"]))

    def test_all_zero_series_remains_finite(self):
        index=[date(2025,1,1)+timedelta(days=i) for i in range(180)]
        r=forecast(pd.Series(np.zeros(180),index=index))
        self.assertEqual(r["selected_model"],"seasonal_naive")
        self.assertEqual(r["total_predicted_quantity"],0)


if __name__=="__main__": unittest.main()
