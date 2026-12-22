from datetime import timedelta
from uuid import UUID
from contextlib import closing
import pandas as pd
import pyodbc

import business_day


class ProductNotFound(Exception):
    pass


class SalesRepository:
    def __init__(self, connection_string):
        self.connection_string = connection_string

    def readiness(self):
        with closing(pyodbc.connect(self.connection_string,timeout=2,autocommit=True)) as conn:
            conn.timeout=2
            conn.execute('SELECT 1').fetchone()

    def load(self, tenant_id: UUID, product_id: UUID):
        # Bugün henüz tamamlanmadığı için eğitime girmez; son iki yıl okunur.
        today = business_day.today()
        start = today - timedelta(days=730)
        with closing(pyodbc.connect(self.connection_string, timeout=10, autocommit=True)) as conn:
            conn.timeout = 30
            cur = conn.cursor()
            if not cur.execute("SELECT 1 FROM Products WHERE TenantId=? AND Id=? AND IsDeleted=0",
                               str(tenant_id), str(product_id)).fetchone():
                raise ProductNotFound()
            local_day = f"CAST(i.InvoiceDate AT TIME ZONE '{business_day.SQL_ZONE}' AS date)"
            rows = cur.execute(f"""
                SELECT {local_day}, SUM(l.Quantity)
                FROM InvoiceItems l
                JOIN Invoices i ON i.Id=l.InvoiceId AND i.TenantId=l.TenantId
                WHERE l.TenantId=? AND l.ProductId=? AND l.IsDeleted=0
                  AND i.IsDeleted=0 AND i.Status=2 AND i.Type=1
                  AND i.InvoiceDate>=? AND i.InvoiceDate<?
                GROUP BY {local_day}
                ORDER BY 1
                """, str(tenant_id), str(product_id), 
                     business_day.start_of(start).isoformat(), business_day.start_of(today).isoformat()).fetchall()
        if not rows:
            raise ValueError("No completed posted sales history")
        raw = {row[0]: float(row[1]) for row in rows}
        index = [x.date() for x in pd.date_range(min(raw), today-timedelta(days=1))]
        return pd.Series([raw.get(d, 0.) for d in index], index=index, dtype=float)
