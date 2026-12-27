"""Bitirme_Projesi_Teknik_Raporu.md dosyasını denetler ve PDF'e çevirir.

PDF'ten önce rapordaki tablo sütunları kurulum SQL'iyle, API uçları OpenAPI sözleşmesiyle, model hataları ve test sayıları
son koşunun kayıtlarıyla karşılaştırılır; biri tutmazsa PDF üretilmez. Gerçek-tahmin grafiği aynı tohumlu yapay veriden
yeniden hesaplanır. Mermaid diyagramları Visual Studio veya SSMS ile gelen mermaid.min.js ile çizilir; ek paket gerekmez.

Kullanım: 04_AI_MODULE/.venv/Scripts/python.exe 01_DOKUMANTASYON/build_report.py
"""
import html
import json
import re
import sys
from datetime import date, timedelta
from pathlib import Path

from build_documents import AI, COMMON, DOCS, facts, print_pdf, read_schema, tr

SOURCE = DOCS / "Bitirme_Projesi_Teknik_Raporu.md"
CHART = DOCS / "Ekranlar/gercek-tahmin.svg"
MERMAID = "Common7/IDE/CommonExtensions/Microsoft/Markdown/Preview/Dependencies/mermaidJS/mermaid.min.js"
MONTHS = "Oca Şub Mar Nis May Haz Tem Ağu Eyl Eki Kas Ara".split()

STYLE = """
body{font-size:9.8pt;line-height:1.45}h1{font-size:21pt}h2{font-size:14pt;margin-top:17pt;border-bottom:.8pt solid #c9d8f0;padding-bottom:3pt}
h3{font-size:11pt;margin-top:11pt}h4{font-size:9.6pt;margin:9pt 0 3pt;break-after:avoid}p{margin-bottom:6pt}
table{font-size:8.1pt;line-height:1.32;margin:4pt 0 9pt}th,td{padding:2.8pt 5pt}td:first-child{white-space:normal}
code{font-size:.9em;overflow-wrap:anywhere}td code{background:none;padding:0}
pre{font:7.7pt/1.42 Consolas,monospace;background:#f5f7fa;border:.6pt solid #dbe2ec;border-radius:3pt;padding:6pt 8pt;margin:4pt 0 9pt;white-space:pre-wrap;break-inside:avoid}
p:has(+pre){break-after:avoid}.nowrap,td:first-child code:only-child{white-space:nowrap}
.schema{columns:2;column-gap:6mm}.schema h4{margin:0 0 2pt;font-size:8.8pt}.schema table{font-size:7.1pt;line-height:1.25;margin:0 0 7pt}.schema th,.schema td{padding:1.6pt 3pt}
.schema th:nth-child(3){width:7mm}.api{font-size:7.4pt;line-height:1.25}.api th,.api td{padding:1.9pt 4pt}.api td:nth-child(2) code{white-space:nowrap}
.diagram{text-align:center;margin:6pt 0 2pt;break-inside:avoid}.diagram svg{max-width:100%;max-height:98mm}.flowchart svg{max-height:88mm}.erDiagram svg{max-height:168mm}
figure{margin:6pt 0 2pt;text-align:center;break-inside:avoid}figure img{max-width:100%;max-height:72mm;border:.6pt solid #dbe2ec;border-radius:3pt}
figure.chart img{max-height:104mm;border:0}
.pair{display:flex;gap:4mm;break-inside:avoid}.pair>div:first-child{flex:1}.pair>div:last-child{width:60mm}.pair .diagram svg,.pair figure img{max-height:154mm}
li.box{list-style:none;margin-left:-12pt}
.caption{text-align:center;font-size:8.4pt;color:#51607a;margin:2pt 0 10pt;break-before:avoid}.caption.top{text-align:left;margin:8pt 0 2pt;break-after:avoid;color:#17233b}
.todo{border:1pt dashed #b45309;background:#fff8eb;color:#7c3a06;padding:12pt;margin:7pt 0;text-align:center;font-weight:600}
.cover{height:250mm;display:flex;flex-direction:column;justify-content:center;break-after:page}.cover .school{text-align:center;font-size:13pt;line-height:1.6;margin-bottom:34mm}
.cover h1{text-align:center;font-size:23pt;margin-bottom:6pt}.cover .kind{text-align:center;font-size:13pt;color:#44526b;margin-bottom:30mm}
.cover h2{font-size:11.5pt}.cover table{font-size:10pt}.cover td{padding:5pt 7pt}.cover td:first-child{width:38mm;font-weight:600}
.toc{break-after:page}.toc a{display:flex;color:inherit;text-decoration:none;padding:.4pt 0;font-size:9.2pt}.toc a.sub{padding-left:14pt;color:#44526b;font-size:8.8pt}
.toc i{flex:1;border-bottom:.7pt dotted #9aa8bf;margin:0 5pt 3pt}.last{break-before:page}
"""


