"""Ilerleme_Raporu.md dosyasının tablolarını ve grafiklerini deney kaydından yeniler, PDF'e çevirir.

Tablolar `<!-- tablo:ad -->` ile `<!-- tablo sonu -->` arasında durur ve elle değiştirilmez; sayılar
04_AI_MODULE/artifacts/Experiment_Results.json dosyasından gelir. Teknik rapordaki deney tabloları da buradan yenilenir.

Kullanım: 04_AI_MODULE/.venv/Scripts/python.exe 01_DOKUMANTASYON/build_progress_report.py
"""
import json
import re

from build_documents import AI, DOCS, print_pdf, tr
from build_report import STYLE, convert

SOURCE = DOCS / "Ilerleme_Raporu.md"
TECHNICAL = DOCS / "Bitirme_Projesi_Teknik_Raporu.md"
LABELS = {"seasonal_naive": "Haftalık referans", "moving_average": "28 günlük ortalama", "ses": "Üstel düzeltme (SES)",
          "holt_winters": "Holt-Winters", "sba": "Croston-SBA", "sarima": "SARIMA", "ridge": "Ridge regresyonu",
          "random_forest": "Rastgele orman", "hist_gradient_boosting": "HistGradientBoosting", "xgboost": "XGBoost",
          "xgboost_reduced": "XGBoost, takvim konumu olmadan", "erp_selection": "ERP'deki seçim",
          "proposed_selection": "Önerilen seçim", "wide_selection": "On yöntemden seçim", "perfect": "Hatasız tahmin"}
CLASSES = ("düzenli", "dalgalı", "seyrek", "düzensiz-seyrek")
SOURCES = {"yapay": "Yapay", "uci": "Online Retail II", "m5": "M5"}
SCENARIOS = {"ana": "Ana senaryo: tedarik 7, plan 14, kritik stok 5 gün", "tedarik_3": "Tedarik 3, plan 10 gün",
             "tedarik_14": "Tedarik 14, plan 21 gün", "kritik_0": "Kritik stok yok", "kritik_10": "Kritik stok 10 gün",
             "aralik_yazilmadi": "Plan yalnız tedarik süresi kadar (7 gün)"}
BLUE, ORANGE, GRAY, INK, MUTED = "#1a56b0", "#f47230", "#9aa5b5", "#191919", "#5c6675"


def percent(value, digits=1):
    return tr(100 * value, digits)


def signed(value):
    return ("+" if value > 0 else "−" if value < 0 else "") + percent(abs(value))


def capital(value):
    return ("İ" if value[0] == "i" else value[0].upper()) + value[1:]


def p_text(value):
    return "<\u00a00,001" if value < .001 else tr(value, 3)


def grid(head, rows):
    line = lambda cells: "| " + " | ".join(str(c) for c in cells) + " |"
    return "\n".join([line(head), "|" + "---|" * len(head), *map(line, rows)])


def ranked(data, group="tümü", metric="mase"):
    names = [n for n in LABELS if n in data["accuracy"][group] and "rank_mase" in data["accuracy"][group][n]]
    return sorted(names, key=lambda n: data["accuracy"][group][n][metric])


def bold(name, text):
    return f"**{text}**" if name == "xgboost" else text


# ------------------------------------------------------------------ tablolar

