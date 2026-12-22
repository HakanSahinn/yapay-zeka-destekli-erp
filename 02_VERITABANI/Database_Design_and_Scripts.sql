SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE TABLE [Accounts] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [CurrentBalance] decimal(18,2) NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Accounts] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Accounts_TenantId_Id] UNIQUE ([TenantId], [Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Unit] nvarchar(20) NOT NULL,
        [CriticalStock] decimal(18,4) NOT NULL,
        [CurrentStock] decimal(18,4) NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Products_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [CK_Products_CriticalStock] CHECK ([CriticalStock] >= 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE TABLE [Invoices] (
        [Id] uniqueidentifier NOT NULL,
        [Number] nvarchar(50) NOT NULL,
        [IdempotencyKey] nvarchar(100) NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [Type] int NOT NULL,
        [Status] int NOT NULL,
        [InvoiceDate] datetimeoffset NOT NULL,
        [NetTotal] decimal(18,2) NOT NULL,
        [TaxTotal] decimal(18,2) NOT NULL,
        [GrandTotal] decimal(18,2) NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_Invoices_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [AK_Invoices_TenantId_Id_AccountId] UNIQUE ([TenantId], [Id], [AccountId]),
        CONSTRAINT [CK_Invoices_Status] CHECK ([Status] IN (1, 2, 3)),
        CONSTRAINT [CK_Invoices_Totals] CHECK ([NetTotal] >= 0 AND [TaxTotal] >= 0 AND [GrandTotal] = [NetTotal] + [TaxTotal]),
        CONSTRAINT [CK_Invoices_Type] CHECK ([Type] IN (1, 2)),
        CONSTRAINT [FK_Invoices_Accounts_TenantId_AccountId] FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE TABLE [AccountMovements] (
        [Id] uniqueidentifier NOT NULL,
        [InvoiceId] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [ReversalOfId] uniqueidentifier NULL,
        [Amount] decimal(18,2) NOT NULL,
        [OccurredAt] datetimeoffset NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AccountMovements] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_AccountMovements_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [FK_AccountMovements_AccountMovements_TenantId_ReversalOfId] FOREIGN KEY ([TenantId], [ReversalOfId]) REFERENCES [AccountMovements] ([TenantId], [Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AccountMovements_Accounts_TenantId_AccountId] FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AccountMovements_Invoices_TenantId_InvoiceId_AccountId] FOREIGN KEY ([TenantId], [InvoiceId], [AccountId]) REFERENCES [Invoices] ([TenantId], [Id], [AccountId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE TABLE [InvoiceItems] (
        [Id] uniqueidentifier NOT NULL,
        [InvoiceId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [LineNumber] int NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [UnitPrice] decimal(18,4) NOT NULL,
        [TaxRate] decimal(5,2) NOT NULL,
        [NetAmount] decimal(18,2) NOT NULL,
        [TaxAmount] decimal(18,2) NOT NULL,
        [TotalAmount] decimal(18,2) NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_InvoiceItems] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_InvoiceItems_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [AK_InvoiceItems_TenantId_Id_ProductId] UNIQUE ([TenantId], [Id], [ProductId]),
        CONSTRAINT [CK_InvoiceItems_Values] CHECK ([Quantity] > 0 AND [UnitPrice] >= 0 AND [LineNumber] > 0 AND [TaxRate] BETWEEN 0 AND 100 AND [NetAmount] >= 0 AND [TaxAmount] >= 0 AND [TotalAmount] = [NetAmount] + [TaxAmount]),
        CONSTRAINT [FK_InvoiceItems_Invoices_TenantId_InvoiceId] FOREIGN KEY ([TenantId], [InvoiceId]) REFERENCES [Invoices] ([TenantId], [Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_InvoiceItems_Products_TenantId_ProductId] FOREIGN KEY ([TenantId], [ProductId]) REFERENCES [Products] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE TABLE [StockMovements] (
        [Id] uniqueidentifier NOT NULL,
        [InvoiceItemId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [ReversalOfId] uniqueidentifier NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [OccurredAt] datetimeoffset NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StockMovements] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_StockMovements_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [CK_StockMovements_Quantity] CHECK ([Quantity] <> 0),
        CONSTRAINT [FK_StockMovements_InvoiceItems_TenantId_InvoiceItemId_ProductId] FOREIGN KEY ([TenantId], [InvoiceItemId], [ProductId]) REFERENCES [InvoiceItems] ([TenantId], [Id], [ProductId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StockMovements_Products_TenantId_ProductId] FOREIGN KEY ([TenantId], [ProductId]) REFERENCES [Products] ([TenantId], [Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_StockMovements_StockMovements_TenantId_ReversalOfId] FOREIGN KEY ([TenantId], [ReversalOfId]) REFERENCES [StockMovements] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AccountMovements_TenantId_AccountId_OccurredAt] ON [AccountMovements] ([TenantId], [AccountId], [OccurredAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AccountMovements_TenantId_InvoiceId] ON [AccountMovements] ([TenantId], [InvoiceId]) WHERE [ReversalOfId] IS NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AccountMovements_TenantId_InvoiceId_AccountId] ON [AccountMovements] ([TenantId], [InvoiceId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AccountMovements_TenantId_ReversalOfId] ON [AccountMovements] ([TenantId], [ReversalOfId]) WHERE [ReversalOfId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Accounts_TenantId_Code] ON [Accounts] ([TenantId], [Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_InvoiceItems_TenantId_InvoiceId_LineNumber] ON [InvoiceItems] ([TenantId], [InvoiceId], [LineNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_InvoiceItems_TenantId_ProductId] ON [InvoiceItems] ([TenantId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Invoices_TenantId_AccountId] ON [Invoices] ([TenantId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Invoices_TenantId_IdempotencyKey] ON [Invoices] ([TenantId], [IdempotencyKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Invoices_TenantId_InvoiceDate] ON [Invoices] ([TenantId], [InvoiceDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Invoices_TenantId_Number] ON [Invoices] ([TenantId], [Number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Products_TenantId_Code] ON [Products] ([TenantId], [Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_TenantId_InvoiceItemId] ON [StockMovements] ([TenantId], [InvoiceItemId]) WHERE [ReversalOfId] IS NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StockMovements_TenantId_InvoiceItemId_ProductId] ON [StockMovements] ([TenantId], [InvoiceItemId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_StockMovements_TenantId_ProductId_OccurredAt] ON [StockMovements] ([TenantId], [ProductId], [OccurredAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_TenantId_ReversalOfId] ON [StockMovements] ([TenantId], [ReversalOfId]) WHERE [ReversalOfId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261120112758_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261120112758_InitialCreate', N'8.0.34');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    DROP INDEX [IX_AccountMovements_TenantId_InvoiceId] ON [AccountMovements];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AccountMovements]') AND [c].[name] = N'InvoiceId');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [AccountMovements] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [AccountMovements] ALTER COLUMN [InvoiceId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    ALTER TABLE [AccountMovements] ADD [CashTransactionId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    CREATE TABLE [CashTransactions] (
        [Id] uniqueidentifier NOT NULL,
        [Number] nvarchar(50) NOT NULL,
        [IdempotencyKey] nvarchar(100) NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [Type] int NOT NULL,
        [Status] int NOT NULL,
        [TransactionDate] datetimeoffset NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [Description] nvarchar(500) NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CashTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_CashTransactions_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [AK_CashTransactions_TenantId_Id_AccountId] UNIQUE ([TenantId], [Id], [AccountId]),
        CONSTRAINT [CK_CashTransactions_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_CashTransactions_Status] CHECK ([Status] IN (1, 2, 3)),
        CONSTRAINT [CK_CashTransactions_Type] CHECK ([Type] IN (1, 2)),
        CONSTRAINT [FK_CashTransactions_Accounts_TenantId_AccountId] FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AccountMovements_TenantId_CashTransactionId] ON [AccountMovements] ([TenantId], [CashTransactionId]) WHERE [ReversalOfId] IS NULL AND [CashTransactionId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    CREATE INDEX [IX_AccountMovements_TenantId_CashTransactionId_AccountId] ON [AccountMovements] ([TenantId], [CashTransactionId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AccountMovements_TenantId_InvoiceId] ON [AccountMovements] ([TenantId], [InvoiceId]) WHERE [ReversalOfId] IS NULL AND [InvoiceId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    EXEC(N'ALTER TABLE [AccountMovements] ADD CONSTRAINT [CK_AccountMovements_Source] CHECK (([InvoiceId] IS NOT NULL AND [CashTransactionId] IS NULL) OR ([InvoiceId] IS NULL AND [CashTransactionId] IS NOT NULL))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    CREATE INDEX [IX_CashTransactions_TenantId_AccountId] ON [CashTransactions] ([TenantId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CashTransactions_TenantId_IdempotencyKey] ON [CashTransactions] ([TenantId], [IdempotencyKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CashTransactions_TenantId_Number] ON [CashTransactions] ([TenantId], [Number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    CREATE INDEX [IX_CashTransactions_TenantId_TransactionDate] ON [CashTransactions] ([TenantId], [TransactionDate]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    ALTER TABLE [AccountMovements] ADD CONSTRAINT [FK_AccountMovements_CashTransactions_TenantId_CashTransactionId_AccountId] FOREIGN KEY ([TenantId], [CashTransactionId], [AccountId]) REFERENCES [CashTransactions] ([TenantId], [Id], [AccountId]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122101926_AddCashTransactions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261122101926_AddCashTransactions', N'8.0.34');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    DROP INDEX [IX_StockMovements_TenantId_InvoiceItemId] ON [StockMovements];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[StockMovements]') AND [c].[name] = N'InvoiceItemId');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [StockMovements] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [StockMovements] ALTER COLUMN [InvoiceItemId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_TenantId_InvoiceItemId] ON [StockMovements] ([TenantId], [InvoiceItemId]) WHERE [ReversalOfId] IS NULL AND [InvoiceItemId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    ALTER TABLE [StockMovements] ADD [GoodsReceiptItemId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    ALTER TABLE [Invoices] ADD [GoodsReceiptId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE TABLE [PurchaseOrders] (
        [Id] uniqueidentifier NOT NULL,
        [Number] nvarchar(50) NOT NULL,
        [IdempotencyKey] nvarchar(100) NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [ExpectedAt] datetimeoffset NOT NULL,
        [Status] int NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PurchaseOrders] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_PurchaseOrders_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [AK_PurchaseOrders_TenantId_Id_AccountId] UNIQUE ([TenantId], [Id], [AccountId]),
        CONSTRAINT [CK_PurchaseOrder_Status] CHECK ([Status] IN (1,2,3)),
        CONSTRAINT [FK_PurchaseOrders_Accounts_TenantId_AccountId] FOREIGN KEY ([TenantId], [AccountId]) REFERENCES [Accounts] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE TABLE [GoodsReceipts] (
        [Id] uniqueidentifier NOT NULL,
        [Number] nvarchar(50) NOT NULL,
        [IdempotencyKey] nvarchar(100) NOT NULL,
        [PurchaseOrderId] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [ReceivedAt] datetimeoffset NOT NULL,
        [Status] int NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_GoodsReceipts] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_GoodsReceipts_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [AK_GoodsReceipts_TenantId_Id_AccountId] UNIQUE ([TenantId], [Id], [AccountId]),
        CONSTRAINT [CK_GoodsReceipt_Status] CHECK ([Status] IN (2,3)),
        CONSTRAINT [FK_GoodsReceipts_PurchaseOrders_TenantId_PurchaseOrderId_AccountId] FOREIGN KEY ([TenantId], [PurchaseOrderId], [AccountId]) REFERENCES [PurchaseOrders] ([TenantId], [Id], [AccountId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE TABLE [PurchaseOrderItems] (
        [Id] uniqueidentifier NOT NULL,
        [PurchaseOrderId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [UnitPrice] decimal(18,4) NOT NULL,
        [TaxRate] decimal(5,2) NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PurchaseOrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_PurchaseOrderItems_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [AK_PurchaseOrderItems_TenantId_Id_ProductId] UNIQUE ([TenantId], [Id], [ProductId]),
        CONSTRAINT [CK_PurchaseOrderItem_Values] CHECK ([Quantity]>0 AND [UnitPrice]>=0 AND [TaxRate] BETWEEN 0 AND 100),
        CONSTRAINT [FK_PurchaseOrderItems_Products_TenantId_ProductId] FOREIGN KEY ([TenantId], [ProductId]) REFERENCES [Products] ([TenantId], [Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PurchaseOrderItems_PurchaseOrders_TenantId_PurchaseOrderId] FOREIGN KEY ([TenantId], [PurchaseOrderId]) REFERENCES [PurchaseOrders] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE TABLE [GoodsReceiptItems] (
        [Id] uniqueidentifier NOT NULL,
        [GoodsReceiptId] uniqueidentifier NOT NULL,
        [PurchaseOrderItemId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_GoodsReceiptItems] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_GoodsReceiptItems_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [AK_GoodsReceiptItems_TenantId_Id_ProductId] UNIQUE ([TenantId], [Id], [ProductId]),
        CONSTRAINT [CK_GoodsReceiptItem_Quantity] CHECK ([Quantity]>0),
        CONSTRAINT [FK_GoodsReceiptItems_GoodsReceipts_TenantId_GoodsReceiptId] FOREIGN KEY ([TenantId], [GoodsReceiptId]) REFERENCES [GoodsReceipts] ([TenantId], [Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_GoodsReceiptItems_PurchaseOrderItems_TenantId_PurchaseOrderItemId_ProductId] FOREIGN KEY ([TenantId], [PurchaseOrderItemId], [ProductId]) REFERENCES [PurchaseOrderItems] ([TenantId], [Id], [ProductId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockMovements_TenantId_GoodsReceiptItemId] ON [StockMovements] ([TenantId], [GoodsReceiptItemId]) WHERE [ReversalOfId] IS NULL AND [GoodsReceiptItemId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_StockMovements_TenantId_GoodsReceiptItemId_ProductId] ON [StockMovements] ([TenantId], [GoodsReceiptItemId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    EXEC(N'ALTER TABLE [StockMovements] ADD CONSTRAINT [CK_StockMovement_Source] CHECK (([InvoiceItemId] IS NOT NULL AND [GoodsReceiptItemId] IS NULL) OR ([InvoiceItemId] IS NULL AND [GoodsReceiptItemId] IS NOT NULL))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_Invoices_TenantId_GoodsReceiptId] ON [Invoices] ([TenantId], [GoodsReceiptId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_Invoices_TenantId_GoodsReceiptId_AccountId] ON [Invoices] ([TenantId], [GoodsReceiptId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    EXEC(N'ALTER TABLE [Invoices] ADD CONSTRAINT [CK_Invoice_ReceiptType] CHECK ([GoodsReceiptId] IS NULL OR [Type]=2)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GoodsReceiptItems_TenantId_GoodsReceiptId_PurchaseOrderItemId] ON [GoodsReceiptItems] ([TenantId], [GoodsReceiptId], [PurchaseOrderItemId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_GoodsReceiptItems_TenantId_PurchaseOrderItemId_ProductId] ON [GoodsReceiptItems] ([TenantId], [PurchaseOrderItemId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GoodsReceipts_TenantId_IdempotencyKey] ON [GoodsReceipts] ([TenantId], [IdempotencyKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GoodsReceipts_TenantId_Number] ON [GoodsReceipts] ([TenantId], [Number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_GoodsReceipts_TenantId_PurchaseOrderId_AccountId] ON [GoodsReceipts] ([TenantId], [PurchaseOrderId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrderItems_TenantId_ProductId] ON [PurchaseOrderItems] ([TenantId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PurchaseOrderItems_TenantId_PurchaseOrderId_ProductId] ON [PurchaseOrderItems] ([TenantId], [PurchaseOrderId], [ProductId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrders_TenantId_AccountId] ON [PurchaseOrders] ([TenantId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PurchaseOrders_TenantId_IdempotencyKey] ON [PurchaseOrders] ([TenantId], [IdempotencyKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PurchaseOrders_TenantId_Number] ON [PurchaseOrders] ([TenantId], [Number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrders_TenantId_Status_ExpectedAt] ON [PurchaseOrders] ([TenantId], [Status], [ExpectedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    ALTER TABLE [Invoices] ADD CONSTRAINT [FK_Invoices_GoodsReceipts_TenantId_GoodsReceiptId_AccountId] FOREIGN KEY ([TenantId], [GoodsReceiptId], [AccountId]) REFERENCES [GoodsReceipts] ([TenantId], [Id], [AccountId]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    ALTER TABLE [StockMovements] ADD CONSTRAINT [FK_StockMovements_GoodsReceiptItems_TenantId_GoodsReceiptItemId_ProductId] FOREIGN KEY ([TenantId], [GoodsReceiptItemId], [ProductId]) REFERENCES [GoodsReceiptItems] ([TenantId], [Id], [ProductId]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122114124_AddProcurement'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261122114124_AddProcurement', N'8.0.34');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE TABLE [AuditEvents] (
        [Id] uniqueidentifier NOT NULL,
        [EntityType] nvarchar(80) NOT NULL,
        [EntityId] uniqueidentifier NOT NULL,
        [Action] nvarchar(20) NOT NULL,
        [ChangesJson] nvarchar(max) NOT NULL,
        [Reason] nvarchar(500) NULL,
        [TraceId] nvarchar(32) NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AuditEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_AuditEvents_TenantId_Id] UNIQUE ([TenantId], [Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE TABLE [FinancialControls] (
        [Id] uniqueidentifier NOT NULL,
        [ClosedThrough] date NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_FinancialControls] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_FinancialControls_TenantId_Id] UNIQUE ([TenantId], [Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE TABLE [InvoiceTerms] (
        [Id] uniqueidentifier NOT NULL,
        [InvoiceId] uniqueidentifier NOT NULL,
        [DueDate] date NOT NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_InvoiceTerms] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_InvoiceTerms_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [FK_InvoiceTerms_Invoices_TenantId_InvoiceId] FOREIGN KEY ([TenantId], [InvoiceId]) REFERENCES [Invoices] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE TABLE [PaymentAllocations] (
        [Id] uniqueidentifier NOT NULL,
        [IdempotencyKey] nvarchar(100) NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [InvoiceId] uniqueidentifier NOT NULL,
        [CashTransactionId] uniqueidentifier NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [IsReversed] bit NOT NULL,
        [ReversedAt] datetimeoffset NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PaymentAllocations] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_PaymentAllocations_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [CK_Allocation_Values] CHECK ([Amount]>0 AND (([IsReversed]=0 AND [ReversedAt] IS NULL) OR ([IsReversed]=1 AND [ReversedAt] IS NOT NULL))),
        CONSTRAINT [FK_PaymentAllocations_CashTransactions_TenantId_CashTransactionId_AccountId] FOREIGN KEY ([TenantId], [CashTransactionId], [AccountId]) REFERENCES [CashTransactions] ([TenantId], [Id], [AccountId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PaymentAllocations_Invoices_TenantId_InvoiceId_AccountId] FOREIGN KEY ([TenantId], [InvoiceId], [AccountId]) REFERENCES [Invoices] ([TenantId], [Id], [AccountId]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE INDEX [IX_AuditEvents_TenantId_CreatedAt] ON [AuditEvents] ([TenantId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE INDEX [IX_AuditEvents_TenantId_EntityType_EntityId_CreatedAt] ON [AuditEvents] ([TenantId], [EntityType], [EntityId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FinancialControls_TenantId] ON [FinancialControls] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE UNIQUE INDEX [IX_InvoiceTerms_TenantId_InvoiceId] ON [InvoiceTerms] ([TenantId], [InvoiceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE INDEX [IX_PaymentAllocations_TenantId_CashTransactionId_AccountId] ON [PaymentAllocations] ([TenantId], [CashTransactionId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE INDEX [IX_PaymentAllocations_TenantId_CashTransactionId_IsReversed] ON [PaymentAllocations] ([TenantId], [CashTransactionId], [IsReversed]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PaymentAllocations_TenantId_IdempotencyKey] ON [PaymentAllocations] ([TenantId], [IdempotencyKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE INDEX [IX_PaymentAllocations_TenantId_InvoiceId_AccountId] ON [PaymentAllocations] ([TenantId], [InvoiceId], [AccountId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    CREATE INDEX [IX_PaymentAllocations_TenantId_InvoiceId_IsReversed] ON [PaymentAllocations] ([TenantId], [InvoiceId], [IsReversed]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261122115025_AddFinancialControls'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261122115025_AddFinancialControls', N'8.0.34');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    ALTER TABLE [Accounts] ADD [Address] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    ALTER TABLE [Accounts] ADD [Email] nvarchar(254) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    ALTER TABLE [Accounts] ADD [Phone] nvarchar(30) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    ALTER TABLE [Accounts] ADD [TaxNumber] nvarchar(11) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    ALTER TABLE [Accounts] ADD [Type] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    CREATE TABLE [StockAlerts] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [StockAtAlert] decimal(18,4) NOT NULL,
        [CriticalStock] decimal(18,4) NOT NULL,
        [ResolvedAt] datetimeoffset NULL,
        [TenantId] uniqueidentifier NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NULL,
        [CreatedBy] uniqueidentifier NULL,
        [IsDeleted] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StockAlerts] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_StockAlerts_TenantId_Id] UNIQUE ([TenantId], [Id]),
        CONSTRAINT [FK_StockAlerts_Products_TenantId_ProductId] FOREIGN KEY ([TenantId], [ProductId]) REFERENCES [Products] ([TenantId], [Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    EXEC(N'ALTER TABLE [Accounts] ADD CONSTRAINT [CK_Accounts_Type] CHECK ([Type] IS NULL OR [Type] IN (1, 2, 3))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    CREATE INDEX [IX_StockAlerts_TenantId_CreatedAt] ON [StockAlerts] ([TenantId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_StockAlerts_TenantId_ProductId] ON [StockAlerts] ([TenantId], [ProductId]) WHERE [ResolvedAt] IS NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    INSERT INTO [StockAlerts] ([Id], [TenantId], [ProductId], [StockAtAlert], [CriticalStock], [CreatedAt], [IsDeleted])
    SELECT NEWID(), [TenantId], [Id], [CurrentStock], [CriticalStock], SYSUTCDATETIME(), 0
    FROM [Products]
    WHERE [IsDeleted] = 0 AND [CriticalStock] > 0 AND [CurrentStock] <= [CriticalStock];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222180128_AddAccountDetailsAndStockAlerts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222180128_AddAccountDetailsAndStockAlerts', N'8.0.34');
END;
GO

COMMIT;
GO

