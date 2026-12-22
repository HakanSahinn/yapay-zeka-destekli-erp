"""Run ONLY against the uniquely named, migrated test DB supplied by the runner."""
import json
import os
import re
import threading
import time
import unittest
from unittest.mock import patch
import urllib.request
import urllib.error
from datetime import datetime, timedelta
from uuid import UUID, uuid4
from zoneinfo import ZoneInfo
from pathlib import Path
from contextlib import closing
import pyodbc
import uvicorn
import business_day
from main import create_app
from repository import SalesRepository, ProductNotFound
from demo_company import COLUMNS, build_company, write_company
from seed_synthetic_data import seed_database
from Demand_Forecasting import forecast

connection=os.environ["ERP_AI_TEST_CONNECTION_STRING"]
match=re.search(r"(?:^|;)Database=(ERP_Phase3_Test_[0-9a-f]{32})(?:;|$)",connection,re.IGNORECASE)
if not match: raise RuntimeError("Dedicated test database is required")
with closing(pyodbc.connect(connection,autocommit=True)) as safety_connection:
    if safety_connection.getinfo(pyodbc.SQL_DATABASE_NAME).lower()!=match[1].lower():
        raise RuntimeError("Actual database does not match dedicated test target")
tenant=uuid4()
other_tenant=uuid4()
repo=SalesRepository(connection)
seed=seed_database(connection,tenant,business_day.today())
product=UUID(seed["products"][0])