def tables(data):
    accuracy, stock, products = data["accuracy"], data["stock"], data["products"]
    order = ranked(data)
    result = {}
    result["veri"] = grid(["Veri", "Uygun ürün", "Seçilen", *(capital(c) for c in CLASSES), "Satışsız gün (%)"], [
        [SOURCES[s], tr(data["sources"][s]["candidates"], 0), products[s]["count"], *(products[s][c] for c in CLASSES),
         percent(products[s]["zero_share"], 0)] for s in SOURCES] + [
        ["**Toplam**", "", f"**{products['tümü']['count']}**", *(f"**{products['tümü'][c]}**" for c in CLASSES), percent(products["tümü"]["zero_share"], 0)]])
    result["dogruluk"] = grid(["Yöntem", "Ortalama sıra", "MASE ortalama", "MASE ortanca", "RMSSE ortalama", *(capital(c) for c in CLASSES)], [
        [bold(n, LABELS[n]), bold(n, tr(accuracy["tümü"][n]["rank_mase"], 1)), *(bold(n, tr(accuracy["tümü"][n][k], 3)) for k in ("mase", "mase_median", "rmsse")),
         *(bold(n, tr(accuracy[c][n]["mase"], 3)) for c in CLASSES)] for n in order])
    result["kaynak"] = grid(["Yöntem", *(f"{SOURCES[s]}: ortalama / ortanca" for s in SOURCES)], [
        [bold(n, LABELS[n]), *(bold(n, f"{tr(accuracy[s][n]['mase'], 3)} / {tr(accuracy[s][n]['mase_median'], 3)}") for s in SOURCES)] for n in order])
    pairs = {g: data["tests"][g]["mase"]["pairs"] for g in ("tümü", "gerçek", "yapay")}
    result["testler"] = grid(["Karşılaştırılan yöntem", *(x for g in ("Tüm ürünler", "Gerçek", "Yapay") for x in (f"{g} (%)", "p"))], [
        [LABELS[n], *(x for g in pairs for x in (percent(pairs[g][n]["xgboost_better_share"], 0), p_text(pairs[g][n]["p_holm"])))]
        for n in order if n != "xgboost"])
    trial = data["xgboost_variants"]
    result["ozellik"] = grid(["Kullanılan özellikler", "Doğrulama: MASE", "Test: MASE", "Test: yanlılık (%)", *(capital(c) for c in CLASSES), "Yapay mevsimsel"], [
        [capital(v), tr(trial["tümü"]["doğrulama"][v]["mase"], 3), tr(trial["tümü"]["test"][v]["mase"], 3), signed(trial["tümü"]["test"][v]["bias"]),
         *(tr(trial[g]["test"][v]["mase"], 3) for g in (*CLASSES, "yapay: mevsimsel"))] for v in trial["tümü"]["test"]])
    fresh, chosen = data["new_products"], ("erp_selection", "proposed_selection")
    result["yeni_urun"] = grid(["Ürün grubu", "Yeni ürün", *(f"{LABELS[n]}: MASE" for n in chosen), "Daha iyi / kötü", "p", *(f"İlk deney, {LABELS[n]}" for n in chosen)], [
        [label, fresh[g]["count"], *(tr(fresh[g]["accuracy"][n]["mase"], 3) for n in chosen), f'{fresh[g]["better"]} / {fresh[g]["worse"]}', p_text(fresh[g]["p"]),
         *(tr(accuracy[g][n]["mase"], 3) for n in chosen)]
        for g, label in (("tümü", "Tümü"), *((s, SOURCES[s]) for s in SOURCES), *((c, capital(c)) for c in CLASSES), ("yapay: mevsimsel", "Yapay, mevsimsel"))])
    result["siparis"] = grid(["Yöntem", "Plandaki eksik (%)", "Plandaki fazla (%)", "Karşılanan talep (%)", "Stoksuz gün (%)", "Ortanca stok (gün)"], [
        [bold(n, LABELS[n]), *(percent(accuracy["tümü"][n][k]) if n != "perfect" else "0,0" for k in ("under", "over")),
         percent(stock["ana"]["tümü"][n]["fill_rate"]), percent(stock["ana"]["tümü"][n]["stockout_share"]),
         tr(stock["ana"]["tümü"][n]["stock_days"], 1)] for n in [*order, "erp_selection", "proposed_selection", "perfect"]])
    shown = ("seasonal_naive", "sarima", "xgboost", "perfect")
    pair = lambda cell: f"%{percent(cell['fill_rate'])} / {tr(cell['stock_days'], 1)}"
    result["sinif_stok"] = grid(["Talep sınıfı", *(LABELS[n] for n in shown)], [[capital(c), *(pair(stock["ana"][c][n]) for n in shown)] for c in CLASSES])
    result["senaryolar"] = grid(["Senaryo", *(LABELS[n] for n in shown)], [[label, *(pair(stock[s]["tümü"][n]) for n in shown)] for s, label in SCENARIOS.items()])
    gaps = data["equal_stock"]["tümü"]
    result["esit_stok"] = grid(["Yöntem", *(f"Kritik stok {c} gün" if c != "0" else "Kritik stok yok" for c in gaps["sarima"])], [
        [LABELS[n], *(f'{signed(x["difference"])} ({x["better"]} / {x["worse"]})' for x in gaps[n].values())]
        for n in (*(m for m in order if m != "xgboost"), "xgboost_reduced")])
    response = data["error_response"]
    result["hata_turu"] = grid(["Hata büyüklüğü", "Hep eksik", "Hep fazla", "Rastgele", "Hep eksik, kritik stok yok", "Rastgele, kritik stok yok"], [
        [f"%{percent(float(z), 0)}", *(pair(response[s]["tümü"][k][z]) for s, k in (("ana", "eksik"), ("ana", "fazla"), ("ana", "rastgele"), ("kritik_0", "eksik"), ("kritik_0", "rastgele")))]
        for z in response["ana"]["tümü"]["eksik"]])
    return result


