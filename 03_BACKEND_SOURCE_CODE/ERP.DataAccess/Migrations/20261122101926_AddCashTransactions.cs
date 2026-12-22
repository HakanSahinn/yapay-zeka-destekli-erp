using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERP.DataAccess.Migrations
{
    public partial class AddCashTransactions : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AccountMovements_TenantId_InvoiceId",
                table: "AccountMovements");

            migrationBuilder.AlterColumn<Guid>(
                name: "InvoiceId",
                table: "AccountMovements",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<Guid>(
                name: "CashTransactionId",
                table: "AccountMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CashTransactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TransactionDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CashTransactions", x => x.Id);
                    table.UniqueConstraint("AK_CashTransactions_TenantId_Id", x => new { x.TenantId, x.Id });
                    table.UniqueConstraint("AK_CashTransactions_TenantId_Id_AccountId", x => new { x.TenantId, x.Id, x.AccountId });
                    table.CheckConstraint("CK_CashTransactions_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_CashTransactions_Status", "[Status] IN (1, 2, 3)");
                    table.CheckConstraint("CK_CashTransactions_Type", "[Type] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_CashTransactions_Accounts_TenantId_AccountId",
                        columns: x => new { x.TenantId, x.AccountId },
                        principalTable: "Accounts",
                        principalColumns: new[] { "TenantId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountMovements_TenantId_CashTransactionId",
                table: "AccountMovements",
                columns: new[] { "TenantId", "CashTransactionId" },
                unique: true,
                filter: "[ReversalOfId] IS NULL AND [CashTransactionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AccountMovements_TenantId_CashTransactionId_AccountId",
                table: "AccountMovements",
                columns: new[] { "TenantId", "CashTransactionId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountMovements_TenantId_InvoiceId",
                table: "AccountMovements",
                columns: new[] { "TenantId", "InvoiceId" },
                unique: true,
                filter: "[ReversalOfId] IS NULL AND [InvoiceId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AccountMovements_Source",
                table: "AccountMovements",
                sql: "([InvoiceId] IS NOT NULL AND [CashTransactionId] IS NULL) OR ([InvoiceId] IS NULL AND [CashTransactionId] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_TenantId_AccountId",
                table: "CashTransactions",
                columns: new[] { "TenantId", "AccountId" });

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_TenantId_IdempotencyKey",
                table: "CashTransactions",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_TenantId_Number",
                table: "CashTransactions",
                columns: new[] { "TenantId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CashTransactions_TenantId_TransactionDate",
                table: "CashTransactions",
                columns: new[] { "TenantId", "TransactionDate" });

            migrationBuilder.AddForeignKey(
                name: "FK_AccountMovements_CashTransactions_TenantId_CashTransactionId_AccountId",
                table: "AccountMovements",
                columns: new[] { "TenantId", "CashTransactionId", "AccountId" },
                principalTable: "CashTransactions",
                principalColumns: new[] { "TenantId", "Id", "AccountId" },
                onDelete: ReferentialAction.Restrict);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [CashTransactions]) OR EXISTS (SELECT 1 FROM [AccountMovements] WHERE [CashTransactionId] IS NOT NULL) THROW 51000, 'Cash records exist; automatic downgrade would lose financial history.', 1;");
            migrationBuilder.DropForeignKey(
                name: "FK_AccountMovements_CashTransactions_TenantId_CashTransactionId_AccountId",
                table: "AccountMovements");

            migrationBuilder.DropTable(
                name: "CashTransactions");

            migrationBuilder.DropIndex(
                name: "IX_AccountMovements_TenantId_CashTransactionId",
                table: "AccountMovements");

            migrationBuilder.DropIndex(
                name: "IX_AccountMovements_TenantId_CashTransactionId_AccountId",
                table: "AccountMovements");

            migrationBuilder.DropIndex(
                name: "IX_AccountMovements_TenantId_InvoiceId",
                table: "AccountMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AccountMovements_Source",
                table: "AccountMovements");

            migrationBuilder.DropColumn(
                name: "CashTransactionId",
                table: "AccountMovements");

            migrationBuilder.AlterColumn<Guid>(
                name: "InvoiceId",
                table: "AccountMovements",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AccountMovements_TenantId_InvoiceId",
                table: "AccountMovements",
                columns: new[] { "TenantId", "InvoiceId" },
                unique: true,
                filter: "[ReversalOfId] IS NULL");
        }
    }
}