class DatabaseChecks(unittest.TestCase):
    def test_seed_rolls_back_on_database_failure(self):
        failure_tenant=uuid4()
        trigger="""CREATE TRIGGER Phase3_Test_RejectLines ON InvoiceItems AFTER INSERT AS
                   BEGIN THROW 51000, 'Intentional test failure', 1; END"""
        with pyodbc.connect(connection,autocommit=True) as c:
            c.execute(trigger)
        try:
            with self.assertRaises(pyodbc.Error):
                seed_database(connection,failure_tenant,business_day.today())
            with pyodbc.connect(connection,autocommit=True) as c:
                for table in ("Products","Accounts","Invoices","InvoiceItems","StockMovements","AccountMovements"):
                    count=c.execute(f"SELECT COUNT(*) FROM [{table}] WHERE TenantId=?",str(failure_tenant)).fetchone()[0]
                    self.assertEqual(count,0)
        finally:
            with pyodbc.connect(connection,autocommit=True) as c:
                c.execute("DROP TRIGGER Phase3_Test_RejectLines")

    def test_seed_balances_match_ledgers(self):
        with pyodbc.connect(connection,autocommit=True) as c:
            cur=c.cursor()
            stocks=cur.execute("SELECT CurrentStock FROM Products WHERE TenantId=?",str(tenant)).fetchall()
            self.assertEqual([float(r[0]) for r in stocks],[100.,100.,100.])
            actual=cur.execute("SELECT CurrentBalance FROM Accounts WHERE TenantId=?",str(tenant)).fetchone()[0]
            ledger=cur.execute("SELECT SUM(Amount) FROM AccountMovements WHERE TenantId=?",str(tenant)).fetchone()[0]
            self.assertEqual(actual,ledger)
            bad=cur.execute("""SELECT COUNT(*) FROM Products p WHERE p.TenantId=? AND p.CurrentStock<>(SELECT SUM(Quantity) FROM StockMovements m WHERE m.TenantId=p.TenantId AND m.ProductId=p.Id)""",str(tenant)).fetchone()[0]
            self.assertEqual(bad,0)

    def test_duplicate_seed_rejected_without_change(self):
        with self.assertRaises(ValueError): seed_database(connection,tenant,business_day.today())
        self.test_seed_balances_match_ledgers()

    def test_demo_company_is_written_and_rebuilt_without_touching_others(self):
        own=uuid4()
        company=build_company(own,business_day.today())
        counts=lambda owner: [c.execute(f"SELECT COUNT(*) FROM [{table}] WHERE TenantId=?",str(owner)).fetchone()[0] for table in COLUMNS]
        with closing(pyodbc.connect(connection)) as c:
            others=counts(tenant)
        first=write_company(connection,company)
        with self.assertRaises(ValueError): write_company(connection,company)
        self.assertEqual(write_company(connection,company,replace=True),first)
        with closing(pyodbc.connect(connection)) as c:
            self.assertEqual(counts(own),[len(company.rows[table]) for table in COLUMNS])
            self.assertEqual(counts(tenant),others)
            for card,total,moves,key,amount in (("Products","CurrentStock","StockMovements","ProductId","Quantity"),("Accounts","CurrentBalance","AccountMovements","AccountId","Amount")):
                self.assertEqual(c.execute(f"""SELECT COUNT(*) FROM {card} p WHERE p.TenantId=? AND p.{total}<>
                    (SELECT SUM(m.{amount}) FROM {moves} m WHERE m.TenantId=p.TenantId AND m.{key}=p.Id)""",str(own)).fetchone()[0],0)
            self.assertEqual(c.execute("""SELECT COUNT(*) FROM Products p WHERE p.TenantId=? AND
                CASE WHEN p.CriticalStock>0 AND p.CurrentStock<=p.CriticalStock THEN 1 ELSE 0 END<>
                (SELECT COUNT(*) FROM StockAlerts a WHERE a.TenantId=p.TenantId AND a.ProductId=p.Id AND a.ResolvedAt IS NULL)""",str(own)).fetchone()[0],0)
            name=c.execute("SELECT Name FROM Products WHERE TenantId=? AND Code='KGT-A4-80'",str(own)).fetchone()[0]
        self.assertEqual(name,"A4 fotokopi kâğıdı, 80 g (500 yaprak)")
        self.assertGreaterEqual(len(repo.load(own,UUID(first["check_product"]))),725)

    def test_repository_tenant_isolation(self):
        with self.assertRaises(ProductNotFound): repo.load(other_tenant,product)
        series=repo.load(tenant,product)
        self.assertGreaterEqual(len(series),730)
        self.assertLess(series.index[-1],business_day.today())

    def test_sales_are_counted_on_the_turkish_business_day(self):
        owner,account,item=uuid4(),uuid4(),uuid4()
        turkey=ZoneInfo("Europe/Istanbul")
        today=datetime.now(turkey).date()
        midnight=lambda days:datetime.combine(today-timedelta(days=days),datetime.min.time(),tzinfo=turkey)
        sales=[(midnight(3)+timedelta(minutes=30),4),(midnight(1)-timedelta(minutes=30),5),(midnight(1),6),(midnight(0),7)]
        with closing(pyodbc.connect(connection,autocommit=True)) as c:
            base="Id,TenantId,CreatedAt,IsDeleted"
            c.execute(f"INSERT INTO Accounts ({base},Code,Name,CurrentBalance) VALUES (?,?,SYSUTCDATETIME(),0,'GUN','GUN',0)",str(account),str(owner))
            c.execute(f"INSERT INTO Products ({base},Code,Name,Unit,CriticalStock,CurrentStock) VALUES (?,?,SYSUTCDATETIME(),0,'GUN','GUN','ADET',0,0)",str(item),str(owner))
            for number,(moment,quantity) in enumerate(sales):
                invoice=uuid4()
                c.execute(f"INSERT INTO Invoices ({base},Number,IdempotencyKey,AccountId,Type,Status,InvoiceDate,NetTotal,TaxTotal,GrandTotal) VALUES (?,?,SYSUTCDATETIME(),0,?,?,?,1,2,?,1,0,1)",
                          str(invoice),str(owner),f"GUN-{number}",f"GUN-{number}",str(account),moment.isoformat())
                c.execute(f"INSERT INTO InvoiceItems ({base},InvoiceId,ProductId,LineNumber,Quantity,UnitPrice,TaxRate,NetAmount,TaxAmount,TotalAmount) VALUES (?,?,SYSUTCDATETIME(),0,?,?,1,?,1,0,1,0,1)",
                          str(uuid4()),str(owner),str(invoice),str(item),quantity)
        series=repo.load(owner,item)
        self.assertEqual(series.to_dict(),{today-timedelta(days=3):4.,today-timedelta(days=2):5.,today-timedelta(days=1):6.})

    def test_each_product_forecast(self):
        results=[]
        for p in seed["products"]:
            result=forecast(repo.load(tenant,UUID(p)))
            self.assertEqual(len(result["daily_forecast"]),30)
            self.assertIn(result["selected_model"],("xgboost","seasonal_naive"))
            results.append({"product_id":p,**result})
        Path("artifacts").mkdir(exist_ok=True)
        Path("artifacts/Phase3_Evaluation.json").write_text(json.dumps({"source":"synthetic_test_database","seed":seed,"results":results},indent=2,allow_nan=False),encoding="utf-8")


