"""Teslim PDF'lerini üretir: SRS, UML/ER diyagramları, model raporu ve jüri sunumu.

ER diyagramının sütunları kurulum SQL'inden, model sonuçları ve test sayıları son koşunun kayıtlarından okunur;
böylece belgeler koddan ayrı düşmez. PDF baskısı Windows ile gelen Microsoft Edge ile yapılır, ek paket gerekmez.

Kullanım: 04_AI_MODULE/.venv/Scripts/python.exe 01_DOKUMANTASYON/build_documents.py
"""
import html
import json
import re
import subprocess
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "01_DOKUMANTASYON"
AI = ROOT / "04_AI_MODULE"
EDGE = [Path(base) / "Microsoft/Edge/Application/msedge.exe" for base in ("C:/Program Files (x86)", "C:/Program Files")]
COMMON = {"TenantId", "CreatedAt", "UpdatedAt", "CreatedBy", "IsDeleted", "RowVersion"}
AUTHOR = "ROTA ERP&nbsp;&nbsp;/&nbsp;&nbsp;HAKAN ŞAHİN"

STYLE = """
*{box-sizing:border-box}body{margin:0;color:#17233b;font:10.5pt/1.5 'Segoe UI',Arial,sans-serif;-webkit-print-color-adjust:exact}
h1{font-size:24pt;line-height:1.2;margin:0 0 8pt;letter-spacing:-.3pt}h2{font-size:14.5pt;color:#1a56b0;margin:20pt 0 6pt;break-after:avoid}
h3{font-size:11.5pt;margin:13pt 0 4pt;break-after:avoid}p{margin:0 0 7pt}ul,ol{margin:0 0 8pt;padding-left:16pt}li{margin-bottom:2.5pt}
.kicker{color:#51607a;font-size:9pt;letter-spacing:.6pt;margin-bottom:6pt;text-transform:uppercase}.lead{font-size:12pt;color:#44526b}
table{width:100%;border-collapse:collapse;margin:6pt 0 11pt;font-size:9pt;line-height:1.4}th{background:#e8f0fd;text-align:left;font-weight:600}
th,td{padding:5pt 7pt;vertical-align:top;border-bottom:.6pt solid #dbe2ec}tr{break-inside:avoid}thead{display:table-header-group}
code{font:8.7pt Consolas,monospace;background:#f2f5f9;padding:0 2pt;border-radius:2pt}td:first-child{white-space:nowrap}.wrap td:first-child{white-space:normal}
.num td:nth-child(n+3),.num th:nth-child(n+3){text-align:right;font-variant-numeric:tabular-nums}.note{background:#f4f7fb;border-left:3pt solid #1a56b0;padding:7pt 10pt;margin:8pt 0 11pt}
"""


# ------------------------------------------------------------------ yardımcılar

def wait_for(output, seconds=60):
    """Edge başlatıcısı hemen döner, PDF'i arka planda yazar; dosyanın sonu yazılana kadar beklenir."""
    for _ in range(seconds * 5):
        if output.is_file() and (data := output.read_bytes()).rstrip().endswith(b"%%EOF"):
            return data
        time.sleep(0.2)
    raise RuntimeError("Edge PDF dosyasını yazmadı.")