def refresh(path, made):
    """İşaretler arasındaki tabloları kayıttan yazar; bilinmeyen işaret hatadır."""
    text = path.read_text(encoding="utf-8").replace("\r\n", "\n")
    fill = lambda m: f"<!-- tablo:{m[1]} -->\n{made[m[1]]}\n<!-- tablo sonu -->"
    text = re.sub(r"<!-- tablo:(\w+) -->\n.*?<!-- tablo sonu -->", fill, text, flags=re.S)
    path.write_text(text, encoding="utf-8", newline="\n")
    return text


# ------------------------------------------------------------------ grafikler

def svg(name, title, width, height, parts):
    (DOCS / "Ekranlar" / name).write_text(
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {width} {height}" font-family="Segoe UI,Arial,sans-serif" font-size="12.5">'
        f'<title>{title}</title><rect width="{width}" height="{height}" fill="#fff"/>{"".join(parts)}</svg>\n', encoding="utf-8", newline="\n")


def text(x, y, value, anchor="start", color=INK, weight=400):
    return f'<text x="{x:.1f}" y="{y:.1f}" text-anchor="{anchor}" fill="{color}" font-weight="{weight}">{value}</text>'


def dot(x, y, color, radius=5):
    return f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{radius}" fill="{color}" stroke="#fff" stroke-width="2"/>'


