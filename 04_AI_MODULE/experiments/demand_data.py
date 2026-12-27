"""Deney ürünleri: davranışı bilinen yapay seriler ile iki herkese açık gerçek satış veri kümesi.

Gerçek veriler depoya konmaz; adresleri ve özetleri experiments/README.md içindedir. Ürünler talep davranışına göre
dengeli seçilir. Sınıflandırma ve seçim, son HELD_OUT günü (doğrulama ve test) hiç görmeden yapılır.
"""
import csv
import io
import re
import zipfile
from collections import defaultdict
from dataclasses import dataclass
from datetime import date, datetime, timedelta
from functools import cached_property
from xml.etree import ElementTree

import numpy as np

DAYS = 730          # tahmin servisinin okuduğu en uzun geçmiş
HELD_OUT = 180      # ilk doğrulama penceresinin başlangıcı
SEED = 20261227
PER_BEHAVIOUR, PER_CLASS = 12, 25
SYNTHETIC_END = date(2026, 12, 20)
CLASSES = ("düzenli", "dalgalı", "seyrek", "düzensiz-seyrek")
BEHAVIOURS = ("kararlı", "mevsimsel", "trendli", "kampanyalı", "düzey değişimi", "dalgalı", "seyrek", "düzensiz-seyrek")
ADI_LIMIT, CV2_LIMIT = 1.32, .49    # Syntetos, Boylan ve Croston (2005)


def classify(values):
    """Talep sınıfı: satışlar arası ortalama süre (ADI) ve satış miktarının değişkenliği (CV²)."""
    values = np.asarray(values, float)
    sizes = values[values > 0]
    if not len(sizes):
        raise ValueError("Satışı olmayan ürün sınıflandırılamaz")
    sparse = len(values) / len(sizes) >= ADI_LIMIT
    variable = (sizes.std() / sizes.mean()) ** 2 >= CV2_LIMIT
    return CLASSES[2 * sparse + variable]


@dataclass(frozen=True)
class Product:
    key: str
    source: str
    behaviour: str
    start: date
    values: np.ndarray

    @cached_property
    def days(self):
        return [self.start + timedelta(days=i) for i in range(len(self.values))]

    @cached_property
    def demand_class(self):
        return classify(self.values[:-HELD_OUT])


def eligible(values):
    """Geçmişin başında ve ayrılan dönemden hemen önce satılan, en az on satış günü olan ürünler."""
    seen = np.asarray(values)[:-HELD_OUT]
    return bool(seen[:30].any() and seen[-60:].any() and (seen > 0).sum() >= 10)


def sample(products, per_group, key=lambda p: p.demand_class, seed=SEED):
    """Her gruptan eşit sayıda ürün; sonuç girdinin sırasına bağlı değildir."""
    groups = defaultdict(list)
    for product in sorted(products, key=lambda p: p.key):
        groups[key(product)].append(product)
    rng = np.random.default_rng(seed)
    return [groups[g][i] for g in sorted(groups)
            for i in sorted(rng.permutation(len(groups[g]))[:per_group])]


def from_window(key, source, start, values):
    """Tahmin servisi gibi seriyi ilk satıştan başlatır."""
    first = int(np.argmax(values > 0))
    series = np.array(values[first:], float)
    return Product(key, source, classify(series[:-HELD_OUT]), start + timedelta(days=first), series)


# ------------------------------------------------------------------ yapay veri

def _series(behaviour, rng, days):
    n, t = len(days), np.arange(len(days))
    level = np.exp(rng.uniform(np.log(8), np.log(60)))
    weekend = np.where([d.weekday() >= 5 for d in days], rng.uniform(.4, 1.), 1.)
    mean = level * weekend
    if behaviour == "mevsimsel":
        mean = mean * (1 + rng.uniform(.3, .5) * np.sin(2 * np.pi * (t / 365.25 + rng.uniform())))
    elif behaviour == "trendli":
        mean = mean * np.linspace(1, rng.choice([.45, 1.8, 2.4]), n)
    elif behaviour == "kampanyalı":
        for begin in rng.choice(n - 8, size=10, replace=False):
            mean[begin:begin + rng.integers(4, 9)] *= rng.uniform(2, 3.5)
    elif behaviour == "düzey değişimi":
        mean = np.where(t >= n - rng.integers(60, 240), mean * rng.choice([.5, 1.8]), mean)
    elif behaviour == "dalgalı":
        mean = 2 * mean * rng.gamma(shape := rng.uniform(.9, 1.4), 1 / shape, n)
    elif behaviour == "seyrek":
        return (rng.random(n) < rng.uniform(.1, .4)) * (rng.integers(2, 7) + rng.poisson(1.5, n))
    elif behaviour == "düzensiz-seyrek":
        return (rng.random(n) < rng.uniform(.1, .35)) * np.ceil(rng.lognormal(rng.uniform(1, 2), 1.1, n))
    return rng.poisson(mean)


