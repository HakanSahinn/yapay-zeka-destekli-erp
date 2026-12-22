"""Explicit opt-in, atomic seed into a previously empty dedicated demo tenant."""
import argparse
import json
import os
from datetime import date, datetime, timedelta, timezone
from decimal import Decimal, ROUND_HALF_UP
from uuid import UUID, uuid4, uuid5
import numpy as np
import pandas as pd
import pyodbc


def synthetic_history(as_of: date, products=3, seed=42):
    try:
        start = as_of.replace(year=as_of.year-2)
    except ValueError:
        start = as_of.replace(year=as_of.year-2, day=28)
    days = [d.date() for d in pd.date_range(start, as_of-timedelta(days=1))]
    rng = np.random.default_rng(seed)
    data = []
    for p in range(products):
        values = []
        for day in days:
            season = 1 + .35*np.sin(2*np.pi*day.timetuple().tm_yday/365.25 + p*.3)
            weekend = .45 if day.weekday() >= 5 else 1.
            campaign = 2.2 if (day.month == 11 and 20 <= day.day <= 27) or (day.month == 6 and 10 <= day.day <= 15) else 1.
            mean = (18+p*8) * season * weekend * campaign
            values.append(int(rng.poisson(mean)))
        data.append(pd.Series(values, index=days, dtype=float))
    return data


def money(x):
    return Decimal(x).quantize(Decimal(".01"), rounding=ROUND_HALF_UP)


def lock_tenant(cur, tenant: UUID):
    """Aynı firmaya iki kurulumun birlikte yazmasını önler; kilit transaction bitince kalkar."""
    cur.execute("IF @@TRANCOUNT=0 BEGIN TRANSACTION")
    result = cur.execute("""DECLARE @r int; EXEC @r=sp_getapplock @Resource=?, @LockMode='Exclusive',
        @LockOwner='Transaction', @LockTimeout=10000; SELECT @r""", f"ERP-SyntheticSeed-{tenant}").fetchone()[0]
    if result < 0:
        raise RuntimeError("Cannot acquire demo tenant lock")


