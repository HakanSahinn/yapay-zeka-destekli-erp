"""Jüri sunumu için kurgusal bir toptancı firması: ürünler, cariler ve iki yıllık belgeler.

Kayıtlar gerçek değildir. Talep, seed_synthetic_data.synthetic_history ile üretilir; belgeler
uygulamanın kendi kurallarını izler: sipariş → mal kabul → alış faturası → ödeme ve
satış faturası → tahsilat → eşleme. Stok ve bakiye, hareketlerin toplamından hesaplanır.
"""
from collections import defaultdict
from contextlib import closing
from dataclasses import dataclass, field
from datetime import date, datetime, time, timedelta
from decimal import Decimal
from uuid import UUID, uuid5

import numpy as np
import pyodbc

import business_day
from seed_synthetic_data import lock_tenant, money, synthetic_history

SALE, PURCHASE = 1, 2
DRAFT, POSTED, CANCELLED = 1, 2, 3
CUSTOMER, SUPPLIER = 1, 2
VAT = Decimal(20)
CUSTOMER_TERM, SUPPLIER_TERM = 30, 45

# kod, ad, birim, tedarikçi, alış ve satış fiyatı. Sıra, sentetik talebin büyüklüğünü belirler (en az satan önce).
PRODUCTS = [
    ("TNR-2600", "Lazer yazıcı toneri, siyah", "ADET", "TED-004", 620, 860),
    ("ZMB-M50", "Zımba makinesi, 50 yaprak", "ADET", "TED-002", 145, 210),
    ("TMZ-YZY5", "Yüzey temizleyici, 5 litre", "BİDON", "TED-005", 118, 165),
    ("ETK-100150", "Termal etiket, 100×150 mm", "RULO", "TED-003", 64, 92),
    ("KLS-GENIS", "Geniş klasör", "ADET", "TED-002", 48, 69),
    ("DFT-A5-100", "A5 kareli defter, 100 yaprak", "ADET", "TED-002", 29, 44),
    ("KLI-403030", "Karton koli, 40×30×30 cm", "ADET", "TED-003", 15, 23),
    ("BNT-45100", "Koli bandı, 45 mm × 100 m", "RULO", "TED-003", 23, 34),
    ("KLM-TKN-MV", "Tükenmez kalem, mavi", "ADET", "TED-002", 5, 9),
    ("KGT-A4-80", "A4 fotokopi kâğıdı, 80 g (500 yaprak)", "PAKET", "TED-001", 104, 139),
]
SUPPLIERS = [
    ("TED-001", "Akdere Kâğıt Sanayi A.Ş.", "Gebze, Kocaeli"),
    ("TED-002", "Pusula Kırtasiye Dağıtım Ltd. Şti.", "Yenimahalle, Ankara"),
    ("TED-003", "Kutucuk Ambalaj Ürünleri A.Ş.", "Nilüfer, Bursa"),
    ("TED-004", "Nokta Baskı Sarf Malzemeleri Ltd. Şti.", "Ümraniye, İstanbul"),
    ("TED-005", "Duru Temizlik Kimya A.Ş.", "Bornova, İzmir"),
]
# kod, ad, adres, vadeden kaç gün sonra ödediği
CUSTOMERS = [
    ("MUS-001", "Çınaraltı Eğitim Kurumları", "Çankaya, Ankara", 0),
    ("MUS-002", "Yıldıztepe Hukuk Bürosu", "Şişli, İstanbul", 2),
    ("MUS-003", "Mavi Rota Kargo ve Lojistik", "Tuzla, İstanbul", 4),
    ("MUS-004", "Güneşli Market İşletmeleri", "Seyhan, Adana", 0),
    ("MUS-005", "Akasya Kırtasiye", "Kadıköy, İstanbul", 6),
    ("MUS-006", "Kuzey Yazılım Teknolojileri", "Ortahisar, Trabzon", 1),
    ("MUS-007", "Işıklar Diş Kliniği", "Tepebaşı, Eskişehir", 3),
    ("MUS-008", "İncir Dalı E-Ticaret", "Konak, İzmir", 40),
]
LEAD_DAYS = {"TED-001": 5, "TED-002": 4, "TED-003": 6, "TED-004": 8, "TED-005": 7}
# Sunumda ikmal önerisini göstermek için bugün kritik seviyede bırakılan ürünler.
CRITICAL_TODAY = {"KGT-A4-80", "TNR-2600"}
LATE_SUPPLIER = "TED-004"