def synthetic_products(per_behaviour=PER_BEHAVIOUR, seed=SEED):
    """Sekiz talep davranışının her birinden eşit sayıda ürün."""
    start = SYNTHETIC_END - timedelta(days=DAYS - 1)
    days = [start + timedelta(days=i) for i in range(DAYS)]
    rng = np.random.default_rng(seed)
    result = []
    for behaviour in BEHAVIOURS:
        for number in range(1, per_behaviour + 1):
            values = np.asarray(_series(behaviour, rng, days), float)
            values[0] = max(values[0], 1)
            result.append(Product(f"{behaviour}-{number:02}", "yapay", behaviour, start, values))
    return result


# ------------------------------------------------------------------ UCI Online Retail II

NS = "{http://schemas.openxmlformats.org/spreadsheetml/2006/main}"


def _rows(stream, shared):
    for _, row in ElementTree.iterparse(stream):
        if row.tag != NS + "row":
            continue
        cells = {}
        for cell in row:
            value = cell.find(NS + "v")
            kind = cell.get("t")
            text = "".join(cell.itertext()) if kind == "inlineStr" else value.text if value is not None else None
            cells[cell.get("r")[0]] = shared[int(text)] if kind == "s" else text
        row.clear()
        yield [cells.get(column) for column in "ABCDEFGH"]


def read_workbook(source):
    """Her sayfanın satış satırları: fatura, ürün kodu, miktar, gün, fiyat, müşteri."""
    sheets = []
    with zipfile.ZipFile(source) as book:
        names = book.namelist()
        shared = []
        if "xl/sharedStrings.xml" in names:
            with book.open("xl/sharedStrings.xml") as stream:
                for _, item in ElementTree.iterparse(stream):
                    if item.tag == NS + "si":
                        shared.append("".join(x.text or "" for x in item.iter(NS + "t")))
                        item.clear()
        for name in sorted(n for n in names if re.fullmatch(r"xl/worksheets/sheet\d+\.xml", n)):
            with book.open(name) as stream:
                rows = _rows(stream, shared)
                next(rows)
                sheets.append([(str(invoice), str(code).strip().upper(), float(quantity),
                                (datetime(1899, 12, 30) + timedelta(days=float(moment))).date(), float(price or 0), customer)
                               for invoice, code, _, quantity, moment, price, customer, _ in rows])
    return sheets


def online_retail_daily(sheets):
    """Ürün başına günlük satış. İptal edilen satış, ERP'deki iptal faturası gibi hiç sayılmaz; ürün olmayan kodlar atılır."""
    lines = []
    for number, sheet in enumerate(sheets):
        # İki sayfa Aralık 2010'un ilk günlerinde çakışır; ortak günler yalnızca sonraki sayfadan okunur.
        limit = min(x[3] for x in sheets[number + 1]) if number + 1 < len(sheets) else date.max
        lines += [x for x in sheet if x[3] < limit]
    open_sales = defaultdict(list)
    sales = []
    for invoice, code, quantity, day, price, customer in sorted(lines, key=lambda x: (x[3], x[0].startswith("C"))):
        if not re.fullmatch(r"\d{5}[A-Z]*", code):
            continue
        match = (customer, code, abs(quantity))
        if quantity > 0 and price > 0:
            open_sales[match].append(len(sales))
            sales.append((code, day, quantity))
        elif invoice.startswith("C") and customer and open_sales[match]:
            sales[open_sales[match].pop()] = None
    totals = defaultdict(lambda: defaultdict(float))
    for code, day, quantity in filter(None, sales):
        totals[code][day] += quantity
    return {code: dict(days) for code, days in totals.items()}


def online_retail_products(path):
    """Son 730 tam gün; dosyanın yarım kalan son günü (9 Aralık 2011) kullanılmaz."""
    with zipfile.ZipFile(path) as outer:
        book = io.BytesIO(outer.read(next(n for n in outer.namelist() if n.endswith(".xlsx"))))
    totals = online_retail_daily(read_workbook(book))
    end = max(day for days in totals.values() for day in days) - timedelta(days=1)
    start = end - timedelta(days=DAYS - 1)
    result = []
    for code, sold in totals.items():
        values = np.array([sold.get(start + timedelta(days=i), 0.) for i in range(DAYS)])
        if eligible(values):
            result.append(from_window(code, "uci", start, values))
    return result


# ------------------------------------------------------------------ M5 (Walmart)

def m5_products(path):
    """Mağaza-ürün düzeyinde son 730 gün."""
    with zipfile.ZipFile(path) as archive, archive.open("sales_train_evaluation.csv") as stream:
        reader = csv.reader(io.TextIOWrapper(stream, encoding="utf-8"))
        header = next(reader)
        start = date(2011, 1, 29) + timedelta(days=int(header[-DAYS][2:]) - 1)
        result = []
        for row in reader:
            values = np.array(row[-DAYS:], float)
            if eligible(values):
                result.append(from_window(f"{row[0]}_{row[3]}", "m5", start, values))
    return result