def seed_database(connection, tenant: UUID, as_of: date):
    if tenant.int == 0:
        raise ValueError("Tenant must be a nonzero UUID")
    series = synthetic_history(as_of)
    now = datetime.now(timezone.utc).isoformat()
    base = lambda identity: (str(identity), str(tenant), now, None, None, False)
    rows = {name: [] for name in ("Products", "Accounts", "Invoices", "InvoiceItems", "StockMovements", "AccountMovements")}
    columns = {
        "Products": "Code,Name,Unit,CriticalStock,CurrentStock",
        "Accounts": "Code,Name,CurrentBalance",
        "Invoices": "Number,IdempotencyKey,AccountId,Type,Status,InvoiceDate,NetTotal,TaxTotal,GrandTotal",
        "InvoiceItems": "InvoiceId,ProductId,LineNumber,Quantity,UnitPrice,TaxRate,NetAmount,TaxAmount,TotalAmount",
        "StockMovements": "InvoiceItemId,ProductId,ReversalOfId,Quantity,OccurredAt",
        "AccountMovements": "InvoiceId,AccountId,ReversalOfId,Amount,OccurredAt",
    }
    account = uuid5(tenant,"DEMO-ACCOUNT")
    product_ids = [uuid5(tenant,f"DEMO-P{i+1}") for i in range(len(series))]
    rows["Accounts"].append(base(account)+("DEMO-CARI","Sentetik deneme carisi",Decimal(0)))
    for i, product in enumerate(product_ids):
        rows["Products"].append(base(product)+(f"DEMO-P{i+1}",f"Sentetik deneme ürünü {i+1}","ADET",Decimal(50),Decimal(0)))

    def invoice(day, kind, entries, suffix):
        invoice_id = uuid4()
        occurred = datetime.combine(day,datetime.min.time(),tzinfo=timezone.utc).isoformat()
        net_total = tax_total = Decimal(0)
        for number, (p, quantity, price) in enumerate(entries,1):
            line_id = uuid4()
            net = money(Decimal(quantity)*price)
            tax = money(net*Decimal(".20"))
            net_total += net
            tax_total += tax
            rows["InvoiceItems"].append(base(line_id)+(str(invoice_id),str(product_ids[p]),number,Decimal(quantity),price,Decimal(20),net,tax,net+tax))
            rows["StockMovements"].append(base(uuid4())+(str(line_id),str(product_ids[p]),None,Decimal(quantity)*(1 if kind==2 else -1),occurred))
        key = "SYNTH-"+suffix
        total = net_total+tax_total
        rows["Invoices"].append(base(invoice_id)+(key,key,str(account),kind,2,occurred,net_total,tax_total,total))
        rows["AccountMovements"].append(base(uuid4())+(str(invoice_id),str(account),None,total*(1 if kind==1 else -1),occurred))

    invoice(series[0].index[0]-timedelta(days=1),2,
            [(i,int(s.sum())+100,Decimal(6+i*3)) for i,s in enumerate(series)],"INITIAL-RECEIPT")
    for day in series[0].index:
        entries = [(i,int(s.loc[day]),Decimal(10+i*5)) for i,s in enumerate(series) if s.loc[day]>0]
        if entries:
            invoice(day,1,entries,day.isoformat())
    conn = pyodbc.connect(connection, timeout=10, autocommit=False)
    try:
        conn.timeout = 60
        cur = conn.cursor()
        cur.execute("SET XACT_ABORT ON")
        lock_tenant(cur, tenant)
        for table in rows:
            if cur.execute(f"SELECT TOP 1 1 FROM [{table}] WHERE TenantId=?",str(tenant)).fetchone():
                raise ValueError("Demo tenant must be empty; no overwrite or duplicate seed is allowed")
        for table, values in rows.items():
            cols = "Id,TenantId,CreatedAt,UpdatedAt,CreatedBy,IsDeleted,"+columns[table]
            marks = ",".join("?" for _ in values[0])
            cur.executemany(f"INSERT INTO [{table}] ({cols}) VALUES ({marks})",values)
        cur.execute("""UPDATE p SET CurrentStock=(SELECT SUM(Quantity) FROM StockMovements s WHERE s.TenantId=p.TenantId AND s.ProductId=p.Id)
                       FROM Products p WHERE p.TenantId=?""",str(tenant))
        cur.execute("""UPDATE a SET CurrentBalance=(SELECT SUM(Amount) FROM AccountMovements m WHERE m.TenantId=a.TenantId AND m.AccountId=a.Id)
                       FROM Accounts a WHERE a.TenantId=?""",str(tenant))
        conn.commit()
    except Exception:
        conn.rollback()
        raise
    finally:
        conn.close()
    return {"tenant_id":str(tenant),"products":[str(x) for x in product_ids],
            "start_date":series[0].index[0].isoformat(),"end_date":series[0].index[-1].isoformat(),
            "sales_days":len(series[0]),"rows":{t:len(r) for t,r in rows.items()},"source":"synthetic"}


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--tenant",type=UUID,required=True)
    parser.add_argument("--as-of",type=date.fromisoformat,default=datetime.now(timezone.utc).date())
    parser.add_argument("--apply",action="store_true",help="Explicitly allow writing to an empty demo tenant")
    args = parser.parse_args()
    if args.tenant.int == 0:
        parser.error("Tenant must be a nonzero UUID")
    if not args.apply:
        data=synthetic_history(args.as_of)
        print(json.dumps({"mode":"preview","days":len(data[0]),"products":len(data),"totals":[int(x.sum()) for x in data]}))
    else:
        print(json.dumps(seed_database(os.environ["ERP_AI_SEED_CONNECTION_STRING"],args.tenant,args.as_of),indent=2))