COLUMNS = {
    "Accounts": "Code,Name,Type,TaxNumber,Phone,Email,Address,CurrentBalance",
    "Products": "Code,Name,Unit,CriticalStock,CurrentStock",
    "PurchaseOrders": "Number,IdempotencyKey,AccountId,ExpectedAt,Status",
    "PurchaseOrderItems": "PurchaseOrderId,ProductId,Quantity,UnitPrice,TaxRate",
    "GoodsReceipts": "Number,IdempotencyKey,PurchaseOrderId,AccountId,ReceivedAt,Status",
    "GoodsReceiptItems": "GoodsReceiptId,PurchaseOrderItemId,ProductId,Quantity",
    "Invoices": "Number,IdempotencyKey,GoodsReceiptId,AccountId,Type,Status,InvoiceDate,NetTotal,TaxTotal,GrandTotal",
    "InvoiceItems": "InvoiceId,ProductId,LineNumber,Quantity,UnitPrice,TaxRate,NetAmount,TaxAmount,TotalAmount",
    "InvoiceTerms": "InvoiceId,DueDate",
    "CashTransactions": "Number,IdempotencyKey,AccountId,Type,Status,TransactionDate,Amount,Description",
    "PaymentAllocations": "IdempotencyKey,AccountId,InvoiceId,CashTransactionId,Amount,IsReversed,ReversedAt",
    "StockMovements": "InvoiceItemId,GoodsReceiptItemId,ProductId,ReversalOfId,Quantity,OccurredAt",
    "AccountMovements": "InvoiceId,CashTransactionId,AccountId,ReversalOfId,Amount,OccurredAt",
    "StockAlerts": "ProductId,StockAtAlert,CriticalStock,ResolvedAt",
}
COMMON = "Id,TenantId,CreatedAt,UpdatedAt,CreatedBy,IsDeleted"
# Yabancı anahtarlara göre silme sırası: önce bağlı kayıtlar, en son kartlar.
DELETE_ORDER = ["PaymentAllocations", "InvoiceTerms", "AccountMovements", "StockMovements", "StockAlerts", "InvoiceItems",
                "Invoices", "CashTransactions", "GoodsReceiptItems", "GoodsReceipts", "PurchaseOrderItems", "PurchaseOrders",
                "AuditEvents", "FinancialControls", "Products", "Accounts"]


@dataclass
class Order:
    """Planlanan tek bir satın alma: hangi gün verildi, hangi gün geldi, neler istendi."""
    supplier: str
    ordered: date
    expected: date
    received: date | None
    lines: dict[int, int]
    received_lines: dict[int, int] | None = None
    status: int = POSTED

    def arrivals(self):
        return (self.lines if self.received_lines is None else self.received_lines) if self.received else {}


@dataclass
class Company:
    tenant: UUID
    as_of: date
    rows: dict[str, list[dict]] = field(default_factory=lambda: {table: [] for table in COLUMNS})

    def add(self, table, key, at, **values):
        """Kimlik, içerikten türetilir; aynı gün yeniden kurulan firma aynı kimlikleri alır."""
        row = {"Id": uuid5(self.tenant, table + ":" + key), "TenantId": self.tenant, "CreatedAt": at, "UpdatedAt": None,
               "CreatedBy": uuid5(self.tenant, "Operator"), "IsDeleted": False, **values}
        self.rows[table].append(row)
        return row["Id"]


def at(day, hour, minute=0):
    return datetime.combine(day, time(hour, minute), tzinfo=business_day.ZONE)