class ApiChecks(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import socket
        cls.sock=socket.socket()
        cls.sock.bind(("127.0.0.1",0))
        cls.sock.listen(128)
        cls.url=f"http://127.0.0.1:{cls.sock.getsockname()[1]}"
        cls.key="test-only-service-key-"+uuid4().hex
        cls.other_key="other-test-only-key-"+uuid4().hex
        cls.server=uvicorn.Server(uvicorn.Config(create_app(repo,{str(tenant):cls.key,str(other_tenant):cls.other_key},busy_timeout=2),log_level="error"))
        cls.thread=threading.Thread(target=lambda:cls.server.run(sockets=[cls.sock]),daemon=True)
        cls.thread.start()
        deadline=time.monotonic()+15
        while not cls.server.started:
            if time.monotonic()>deadline: raise RuntimeError("Server startup timeout")
            time.sleep(.02)

    @classmethod
    def tearDownClass(cls):
        cls.server.should_exit=True
        cls.thread.join(timeout=10)
        cls.sock.close()

    def request(self,key=None,tid=None,path=None):
        headers={"X-Tenant-Id":str(tid or tenant)}
        if key: headers["Authorization"]="Bearer "+key
        request=urllib.request.Request(self.url+(path or f"/v1/forecast/{product}"),headers=headers)
        try:
            with urllib.request.urlopen(request,timeout=60) as response: return response.status,json.load(response)
        except urllib.error.HTTPError as ex: return ex.code,json.load(ex)

    def test_missing_auth(self): self.assertEqual(self.request()[0],401)
    def test_wrong_tenant_key(self): self.assertEqual(self.request(self.key,other_tenant)[0],401)
    def test_valid_other_tenant_cannot_read(self): self.assertEqual(self.request(self.other_key,other_tenant)[0],404)
    def test_invalid_product_uuid(self): self.assertEqual(self.request(self.key,path="/v1/forecast/not-a-uuid")[0],422)
    def test_success_contract(self):
        status,body=self.request(self.key)
        self.assertEqual(status,200)
        self.assertEqual(body["tenant_id"],str(tenant))
        self.assertEqual(body["product_id"],str(product))
        self.assertEqual(body["schema_version"],1)
        self.assertEqual(len(body["daily_forecast"]),30)
        self.assertEqual(body["horizon_days"],30)
    def test_health(self): self.assertEqual(self.request(path="/health/live")[0],200)

    def test_database_failure_is_503(self):
        with patch.object(repo,"load",side_effect=pyodbc.OperationalError("Intentional test outage")):
            self.assertEqual(self.request(self.key)[0],503)

    def test_insufficient_history_is_422(self):
        history=repo.load(tenant,product).iloc[:10]
        with patch.object(repo,"load",return_value=history):
            self.assertEqual(self.request(self.key)[0],422)

    def test_busy_worker_rejects_parallel_work(self):
        entered,released=threading.Event(),threading.Event()
        outcome=[]
        def blocked_forecast(series):
            entered.set()
            if not released.wait(20): raise RuntimeError("Test timeout")
            return {"test_only":True}
        with patch("main.forecast",side_effect=blocked_forecast):
            worker=threading.Thread(target=lambda:outcome.append(self.request(self.key)))
            worker.start()
            try:
                self.assertTrue(entered.wait(10))
                self.assertEqual(self.request(self.key)[0],503)
            finally:
                released.set()
                worker.join(timeout=25)
            self.assertEqual(outcome[0][0],200)

    def test_second_request_waits_for_its_turn(self):
        entered,released=threading.Event(),threading.Event()
        outcome=[]
        def slow_forecast(series):
            entered.set()
            if not released.wait(20): raise RuntimeError("Test timeout")
            return {"test_only":True}
        with patch("main.forecast",side_effect=slow_forecast):
            workers=[threading.Thread(target=lambda:outcome.append(self.request(self.key)[0])) for _ in range(2)]
            workers[0].start()
            self.assertTrue(entered.wait(10))
            workers[1].start()
            time.sleep(.5)
            released.set()
            for worker in workers: worker.join(timeout=25)
        self.assertEqual(outcome,[200,200])


if __name__=="__main__": unittest.main(verbosity=2)