def print_pdf(name, body, *, css="", page="size:A4;margin:17mm 15mm 16mm", target=DOCS, footer=True, options=()):
    """HTML'i Edge ile PDF'e basar. Sayfa numarası CSS sayfa kenarı kutusundan gelir."""
    foot = ("@page{@bottom-left{content:'ROTA ERP   /   HAKAN ŞAHİN';font:8pt 'Segoe UI';color:#51607a}"
            "@bottom-right{content:counter(page);font:8pt 'Segoe UI';color:#51607a}}") if footer else ""
    title = html.escape(name.removesuffix(".pdf").replace("_", " "))
    source = f'<!doctype html><html lang="tr"><meta charset="utf-8"><title>{title}</title><style>@page{{{page}}}{foot}{STYLE}{css}</style>{body}</html>'
    edge = next((path for path in EDGE if path.is_file()), None)
    if edge is None:
        raise SystemExit("PDF üretmek için Microsoft Edge gerekir.")
    with tempfile.TemporaryDirectory(prefix="rota-belge-", ignore_cleanup_errors=True) as folder:
        page_file, output = Path(folder) / "belge.html", Path(folder) / "belge.pdf"
        page_file.write_text(source, encoding="utf-8")
        subprocess.run([str(edge), "--headless=new", "--disable-gpu", "--no-first-run", f"--user-data-dir={folder}/profil",
                        "--no-pdf-header-footer", *options, f"--print-to-pdf={output}", page_file.as_uri()],
                       check=True, timeout=90, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        data = wait_for(output)
    if not data.startswith(b"%PDF-") or len(data) < 10_000:
        raise RuntimeError(f"PDF üretilemedi: {name}")
    (target / name).write_bytes(data)
    print(f"{name}: {len(data) // 1024} KB, {len(re.findall(rb'/Type */Page[^s]', data))} sayfa")
    return data


def table(head, rows, kind=""):
    cells = lambda tag, row: "".join(f"<{tag}>{value}</{tag}>" for value in row)
    return (f'<table class="{kind}"><thead><tr>{cells("th", head)}</tr></thead><tbody>'
            + "".join(f"<tr>{cells('td', row)}</tr>" for row in rows) + "</tbody></table>")


def bullets(items):
    return "<ul>" + "".join(f"<li>{item}</li>" for item in items) + "</ul>"


def tr(value, digits=2):
    return f"{value:,.{digits}f}".replace(",", " ").replace(".", ",").replace(" ", ".")


def facts():
    """Belgelere yazılan bütün sayılar buradan, yani son koşunun kayıtlarından gelir."""
    contract = json.loads((DOCS / "OpenApi.v1.json").read_text(encoding="utf-8"))
    tests = json.loads((ROOT / ".local/regression-results.json").read_text(encoding="utf-8-sig"))
    general = json.loads((ROOT / ".local/general-checks-last.json").read_text(encoding="utf-8-sig"))
    if not tests["passed"] or not general["passed"]:
        raise SystemExit("Son genel test başarılı değil; belgelere sonuç yazılmadı.")
    day = general["finishedAt"][:10].split("-")
    return {"operations": sum(len(path) for path in contract["paths"].values()), "schemas": len(contract["components"]["schemas"]),
            "version": contract["info"]["version"], "tests": tests, "test_date": f"{day[2]}.{day[1]}.{day[0]}",
            "evaluation": json.loads((AI / "artifacts/Phase4_Evaluation.json").read_text(encoding="utf-8"))}


def read_schema():
    """Kurulum SQL'inden tablo → sütunlar ve yabancı anahtarlar."""
    sql = (ROOT / "02_VERITABANI/Database_Design_and_Scripts.sql").read_text(encoding="utf-8-sig")
    tables = {}
    for name, body in re.findall(r"CREATE TABLE \[(\w+)\] \((.*?)\n    \);", sql, re.S):
        columns = re.findall(r"^\s+\[(\w+)\] (\w+(?:\([\w,]+\))?) (NOT NULL|NULL)", body, re.M)
        tables[name] = {"columns": columns, "foreign": set()}
    for name, column, kind, null in re.findall(r"ALTER TABLE \[(\w+)\] ADD \[(\w+)\] (\w+(?:\([\w,]+\))?) (NOT NULL|NULL)", sql):
        tables[name]["columns"].append((column, kind, null))
    for name, column, null in re.findall(r"ALTER TABLE \[(\w+)\] ALTER COLUMN \[(\w+)\] \w+(?:\([\w,]+\))? (NOT NULL|NULL)", sql):
        tables[name]["columns"] = [(c, kind, null if c == column else old) for c, kind, old in tables[name]["columns"]]
    del tables["__EFMigrationsHistory"]
    for name, columns, _ in re.findall(r"CONSTRAINT \[FK_(\w+?)_\w+\] FOREIGN KEY \(([^)]*)\) REFERENCES \[(\w+)\]", sql):
        tables[name]["foreign"].update(set(re.findall(r"\w+", columns)) - {"TenantId"})
    return tables


# ------------------------------------------------------------------ diyagram çizimi

class Diagram:
    """Kutular ve dik açılı bağlantılardan oluşan küçük bir SVG çizici."""

    def __init__(self, width=1040, height=610):
        self.size, self.boxes, self.under, self.over = (width, height), {}, [], []

    def box(self, key, x, y, width, rows, *, title=None, tag=None, fill="#1a56b0", row=13):
        head = 32 if tag else 22
        height = head + len(rows) * row + (7 if rows else 0)
        self.boxes[key] = (x, y, width, height)
        out = [f'<rect x="{x}" y="{y}" width="{width}" height="{height}" rx="5" fill="white" stroke="{fill}"/>',
               f'<path d="M{x} {y + head}V{y + 5}a5 5 0 0 1 5-5H{x + width - 5}a5 5 0 0 1 5 5V{y + head}Z" fill="{fill}"/>']
        if tag:
            out.append(f'<text x="{x + width / 2}" y="{y + 12}" text-anchor="middle" fill="#dbe7fb" font-size="8.5">{tag}</text>')
        out.append(f'<text x="{x + width / 2}" y="{y + head - 7}" text-anchor="middle" fill="white" font-weight="600" font-size="11.5">{title or key}</text>')
        for index, line in enumerate(rows):
            top = y + head + 12 + index * row
            left, right, weight = (*line, "", "")[:3] if isinstance(line, tuple) else (line, "", "")
            if left == "-":
                out.append(f'<path d="M{x} {top - 4}H{x + width}" stroke="#c9d4e5"/>')
                continue
            out.append(f'<text x="{x + 7}" y="{top}" font-size="9" {weight}>{left}</text>')
            if right:
                out.append(f'<text x="{x + width - 7}" y="{top}" font-size="8.2" text-anchor="end" fill="#64728a">{right}</text>')
        self.over += out

    def point(self, key, side, shift=0.5):
        x, y, width, height = self.boxes[key]
        return {"l": (x, y + height * shift), "r": (x + width, y + height * shift),
                "t": (x + width * shift, y), "b": (x + width * shift, y + height)}[side]

    def link(self, start, end, sides, labels=("1", "N"), *, at=(0.5, 0.5), dash=False, head="", tail="", bend=0.5, text=""):
        (x1, y1), (x2, y2) = self.point(start, sides[0], at[0]), self.point(end, sides[1], at[1])
        if sides[0] in "lr":
            middle = x1 + (x2 - x1) * bend
            path = f"M{x1} {y1}H{middle}V{y2}H{x2}"
        else:
            middle = y1 + (y2 - y1) * bend
            path = f"M{x1} {y1}V{middle}H{x2}V{y2}"
        marks = (f' marker-end="url(#{head})"' if head else "") + (f' marker-start="url(#{tail})"' if tail else "")
        self.under.append(f'<path d="{path}" fill="none" stroke="#44526b" stroke-width="1.2"{" stroke-dasharray=\'5 3\'" if dash else ""}{marks}/>')
        for (x, y), side, label in (((x1, y1), sides[0], labels[0]), ((x2, y2), sides[1], labels[1])):
            dx, dy = {"l": (-9, -4), "r": (9, -4), "t": (9, -5), "b": (9, 12)}[side]
            self.under.append(f'<text x="{x + dx}" y="{y + dy}" text-anchor="middle" font-size="9.5" font-weight="600" fill="#1a56b0">{label}</text>')
        if text:
            x, y = ((x1 + x2) / 2, min(y1, y2) - 5) if sides[0] in "lr" else (middle, middle)
            self.under.append(f'<text x="{x}" y="{y}" text-anchor="middle" font-size="9" fill="#44526b">{text}</text>')

    def raw(self, value):
        self.over.append(value)

    def svg(self):
        width, height = self.size
        return (f'<svg viewBox="0 0 {width} {height}" xmlns="http://www.w3.org/2000/svg" font-family="Segoe UI,Arial" fill="#17233b"><defs>'
                '<marker id="ok" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="8" markerHeight="8" orient="auto"><path d="M1 1 9 5 1 9" fill="none" stroke="#44526b" stroke-width="1.5"/></marker>'
                '<marker id="ucgen" viewBox="0 0 12 12" refX="11" refY="6" markerWidth="11" markerHeight="11" orient="auto"><path d="M1 1 11 6 1 11Z" fill="white" stroke="#44526b"/></marker>'
                '<marker id="elmas" viewBox="0 0 16 10" refX="1" refY="5" markerWidth="13" markerHeight="9" orient="auto"><path d="M1 5 8 1 15 5 8 9Z" fill="#44526b"/></marker></defs>'
                + "".join(self.under + self.over) + "</svg>")


def sheet(kicker, title, lead, drawing, note):
    return (f'<section><p class="kicker">{kicker}</p><h1>{title}</h1><p class="lead">{lead}</p>'
            f'<div class="draw">{drawing}</div><p class="foot">{note}</p></section>')


def er_box(diagram, schema, name, x, y, width=215):
    """Tek tablonun kutusu: birincil anahtar, yabancı anahtarlar ve kendi sütunları."""
    foreign = schema[name]["foreign"]
    rows = []
    for column, kind, null in schema[name]["columns"]:
        if column in COMMON:
            continue
        mark = "PK " if column == "Id" else "FK " if column in foreign else ""
        rows.append((f'<tspan fill="#1a56b0" font-weight="600">{mark}</tspan>{column}{"" if null == "NOT NULL" else "?"}', kind.replace("uniqueidentifier", "guid")))
    diagram.box(name, x, y, width, rows)


def er_pages():
    schema = read_schema()
    core = Diagram(1040, 560)
    for name, x, y in (("Accounts", 0, 0), ("CashTransactions", 0, 225), ("Invoices", 275, 0), ("AccountMovements", 275, 330),
                       ("InvoiceItems", 550, 0), ("StockMovements", 550, 330), ("Products", 825, 0), ("StockAlerts", 825, 330)):
        er_box(core, schema, name, x, y)
    core.link("Accounts", "Invoices", "rl", at=(0.3, 0.3))
    core.link("Accounts", "CashTransactions", "bt")
    core.link("Accounts", "AccountMovements", "rl", at=(0.75, 0.14), bend=0.6)
    core.link("CashTransactions", "AccountMovements", "rl", at=(0.93, 0.8), labels=("0..1", "N"), bend=0.3)
    core.link("Invoices", "AccountMovements", "bt", labels=("0..1", "N"))
    core.link("Invoices", "InvoiceItems", "rl", at=(0.3, 0.3))
    core.link("InvoiceItems", "StockMovements", "bt", labels=("0..1", "N"))
    core.link("Products", "InvoiceItems", "lr", at=(0.35, 0.25))
    core.link("Products", "StockMovements", "lr", at=(0.8, 0.3), bend=0.4)
    core.link("Products", "StockAlerts", "bt")
    buying = Diagram(1040, 590)
    for name, x, y in (("AuditEvents", 0, 440), ("FinancialControls", 275, 500), ("PurchaseOrders", 275, 30), ("PurchaseOrderItems", 275, 255),
                       ("GoodsReceipts", 550, 30), ("GoodsReceiptItems", 550, 255), ("InvoiceTerms", 825, 30),
                       ("PaymentAllocations", 825, 255)):
        er_box(buying, schema, name, x, y)
    for key, x, y in (("Accounts", 0, 60), ("Products", 0, 290), ("Invoices", 825, 160), ("CashTransactions", 825, 465)):
        buying.box(key + "*", x, y, 215, [("önceki sayfada ayrıntılı", "")], title=key, fill="#7b8aa3")
    buying.link("Accounts*", "PurchaseOrders", "rl", at=(0.5, 0.4))
    buying.link("Products*", "PurchaseOrderItems", "rl")
    buying.link("PurchaseOrders", "PurchaseOrderItems", "bt")
    buying.link("PurchaseOrders", "GoodsReceipts", "rl")
    buying.link("PurchaseOrderItems", "GoodsReceiptItems", "rl", at=(0.4, 0.5))
    buying.link("GoodsReceipts", "GoodsReceiptItems", "bt")
    buying.link("GoodsReceipts", "Invoices*", "rl", at=(0.8, 0.5), labels=("0..1", "0..1"))
    buying.link("Invoices*", "InvoiceTerms", "tb", labels=("1", "0..1"))
    buying.link("Invoices*", "PaymentAllocations", "bt")
    buying.link("CashTransactions*", "PaymentAllocations", "tb")
    common = ("Her tabloda ayrıca TenantId, CreatedAt, UpdatedAt, CreatedBy, IsDeleted ve RowVersion bulunur. "
              "Yabancı anahtarlar TenantId ile birlikte tanımlıdır; bir firma başka firmanın kaydına bağlanamaz. Soru işareti boş bırakılabilen alandır.")
    return [sheet("Veri modeli / 1", "ER diyagramı: cari, stok ve satış", "Belgeler hareket üretir; stok ve bakiye bu hareketlerin toplamıdır.",
                  core.svg(), common + " ReversalOfId, ters kaydın düzelttiği hareketi gösterir."),
            sheet("Veri modeli / 2", "ER diyagramı: satın alma ve finansal kontrol", "Sipariş, mal kabul, ödeme eşleme, vade, dönem ve değişiklik geçmişi.",
                  buying.svg(), common + " Bu sayfada çizgisi olmayan FK alanları adını taşıdığı tabloya bağlanır; GoodsReceiptItems ayrıca StockMovements satırlarının kaynağıdır (0..1 – N). AuditEvents ve FinancialControls bağımsız kayıtlardır.")], len(schema)


def class_page():
    d = Diagram(1040, 590)
    bold = 'font-style="italic"'
    d.box("BaseEntity", 0, 0, 200, ["+ Id : Guid", "+ TenantId : Guid", "+ CreatedAt, UpdatedAt", "+ CreatedBy : Guid?", "+ IsDeleted : bool",
                                    "+ RowVersion : byte[]"], tag="«abstract»", fill="#44526b")
    d.box("Account", 0, 190, 200, ["+ Code, Name : string", "+ Type : AccountType?", "+ TaxNumber, Phone", "+ Email, Address", "+ CurrentBalance : decimal",
                                   ("-",), ("~ ApplyBalanceDelta(delta)", "", bold)])
    d.box("CashTransaction", 0, 390, 200, ["+ Number : string", "+ Type : CashTransactionType", "+ Status : InvoiceStatus", "+ TransactionDate", "+ Amount : decimal"])
    d.box("Invoice", 280, 190, 200, ["+ Number : string", "+ Type : InvoiceType", "+ Status : InvoiceStatus", "+ InvoiceDate", "+ NetTotal, TaxTotal", "+ GrandTotal : decimal"])
    d.box("AccountMovement", 280, 390, 200, ["+ Amount : decimal", "+ OccurredAt", "+ ReversalOf : AccountMovement?"])
    d.box("InvoiceItem", 560, 190, 200, ["+ LineNumber : int", "+ Quantity : decimal", "+ UnitPrice, TaxRate", "+ NetAmount, TaxAmount", "+ TotalAmount : decimal"])
    d.box("StockMovement", 560, 390, 200, ["+ Quantity : decimal", "+ OccurredAt", "+ ReversalOf : StockMovement?"])
    d.box("Product", 840, 190, 200, ["+ Code, Name, Unit", "+ CriticalStock : decimal", "+ CurrentStock : decimal", ("-",), ("~ ApplyStockDelta(delta)", "", bold)])
    d.box("StockAlert", 840, 390, 200, ["+ StockAtAlert : decimal", "+ CriticalStock : decimal", "+ ResolvedAt?"])
    d.box("PurchaseOrder", 280, 0, 200, ["+ Number, ExpectedAt", "+ Status : InvoiceStatus"])
    d.box("PurchaseOrderItem", 280, 95, 200, ["+ Quantity, UnitPrice, TaxRate"])
    d.box("GoodsReceipt", 560, 0, 200, ["+ Number, ReceivedAt", "+ Status : InvoiceStatus"])
    d.box("GoodsReceiptItem", 560, 95, 200, ["+ Quantity : decimal"])
    d.box("Enum", 840, 0, 200, ["AccountType: Customer, Supplier, Both", "InvoiceType: Sale, Purchase", "InvoiceStatus: Draft, Posted,", "&#160;&#160;&#160;&#160;Cancelled",
                                "CashTransactionType: Collection,", "&#160;&#160;&#160;&#160;Payment"], title="Durum ve türler", tag="«enumeration»", fill="#7b8aa3")
    d.link("Account", "BaseEntity", "tb", labels=("", ""), head="ucgen")
    d.link("Account", "Invoice", "rl", labels=("1", "*"), at=(0.4, 0.45))
    d.link("Account", "CashTransaction", "bt", labels=("1", "*"))
    d.link("Account", "AccountMovement", "rl", labels=("1", "*"), at=(0.85, 0.3), bend=0.4)
    d.link("CashTransaction", "AccountMovement", "rl", labels=("0..1", "*"), at=(0.75, 0.85))
    d.link("Invoice", "AccountMovement", "bt", labels=("0..1", "*"))
    d.link("Invoice", "InvoiceItem", "rl", labels=("", "1..*"), tail="elmas")
    d.link("InvoiceItem", "StockMovement", "bt", labels=("0..1", "*"))
    d.link("Product", "InvoiceItem", "lr", labels=("1", "*"))
    d.link("Product", "StockMovement", "lr", at=(0.85, 0.35), bend=0.4, labels=("1", "*"))
    d.link("Product", "StockAlert", "bt", labels=("1", "*"))
    d.link("PurchaseOrder", "PurchaseOrderItem", "bt", labels=("", "1..*"), tail="elmas")
    d.link("GoodsReceipt", "GoodsReceiptItem", "bt", labels=("", "1..*"), tail="elmas")
    d.link("PurchaseOrder", "GoodsReceipt", "rl", labels=("1", "*"))
    d.link("PurchaseOrderItem", "GoodsReceiptItem", "rl", labels=("1", "*"))
    return sheet("UML / sınıf diyagramı 1", "Varlık sınıfları", "Stok ve bakiye yalnızca ERP.Business içinden, hareketle birlikte değişir.", d.svg(),
                 "Bütün varlıklar BaseEntity'den türer; çizimi sade tutmak için ok yalnızca Account üzerinde gösterildi. AuditEvent, PaymentAllocation, InvoiceTerm ve "
                 "FinancialControl ile satın alma sınıflarının cari, ürün ve fatura bağları ER diyagramındadır. Dolu elmas bileşimi gösterir. ~ işareti dışarıya kapalı, yalnızca iş katmanının çağırabildiği (internal) yöntemdir.")


def service_page():
    d = Diagram(1040, 590)
    def service(key, x, y, methods, **options):
        d.box(key, x, y, options.pop("width", 235), [f"+ {name}" for name in methods], **options)
    d.box("API", 0, 0, 1040, [("Program, ProcurementRegistration, FinancialControlRegistration, AssistantRegistration — Read / Write / Admin yetki politikaları, girdi doğrulama, tek tip hata yanıtı", "")],
          title="ERP.WebAPI (HTTP uçları)", fill="#44526b")
    service("MasterService", 0, 95, ["Create, Update (ürün, cari)", "DeleteProduct, DeleteAccount", "ArchiveProduct, ArchiveAccount"])
    service("InvoiceService", 268, 95, ["Create, Update : InvoiceView", "Post(id, rowVersion)", "Cancel(id, rowVersion)"])
    service("ProcurementService", 536, 95, ["CreateOrder, UpdateDraft", "ChangeOrder (onay / iptal)", "Receive, CancelReceipt", "CreateInvoice(receiptId)"])
    service("QueryService", 804, 95, ["Products, Accounts, Invoices", "StockV2, AccountV2 (ekstreler)", "StockAlerts, Dashboard"], width=236)
    service("CashTransactionService", 0, 235, ["Create, Update, List", "Post, Cancel"])
    service("FinancialControlService", 268, 235, ["Allocate, Reverse, SetDue", "OpenInvoices, Audit", "Close(period)"])
    service("StockAlarm", 536, 235, ["Evaluate(db, products)"], tag="«static»")
    service("OrderPlanningService", 804, 235, ["Suggest(orderRequest)"], width=236)
    service("MrpService", 804, 325, ["Suggest(request) : MrpResult"], width=236)
    d.box("ErpDbContext", 134, 420, 503, [("Tenant ve silinmiş kayıt filtresi, bileşik yabancı anahtarlar, RowVersion, değişiklik geçmişi yazımı", ""), ("+ SaveChangesAsync, TenantRows&lt;T&gt;", "")],
          title="ErpDbContext (ERP.DataAccess, EF Core 8)", fill="#0f766e")
    d.box("IForecastClient", 804, 420, 236, ["+ Get(tenantId, productId, date)"], tag="«interface»", fill="#7b8aa3")
    d.box("ForecastClient", 804, 520, 236, ["HTTP → Python FastAPI / XGBoost"], fill="#7c3aed")
    d.box("SQL", 268, 525, 235, [("16 tablo, hareket defterleri", "")], title="Microsoft SQL Server", fill="#0f766e")
    for name, at in (("MasterService", .11), ("InvoiceService", .37), ("ProcurementService", .63), ("QueryService", .885)):
        d.link("API", name, "bt", labels=("", ""), at=(at, .5), head="ok", dash=True)
    d.link("CashTransactionService", "ErpDbContext", "bt", labels=("", ""), at=(.7, .06), head="ok", dash=True)
    d.link("FinancialControlService", "ErpDbContext", "bt", labels=("", ""), at=(.5, .5), head="ok", dash=True)
    d.link("ProcurementService", "StockAlarm", "bt", labels=("", ""), head="ok", dash=True)
    d.link("StockAlarm", "ErpDbContext", "bt", labels=("", ""), at=(.3, .94), head="ok", dash=True)
    d.link("OrderPlanningService", "MrpService", "bt", labels=("", ""), head="ok", dash=True)
    d.link("MrpService", "IForecastClient", "bt", labels=("", ""), head="ok", dash=True)
    d.link("ForecastClient", "IForecastClient", "tb", labels=("", ""), head="ucgen", dash=True)
    d.link("ErpDbContext", "SQL", "bt", labels=("", ""), at=(.5, .5), head="ok")
    return sheet("UML / sınıf diyagramı 2", "Katmanlar ve iş servisleri", "Kesikli ok bağımlılığı, boş üçgen arayüzün uygulanmasını gösterir.", d.svg(),
                 "Bütün iş servisleri ErpDbContext kullanır; okunurluk için alt sıradaki servislerin okları çizildi. InvoiceService de stok değişince StockAlarm'ı çağırır. "
                 "Tahmin servisi yalnızca IForecastClient üzerinden bilinir; Python tarafı değiştirilse iş katmanı değişmez.")


def use_case_page():
    d = Diagram(1040, 590)
    out = ['<rect x="215" y="0" width="610" height="585" rx="10" fill="#f8fafd" stroke="#1a56b0"/>',
           '<text x="232" y="22" font-size="11.5" font-weight="600" fill="#1a56b0">Rota ERP sistem sınırı</text>']
    def actor(x, y, name, note):
        out.append(f'<g fill="none" stroke="#17233b" stroke-width="1.6"><circle cx="{x}" cy="{y}" r="10" fill="white"/><path d="M{x} {y + 10}v26M{x - 17} {y + 20}h34M{x} {y + 36}l-14 20M{x} {y + 36}l14 20"/></g>'
                   f'<text x="{x}" y="{y + 72}" text-anchor="middle" font-size="12" font-weight="600">{name}</text><text x="{x}" y="{y + 86}" text-anchor="middle" font-size="9.5" fill="#51607a">{note}</text>')
    def case(x, y, first, second=""):
        out.append(f'<ellipse cx="{x}" cy="{y}" rx="118" ry="24" fill="white" stroke="#1a56b0"/>'
                   + (f'<text x="{x}" y="{y + 4}" text-anchor="middle" font-size="10">{first}</text>' if not second else
                      f'<text x="{x}" y="{y - 1}" text-anchor="middle" font-size="10">{first}</text><text x="{x}" y="{y + 11}" text-anchor="middle" font-size="8.8" fill="#51607a">{second}</text>'))
    def line(x1, y1, x2, y2, extra=""):
        out.append(f'<path d="M{x1} {y1}L{x2} {y2}" stroke="#44526b" stroke-width="1.1" {extra}/>')
    reads = [(370, 60, "Panel ve bildirimleri izle", "kritik stok, geciken sipariş"), (370, 118, "Kart, belge ve ekstre incele", "arama, filtre, dönem")]
    writes = [(370, 190, "Ürün ve cari kartı yönet", "ekle, düzenle, sil, geri al"), (370, 248, "Satış / alış faturası işle", "taslak, onay, iptal"),
              (370, 306, "Tahsilat ve ödeme işle", "faturayla eşleme, vade"), (370, 364, "Sipariş ver, mal kabul et", "kısmi teslim, alış faturası"),
              (370, 422, "Talep tahmini ve ikmal al", "öneri, hata ölçüleri")]
    admins = [(370, 494, "Mali dönemi kapat"), (370, 550, "Değişiklik geçmişini incele")]
    for x, y, *_ in reads: line(105, 95, x - 118, y)
    for x, y, *_ in writes: line(105, 300, x - 118, y)
    for x, y, *_ in admins: line(105, 510, x - 118, y)
    line(80, 275, 80, 192, 'marker-end="url(#ucgen)"')
    line(80, 485, 80, 397, 'marker-end="url(#ucgen)"')
    for item in reads + writes: case(*item)
    for item in admins: case(*item)
    case(695, 60, "Oturum aç", "OIDC + PKCE")
    case(695, 248, "Stok ve bakiyeyi birlikte güncelle", "tek transaction, ters kayıt")
    case(695, 335, "Kritik stok alarmı aç / kapat", "otomatik")
    case(695, 422, "30 günlük talebi tahmin et", "XGBoost veya haftalık referans")
    for (y1, x2, y2) in ((248, 577, 248), (364, 577, 268), (422, 577, 422)):
        line(488, y1, x2, y2, 'stroke-dasharray="5 3" marker-end="url(#ok)"')
    line(695, 272, 695, 311, 'stroke-dasharray="5 3" marker-end="url(#ok)"')
    for x, y in ((532, 242), (505, 300), (532, 416)): out.append(f'<text x="{x}" y="{y}" text-anchor="middle" font-size="8.8" fill="#51607a">«include»</text>')
    out.append('<text x="722" y="295" font-size="8.8" fill="#51607a">«include»</text>')
    line(813, 60, 905, 60)
    line(813, 422, 905, 422)
    actor(80, 60, "Viewer", "yalnızca okur"); actor(80, 285, "Operator", "günlük iş kayıtları"); actor(80, 495, "Admin", "dönem ve denetim")
    actor(935, 40, "Keycloak", "kimlik sağlayıcı"); actor(935, 400, "Tahmin servisi", "Python FastAPI")
    for value in out: d.raw(value)
    return sheet("UML / kullanım senaryoları", "Kullanıcı rolleri ve sistemin işlevleri", "Üst rol alt rolün bütün haklarını devralır: Admin → Operator → Viewer.", d.svg(),
                 "Yetki ekranda gizlenen düğmeyle değil, sunucudaki Read / Write / Admin politikasıyla uygulanır. Oturum açmak bütün senaryoların ön koşuludur.")


def sequence_page(kicker, title, lead, actors, steps, note):
    width, top, gap = 1040, 58, 31
    height = top + gap * (len(steps) + 1)
    d = Diagram(width, max(height, 500))
    column = {name: 70 + index * (width - 140) / (len(actors) - 1) for index, name in enumerate(actors)}
    for name, x in column.items():
        d.raw(f'<path d="M{x} 34V{height - 8}" stroke="#a9b6ca" stroke-dasharray="4 4"/><rect x="{x - 68}" y="0" width="136" height="34" rx="5" fill="#1a56b0"/>'
              f'<text x="{x}" y="21" text-anchor="middle" fill="white" font-size="10.5" font-weight="600">{name}</text>')
    for index, (source, target, text, *kind) in enumerate(steps):
        y, x1, x2 = top + gap * (index + 1) - 8, column[source], column[target]
        dash = ' stroke-dasharray="5 3"' if kind else ""
        if source == target:
            d.raw(f'<path d="M{x1} {y - 12}h26v14h-24" fill="none" stroke="#44526b" stroke-width="1.2" marker-end="url(#ok)"/><text x="{x1 + 33}" y="{y}" font-size="9.8">{text}</text>')
        else:
            d.raw(f'<path d="M{x1} {y}H{x2}" stroke="#44526b" stroke-width="1.3"{dash} marker-end="url(#ok)"/><text x="{(x1 + x2) / 2}" y="{y - 5}" text-anchor="middle" font-size="9.8">{text}</text>')
    return sheet(kicker, title, lead, d.svg(), note)


def build_diagrams():
    pages, count = er_pages()
    if count != 16:
        raise RuntimeError(f"Beklenmeyen tablo sayısı: {count}")
    pages += [class_page(), service_page(), use_case_page(), sequence_page(
        "UML / sıralı etkileşim 1", "Satış faturasının onaylanması", "Stok, bakiye ve hareketler ya birlikte yazılır ya da hiç yazılmaz.",
        ["Operator", "React arayüzü", "ERP.WebAPI", "InvoiceService", "SQL Server"],
        [("Operator", "React arayüzü", "Onayla → İşlemi doğrula"), ("React arayüzü", "ERP.WebAPI", "POST /api/invoices/{id}/post"),
         ("ERP.WebAPI", "ERP.WebAPI", "JWT, tenant ve Write yetkisi"), ("ERP.WebAPI", "InvoiceService", "Post(id, rowVersion)"),
         ("InvoiceService", "SQL Server", "transaction başlat, belge ve kartları oku"), ("InvoiceService", "InvoiceService", "durum, sürüm, dönem ve stok denetimi"),
         ("InvoiceService", "SQL Server", "stok hareketi (−) ve cari hareket (+)"), ("InvoiceService", "SQL Server", "CurrentStock ve CurrentBalance"),
         ("InvoiceService", "SQL Server", "eşiğe inen ürün için stok alarmı"), ("InvoiceService", "SQL Server", "değişiklik geçmişi, commit"),
         ("InvoiceService", "ERP.WebAPI", "onaylı fatura", 1), ("ERP.WebAPI", "React arayüzü", "200 ve yeni sürüm", 1), ("React arayüzü", "Operator", "Onaylı durumu", 1)],
        "Yetersiz stokta veya kayıt bu sırada değiştiyse 409 döner ve hiçbir kayıt değişmez. İptal aynı yolu ters işaretli hareketlerle izler."), sequence_page(
        "UML / sıralı etkileşim 2", "Talep tahmini ve ikmal önerisi", "Hesap yalnızca okur; sipariş oluşturmaz.",
        ["Operator", "ERP.WebAPI", "OrderPlanning / Mrp", "Python FastAPI", "SQL Server"],
        [("Operator", "ERP.WebAPI", "Ürün ve tedarik süresi"), ("ERP.WebAPI", "OrderPlanning / Mrp", "Suggest(request)"),
         ("OrderPlanning / Mrp", "SQL Server", "stok, kritik eşik ve açık siparişler"), ("OrderPlanning / Mrp", "Python FastAPI", "GET /v1/forecast/{ürün}"),
         ("Python FastAPI", "SQL Server", "onaylı günlük satışlar"), ("Python FastAPI", "Python FastAPI", "iki doğrulama penceresinde model seç"),
         ("Python FastAPI", "Python FastAPI", "son 30 günde ölç, 30 gün tahmin et"), ("Python FastAPI", "OrderPlanning / Mrp", "günlük tahmin ve MAE, RMSE, MAPE", 1),
         ("OrderPlanning / Mrp", "OrderPlanning / Mrp", "talep + eşik − stok − açık giriş"), ("OrderPlanning / Mrp", "SQL Server", "stok sürümü değişti mi?"),
         ("OrderPlanning / Mrp", "ERP.WebAPI", "öneri ve ölçüler", 1), ("ERP.WebAPI", "Operator", "satın alma miktarı", 1)],
        "Tahmin servisi yanıt vermezse veya satış geçmişi yetersizse neden gösterilir; talep hiçbir zaman sessizce sıfır sayılmaz.")]
    css = ("section{height:177mm;break-after:page;position:relative}section:last-child{break-after:auto}h1{font-size:19pt;margin-bottom:2pt}.kicker{color:#1a56b0;font-weight:600;margin-bottom:2pt}"
           ".lead{font-size:10.5pt;margin-bottom:6pt}.draw svg{display:block;width:100%;height:139mm}.foot{font-size:8.5pt;color:#44526b;margin:5pt 0 0;line-height:1.4}")
    print_pdf("UML_ve_ER_Diyagramlari.pdf", "".join(pages), css=css, page="size:A4 landscape;margin:11mm 14mm 14mm")


# ------------------------------------------------------------------ SRS

def build_srs(data):
    tests = data["tests"]
    functional = {
        "Cari hesap": [("F-01", "Müşteri, tedarikçi veya her ikisi olarak cari kart açılır; vergi/T.C. no, telefon, e-posta ve adres tutulur."),
                       ("F-02", "Kart listelenir, aranır, türe göre süzülür, düzenlenir. Belgede kullanılmamış kart silinir ve geri alınabilir."),
                       ("F-03", "Bakiye her onaylı belgeyle güncellenir; artı bakiye carinin bize, eksi bakiye bizim cariye borcumuzdur."),
                       ("F-04", "Seçilen dönemin açılış, hareket ve kapanış tutarlarını veren cari ekstre alınır."),
                       ("F-05", "Tahsilat ve ödeme girilir, faturalarla eşlenir; vade ve açık tutar izlenir.")],
        "Stok": [("F-06", "Ürün kartı kod, ad, birim ve kritik stok eşiğiyle yönetilir."),
                 ("F-07", "Mevcut stok yalnızca onaylı belgelerin hareketleriyle değişir; elle yazılamaz."),
                 ("F-08", "Stok eşiğe eşitlendiğinde veya altına indiğinde sistem kendiliğinden tarihli bir alarm açar, stok toparlanınca kapatır."),
                 ("F-09", "Açık alarmlar bildirim panelinde ve panoda görünür; ürün listesi kritik ürünlere süzülür."),
                 ("F-10", "Ürünün giriş ve çıkışlarını kaynağıyla gösteren stok ekstresi alınır.")],
        "Satış ve satın alma": [("F-11", "Tarih, cari, ürün, miktar, fiyat ve KDV içeren satış veya alış faturası taslak olarak hazırlanır."),
                                ("F-12", "Onay, stok ve cari etkisini tek işlemde yazar. Yetersiz stokta onay reddedilir."),
                                ("F-13", "İptal kaydı silmez; ters hareketle etkisini geri alır ve iz bırakır."),
                                ("F-14", "Satın alma siparişi verilir, tamamı veya bir kısmı teslim alınır, teslimden alış faturası oluşturulur.")],
        "Talep tahmini ve ikmal": [("F-15", "Onaylı satışlardan ürün bazında gelecek 30 günün günlük talebi tahmin edilir."),
                                   ("F-16", "Tahminin hatası MAE, RMSE ve MAPE ile, haftalık referans modelle birlikte gösterilir."),
                                   ("F-17", "Tahmini talep, kritik eşik, mevcut stok ve beklenen girişten satın alma miktarı önerilir. Adetle sayılan ürünler tam sayıya yuvarlanır."),
                                   ("F-18", "En az 180 günlük satış geçmişi yoksa veya servis kapalıysa nedeni gösterilir.")],
        "Yönetim": [("F-19", "Pano aylık ciroyu, aktif ve geciken siparişleri, kritik stoğu özetler."),
                    ("F-20", "Admin geçmiş bir tarihe kadar mali dönemi kapatır; kapalı döneme kayıt yazılamaz."),
                    ("F-21", "Kart ve belgelerdeki değişiklikler kim, ne zaman ve hangi alanı değiştirdi bilgisiyle saklanır.")]}
    trace = [("Cari: müşteri/tedarikçi kaydı, borç/alacak", "F-01 … F-05", "Accounts, AccountMovements, CashTransactions", "MasterService, CashTransactionService"),
             ("Stok: ürün, mevcut stok, kritik eşik, otomatik alarm", "F-06 … F-10", "Products, StockMovements, StockAlerts", "MasterService, StockAlarm"),
             ("Satış: kim, ne zaman, hangi ürün, kaç adet", "F-11 … F-14", "Invoices, InvoiceItems", "InvoiceService"),
             ("AI: 30 günlük talep tahmini", 'F-15, F-16, <span style="white-space:nowrap">F-18</span>', "Onaylı satış satırları", "Demand_Forecasting.py, main.py"),
             ("Stok tavsiyesi", "F-17", "PurchaseOrders, Products", "MrpService, OrderPlanningService"),
             ("Katmanlı mimari ve API-first", "K-01, K-02", "—", "Dört C# projesi, OpenAPI sözleşmesi"),
             ("Çok kiracılı yapı ve güvenlik", "K-03 … K-06", "Her tabloda TenantId", "ErpDbContext, Program")]
    body = ['<p class="kicker">Bitirme projesi / yazılım gereksinimleri</p><h1>Yazılım Gereksinimleri Dokümanı</h1>',
            '<p class="lead">Yapay Zeka Destekli Akıllı Stok ve Talep Tahminleme Sistemi: Rota ERP</p>',
            table(("Hazırlayan", "Sürüm", "Tarih", "Kaynak"), [("Hakan Şahin", "2.0", data["test_date"], "Bitirme Projesi.pdf, s. 1–2")]),
            "<h2>1. Amaç ve kapsam</h2><p>Küçük ve orta ölçekli bir işletmenin cari, stok ve satış kayıtlarını tek yerde tutan; bu kayıtlardan gelecek talebi tahmin edip "
            "ne kadar satın alınması gerektiğini öneren bir ERP yazılımıdır. Amaç, stok tükenmesini ve gereksiz stok bağlanmasını azaltacak kararı satış geçmişine dayandırmaktır.</p>",
            "<h3>Kullanıcılar</h3>", table(("Rol", "Kim", "Yetki"), [("Viewer", "Yönetici, denetleyen", "Firma kayıtlarını ve ekstreleri okur. Tahmin ve denetim erişimi yoktur."),
            ("Operator", "Satış, depo, finans çalışanı", "Okumaya ek olarak kart, fatura, sipariş, mal kabul, tahsilat işler; ikmal önerisi alır."),
            ("Admin", "Firma sorumlusu", "Operator yetkilerine ek olarak dönem kapatır ve değişiklik geçmişini görür.")]),
            "<h3>Çalışma ortamı</h3><p>Windows, .NET 8, Microsoft SQL Server (LocalDB), Python 3.12, Node 24 ve güncel bir tarayıcı. Kimlik doğrulama yerel Keycloak sunucusuyla yapılır.</p>",
            "<h2>2. İşlevsel gereksinimler</h2><p>Aşağıdaki işlevlerin tamamı uygulanmıştır.</p>"]
    for name, rows in functional.items():
        body.append(f"<h3>{name}</h3>" + table(("Kod", "Gereksinim"), rows))
    body += ["<h2>3. İş kuralları</h2>", bullets([
        "Belge durumu Taslak → Onaylı → İptal sırasını izler. Taslağın stok ve bakiyeye etkisi yoktur; onaylı belge değiştirilemez.",
        "Satış stoku azaltır, cari borcu artırır. Alış stoku artırır, cari alacağı artırır. Tahsilat ve ödeme yalnızca bakiyeyi etkiler.",
        "Mal kabul stoku artırır; ona bağlı alış faturası stoku ikinci kez artırmaz.",
        "Stok eksiye düşemez. Bu kural onay, mal kabul iptali ve eş zamanlı işlemlerde de geçerlidir.",
        "Kritik eşik 0 ise ürün izlenmez. Bir ürünün aynı anda en fazla bir açık alarmı olur.",
        "Belgede kullanılmış, stoku veya bakiyesi sıfır olmayan kart silinemez.",
        "Aynı kayıt iki kez gönderilirse ikinci belge oluşmaz; başkasının değiştirdiği kayda eski sürümle yazılamaz.",
        "İş günü Türkiye saatine göre belirlenir. Miktar ve birim fiyat 4, para tutarları 2 ondalıkla saklanır."]),
        "<h3>İkmal formülü</h3><p class=\"note\">Öneri = yukarı yuvarla( en az 0, tedarik süresindeki tahmini talep + kritik eşik − mevcut stok − süre içinde beklenen giriş )</p>",
        "<h2>4. İşlevsel olmayan gereksinimler</h2>", table(("Kod", "Nitelik", "Karşılığı"), [
        ("K-01", "Katmanlı mimari", "ERP.Entities, ERP.DataAccess, ERP.Business ve ERP.WebAPI ayrı projelerdir; bağımlılık tek yönlüdür."),
        ("K-02", "API-first", f"OpenAPI 3.0.3 sözleşmesi {data['version']}: {data['operations']} işlem, {data['schemas']} veri şeması. Arayüzün istemcisi bu sözleşmeden üretilir."),
        ("K-03", "Çok kiracılı yapı", "Firma kimliği yalnızca doğrulanmış oturumdan alınır; sorgu süzgeci, yazma denetimi ve bileşik yabancı anahtarla korunur."),
        ("K-04", "Kimlik ve yetki", "OpenID Connect + PKCE; parola ERP'ye hiç gelmez. Her uçta sunucu tarafında rol denetimi yapılır."),
        ("K-05", "SQL enjeksiyonuna karşı koruma", "Bütün sorgular EF Core veya parametreli komutla çalışır; metin birleştirerek kullanıcı girdisi sorguya eklenmez."),
        ("K-06", "Bütünlük", "Belge, hareket ve özet aynı transaction içindedir. RowVersion ile eş zamanlı değişiklik yakalanır."),
        ("K-07", "Gevşek bağlılık", "Tahmin, ayrı süreçte çalışan bir HTTP servisidir. Servis kapalıyken ERP'nin geri kalanı çalışır."),
        ("K-08", "Kullanılabilirlik", "Türkçe arayüz; 360, 768 ve 1440 piksel genişlikte yatay taşma olmadan çalışır."),
        ("K-09", "Test edilebilirlik", f"{tests['total']} otomatik kontrol vardır. Sunucu ve tahmin kontrollerinin SQL bölümü gerçek SQL Server'da, arayüz kontrolleri benzetilmiş tarayıcıda çalışır.")]),
        "<h2>5. Sistemin yapamadıkları</h2><p>Aşağıdakiler bu sürümün bilinen sınırlarıdır.</p>", bullets([
        "Tek depo, tek para birimi ve ürün başına tek birim kullanılır; depo transferi, kur ve birim dönüşümü yoktur.",
        "Elle stok sayım düzeltmesi, iade belgesi ve açılış bakiyesi belgesi yoktur.",
        "e-Fatura/e-Arşiv, resmî muhasebe fişleri, banka bağlantısı ve belge çıktısı alma yoktur.",
        "Alarm uygulama içinde gösterilir; e-posta, SMS veya telefon bildirimi gönderilmez.",
        "İkmal önerisi kendiliğinden siparişe dönüşmez; karar kullanıcınındır.",
        "Tahmin yalnızca geçmiş satışa bakar. Planlanan kampanya, fiyat değişikliği ve stok yokken kaçan satış modele girmez.",
        "Tahmin yöntemleri yapay veriyle ve herkese açık iki gerçek satış kümesiyle ölçüldü. Uygulamayı kullanan bir işletmenin verisiyle doğrulanmadı.",
        "Yeni kullanıcı ve firma açma ekranı yoktur; bu işlem Keycloak yönetiminden yapılır.",
        "Mobil uygulama, bulut kurulumu ve yük altında çalışma bu teslimin dışındadır."]),
        "<h2>6. Veri gereksinimleri</h2><p>Veritabanı 16 iş tablosundan oluşur. Her satır firma kimliği, oluşturma ve değiştirme bilgisi, silinme işareti ve sürüm taşır. "
        "Hareket tabloları esas kayıttır: ürün stoku hareket miktarlarının, cari bakiyesi hareket tutarlarının toplamına eşittir. Ayrıntılı şema "
        "<code>UML_ve_ER_Diyagramlari.pdf</code>, kurulum betiği <code>02_VERITABANI</code> klasöründedir.</p>",
        "<h2>7. İzlenebilirlik</h2>", table(("Ön dosyadaki istek", "Gereksinim", "Tablo", "Kod"), trace, "wrap"),
        "<h2>8. Kabul ve doğrulama</h2>", table(("Kontrol grubu", "Sayı"), [
        ("Sunucu: iş kuralları, SQL, HTTP, yetki, sözleşme", tests["backendChecks"]), ("Arayüz: ekran ve istemci davranışı", tests["frontendChecks"]),
        ("Python: tahmin ve veri kuralları", tests["pythonUnitChecks"]), ("Python: SQL ve servis", tests["pythonSqlChecks"]),
        ("Uçtan uca tahmin ve ikmal", tests["mrpChecks"]), ("<b>Toplam, hepsi başarılı</b>", f"<b>{tests['total']}</b>")], "wrap"),
        f"<p>Koşu tarihi {data['test_date']}. Aynı koşu ayrıca üç rolle gerçek oturum açmayı, satış ve tahsilat akışını, tahmini ve servisler yeniden başlatıldığında verinin korunmasını doğruladı. "
        "Kontroller belirli davranışları kanıtlar; gerçek işletme verisi ve üretim yükü için ayrı değerlendirme gerekir.</p>"]
    print_pdf("SRS_Gereksinim_Dokumani.pdf", "".join(body))


# ------------------------------------------------------------------ model raporu

def markdown(text):
    """Projedeki raporların kullandığı Markdown alt kümesi: başlık, paragraf, liste, tablo ve bağlantı."""
    def inline(value):
        value = html.escape(value, quote=False)
        value = re.sub(r"`([^`]+)`", r"<code>\1</code>", value)
        value = re.sub(r"\*\*([^*]+)\*\*", r"<b>\1</b>", value)
        return re.sub(r"\[([^\]]+)\]\(([^)]+)\)", r'<a href="\2">\1</a>', value)
    out = []
    for block in re.split(r"\n\s*\n", text.strip()):
        lines = block.splitlines()
        if match := re.match(r"(#+) (.*)", block):
            level = len(match[1])
            out.append(f"<h{level}>{inline(match[2])}</h{level}>")
        elif lines[0].startswith("|"):
            rows = [[inline(cell.strip()) for cell in line.strip().strip("|").split("|")] for line in lines]
            out.append(table(rows[0], rows[2:], "num" if len(rows[0]) > 4 else "wrap"))
        elif lines[0].startswith("- "):
            out.append(bullets(inline(line[2:]) for line in lines))
        else:
            out.append(f"<p>{inline(' '.join(lines))}</p>")
    return "".join(out)


def error_chart(results, width=680):
    """Her ürün için seçilen modelin ve haftalık referansın test MAE değeri."""
    top = max(max(r["test_metrics"][m]["mae"] for m in ("xgboost", "seasonal_naive")) for r in results)
    out, y = [], 24
    out.append('<rect x="96" y="2" width="11" height="11" rx="2" fill="#1a56b0"/><text x="112" y="12">XGBoost</text><rect x="180" y="2" width="11" height="11" rx="2" fill="#94a5bd"/><text x="196" y="12">Haftalık referans</text>')
    for index, result in enumerate(results, 1):
        out.append(f'<text x="0" y="{y + 22}" font-weight="600">Demo {index}</text>')
        for name, color in (("xgboost", "#1a56b0"), ("seasonal_naive", "#94a5bd")):
            value = result["test_metrics"][name]
            size = value["mae"] / top * (width - 290)
            out.append(f'<rect x="96" y="{y}" width="{size:.1f}" height="14" rx="2" fill="{color}"/><text x="{104 + size:.1f}" y="{y + 11}">'
                       f'MAE {tr(value["mae"])} · MAPE %{tr(value["mape_percent"], 1)}</text>')
            y += 17
        y += 12
    return f'<svg viewBox="0 0 {width} {y}" style="width:100%" font-family="Segoe UI" font-size="11" fill="#17233b">{"".join(out)}</svg>'


def forecast_chart(result, width=680, height=190):
    points = [day["quantity"] for day in result["daily_forecast"]]
    top = max(points) * 1.15
    x = lambda i: 42 + i * (width - 60) / (len(points) - 1)
    y = lambda value: height - 26 - value / top * (height - 46)
    grid = "".join(f'<path d="M42 {y(v):.1f}H{width - 12}" stroke="#e2e8f1"/><text x="36" y="{y(v) + 4:.1f}" text-anchor="end" fill="#51607a">{tr(v, 1)}</text>'
                   for v in (0, top / 1.15 / 2, top / 1.15))
    line = " ".join(f"{x(i):.1f},{y(value):.1f}" for i, value in enumerate(points))
    dates = [result["daily_forecast"][i]["date"] for i in (0, 14, 29)]
    labels = "".join(f'<text x="{x(i):.1f}" y="{height - 6}" text-anchor="{a}" fill="#51607a">{d[8:]}.{d[5:7]}.{d[:4]}</text>'
                     for i, d, a in zip((0, 14, 29), dates, ("start", "middle", "end")))
    return (f'<svg viewBox="0 0 {width} {height}" style="width:100%" font-family="Segoe UI" font-size="10.5">{grid}{labels}'
            f'<polyline points="{line}" fill="none" stroke="#1a56b0" stroke-width="2" stroke-linejoin="round"/></svg>')


def build_model_report(data):
    text = (AI / "Model_Performans_Raporu.md").read_text(encoding="utf-8")
    results = data["evaluation"]["results"]
    page = markdown(text)
    charts = ("<h3>Ürün bazında ortalama hata</h3>" + error_chart(results)
              + "<h3>Demo 1 için gelecek 30 günün tahmini (adet)</h3>" + forecast_chart(results[0]))
    mark = page.index("<h2>Model seçimi")
    page = '<p class="kicker">Yapay zeka modülü / ölçüm sonuçları</p>' + page[:mark] + charts + page[mark:]
    print_pdf("Model_Performans_Raporu.pdf", page, target=AI, css="table.num td:nth-child(2){white-space:nowrap}svg{break-inside:avoid;margin:4pt 0 8pt}")


# ------------------------------------------------------------------ jüri sunumu

def architecture():
    """Mimari slaydının çizimi: hangi parça hangisini, nasıl çağırır."""
    d = Diagram(620, 246)
    d.box("React", 0, 94, 150, ["Ekranlar ve raporlar", "İş kuralı içermez"], title="React arayüzü")
    d.box("Keycloak", 235, 0, 150, ["Parola ve oturum", "Admin, Operator, Viewer"], fill="#7b8aa3")
    d.box("Api", 235, 94, 150, ["Yetki, iş kuralları", "Business, DataAccess, Entities"], title=".NET 8 Web API")
    d.box("Python", 235, 190, 150, ["XGBoost, haftalık referans", "MAE, RMSE, MAPE"], title="Python FastAPI", fill="#7c3aed")
    d.box("Sql", 470, 94, 150, ["16 tablo", "Stok ve cari hareketleri"], title="SQL Server", fill="#0f766e")
    for path, x, y, side, text in (("M75 94V28H235", 82, 22, "start", "OIDC + PKCE"), ("M150 122H235", 192, 116, "middle", "HTTPS + JWT"), ("M385 122H470", 427, 116, "middle", "EF Core"),
                                   ("M310 149V190", 317, 173, "start", "HTTP + servis anahtarı"), ("M385 218H545V149", 465, 232, "middle", "satışları yalnızca okur"),
                                   ("M310 94V55", 317, 78, "start", "imza doğrulama")):
        d.raw(f'<path d="{path}" fill="none" stroke="#44526b" stroke-width="1.3" marker-end="url(#ok)"/><text x="{x}" y="{y}" text-anchor="{side}" font-size="8.6" fill="#51607a">{text}</text>')
    return d.svg()


def experiment_slides(slide, cards, picture):
    """256 ürünlük deneyin iki sayfası; sayılar deney kaydından okunur, grafikleri build_progress_report.py çizer."""
    data = json.loads((AI / "artifacts/Experiment_Results.json").read_text(encoding="utf-8"))
    mase = lambda group, name, digits=2: tr(data["accuracy"][group][name]["mase"], digits)
    ranked = lambda group: sorted((n for n, v in data["accuracy"][group].items() if "rank_mase" in v), key=lambda n: data["accuracy"][group][n]["mase"])
    response, products = data["error_response"], data["products"]
    fill = lambda scenario, kind, size: response[scenario]["tümü"][kind][size]["fill_rate"]
    days = lambda size: tr(response["kritik_0"]["tümü"]["fazla"][size]["stock_days"], 1)
    real = data["tests"]["gerçek"]["mase"]["pairs"]["seasonal_naive"]
    sizes = list(response["ana"]["tümü"]["eksik"])
    covered = max((z for z in sizes if fill("ana", "eksik", z) > .9995), key=float)
    if ranked("tümü")[:2] != ["sarima", "holt_winters"] or ranked("seyrek")[-1] != "xgboost" or real["p_holm"] < .05:
        raise SystemExit("Sunumdaki deney yorumu kayıtla uyuşmuyor.")
    better = 100 * (1 - data["accuracy"]["düzenli"]["xgboost"]["mase"] / data["accuracy"]["düzenli"]["seasonal_naive"]["mase"])
    return [
        slide("Genişletilmiş deney", f"{products['tümü']['count']} üründe on yöntem karşılaştırıldı",
              f"{products['yapay']['count']} yapay, {products['gerçek']['count']} gerçek ürün (Online Retail II ve M5). Nokta ne kadar soldaysa hata o kadar azdır.",
              f'<div class="chart plot"><img src="{picture("deney-yontemler.svg")}"></div>'
              + cards(("Düzenli satış", f"XGBoost'un hatası haftalık referanstan %{tr(better, 0)} düşük."),
                      ("Seyrek satış", f"XGBoost on yöntemin en kötüsü: {mase('seyrek', 'xgboost')}. Haftalık referans {mase('seyrek', 'seasonal_naive')}."),
                      ("Bütün ürünler", f"En az hata SARIMA ({mase('tümü', 'sarima', 3)}) ve Holt-Winters'ta ({mase('tümü', 'holt_winters', 3)}). XGBoost {mase('tümü', 'xgboost', 3)}.")),
              "Gerçek ürünlerde XGBoost ile haftalık referans arasında anlamlı fark çıkmadı. Seyrek satıştaki hatanın nedeni bulundu; düzeltmesi uygulamaya henüz eklenmedi."),
        slide("Satın almaya etkisi", "Hatanın yönü, büyüklüğünden önemli", "ERP'nin ikmal formülü, haftada bir sipariş verilen bir stok benzetiminde çalıştırıldı.",
              f'<div class="chart plot large"><img src="{picture("deney-hata-sunum.svg")}"></div>'
              + cards(("Hep eksik tahmin", f"Satış kaybettirir. %30 eksik tahminde talebin %{tr(100 * (1 - fill('kritik_0', 'eksik', '0.3')), 1)}'i karşılanamaz."),
                      ("Hep fazla tahmin", f"Stok biriktirir. %50 fazla tahminde ortanca stok {days(sizes[0])} günden {days('0.5')} güne çıkar."),
                      ("Rastgele hata", f"Büyük ölçüde birbirini götürür. %30 hatada talebin %{tr(100 * fill('kritik_0', 'rastgele', '0.3'), 1)}'i karşılanır.")),
              f"5 günlük kritik stok, %{tr(100 * float(covered), 0)}'a kadar eksik tahmini tamamen karşılar. Haftada bir sipariş verilirken yalnızca teslim süresi yazılırsa hatasız tahmin bile "
              f"talebin %{tr(100 * data['stock']['aralik_yazilmadi']['tümü']['perfect']['fill_rate'], 1)}'sını karşılar; ekrandaki açıklama buna göre düzeltildi.")]


def build_slides(data):
    tests, results = data["tests"], data["evaluation"]["results"]
    picture = lambda name: (DOCS / "Ekranlar" / name).resolve().as_uri()
    card = lambda title, text: f'<div class="card"><h3>{title}</h3><p>{text}</p></div>'
    cards = lambda *items: '<div class="cards">' + "".join(card(*item) for item in items) + "</div>"
    shot = lambda name, text: f'<figure><img src="{picture(name)}"><figcaption>{text}</figcaption></figure>'
    def slide(kicker, title, lead, content, end=""):
        return f'<section><p class="kicker">{kicker}</p><h1>{title}</h1><p class="lead">{lead}</p>{content}<p class="end">{end}</p></section>'
    best = sum(r["test_metrics"]["xgboost"]["mae"] < r["test_metrics"]["seasonal_naive"]["mae"] for r in results)
    pages = [
        slide("Bitirme projesi", "Yapay Zeka Destekli Akıllı Stok ve Talep Tahminleme Sistemi", "HAKAN ŞAHİN",
              cards(("Cari", "Müşteri ve tedarikçiler, borç ve alacak"), ("Stok", "Mevcut miktar, kritik eşik ve otomatik alarm"), ("Satış", "Tahminin veri kaynağı")),
              "Satış geçmişini satın alma kararına bağlayan katmanlı bir ERP yazılımı."),
        slide("Problem ve kapsam", "Ne kadar satın almalıyız?", "Az stok satış kaçırır, fazla stok parayı bağlar. Sistem bu kararı satış geçmişine dayandırır.",
              '<div class="split">' + shot("pano.png", "Genel bakış: ciro, alacak, borç, kritik stok ve bugün yapılacaklar")
              + '<div>' + card("Kayıt", "Cari, stok, satış ve satın alma tek veritabanında tutulur.") + card("Uyarı", "Kritik eşiğe inen ürün için sistem kendiliğinden alarm açar.")
              + card("Öneri", "Gelecek 30 günün talebi tahmin edilir ve alınacak miktar hesaplanır.") + "</div></div>"),
        slide("Uygulama mimarisi", "ERP ve tahmin servisi ayrı katmanlarda", "İş kuralları ve veri bütünlüğü arayüzde değil, sunucuda uygulanır.",
              '<div class="arch">' + architecture() + "</div>",
              f"Tahmin servisi kapalıyken ERP çalışmaya devam eder. Arayüz ile sunucu, {data['operations']} işlemlik tek bir OpenAPI sözleşmesiyle konuşur."),
        slide("İş kuralı", "Satış onayı stok ve cariyi birlikte günceller", "Örnek satış: 2 adet × 100 TL, %20 KDV. Toplam 240 TL.",
              cards(("Taslak", "Satırlar kaydedilir. Stok ve bakiye değişmez."), ("Onay", "Stok −2, müşteri borcu +240 TL. Hepsi tek transaction içinde."),
                    ("İptal", "Stok +2, müşteri borcu −240 TL. Asıl kayıt ve ters kayıt durur.")) + '<div class="wide">' + shot("ekstre.png", "Cari ekstresi: her tutarın kaynağı olan belge görünür") + "</div>"),
        slide("Tahmin yöntemi", "XGBoost haftalık referansla karşılaştırılır", "Doğrulama döneminde basit yöntemi geçemeyen model seçilmez.",
              cards(("1. Veriyi hazırla", "Onaylı satışlar ürün ve güne göre toplanır. Takvim, gecikme ve hareketli ortalama özellikleri çıkarılır."),
                    ("2. Modeli seç", "İki ardışık 30 günlük pencerede XGBoost ile “geçen hafta neyse o” yönteminin hatası karşılaştırılır."),
                    ("3. Ölç", "Seçimde hiç kullanılmayan son 30 günde MAE, RMSE ve MAPE hesaplanır."))
              + '<div class="chart forecast"><h3>Örnek çıktı: Demo 1 için gelecek 30 günün tahmini (adet)</h3>' + forecast_chart(results[0], height=165) + "</div>",
              "Çok adımlı tahminde gelecek günlerin gerçek satışı kullanılmaz. MAPE, satışın sıfır olduğu günleri dışarıda bırakır."),
        slide("Ölçüm sonuçları", "Son 30 günlük testte ürün bazında hata", f"730 günlük yapay veri, 3 ürün. XGBoost'un haftalık referanstan az hata yaptığı ürün: {best} / {len(results)}.",
              f'<div class="chart">{error_chart(results)}</div>',
              "MAE, tahminin günde ortalama kaç adet saptığıdır. MAPE yüksektir: model, kampanyanın ardından gelen az satışlı günleri fazla tahmin eder. Haftalık referans testten önceki haftayı tekrarlar; o hafta kampanyaysa fark büyür. Sonuçlar gerçek işletme başarısı değildir."),
        *experiment_slides(slide, cards, picture),
        slide("Karar desteği", "Tahminden satın alma önerisine", "Öneri = tahmini talep + kritik eşik − mevcut stok − beklenen giriş",
              '<div class="wide tall">' + shot("ikmal.png", "A4 fotokopi kâğıdı için 30 günlük öneri. Adetle sayılan ürün tam sayıya yuvarlanır.") + "</div>",
              "Öneri kendiliğinden sipariş oluşturmaz. Geçmiş yetersizse veya servis kapalıysa nedeni gösterilir."),
        slide("Demo ve doğrulama", "Canlı demo akışı", "Önce bir satışın stok ve cariye etkisi, sonra satın alma önerisi.",
              '<div class="split"><div>' + card("1. Kaydı aç", "Bildirim panelindeki alarmı, ürün ve cari kartını göster.") + card("2. İşlemi izle", "Satış taslağını onayla, iki ekstrede etkisini göster, iptal et.")
              + card("3. Hesapla", "Kritik ürün için ikmal önerisini ve hata ölçülerini göster.") + "</div>" + shot("bildirim.png", "Otomatik açılan kritik stok alarmları") + "</div>",
              f"{tests['total']} otomatik kontrol ile gerçek oturum, satış, tahmin ve yeniden başlatma testi geçti ({data['test_date']})."),
        slide("Sonuç ve sınırlar", "Bitirme projesinin teslimi", "Çalışan bir ERP çekirdeği, izlenebilir bir satış akışı ve ölçülen bir tahmin yöntemi.",
              cards(("Yazılım", "SQL kurulum betikleri, katmanlı .NET kaynağı, Python tahmin modülü ve web arayüzü."),
                    ("Belgeler", "SRS, ER ve UML diyagramları, teknik rapor, model ve ilerleme raporları."),
                    ("Doğrulama", f"{tests['total']} otomatik kontrol; gerçek oturum, tarayıcıda satış ve yeniden başlatma testi."),
                    ("Tahminin sınırı", "Sonuç talep türüne göre değişir; seyrek satışta hata büyür. Kampanya ve fiyat değişikliğini önceden bilmez."),
                    ("ERP'nin sınırı", "Tek depo, tek para birimi. Stok sayım düzeltmesi ve iade belgesi yok."),
                    ("Kapsam dışı", "e-Fatura, mobil uygulama ve bulut kurulumu.")),
              "Deneylerin ayrıntısı ilerleme raporundadır. Sıradaki adım: uygulamayı kullanan bir işletmenin verisiyle değerlendirme.")]
    css = ("section{height:176mm;break-after:page;position:relative}section:last-child{break-after:auto}h1{font-size:25pt}.kicker{color:#1a56b0;font-weight:600}.lead{font-size:14pt;margin-bottom:14pt}"
           ".cards{display:grid;grid-template-columns:repeat(3,1fr);gap:12pt}.card{border:1pt solid #cdd7e6;border-radius:6pt;padding:11pt 13pt;background:#fbfcfe;break-inside:avoid}"
           ".card h3{color:#1a56b0;font-size:13.5pt;margin:0 0 4pt}.card p{font-size:11.5pt;margin:0}.split{display:grid;grid-template-columns:1.75fr 1fr;gap:14pt;align-items:start}.split>div:first-child{order:0}"
           ".split .card{margin-bottom:9pt}"
           "figure{margin:0}img{width:100%;border:1pt solid #cdd7e6;border-radius:5pt;display:block}figcaption{font-size:9.5pt;color:#51607a;margin-top:4pt}"
           ".wide{margin:12pt auto 0;width:74%}.wide img{max-height:82mm;object-fit:cover;object-position:top}.tall{margin-top:0;width:80%}.tall img{max-height:111mm}"
           ".chart{width:96%;margin:0 auto}.plot{width:84%;margin-bottom:8pt}.plot img{border:0;border-radius:0}.large{width:100%}.forecast{margin-top:16pt}.forecast h3{margin:0 0 4pt;font-size:12pt}.arch{width:92%;margin:0 auto}section:first-child{padding-top:34mm;box-sizing:border-box}section:first-child h1{font-size:33pt;line-height:1.2}section:first-child .cards{margin-top:16mm}.end{position:absolute;left:0;right:0;bottom:2mm;font-size:12.5pt;color:#17233b;margin:0}")
    css += "section:nth-child(10) .split{grid-template-columns:1fr 1.5fr}"
    print_pdf("Rota_ERP_Juri_Sunumu.pdf", "".join(pages), css=css, page="size:A4 landscape;margin:14mm 15mm 14mm")


if __name__ == "__main__":
    build_diagrams()
    figures = facts()
    build_srs(figures)
    build_model_report(figures)
    build_slides(figures)