def round_up(quantity, step=10):
    return int(-(-quantity // step) * step)


def plan_purchases(demand, as_of):
    """Tedarikçileri iki haftada bir gözden geçirip son dört haftanın satışına göre sipariş verir."""
    days = list(demand[0].index)
    critical = [round_up(float(series.iloc[-365:].mean()) * 5) for series in demand]
    first = days[0]
    orders = [Order(code, first - timedelta(days=9), first - timedelta(days=2), first - timedelta(days=1),
                    {p: round_up(float(demand[p].iloc[:28].mean()) * 30) for p, item in enumerate(PRODUCTS) if item[3] == code})
              for code, *_ in SUPPLIERS]
    stock = [0] * len(PRODUCTS)
    for order in orders:
        for p, quantity in order.lines.items():
            stock[p] += quantity
    stop = as_of - timedelta(days=24)
    sold = [[0] * len(days) for _ in PRODUCTS]
    for number, day in enumerate(days):
        for order in orders:
            if order.received == day and day > first - timedelta(days=1):
                for p, quantity in order.lines.items():
                    stock[p] += quantity
        for p, series in enumerate(demand):
            # Eldeki stoktan fazlası satılamaz; uygulama da buna izin vermez.
            sold[p][number] = min(int(series.iloc[number]), stock[p])
            stock[p] -= sold[p][number]
        for index, (code, *_) in enumerate(SUPPLIERS):
            lead = LEAD_DAYS[code]
            if (number - index) % 14 or day + timedelta(days=lead + 1) >= as_of:
                continue
            lines = {}
            for p, item in enumerate(PRODUCTS):
                if item[3] != code or (item[0] in CRITICAL_TODAY and day > stop):
                    continue
                daily = np.mean(sold[p][max(0, number - 27):number + 1])
                on_order = sum(o.lines.get(p, 0) for o in orders if o.received and o.received > day)
                missing = daily * (lead + 14 + 12) + critical[p] - stock[p] - on_order
                if missing > 0:
                    lines[p] = round_up(missing)
            if lines:
                late = (number // 14 + index) % 3 == 0
                expected = day + timedelta(days=lead)
                orders.append(Order(code, day, expected, expected + timedelta(days=int(late)), lines))
    steer_final_stock(orders, stock, critical)
    add_open_orders(orders, as_of)
    return orders, sold, critical


def steer_final_stock(orders, stock, critical):
    """Son mal kabul miktarını ayarlar: seçilen iki ürün kritik seviyede, diğerleri rahat biter.

    Son kabulden sonra stok yalnızca azaldığı için bitiş değeri artı ise yol boyunca eksiye düşülmez.
    """
    for p, item in enumerate(PRODUCTS):
        target = critical[p] * 6 // 10 if item[0] in CRITICAL_TODAY else max(stock[p], critical[p] * 2)
        last = max((o for o in orders if p in o.lines), key=lambda o: o.received)
        last.lines[p] += target - stock[p]
        if last.lines[p] <= 0:
            raise ValueError(f"Demo planı {item[0]} için geçersiz miktar üretti")
        stock[p] = target


def add_open_orders(orders, as_of):
    """Sunum için açık belgeler: biri gecikmiş, biri kısmen gelmiş, biri taslak."""
    of = {item[0]: p for p, item in enumerate(PRODUCTS)}
    ago = lambda days: as_of - timedelta(days=days)
    orders.append(Order(LATE_SUPPLIER, ago(12), ago(4), None, {of["TNR-2600"]: 400}))
    orders.append(Order("TED-003", ago(7), as_of + timedelta(days=2), ago(1), {of["KLI-403030"]: 900, of["BNT-45100"]: 1000},
                        received_lines={of["KLI-403030"]: 500}))
    orders.append(Order("TED-005", as_of, as_of + timedelta(days=7), None, {of["TMZ-YZY5"]: 350}, status=DRAFT))


def price(base, day, as_of):
    """Fiyatlar her ay yaklaşık %1,5 artarak bugünkü listeye ulaşır."""
    months = (as_of.year - day.year) * 12 + as_of.month - day.month
    return (Decimal(base) / Decimal("1.015") ** months).quantize(Decimal("0.01"))


def add_cards(company, critical):
    opened = at(company.as_of - timedelta(days=760), 9)
    accounts = {}
    for kind, cards in ((SUPPLIER, SUPPLIERS), (CUSTOMER, [c[:3] for c in CUSTOMERS])):
        for number, (code, name, address) in enumerate(cards, 1):
            accounts[code] = company.add(
                "Accounts", code, opened, Code=code, Name=name, Type=kind, TaxNumber=f"{kind}{number:09d}",
                Phone=f"0{212 + kind} 555 {number:02d} {number:02d}", Email=f"{code.lower().replace('-', '')}@example.com",
                Address=address, CurrentBalance=Decimal(0))
    products = [company.add("Products", code, opened, Code=code, Name=name, Unit=unit, CriticalStock=Decimal(critical[p]),
                            CurrentStock=Decimal(0)) for p, (code, name, unit, *_) in enumerate(PRODUCTS)]
    return accounts, products


def add_invoice(company, number, account, kind, when, lines, *, status=POSTED, receipt=None, term):
    """lines: (ürün kimliği, miktar, birim fiyat). Stok hareketi yalnızca mal kabule bağlı olmayan faturada oluşur."""
    key = "demo-" + number
    amounts = []
    for _, quantity, unit_price in lines:
        net = money(quantity * unit_price)
        amounts.append((net, money(net * VAT / 100)))
    net_total, tax_total = sum(x[0] for x in amounts), sum(x[1] for x in amounts)
    invoice = company.add("Invoices", number, when, Number=number, IdempotencyKey=key, GoodsReceiptId=receipt, AccountId=account,
                          Type=kind, Status=status, InvoiceDate=when, NetTotal=net_total, TaxTotal=tax_total,
                          GrandTotal=net_total + tax_total)
    company.add("InvoiceTerms", number, when, InvoiceId=invoice, DueDate=business_day.day_of(when) + timedelta(days=term))
    reversed_at = when + timedelta(hours=2)
    for index, ((product, quantity, unit_price), (net, tax)) in enumerate(zip(lines, amounts), 1):
        line = company.add("InvoiceItems", f"{number}/{index}", when, InvoiceId=invoice, ProductId=product, LineNumber=index,
                           Quantity=Decimal(quantity), UnitPrice=unit_price, TaxRate=VAT, NetAmount=net, TaxAmount=tax,
                           TotalAmount=net + tax)
        if status == DRAFT or receipt:
            continue
        delta = Decimal(quantity if kind == PURCHASE else -quantity)
        moved = company.add("StockMovements", f"{number}/{index}", when, InvoiceItemId=line, GoodsReceiptItemId=None,
                            ProductId=product, ReversalOfId=None, Quantity=delta, OccurredAt=when)
        if status == CANCELLED:
            company.add("StockMovements", f"{number}/{index}/iptal", reversed_at, InvoiceItemId=line, GoodsReceiptItemId=None,
                        ProductId=product, ReversalOfId=moved, Quantity=-delta, OccurredAt=reversed_at)
    if status != DRAFT:
        total = (net_total + tax_total) * (1 if kind == SALE else -1)
        moved = company.add("AccountMovements", number, when, InvoiceId=invoice, CashTransactionId=None, AccountId=account,
                            ReversalOfId=None, Amount=total, OccurredAt=when)
        if status == CANCELLED:
            company.add("AccountMovements", number + "/iptal", reversed_at, InvoiceId=invoice, CashTransactionId=None,
                        AccountId=account, ReversalOfId=moved, Amount=-total, OccurredAt=reversed_at)
    return invoice, net_total + tax_total


def add_purchases(company, orders, accounts, products):
    """Her sipariş için mal kabul, ona bağlı alış faturası ve vadesinde ödeme yazar."""
    payable = []
    for sequence, order in enumerate(sorted(orders, key=lambda o: (o.ordered, o.supplier)), 1):
        number = f"SP-{order.ordered:%Y}-{sequence:04d}"
        ordered_at, account = at(order.ordered, 9, 30), accounts[order.supplier]
        order_id = company.add("PurchaseOrders", number, ordered_at, Number=number, IdempotencyKey="demo-" + number,
                               AccountId=account, ExpectedAt=at(order.expected, 0), Status=order.status)
        items = {p: company.add("PurchaseOrderItems", f"{number}/{p}", ordered_at, PurchaseOrderId=order_id, ProductId=products[p],
                                Quantity=Decimal(quantity), UnitPrice=price(PRODUCTS[p][4], order.ordered, company.as_of), TaxRate=VAT)
                 for p, quantity in order.lines.items()}
        if not order.received:
            continue
        received_at, receipt_number = at(order.received, 8, 45), number.replace("SP-", "MK-")
        receipt = company.add("GoodsReceipts", receipt_number, received_at, Number=receipt_number,
                              IdempotencyKey="demo-" + receipt_number, PurchaseOrderId=order_id, AccountId=account,
                              ReceivedAt=received_at, Status=POSTED)
        for p, quantity in order.arrivals().items():
            line = company.add("GoodsReceiptItems", f"{receipt_number}/{p}", received_at, GoodsReceiptId=receipt,
                               PurchaseOrderItemId=items[p], ProductId=products[p], Quantity=Decimal(quantity))
            company.add("StockMovements", f"{receipt_number}/{p}", received_at, InvoiceItemId=None, GoodsReceiptItemId=line,
                        ProductId=products[p], ReversalOfId=None, Quantity=Decimal(quantity), OccurredAt=received_at)
        if order.received_lines is not None:
            continue  # Kısmi kabulün faturası sunumda uygulamadan oluşturulabilir.
        invoice, total = add_invoice(
            company, number.replace("SP-", "AF-"), account, PURCHASE, received_at + timedelta(minutes=30),
            [(products[p], quantity, price(PRODUCTS[p][4], order.ordered, company.as_of)) for p, quantity in order.lines.items()],
            receipt=receipt, term=SUPPLIER_TERM)
        payable.append((order.supplier, order.received + timedelta(days=SUPPLIER_TERM), invoice, total))
    return payable


def add_sales(company, sold, days, accounts, products, rng):
    """Günlük satışı iki ile dört müşteri arasında paylaştırır."""
    receivable, sequence = [], 0
    codes = [c[0] for c in CUSTOMERS]
    for number, day in enumerate(days):
        buyers = rng.choice(len(codes), size=int(rng.integers(2, 5)), replace=False)
        baskets = defaultdict(list)
        for p in range(len(PRODUCTS)):
            quantity = sold[p][number]
            if quantity <= 0:
                continue
            first, second = rng.choice(buyers, size=2, replace=False)
            half = quantity // 2 if quantity >= 20 else 0
            for buyer, part in ((first, quantity - half), (second, half)):
                if part:
                    baskets[int(buyer)].append((products[p], part, price(PRODUCTS[p][5], day, company.as_of)))
        for slot, buyer in enumerate(sorted(baskets)):
            sequence += 1
            invoice, total = add_invoice(company, f"SF-{day:%Y}-{sequence:05d}", accounts[codes[buyer]], SALE,
                                         at(day, 10 + slot, 15), baskets[buyer], term=CUSTOMER_TERM)
            receivable.append((codes[buyer], day + timedelta(days=CUSTOMER_TERM + CUSTOMERS[buyer][3]), invoice, total))
    return receivable


def add_payments(company, pending, accounts, kind):
    """Faturaları haftada bir, cari başına tek belgeyle kapatır: müşteri vadeden sonra, firma vadeden önce öder."""
    prefix, text, weekday = ("TH", "Vadesi gelen satış faturaları tahsilatı", 4) if kind == SALE else \
        ("OD", "Vadesi gelen alış faturaları ödemesi", 3)
    groups = defaultdict(list)
    for code, due, invoice, total in pending:
        paid_on = due + timedelta(days=(weekday - due.weekday()) % 7) if kind == SALE else \
            due - timedelta(days=(due.weekday() - weekday) % 7)
        if paid_on < company.as_of:
            groups[paid_on, code].append((invoice, total))
    for sequence, ((day, code), invoices) in enumerate(sorted(groups.items()), 1):
        number, when = f"{prefix}-{day:%Y}-{sequence:04d}", at(day, 15, 30)
        amount = sum(total for _, total in invoices)
        cash = company.add("CashTransactions", number, when, Number=number, IdempotencyKey="demo-" + number, AccountId=accounts[code],
                           Type=kind, Status=POSTED, TransactionDate=when, Amount=amount, Description=text)
        company.add("AccountMovements", number, when, InvoiceId=None, CashTransactionId=cash, AccountId=accounts[code],
                    ReversalOfId=None, Amount=-amount if kind == SALE else amount, OccurredAt=when)
        for index, (invoice, total) in enumerate(invoices, 1):
            company.add("PaymentAllocations", f"{number}/{index}", when, IdempotencyKey=f"demo-{number}/{index}",
                        AccountId=accounts[code], InvoiceId=invoice, CashTransactionId=cash, Amount=total, IsReversed=False,
                        ReversedAt=None)


def add_alerts(company):
    """Stok alarmlarını, uygulamanın her belgeden sonra yaptığı gibi hareket sırasıyla açıp kapatır."""
    moves = defaultdict(list)
    for row in company.rows["StockMovements"]:
        moves[row["ProductId"]].append(row)
    for product in company.rows["Products"]:
        stock, opened = Decimal(0), None
        for row in sorted(moves[product["Id"]], key=lambda x: x["OccurredAt"]):
            stock += row["Quantity"]
            if stock <= product["CriticalStock"] and opened is None:
                key = f"{product['Code']}/{row['OccurredAt'].isoformat()}"
                company.add("StockAlerts", key, row["OccurredAt"], ProductId=product["Id"], StockAtAlert=stock,
                            CriticalStock=product["CriticalStock"], ResolvedAt=None)
                opened = company.rows["StockAlerts"][-1]
            elif stock > product["CriticalStock"] and opened is not None:
                opened["ResolvedAt"], opened = row["OccurredAt"], None


def build_company(tenant: UUID, as_of: date, seed=42) -> Company:
    """Veritabanına dokunmadan tüm kayıtları hazırlar."""
    if tenant.int == 0:
        raise ValueError("Tenant must be a nonzero UUID")
    demand = synthetic_history(as_of, products=len(PRODUCTS), seed=seed)
    days = list(demand[0].index)
    company = Company(tenant, as_of)
    orders, sold, critical = plan_purchases(demand, as_of)
    accounts, products = add_cards(company, critical)
    payable = add_purchases(company, orders, accounts, products)
    receivable = add_sales(company, sold, days, accounts, products, np.random.default_rng(seed + 1))
    index = {item[0]: p for p, item in enumerate(PRODUCTS)}
    line = lambda code, quantity: (products[index[code]], quantity, price(PRODUCTS[index[code]][5], as_of, as_of))
    add_invoice(company, f"SF-{as_of:%Y}-IPTAL", accounts["MUS-005"], SALE, at(as_of - timedelta(days=6), 16),
                [line("KLS-GENIS", 12)], status=CANCELLED, term=CUSTOMER_TERM)
    add_invoice(company, f"SF-{as_of:%Y}-TASLAK", accounts["MUS-002"], SALE, at(as_of, 9),
                [line("DFT-A5-100", 40), line("KLM-TKN-MV", 100)], status=DRAFT, term=CUSTOMER_TERM)
    add_payments(company, receivable, accounts, SALE)
    add_payments(company, payable, accounts, PURCHASE)
    add_alerts(company)
    return company


def sql_value(value):
    if isinstance(value, UUID):
        return str(value)
    if isinstance(value, datetime):
        return value.isoformat(sep=" ", timespec="seconds")
    return value


def write_company(connection, company: Company, replace=False):
    """Kayıtları tek transaction içinde yazar. replace verilmezse dolu bir firmaya dokunmaz."""
    tenant = str(company.tenant)
    with closing(pyodbc.connect(connection, timeout=10, autocommit=False)) as conn:
        conn.timeout = 180
        cur = conn.cursor()
        cur.fast_executemany = True
        try:
            cur.execute("SET XACT_ABORT ON")
            lock_tenant(cur, company.tenant)
            for table in DELETE_ORDER:
                if replace:
                    cur.execute(f"DELETE FROM [{table}] WHERE TenantId=?", tenant)
                elif cur.execute(f"SELECT TOP 1 1 FROM [{table}] WHERE TenantId=?", tenant).fetchone():
                    raise ValueError("Demo tenant must be empty; pass replace to rebuild it")
            for table, columns in COLUMNS.items():
                names = (COMMON + "," + columns).split(",")
                values = [tuple(sql_value(row[name]) for name in names) for row in company.rows[table]]
                cur.executemany(f"INSERT INTO [{table}] ({','.join(names)}) VALUES ({','.join('?' * len(names))})", values)
            for card, total, movements, key, delta in (("Products", "CurrentStock", "StockMovements", "ProductId", "Quantity"),
                                                       ("Accounts", "CurrentBalance", "AccountMovements", "AccountId", "Amount")):
                cur.execute(f"""UPDATE c SET {total}=COALESCE((SELECT SUM(m.{delta}) FROM {movements} m
                                WHERE m.TenantId=c.TenantId AND m.{key}=c.Id),0) FROM {card} c WHERE c.TenantId=?""", tenant)
            conn.commit()
        except BaseException:
            conn.rollback()
            raise
    ids = {table: {row["Code"]: str(row["Id"]) for row in company.rows[table]} for table in ("Products", "Accounts")}
    sales = [business_day.day_of(x["InvoiceDate"]) for x in company.rows["Invoices"] if x["Type"] == SALE and x["Status"] == POSTED]
    return {"tenant_id": tenant, "source": "synthetic", "as_of": company.as_of.isoformat(),
            "start_date": min(sales).isoformat(), "end_date": max(sales).isoformat(),
            "products": list(ids["Products"].values()), "check_product": ids["Products"]["DFT-A5-100"],
            "check_account": ids["Accounts"]["TED-002"], "rows": {table: len(rows) for table, rows in company.rows.items()}}