# ------------------------------------------------------------------ gerçek-tahmin grafiği

def holdout():
    """Kayıtlı değerlendirmenin son 30 gününü yeniden hesaplar; hatalar kayıttan saparsa durur."""
    sys.path.insert(0, str(AI))
    from Demand_Forecasting import HORIZON, fit, metrics, predict
    from seed_synthetic_data import synthetic_history
    record = json.loads((AI / "artifacts/Phase4_Evaluation.json").read_text(encoding="utf-8"))
    as_of = date.fromisoformat(record["seed"]["end_date"]) + timedelta(days=1)
    for series, result in zip(synthetic_history(as_of), record["results"], strict=True):
        days, values = list(series.index), series.to_numpy(float)
        cut = len(values) - HORIZON
        lines = {"actual": list(values[cut:]), "xgboost": predict(days[:cut], values[:cut], fit(days[:cut], values[:cut])),
                 "seasonal_naive": predict(days[:cut], values[:cut])}
        for name in ("xgboost", "seasonal_naive"):
            if abs(metrics(values[cut:], lines[name])["mae"] - result["test_metrics"][name]["mae"]) > 1e-6:
                raise SystemExit("Grafik, kayıtlı değerlendirme sonucunu vermedi.")
        yield days[cut:], lines, result["test_metrics"]


def draw_chart():
    """Üç ürün için gerçekleşen satış, XGBoost tahmini ve haftalık referans; her panel kendi ölçeğindedir."""
    looks = (("actual", "Gerçekleşen satış", "#257de0", ""), ("xgboost", "XGBoost tahmini", "#f47230", ""),
             ("seasonal_naive", "Haftalık referans", "#00b894", "5 4"))
    width, panel, left, right = 900, 178, 44, 16
    out, x = [], left
    for _, label, color, dash in looks:
        out.append(f'<path d="M{x} 14h24" stroke="{color}" stroke-width="2.4" stroke-dasharray="{dash}"/><text x="{x + 31}" y="18" fill="#191919">{label}</text>')
        x += 175
    for index, (days, lines, scores) in enumerate(holdout()):
        top = 36 + index * panel
        limit = max(max(values) for values in lines.values()) * 1.08
        step = next(size for size in (10, 20, 25, 50) if limit / size <= 5)
        at = lambda i: left + i * (width - left - right) / (len(days) - 1)
        up = lambda value: top + 24 + (panel - 62) * (1 - value / limit)
        out.append(f'<text x="{left}" y="{top + 11}" font-weight="600" fill="#191919">Demo {index + 1}</text>'
                   f'<text x="{width - right}" y="{top + 11}" text-anchor="end" fill="#666">Ortalama mutlak hata: XGBoost {tr(scores["xgboost"]["mae"])}, '
                   f'haftalık referans {tr(scores["seasonal_naive"]["mae"])} adet/gün</text>')
        for value in range(0, int(limit) + 1, step):
            out.append(f'<path d="M{left} {up(value):.1f}H{width - right}" stroke="{"#b9b9b9" if value == 0 else "#ececec"}"/>'
                       f'<text x="{left - 7}" y="{up(value) + 4:.1f}" text-anchor="end" fill="#666">{value}</text>')
        for i in range(0, len(days), 5):
            out.append(f'<text x="{at(i):.1f}" y="{top + panel - 22}" text-anchor="middle" fill="#666">{days[i].day} {MONTHS[days[i].month - 1]}</text>')
        for name, _, color, dash in reversed(looks):
            points = "L".join(f"{at(i):.1f} {up(value):.1f}" for i, value in enumerate(lines[name]))
            out.append(f'<path d="M{points}" fill="none" stroke="{color}" stroke-width="2" stroke-linejoin="round" stroke-dasharray="{dash}"/>')
    height = 36 + 3 * panel
    CHART.write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {width} {height}" font-family="Segoe UI,Arial,sans-serif" font-size="12.5">'
                     f'<title>Son 30 günlük testte gerçekleşen satış ve tahminler (yapay veri)</title><rect width="{width}" height="{height}" fill="#fff"/>'
                     + "".join(out) + "</svg>\n", encoding="utf-8", newline="\n")


