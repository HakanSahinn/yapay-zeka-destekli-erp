-- Tabloları ve ilişkileri göstermek için küçük, kurgusal bir firma.
-- Akış: satın alma siparişi > mal kabul > alış faturası, satış faturası > tahsilat > eşleme.
-- Uygulamanın iki yıllık demo verisi ayrıdır: 04_AI_MODULE/demo_company.py
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Firma uniqueidentifier = '0f0e0d0c-0b0a-4908-8706-050403020100';
IF EXISTS (SELECT 1 FROM Products WHERE TenantId = @Firma)
BEGIN
    PRINT N'Örnek firma zaten kurulu.';
    RETURN;
END;

DECLARE @Dun datetimeoffset = DATEADD(day, -1, SYSDATETIMEOFFSET()), @Bugun datetimeoffset = SYSDATETIMEOFFSET();
DECLARE @Kagit uniqueidentifier = NEWID(), @Kalem uniqueidentifier = NEWID(),
        @Tedarikci uniqueidentifier = NEWID(), @Musteri uniqueidentifier = NEWID(),
        @Siparis uniqueidentifier = NEWID(), @SiparisKagit uniqueidentifier = NEWID(), @SiparisKalem uniqueidentifier = NEWID(),
        @Kabul uniqueidentifier = NEWID(), @KabulKagit uniqueidentifier = NEWID(), @KabulKalem uniqueidentifier = NEWID(),
        @Alis uniqueidentifier = NEWID(), @Satis uniqueidentifier = NEWID(), @SatisSatiri uniqueidentifier = NEWID(),
        @Tahsilat uniqueidentifier = NEWID();

BEGIN TRANSACTION;

-- Kartlar. Stok ve bakiye en sonda hareketlerden hesaplanır.
INSERT INTO Products (Id, TenantId, CreatedAt, IsDeleted, Code, Name, Unit, CriticalStock, CurrentStock) VALUES
    (@Kagit, @Firma, @Dun, 0, N'KGT-A4-80', N'A4 fotokopi kâğıdı, 80 g', N'PAKET', 100, 0),
    (@Kalem, @Firma, @Dun, 0, N'KLM-TKN-MV', N'Tükenmez kalem, mavi', N'ADET', 50, 0);
INSERT INTO Accounts (Id, TenantId, CreatedAt, IsDeleted, Code, Name, Type, TaxNumber, Phone, Email, Address, CurrentBalance) VALUES
    (@Tedarikci, @Firma, @Dun, 0, N'TED-001', N'Akdere Kâğıt Sanayi A.Ş.', 2, N'2000000001', N'0214 555 01 01', N'ted001@example.com', N'Gebze, Kocaeli', 0),
    (@Musteri, @Firma, @Dun, 0, N'MUS-001', N'Çınaraltı Eğitim Kurumları', 1, N'1000000001', N'0213 555 01 01', N'mus001@example.com', N'Çankaya, Ankara', 0);

-- Sipariş ve mal kabul: stok, mal kabul ile artar.
INSERT INTO PurchaseOrders (Id, TenantId, CreatedAt, IsDeleted, Number, IdempotencyKey, AccountId, ExpectedAt, Status) VALUES
    (@Siparis, @Firma, @Dun, 0, N'SP-0001', N'ornek-SP-0001', @Tedarikci, @Bugun, 2);
INSERT INTO PurchaseOrderItems (Id, TenantId, CreatedAt, IsDeleted, PurchaseOrderId, ProductId, Quantity, UnitPrice, TaxRate) VALUES
    (@SiparisKagit, @Firma, @Dun, 0, @Siparis, @Kagit, 120, 104, 20),
    (@SiparisKalem, @Firma, @Dun, 0, @Siparis, @Kalem, 500, 5, 20);
INSERT INTO GoodsReceipts (Id, TenantId, CreatedAt, IsDeleted, Number, IdempotencyKey, PurchaseOrderId, AccountId, ReceivedAt, Status) VALUES
    (@Kabul, @Firma, @Dun, 0, N'MK-0001', N'ornek-MK-0001', @Siparis, @Tedarikci, @Dun, 2);
INSERT INTO GoodsReceiptItems (Id, TenantId, CreatedAt, IsDeleted, GoodsReceiptId, PurchaseOrderItemId, ProductId, Quantity) VALUES
    (@KabulKagit, @Firma, @Dun, 0, @Kabul, @SiparisKagit, @Kagit, 120),
    (@KabulKalem, @Firma, @Dun, 0, @Kabul, @SiparisKalem, @Kalem, 500);
INSERT INTO StockMovements (Id, TenantId, CreatedAt, IsDeleted, GoodsReceiptItemId, ProductId, Quantity, OccurredAt) VALUES
    (NEWID(), @Firma, @Dun, 0, @KabulKagit, @Kagit, 120, @Dun),
    (NEWID(), @Firma, @Dun, 0, @KabulKalem, @Kalem, 500, @Dun);

