"""Demo firmasının kuralları: üretilen kayıtlar, uygulamanın kendi iş kurallarıyla çelişmemelidir."""
from collections import Counter, defaultdict
from datetime import date, timedelta
from decimal import Decimal
import unittest
from uuid import UUID

import business_day
from demo_company import build_company

TENANT = UUID("11111111-2222-3333-4444-555555555555")
AS_OF = date(2026, 12, 22)
SALE, PURCHASE = 1, 2
DRAFT, POSTED, CANCELLED = 1, 2, 3


class DemoCompanyTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.company = build_company(TENANT, AS_OF)
        cls.rows = cls.company.rows
        cls.by_id = {table: {row["Id"]: row for row in rows} for table, rows in cls.rows.items()}

    def stock_path(self):
        moves = defaultdict(list)
        for row in self.rows["StockMovements"]:
            moves[row["ProductId"]].append(row)
        for product, items in moves.items():
            total, path = Decimal(0), []
            for row in sorted(items, key=lambda x: x["OccurredAt"]):
                total += row["Quantity"]
                path.append(total)
            yield self.by_id["Products"][product], path

    def test_stock_never_goes_negative(self):
        paths = list(self.stock_path())
        self.assertEqual(len(paths), len(self.rows["Products"]))
        for product, path in paths:
            self.assertGreaterEqual(min(path), 0, product["Code"])

    def test_two_products_end_critical_and_have_the_only_open_alerts(self):
        critical = {p["Id"] for p, path in self.stock_path() if path[-1] <= p["CriticalStock"]}
        opened = {a["ProductId"] for a in self.rows["StockAlerts"] if a["ResolvedAt"] is None}
        self.assertEqual({self.by_id["Products"][x]["Code"] for x in critical}, {"KGT-A4-80", "TNR-2600"})
        self.assertEqual(opened, critical)
        self.assertTrue(any(a["ResolvedAt"] for a in self.rows["StockAlerts"]))

    def test_sales_cover_two_years_up_to_yesterday(self):
        days = {business_day.day_of(x["InvoiceDate"]) for x in self.rows["Invoices"]
                if x["Type"] == SALE and x["Status"] == POSTED}
        self.assertEqual(max(days), AS_OF - timedelta(days=1))
        self.assertGreaterEqual((max(days) - min(days)).days, 725)

    def test_customers_buy_and_suppliers_sell(self):
        kinds = {a["Id"]: a["Type"] for a in self.rows["Accounts"]}
        for invoice in self.rows["Invoices"]:
            self.assertEqual(kinds[invoice["AccountId"]], 1 if invoice["Type"] == SALE else 2)
        self.assertGreaterEqual(Counter(kinds.values())[1], 6)
        self.assertGreaterEqual(Counter(kinds.values())[2], 4)

    def test_invoice_totals_match_their_lines(self):
        lines = defaultdict(list)
        for line in self.rows["InvoiceItems"]:
            lines[line["InvoiceId"]].append(line)
        for invoice in self.rows["Invoices"]:
            own = lines[invoice["Id"]]
            self.assertTrue(own)
            self.assertEqual(invoice["NetTotal"], sum(x["NetAmount"] for x in own))
            self.assertEqual(invoice["GrandTotal"], sum(x["TotalAmount"] for x in own))

    def test_receipts_stay_within_their_orders(self):
        received = Counter()
        for line in self.rows["GoodsReceiptItems"]:
            received[line["PurchaseOrderItemId"]] += line["Quantity"]
        for line_id, quantity in received.items():
            self.assertLessEqual(quantity, self.by_id["PurchaseOrderItems"][line_id]["Quantity"])
        for receipt in self.rows["GoodsReceipts"]:
            order = self.by_id["PurchaseOrders"][receipt["PurchaseOrderId"]]
            self.assertEqual((order["Status"], order["AccountId"]), (POSTED, receipt["AccountId"]))

    def test_there_is_a_late_order_a_partial_receipt_and_a_draft(self):
        ordered, received = Counter(), Counter()
        for line in self.rows["PurchaseOrderItems"]:
            ordered[line["PurchaseOrderId"]] += line["Quantity"]
        for line in self.rows["GoodsReceiptItems"]:
            received[self.by_id["GoodsReceipts"][line["GoodsReceiptId"]]["PurchaseOrderId"]] += line["Quantity"]
        still_open = [o for o in self.rows["PurchaseOrders"] if o["Status"] == POSTED and received[o["Id"]] < ordered[o["Id"]]]
        late = [o for o in still_open if business_day.day_of(o["ExpectedAt"]) < AS_OF]
        self.assertEqual(len(late), 1)
        self.assertTrue(any(received[o["Id"]] > 0 for o in still_open))
        self.assertEqual(sum(o["Status"] == DRAFT for o in self.rows["PurchaseOrders"]), 1)
        self.assertEqual(sum(i["Status"] == DRAFT for i in self.rows["Invoices"]), 1)

    def test_payments_never_exceed_their_documents(self):
        paid, used = Counter(), Counter()
        for row in self.rows["PaymentAllocations"]:
            invoice = self.by_id["Invoices"][row["InvoiceId"]]
            cash = self.by_id["CashTransactions"][row["CashTransactionId"]]
            self.assertEqual({invoice["AccountId"], cash["AccountId"]}, {row["AccountId"]})
            self.assertEqual(invoice["Type"], cash["Type"])
            paid[invoice["Id"]] += row["Amount"]
            used[cash["Id"]] += row["Amount"]
        for invoice, amount in paid.items():
            self.assertLessEqual(amount, self.by_id["Invoices"][invoice]["GrandTotal"])
        for cash, amount in used.items():
            self.assertLessEqual(amount, self.by_id["CashTransactions"][cash]["Amount"])
        due = {t["InvoiceId"]: t["DueDate"] for t in self.rows["InvoiceTerms"]}
        overdue = [i for i in self.rows["Invoices"] if i["Status"] == POSTED and due[i["Id"]] < AS_OF and paid[i["Id"]] < i["GrandTotal"]]
        self.assertTrue(overdue)
        self.assertTrue(all(i["Type"] == SALE for i in overdue))

    def test_drafts_leave_no_movement_and_cancelled_document_nets_to_zero(self):
        invoice_moves = defaultdict(Decimal)
        for row in self.rows["AccountMovements"]:
            if row["InvoiceId"]:
                invoice_moves[row["InvoiceId"]] += row["Amount"]
        for invoice in self.rows["Invoices"]:
            sign = 1 if invoice["Type"] == SALE else -1
            expected = invoice["GrandTotal"] * sign if invoice["Status"] == POSTED else 0
            self.assertEqual(invoice_moves.get(invoice["Id"], 0), expected)
        self.assertEqual(sum(i["Status"] == CANCELLED for i in self.rows["Invoices"]), 1)

    def test_no_operation_is_dated_after_today_and_numbers_are_unique(self):
        for table, field in (("StockMovements", "OccurredAt"), ("AccountMovements", "OccurredAt"), ("Invoices", "InvoiceDate"),
                             ("CashTransactions", "TransactionDate"), ("GoodsReceipts", "ReceivedAt")):
            self.assertLessEqual(max(business_day.day_of(x[field]) for x in self.rows[table]), AS_OF, table)
        for table in ("Invoices", "CashTransactions", "PurchaseOrders", "GoodsReceipts"):
            numbers = [x["Number"] for x in self.rows[table]]
            self.assertEqual(len(numbers), len(set(numbers)))

    def test_same_day_gives_the_same_company(self):
        self.assertEqual(build_company(TENANT, AS_OF).rows, self.rows)


if __name__ == "__main__":
    unittest.main()
