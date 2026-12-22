import unittest
from datetime import date, datetime, timezone

import business_day


class BusinessDayTests(unittest.TestCase):
    def test_day_changes_at_midnight_in_turkey(self):
        self.assertEqual(business_day.today(datetime(2026, 12, 1, 20, 59, tzinfo=timezone.utc)), date(2026, 12, 1))
        self.assertEqual(business_day.today(datetime(2026, 12, 1, 21, 0, tzinfo=timezone.utc)), date(2026, 12, 2))

    def test_day_start_is_an_exact_instant(self):
        self.assertEqual(business_day.start_of(date(2026, 12, 2)), datetime(2026, 12, 1, 21, 0, tzinfo=timezone.utc))


if __name__ == "__main__":
    unittest.main()