def draw_accuracy(data):
    """Dört talep sınıfında on yöntemin MASE değeri; XGBoost ve haftalık referans vurguludur."""
    order, width, left, top, step = ranked(data), 900, 178, 58, 25
    colors = {"xgboost": BLUE, "seasonal_naive": ORANGE}
    values = [data["accuracy"][c][n]["mase"] for c in CLASSES for n in order]
    low, high = int(min(values) * 10) / 10, -(-max(values) * 10 // 1) / 10
    panel, bottom, parts = (width - left - 12) / 4, top + step * len(order), []
    for i, name in enumerate(order):
        parts.append(text(left - 12, top + step * i + 17, LABELS[name], "end", weight=600 if name in colors else 400))
    for p, group in enumerate(CLASSES):
        begin = left + p * panel + 10
        at = lambda v: begin + (v - low) / (high - low) * (panel - 26)
        parts.append(text(begin, 22, capital(group), weight=600) + text(begin, 39, f'{data["products"][group]["count"]} ürün', color=MUTED))
        for tick in range(round(low * 10), round(high * 10) + 1, 2):
            parts.append(f'<path d="M{at(tick / 10):.1f} {top}V{bottom}" stroke="#e6e9ee"/>' + text(at(tick / 10), bottom + 17, tr(tick / 10, 1), "middle", MUTED))
        for i, name in enumerate(order):
            parts.append(dot(at(data["accuracy"][group][name]["mase"]), top + step * i + 13, colors.get(name, GRAY)))
    parts.append(text(left + 10, bottom + 38, "MASE: ortalama mutlak hatanın, yedi gün önceki satışı kullanmanın hatasına oranı. Düşük değer daha iyidir.", color=MUTED))
    svg("deney-yontemler.svg", "Talep sınıfına göre on yöntemin tahmin hatası", width, bottom + 50, parts)


def draw_response(data, name, scenarios):
    """Aynı büyüklükte üç tür hatanın karşılanamayan talebe ve stoğa etkisi; sunumda yalnızca kritik stoksuz satır kullanılır."""
    looks = {"eksik": ("Hep eksik", "#b45309"), "fazla": ("Hep fazla", "#7c3aed"), "rastgele": ("Rastgele", "#0e9f6e")}
    width, parts, x = 900, [], 60
    for label, color in looks.values():
        parts.append(f'<path d="M{x} 14h24" stroke="{color}" stroke-width="2.4"/>' + text(x + 31, 18, label))
        x += 130
    response, box, height, drawn = data["error_response"], 355, 150, 0
    measures = (("Karşılanamayan talep (%)", lambda r: 100 * (1 - r["fill_rate"])), ("Ortanca stok (gün)", lambda r: r["stock_days"]))
    for title, value in measures:
        series = {(s, k): [value(v) for v in response[s]["tümü"][k].values()] for s in scenarios for k in looks}
        limit = max(max(v) for v in series.values()) * 1.08
        tick = next(t for t in (1, 2, 4, 5, 10) if limit / t <= 5)
        for scenario in scenarios:
            left, top = 60 + drawn % 2 * 440, 62 + drawn // 2 * 222
            drawn += 1
            sizes = [float(z) for z in response[scenario]["tümü"]["eksik"]]
            at, up = lambda z: left + z / .5 * box, lambda v: top + height * (1 - v / limit)
            parts.append(text(left, top - 12, f'{title}, {"kritik stok 5 gün" if scenario == "ana" else "kritik stok yok"}', weight=600))
            for v in range(0, int(limit) + 1, tick):
                parts.append(f'<path d="M{left} {up(v):.1f}h{box}" stroke="{"#b9b9b9" if v == 0 else "#ececec"}"/>' + text(left - 8, up(v) + 4, v, "end", MUTED))
            for z in sizes:
                parts.append(text(at(z), top + height + 18, f"%{percent(z, 0)}", "middle", MUTED))
            for kind, (_, color) in looks.items():
                points = list(zip(map(at, sizes), map(up, series[scenario, kind])))
                parts.append(f'<path d="M{"L".join(f"{a:.1f} {b:.1f}" for a, b in points)}" fill="none" stroke="{color}" stroke-width="2" stroke-linejoin="round"/>'
                             + "".join(dot(a, b, color, 4) for a, b in points))
    bottom = 36 + drawn // 2 * 222
    parts.append(text(60, bottom, "Yatay eksen: tahminin ortalama mutlak hatası, günlük ortalama satışın yüzdesi.", color=MUTED))
    svg(name, "Tahmin hatasının türüne göre karşılanamayan talep ve stok", width, bottom + 12, parts)


def verify(text, data, short=False):
    """Paragraflardaki sayıların deney kaydıyla aynı kaldığını denetler; `short` teknik rapordaki özet içindir."""
    accuracy, stock, pairs = data["accuracy"], data["stock"], {g: data["tests"][g]["mase"]["pairs"] for g in ("tümü", "gerçek", "yapay")}
    mase = lambda group, name: tr(accuracy[group][name]["mase"], 3)
    fill = lambda scenario, name: percent(stock[scenario]["tümü"][name]["fill_rate"])
    response, equal, fresh, trial = data["error_response"], data["equal_stock"]["tümü"], data["new_products"], data["xgboost_variants"]
    link, items, tested = data["error_to_stock"]["tümü"], fresh["m5: yeni kalem"], ranked(data)
    gain = [100 * (stock["ana"]["tümü"][n]["fill_rate"] - stock["aralik_yazilmadi"]["tümü"][n]["fill_rate"]) for n in tested]
    fills = [100 * stock["ana"]["tümü"][n]["fill_rate"] for n in tested]
    expected = [
        f'haftalık referanstan %{percent(1 - accuracy["düzenli"]["xgboost"]["mase"] / accuracy["düzenli"]["seasonal_naive"]["mase"], 0)} düşüktür',
        f'MASE değeri {mase("seyrek", "xgboost")}, haftalık referansın değeri {mase("seyrek", "seasonal_naive")}',
        f'+%{percent(accuracy["tümü"]["xgboost"]["bias"])}', f'ortanca yanlılık +%{percent(accuracy["tümü"]["xgboost"]["bias_median"])}',
        f'SARIMA ({mase("tümü", "sarima")}) ve Holt-Winters ({mase("tümü", "holt_winters")})',
        f'ürünlerin yalnızca %{percent(pairs["tümü"]["sarima"]["xgboost_better_share"], 0)}',
        f'ürünlerin %{percent(pairs["yapay"]["seasonal_naive"]["xgboost_better_share"], 0)}',
        f'bu oran %{percent(pairs["gerçek"]["seasonal_naive"]["xgboost_better_share"], 0)}', f'(p = {p_text(pairs["gerçek"]["seasonal_naive"]["p_holm"])})',
        f'test hatası {mase("tümü", "xgboost")}\'den {mase("tümü", "xgboost_reduced")}\'e',
        f'hata {tr(trial["yapay: mevsimsel"]["test"]["tüm özellikler"]["mase"], 3)}\'ten {tr(trial["yapay: mevsimsel"]["test"]["ikisi de yok"]["mase"], 3)}\'e',
        f'({fresh["tümü"]["better"]} üründe iyi, {fresh["tümü"]["worse"]} üründe kötü', f'yer almayan {fresh["tümü"]["count"]} yeni üründe',
        f'hata {tr(fresh["tümü"]["accuracy"]["erp_selection"]["mase"], 3)}\'den {tr(fresh["tümü"]["accuracy"]["proposed_selection"]["mase"], 3)}\'a',
        f'ortalama hata {tr(fresh["tümü"]["accuracy"]["xgboost_reduced"]["mase"], 3)}',
        f'{fresh["m5"]["count"] - items["count"]}\'i ilk deneydeki', f'({items["better"]} iyi, {items["worse"]} kötü',
        f'karşılar (%{fill("ana", "xgboost")})', f'5 günde {percent(-equal["seasonal_naive"]["5"]["difference"])} puan',
        f'aynı stokla {percent(equal["sarima"]["0"]["difference"])} puan', f'fark {percent(equal["sarima"]["5"]["difference"])} puana, 10 günde {percent(equal["sarima"]["10"]["difference"])} puana',
        f'{data["products"]["tümü"]["with_measured_demand"]} ürünün kritik stok yokken {equal["sarima"]["0"]["products"]}\'ini, 5 günlük kritik stokta {equal["sarima"]["5"]["products"]}\'unu',
        f'karşılanamaz (%{percent(response["kritik_0"]["tümü"]["eksik"]["0.3"]["fill_rate"])}', f'yetmez (%{percent(response["ana"]["tümü"]["eksik"]["0.5"]["fill_rate"])})',
        f'{tr(stock["ana"]["tümü"]["perfect"]["stock_days"], 1)} günden {tr(response["ana"]["tümü"]["fazla"]["0.5"]["stock_days"], 1)} güne',
        f'(Spearman {tr(link["bias_stock_days"]["mean_spearman"], 2)}), MASE\'nin ilişkisinden ({tr(link["mase_stock_days"]["mean_spearman"], 2)})',
        f'ancak %{fill("aralik_yazilmadi", "perfect")}\'sını', f'{int(min(gain))}–{round(max(gain))} puan artar', f'en büyük fark {tr(max(fills) - min(fills), 1)} puandır']
    if short:
        expected = [e for e in expected if re.search("düşüktür|MASE değeri|SARIMA \\(|test hatası|yer almayan|karşılar \\(|aynı stokla|fark 0|ancak %|'a$", e)]
    if missing := [e for e in expected if e not in text]:
        raise SystemExit(("Teknik rapor" if short else "İlerleme raporu") + " deney kaydıyla uyuşmuyor:\n- " + "\n- ".join(missing))


def main():
    data = json.loads((AI / "artifacts/Experiment_Results.json").read_text(encoding="utf-8"))
    draw_accuracy(data)
    draw_response(data, "deney-hata-turu.svg", ("ana", "kritik_0"))
    draw_response(data, "deney-hata-sunum.svg", ("kritik_0",))
    made = tables(data)
    verify(refresh(TECHNICAL, made), data, short=True)
    report = refresh(SOURCE, made)
    verify(report, data)
    body, _ = convert(report)
    print_pdf(SOURCE.stem + ".pdf", body, css=STYLE, options=("--allow-file-access-from-files",))


if __name__ == "__main__":
    main()