-- Alış faturası mal kabule bağlıdır; stok hareketi üretmez, tedarikçiye borç yazar.
INSERT INTO Invoices (Id, TenantId, CreatedAt, IsDeleted, Number, IdempotencyKey, GoodsReceiptId, AccountId, Type, Status, InvoiceDate, NetTotal, TaxTotal, GrandTotal) VALUES
    (@Alis, @Firma, @Dun, 0, N'AF-0001', N'ornek-AF-0001', @Kabul, @Tedarikci, 2, 2, @Dun, 14980, 2996, 17976);
INSERT INTO InvoiceItems (Id, TenantId, CreatedAt, IsDeleted, InvoiceId, ProductId, LineNumber, Quantity, UnitPrice, TaxRate, NetAmount, TaxAmount, TotalAmount) VALUES
    (NEWID(), @Firma, @Dun, 0, @Alis, @Kagit, 1, 120, 104, 20, 12480, 2496, 14976),
    (NEWID(), @Firma, @Dun, 0, @Alis, @Kalem, 2, 500, 5, 20, 2500, 500, 3000);
INSERT INTO AccountMovements (Id, TenantId, CreatedAt, IsDeleted, InvoiceId, AccountId, Amount, OccurredAt) VALUES
    (NEWID(), @Firma, @Dun, 0, @Alis, @Tedarikci, -17976, @Dun);

-- Satış stoku azaltır ve kâğıdı kritik seviyeye indirir; müşteri borçlanır.
INSERT INTO Invoices (Id, TenantId, CreatedAt, IsDeleted, Number, IdempotencyKey, AccountId, Type, Status, InvoiceDate, NetTotal, TaxTotal, GrandTotal) VALUES
    (@Satis, @Firma, @Bugun, 0, N'SF-0001', N'ornek-SF-0001', @Musteri, 1, 2, @Bugun, 5560, 1112, 6672);
INSERT INTO InvoiceItems (Id, TenantId, CreatedAt, IsDeleted, InvoiceId, ProductId, LineNumber, Quantity, UnitPrice, TaxRate, NetAmount, TaxAmount, TotalAmount) VALUES
    (@SatisSatiri, @Firma, @Bugun, 0, @Satis, @Kagit, 1, 40, 139, 20, 5560, 1112, 6672);
INSERT INTO StockMovements (Id, TenantId, CreatedAt, IsDeleted, InvoiceItemId, ProductId, Quantity, OccurredAt) VALUES
    (NEWID(), @Firma, @Bugun, 0, @SatisSatiri, @Kagit, -40, @Bugun);
INSERT INTO AccountMovements (Id, TenantId, CreatedAt, IsDeleted, InvoiceId, AccountId, Amount, OccurredAt) VALUES
    (NEWID(), @Firma, @Bugun, 0, @Satis, @Musteri, 6672, @Bugun);
INSERT INTO InvoiceTerms (Id, TenantId, CreatedAt, IsDeleted, InvoiceId, DueDate) VALUES
    (NEWID(), @Firma, @Dun, 0, @Alis, DATEADD(day, 45, CAST(@Dun AS date))),
    (NEWID(), @Firma, @Bugun, 0, @Satis, DATEADD(day, 30, CAST(@Bugun AS date)));
INSERT INTO StockAlerts (Id, TenantId, CreatedAt, IsDeleted, ProductId, StockAtAlert, CriticalStock) VALUES
    (NEWID(), @Firma, @Bugun, 0, @Kagit, 80, 100);

-- Kısmi tahsilat ve faturayla eşlemesi.
INSERT INTO CashTransactions (Id, TenantId, CreatedAt, IsDeleted, Number, IdempotencyKey, AccountId, Type, Status, TransactionDate, Amount, Description) VALUES
    (@Tahsilat, @Firma, @Bugun, 0, N'TH-0001', N'ornek-TH-0001', @Musteri, 1, 2, @Bugun, 4000, N'Kısmi tahsilat');
INSERT INTO AccountMovements (Id, TenantId, CreatedAt, IsDeleted, CashTransactionId, AccountId, Amount, OccurredAt) VALUES
    (NEWID(), @Firma, @Bugun, 0, @Tahsilat, @Musteri, -4000, @Bugun);
INSERT INTO PaymentAllocations (Id, TenantId, CreatedAt, IsDeleted, IdempotencyKey, AccountId, InvoiceId, CashTransactionId, Amount, IsReversed) VALUES
    (NEWID(), @Firma, @Bugun, 0, N'ornek-eslesme-1', @Musteri, @Satis, @Tahsilat, 4000, 0);

UPDATE p SET CurrentStock = (SELECT SUM(m.Quantity) FROM StockMovements m WHERE m.TenantId = p.TenantId AND m.ProductId = p.Id)
FROM Products p WHERE p.TenantId = @Firma;
UPDATE a SET CurrentBalance = (SELECT SUM(m.Amount) FROM AccountMovements m WHERE m.TenantId = a.TenantId AND m.AccountId = a.Id)
FROM Accounts a WHERE a.TenantId = @Firma;

COMMIT TRANSACTION;

SELECT Code, Name, Unit, CriticalStock, CurrentStock FROM Products WHERE TenantId = @Firma ORDER BY Code;
SELECT Code, Name, CurrentBalance FROM Accounts WHERE TenantId = @Firma ORDER BY Code;
GO
