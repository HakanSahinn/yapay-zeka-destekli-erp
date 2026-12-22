import csv
from datetime import date,timedelta
import tempfile
from pathlib import Path
from uuid import uuid4
import unittest
from monitor_forecasts import monitor

class MonitoringTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory();self.root=Path(self.temp.name);self.tenant=str(uuid4());self.product=str(uuid4());self.today=date(2026,11,22)
        self.history=self.root/'history.csv';self.predictions=self.root/'predictions.csv'
        self.actual=[10]*210;self.write_history();self.rows=[]
        for offset in range(1,8):
            day=self.today-timedelta(days=offset)
            self.rows.append([self.tenant,self.product,(day-timedelta(days=1)).isoformat()+'T12:00:00Z',day.isoformat(),'10'])
        self.write_predictions()
    def tearDown(self):self.temp.cleanup()
    def write_history(self):
        with self.history.open('w',newline='') as f:
            w=csv.writer(f);w.writerow(['tenant_id','product_id','date','quantity'])
            for i,q in enumerate(self.actual):w.writerow([self.tenant,self.product,(self.today-timedelta(days=210-i)).isoformat(),q])
    def write_predictions(self):
        with self.predictions.open('w',newline='') as f:
            w=csv.writer(f);w.writerow(['tenant_id','product_id','issued_at','date','quantity']);w.writerows(self.rows)
    def run_monitor(self):return monitor(self.history,self.predictions,self.tenant,self.today,'synthetic')['products'][self.product]
    def test_exact_match(self):
        r=self.run_monitor();self.assertEqual(r['metrics']['mae'],0);self.assertEqual(r['matched_days'],7);self.assertEqual(r['alerts'],[])
    def test_rejects_information_leak(self):
        self.rows[0][2]=self.rows[0][3]+'T00:00:00Z';self.write_predictions()
        with self.assertRaises(ValueError):self.run_monitor()
    def test_tenant_mismatch(self):
        self.rows[0][0]=str(uuid4());self.write_predictions()
        with self.assertRaises(ValueError):self.run_monitor()
    def test_duplicate_forecasts(self):
        self.rows.append(self.rows[0]);self.write_predictions()
        with self.assertRaises(ValueError):self.run_monitor()
    def test_unobserved_truth(self):
        self.rows[0][3]=(self.today-timedelta(days=211)).isoformat();self.rows[0][2]=(self.today-timedelta(days=212)).isoformat()+'T00:00:00Z';self.write_predictions()
        with self.assertRaises(ValueError):self.run_monitor()
    def test_zero_sales_wape(self):
        self.actual=[0]*210;self.write_history();self.assertIsNone(self.run_monitor()['metrics']['wape_percent'])
    def test_drift_alert(self):
        self.actual[-7:]=[100]*7;self.write_history();r=self.run_monitor();self.assertIn('sales_distribution_shift',r['alerts']);self.assertIn('accuracy_wape',r['alerts'])
    def test_nonfinite_forecast(self):
        self.rows[0][4]='nan';self.write_predictions()
        with self.assertRaises(ValueError):self.run_monitor()