# ------------------------------------------------------------------ rapor denetimi

def verify(text):
    """Raporun kodla aynı şeyi söylediğini denetler ve bulunan bütün farkları birlikte bildirir."""
    data, problems = facts(), []
    for name, table in read_schema().items():
        section = re.search(rf"^#### {name}\b.*?(?=^#{{2,4}} )", text, re.M | re.S)
        rows = dict(re.findall(r"^\| `(\w+)` \| ([^|]+?) \|", section[0], re.M)) if section else {}
        wanted = {column: kind + ("" if null == "NOT NULL" else ", NULL") for column, kind, null in table["columns"] if column not in COMMON | {"Id"}}
        problems += [f"{name}.{column}: raporda {rows.get(column)}, SQL'de {wanted.get(column)}"
                     for column in rows.keys() | wanted.keys() if rows.get(column) != wanted.get(column)]
    contract = json.loads((DOCS / "OpenApi.v1.json").read_text(encoding="utf-8"))
    real = {(method.upper(), path) for path, methods in contract["paths"].items() for method in methods}
    told = set(re.findall(r"^\| (GET|POST|PUT|DELETE) \| `([^`]+)`", text, re.M))
    problems += [f"API ucu tutmuyor: {method} {path}" for method, path in sorted(real ^ told)]
    for result in data["evaluation"]["results"]:
        for scores in result["test_metrics"].values():
            row = " | ".join(tr(scores[key]) for key in ("mae", "rmse", "mape_percent"))
            if row not in text:
                problems.append(f"Model sonucu raporda yok: {row}")
    for key in ("backendChecks", "frontendChecks", "pythonUnitChecks", "pythonSqlChecks", "mrpChecks", "total"):
        if not re.search(rf"\| \**{data['tests'][key]}\**\s*\|", text):
            problems.append(f"Test sayısı raporda yok: {key}={data['tests'][key]}")
    if problems:
        raise SystemExit("Rapor koda uymuyor:\n- " + "\n- ".join(problems))


# ------------------------------------------------------------------ Markdown → HTML

def inline(value):
    value = html.escape(value, quote=False)
    codes = []
    value = re.sub(r"`([^`]+)`", lambda m: codes.append(m[1]) or f"\0{len(codes) - 1}\0", value)
    value = re.sub(r"\b[FKT]-\d\d\b", r'<span class="nowrap">\g<0></span>', value)
    value = re.sub(r"\*\*([^*]+)\*\*", r"<b>\1</b>", value)
    value = re.sub(r"(?<![*\w])\*([^*]+)\*(?![*\w])", r"<em>\1</em>", value)
    value = re.sub(r"\[([^\]]+)\]\(([^)]+)\)", r'<a href="\2">\1</a>', value)
    value = re.sub(r"(?<![\"(>])(https?://[^\s<]+[^\s<.,)])", r'<a href="\1">\1</a>', value)
    return re.sub(r"\0(\d+)\0", lambda m: f"<code>{codes[int(m[1])]}</code>", value)


