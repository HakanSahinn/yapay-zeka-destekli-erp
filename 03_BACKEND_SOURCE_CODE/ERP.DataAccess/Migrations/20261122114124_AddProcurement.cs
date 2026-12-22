using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERP.DataAccess.Migrations
{
    public partial class AddProcurement : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "IX_StockMovements_TenantId_InvoiceItemId", table: "StockMovements");
            migrationBuilder.AlterColumn<Guid>(
                name: "InvoiceItemId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.CreateIndex(name: "IX_StockMovements_TenantId_InvoiceItemId", table: "StockMovements", columns: new[] { "TenantId", "InvoiceItemId" }, unique: true, filter: "[ReversalOfId] IS NULL AND [InvoiceItemId] IS NOT NULL");

            migrationBuilder.AddColumn<Guid>(
                name: "GoodsReceiptItemId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GoodsReceiptId",
                table: "Invoices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PurchaseOrders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExpectedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrders", x => x.Id);
                    table.UniqueConstraint("AK_PurchaseOrders_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_PurchaseOrders_TenantId_Id_AccountId", x => new { x.TenantId, x.Id, x.AccountId });
                    table.CheckConstraint("CK_PurchaseOrder_Status", "[Status] IN (1,2,3)");
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Accounts_TenantId_AccountId",
                        columns: x => new { x.TenantId, x.AccountId },
                        principalTable: "Accounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceipts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceipts", x => x.Id);
                    table.UniqueConstraint("AK_GoodsReceipts_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_GoodsReceipts_TenantId_Id_AccountId", x => new { x.TenantId, x.Id, x.AccountId });
                    table.CheckConstraint("CK_GoodsReceipt_Status", "[Status] IN (2,3)");
                    table.ForeignKey(
                        name: "FK_GoodsReceipts_PurchaseOrders_TenantId_PurchaseOrderId_AccountId",
                        columns: x => new { x.TenantId, x.PurchaseOrderId, x.AccountId },
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "TenantId", "Id", "AccountId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrderItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseOrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderItems", x => x.Id);
                    table.UniqueConstraint("AK_PurchaseOrderItems_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_PurchaseOrderItems_TenantId_Id_ProductId", x => new { x.TenantId, x.Id, x.ProductId });
                    table.CheckConstraint("CK_PurchaseOrderItem_Values", "[Quantity]>0 AND [UnitPrice]>=0 AND [TaxRate] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_PurchaseOrderItems_Products_TenantId_ProductId",
                        columns: x => new { x.TenantId, x.ProductId },
                        principalTable: "Products",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderItems_PurchaseOrders_TenantId_PurchaseOrderId",
                        columns: x => new { x.TenantId, x.PurchaseOrderId },
                        principalTable: "PurchaseOrders",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceiptItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GoodsReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PurchaseOrderItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceiptItems", x => x.Id);
                    table.UniqueConstraint("AK_GoodsReceiptItems_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_GoodsReceiptItems_TenantId_Id_ProductId", x => new { x.TenantId, x.Id, x.ProductId });
                    table.CheckConstraint("CK_GoodsReceiptItem_Quantity", "[Quantity]>0");
                    table.ForeignKey(
                        name: "FK_GoodsReceiptItems_GoodsReceipts_TenantId_GoodsReceiptId",
                        columns: x => new { x.TenantId, x.GoodsReceiptId },
                        principalTable: "GoodsReceipts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReceiptItems_PurchaseOrderItems_TenantId_PurchaseOrderItemId_ProductId",
                        columns: x => new { x.TenantId, x.PurchaseOrderItemId, x.ProductId },
                        principalTable: "PurchaseOrderItems",
                        principalColumns: new[] { "TenantId", "Id", "ProductId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_TenantId_GoodsReceiptItemId",
                table: "StockMovements",
                columns: new[] { "TenantId", "GoodsReceiptItemId" },
                unique: true,
                filter: "[ReversalOfId] IS NULL AND [GoodsReceiptItemId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_TenantId_GoodsReceiptItemId_ProductId",
                table: "StockMovements",
                columns: new[] { "TenantId", "GoodsReceiptItemId", "ProductId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovement_Source",
                table: "StockMovements",
                sql: "([InvoiceItemId] IS NOT NULL AND [GoodsReceiptItemId] IS NULL) OR ([InvoiceItemId] IS NULL AND [GoodsReceiptItemId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId_GoodsReceiptId",
                table: "Invoices",
                columns: new[] { "TenantId", "GoodsReceiptId" });

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TenantId_GoodsReceiptId_AccountId",
                table: "Invoices",
                columns: new[] { "TenantId", "GoodsReceiptId", "AccountId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Invoice_ReceiptType",
                table: "Invoices",
                sql: "[GoodsReceiptId] IS NULL OR [Type]=2");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptItems_TenantId_GoodsReceiptId_PurchaseOrderItemId",
                table: "GoodsReceiptItems",
                columns: new[] { "TenantId", "GoodsReceiptId", "PurchaseOrderItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptItems_TenantId_PurchaseOrderItemId_ProductId",
                table: "GoodsReceiptItems",
                columns: new[] { "TenantId", "PurchaseOrderItemId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_TenantId_IdempotencyKey",
                table: "GoodsReceipts",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_TenantId_Number",
                table: "GoodsReceipts",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_TenantId_PurchaseOrderId_AccountId",
                table: "GoodsReceipts",
                columns: new[] { "TenantId", "PurchaseOrderId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_TenantId_ProductId",
                table: "PurchaseOrderItems",
                columns: new[] { "TenantId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderItems_TenantId_PurchaseOrderId_ProductId",
                table: "PurchaseOrderItems",
                columns: new[] { "TenantId", "PurchaseOrderId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantId_AccountId",
                table: "PurchaseOrders",
                columns: new[] { "TenantId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantId_IdempotencyKey",
                table: "PurchaseOrders",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantId_Number",
                table: "PurchaseOrders",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_TenantId_Status_ExpectedAt",
                table: "PurchaseOrders",
                columns: new[] { "TenantId", "Status", "ExpectedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_Invoices_GoodsReceipts_TenantId_GoodsReceiptId_AccountId",
                table: "Invoices",
                columns: new[] { "TenantId", "GoodsReceiptId", "AccountId" },
                principalTable: "GoodsReceipts",
                principalColumns: new[] { "TenantId", "Id", "AccountId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_GoodsReceiptItems_TenantId_GoodsReceiptItemId_ProductId",
                table: "StockMovements",
                columns: new[] { "TenantId", "GoodsReceiptItemId", "ProductId" },
                principalTable: "GoodsReceiptItems",
                principalColumns: new[] { "TenantId", "Id", "ProductId" },
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM PurchaseOrders) OR EXISTS (SELECT 1 FROM GoodsReceipts) THROW 51001, 'Procurement history prevents downgrade. Restore a verified backup instead.', 1;");
            migrationBuilder.DropForeignKey(
                name: "FK_Invoices_GoodsReceipts_TenantId_GoodsReceiptId_AccountId",
                table: "Invoices");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_GoodsReceiptItems_TenantId_GoodsReceiptItemId_ProductId",
                table: "StockMovements");

            migrationBuilder.DropTable(
                name: "GoodsReceiptItems");

            migrationBuilder.DropTable(
                name: "GoodsReceipts");

            migrationBuilder.DropTable(
                name: "PurchaseOrderItems");

            migrationBuilder.DropTable(
                name: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_TenantId_GoodsReceiptItemId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_TenantId_GoodsReceiptItemId_ProductId",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovement_Source",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TenantId_GoodsReceiptId",
                table: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_Invoices_TenantId_GoodsReceiptId_AccountId",
                table: "Invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Invoice_ReceiptType",
                table: "Invoices");

            migrationBuilder.DropIndex(name: "IX_StockMovements_TenantId_InvoiceItemId", table: "StockMovements");
            migrationBuilder.CreateIndex(name: "IX_StockMovements_TenantId_InvoiceItemId", table: "StockMovements", columns: new[] { "TenantId", "InvoiceItemId" }, unique: true, filter: "[ReversalOfId] IS NULL");
            migrationBuilder.DropColumn(
                name: "GoodsReceiptItemId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "GoodsReceiptId",
                table: "Invoices");

            migrationBuilder.AlterColumn<Guid>(
                name: "InvoiceItemId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);
        }
    }
}
