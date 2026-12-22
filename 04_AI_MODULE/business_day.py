"""İş günü kuralı: satışlar ve planlama günü Türkiye saatine göre gruplanır.

Backend'deki karşılığı ERP.Business/BusinessCalendar.cs dosyasıdır; ikisi birlikte değişmelidir.
Aksi halde backend, tahminin son eğitim gününü eski sayıp yanıtı reddeder.
"""
from datetime import date, datetime, time, timezone
from zoneinfo import ZoneInfo

ZONE = ZoneInfo("Europe/Istanbul")
SQL_ZONE = "Turkey Standard Time"


def day_of(moment: datetime) -> date:
    return moment.astimezone(ZONE).date()


def today(now: datetime | None = None) -> date:
    return day_of(now or datetime.now(timezone.utc))


def start_of(day: date) -> datetime:
    """Günün Türkiye saatiyle 00:00 anı."""
    return datetime.combine(day, time.min, tzinfo=ZONE)