def convert(text):
    """Raporda kullanılan Markdown'ı HTML'e çevirir; başlıkları içindekiler için ayrıca döndürür."""
    out, headings, lines, i = [], [], re.sub(r"<!-- .*? -->\n", "", text).splitlines(), 0
    while i < len(lines):
        line = lines[i]
        if not line.strip() or line.strip() == "---":
            i += 1
            continue
        if fence := re.match(r"```(\w*)", line):
            end = next(k for k in range(i + 1, len(lines)) if lines[k].startswith("```"))
            body = html.escape("\n".join(lines[i + 1:end]), quote=False)
            out.append(f'<div class="diagram mermaid {body.split()[0]}">{body}</div>' if fence[1] == "mermaid" else f"<pre>{body}</pre>")
            i = end + 1
            continue
        end = next((k for k in range(i, len(lines)) if not lines[k].strip() or lines[k].startswith("```")), len(lines))
        if heading := re.match(r"(#+) (.*)", line):
            level, end = len(heading[1]), i + 1
            key = f"b{len(headings)}"
            headings.append((level, key, heading[2]))
            out.append(f'<h{level} id="{key}">{inline(heading[2])}</h{level}>')
        elif line.startswith("|"):
            rows = [[inline(cell.strip().replace("\\|", "|")) for cell in re.split(r"(?<!\\)\|", row.strip())[1:-1]] for row in lines[i:end]]
            make = lambda tag, row: "<tr>" + "".join(f"<{tag}>{cell}</{tag}>" for cell in row) + "</tr>"
            head = make("th", rows[0]) if any(rows[0]) else ""
            kind = ' class="api"' if rows[0][0] == "Metot" else ""
            out.append(f"<table{kind}><thead>{head}</thead><tbody>{''.join(make('td', row) for row in rows[2:])}</tbody></table>")
        elif image := re.match(r"!\[([^\]]*)\]\(([^)]+)\)$", line):
            kind = ' class="chart"' if image[2].endswith(".svg") else ""
            out.append(f'<figure{kind}><img src="{(DOCS / image[2]).resolve().as_uri()}" alt="{html.escape(image[1])}"></figure>')
        elif line.startswith("[GÖRSEL EKLENECEK"):
            out.append(f'<div class="todo">{inline(line)}</div>')
        elif re.match(r"- |\d+\. ", line):
            items = re.split(r"\n(?=- |\d+\. )", "\n".join(lines[i:end]))
            tag = "ul" if line.startswith("- ") else "ol"
            out.append(f"<{tag}>" + "".join(f"<li{' class=box' if item.startswith(('- ☐', '- ☑')) else ''}>{inline(re.sub(r'^(- |[0-9]+[.] )', '', item))}</li>" for item in items) + f"</{tag}>")
        else:
            value = " ".join(lines[i:end])
            kind = ' class="caption"' if re.match(r"\*Şekil \d", value) else ' class="caption top"' if re.match(r"\*\*Tablo \d", value) else ""
            out.append(f"<p{kind}>{inline(value)}</p>")
        i = end
    # SSMS görüntüsü, kendisinden önceki ER diyagramıyla yan yana basılır.
    page = re.sub(r'(<div class="diagram mermaid erDiagram">[^<]*</div><p class="caption">(?:(?!</p>).)*</p>)(<figure><img src="[^"]*ssms-diyagram[^>]*></figure><p class="caption">(?:(?!</p>).)*</p>)',
                  r'<div class="pair"><div>\1</div><div>\2</div></div>', "".join(out))
    return page, headings


