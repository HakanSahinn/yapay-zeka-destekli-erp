"""ERP'nin ikmal formülünü gerçekleşen satışa karşı gün gün çalıştıran stok benzetimi."""
import math

import numpy as np

REVIEW_DAYS = 7
MEASURED = (21, 83)     # ilk siparişlerin varışından sonra başlar, tahmin kapsamı veri dışına taşmadan biter


def suggestion(daily_forecast, coverage, critical, stock, incoming):
    """MrpService.Suggest ile aynı kural: talep + kritik stok − mevcut stok − beklenen giriş, adede yukarı yuvarlanır."""
    shortage = max(0., float(np.sum(daily_forecast[:coverage])) + critical - stock - incoming)
    return math.ceil(round(shortage, 9))


def controlled_errors(future, mean, size, rng):
    """Gerçek satışa ortalama mutlak değeri aynı (`size` × günlük ortalama) üç tür hata ekler: hep eksik, hep fazla, rastgele."""
    step = size * mean
    return {"eksik": future - step, "fazla": future + step,
            "rastgele": future + rng.normal(0, step * math.sqrt(math.pi / 2), len(future))}


def simulate(demand, forecasts, lead, coverage, critical, initial):
    """Haftada bir öneri alınıp aynen sipariş edilir; mal `lead` gün sonra gelir, karşılanamayan satış kaybolur.

    `forecasts`, planlama gününden 30 günlük tahmine sözlüktür. `coverage`, ekrana yazılan tedarik süresidir.
    """
    stock, arrivals = float(initial), {}
    lost, ending, ordered = np.zeros(len(demand)), np.zeros(len(demand)), 0
    for day, wanted in enumerate(demand):
        stock += arrivals.pop(day, 0)
        if day in forecasts:
            incoming = sum(q for arrival, q in arrivals.items() if arrival < day + coverage)
            quantity = suggestion(forecasts[day], coverage, critical, stock, incoming)
            if quantity:
                arrivals[day + lead] = arrivals.get(day + lead, 0) + quantity
                ordered += quantity
        lost[day] = max(0., wanted - stock)
        stock = max(0., stock - wanted)
        ending[day] = stock
    window = slice(*MEASURED)
    total, missing = float(np.sum(demand[window])), float(lost[window].sum())
    return {"days": MEASURED[1] - MEASURED[0], "demand": total, "lost": missing,
            "fill_rate": 1 - missing / total if total else None,
            "stockout_days": int((lost[window] > 0).sum()), "average_stock": float(ending[window].mean()), "ordered": ordered}