def cover(text):
    """Kapak: okul satırları, başlık, belge türü ve künye tablosu."""
    school, rest = re.match(r"(.*?)\n# (.*)", text, re.S).groups()
    title, kind, info = re.match(r"(.*?)\n\s*(.*?)\n\s*(## .*)", rest, re.S).groups()
    return (f'<div class="cover"><div class="school">{"<br>".join(inline(x) for x in school.strip().splitlines() if x.strip())}</div>'
            f'<h1>{inline(title)}</h1><div class="kind">{inline(kind.strip())}</div>{re.sub(' id="b0"', "", convert(info)[0])}</div>')


def contents(headings, pages):
    rows = [(level, key, name) for level, key, name in headings if level in (2, 3)]
    return '<div class="toc"><h1>İçindekiler</h1>' + "".join(
        f'<a class="{"sub" if level == 3 else ""}" href="#{key}"><span>{inline(name)}</span><i></i><span>{pages.get(key, "")}</span></a>'
        for level, key, name in rows) + "</div>"


def page_numbers(data):
    """Edge'in PDF'e yazdığı bağlantı hedeflerinden başlıkların sayfa numarası."""
    objects = {int(number): body for number, body in re.findall(rb"(?:^|\n)(\d+) 0 obj\r?\n?(.*?)endobj", data, re.S)}
    def walk(number):
        kids = re.search(rb"/Kids\s*\[([^\]]*)\]", objects[number])
        return [page for kid in re.findall(rb"(\d+) 0 R", kids[1]) for page in walk(int(kid))] if kids else [number]
    root = next(number for number, body in objects.items() if b"/Type /Pages" in body and b"/Parent" not in body)
    order = {number: index for index, number in enumerate(walk(root), 1)}
    return {key.decode(): order[int(page)] for key, page in re.findall(rb"/(b\d+)\s*\[(\d+) 0 R", data)}


def main():
    text = SOURCE.read_text(encoding="utf-8").replace("\r\n", "\n")
    verify(text)
    draw_chart()
    engine = next((path for base in ("Microsoft Visual Studio/18/Community", "Microsoft SQL Server Management Studio 22/Release")
                   if (path := Path("C:/Program Files") / base / MERMAID).is_file()), None)
    if engine is None:
        raise SystemExit("Mermaid diyagramları için Visual Studio 2026 veya SSMS 22 gerekir.")
    front, main_text = re.split(r"\n## İçindekiler\n.*?(?=\n## )", text, maxsplit=1, flags=re.S)
    body, headings = convert(main_text)
    body = re.sub(r"<h4.*?(?=<h3)", r'<div class="schema">\g<0></div>', body, flags=re.S)
    body = re.sub(r'<h2( id="b\d+">Teslim Öncesi)', r'<h2 class="last"\1', body)
    script = (f'<script src="{engine.as_uri()}"></script><script>mermaid.initialize({{startOnLoad:true,er:{{nodeSpacing:36,rankSpacing:42}},theme:"base",fontFamily:"Segoe UI",'
              'themeVariables:{primaryColor:"#eaf1fc",primaryBorderColor:"#1a56b0",primaryTextColor:"#17233b",lineColor:"#44526b",edgeLabelBackground:"#fff",'
              'fontSize:"14px",clusterBkg:"#f8fafd",clusterBorder:"#b9c9e4"}});</script>')
    pages = {}
    for _ in range(2):
        data = print_pdf(SOURCE.stem + ".pdf", cover(front) + contents(headings, pages) + body + script, css=STYLE,
                         options=("--virtual-time-budget=30000", "--allow-file-access-from-files"))
        pages = page_numbers(data)
    if len(pages) < sum(level in (2, 3) for level, *_ in headings):
        raise SystemExit("İçindekiler için sayfa numarası bulunamadı.")
    left = re.findall(r"\[(?:GÖRSEL )?EKLENECEK: [^\]]+\]", text)
    print("Eklenecek işaret:", *(left or ["yok"]), sep="\n- ")


if __name__ == "__main__":
    main()
