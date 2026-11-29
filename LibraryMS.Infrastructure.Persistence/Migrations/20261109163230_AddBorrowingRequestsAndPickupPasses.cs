using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LibraryMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBorrowingRequestsAndPickupPasses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BorrowRecords_BookId",
                table: "BorrowRecords");

            migrationBuilder.AddColumn<int>(
                name: "BorrowingRequestId",
                table: "BorrowRecords",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProcessedByUserId",
                table: "BorrowRecords",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnedByUserId",
                table: "BorrowRecords",
                type: "character varying(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BorrowingRequests",
                columns: table => new
                {
                    BorrowingRequestId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    BookId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReviewedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PickupExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BorrowingRequests", x => x.BorrowingRequestId);
                    table.ForeignKey(
                        name: "FK_BorrowingRequests_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "BookId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PickupPasses",
                columns: table => new
                {
                    PickupPassId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BorrowingRequestId = table.Column<int>(type: "integer", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EncryptedToken = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PickupPasses", x => x.PickupPassId);
                    table.ForeignKey(
                        name: "FK_PickupPasses_BorrowingRequests_BorrowingRequestId",
                        column: x => x.BorrowingRequestId,
                        principalTable: "BorrowingRequests",
                        principalColumn: "BorrowingRequestId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BorrowRecords_BookId_ReturnDate",
                table: "BorrowRecords",
                columns: new[] { "BookId", "ReturnDate" });

            migrationBuilder.CreateIndex(
                name: "IX_BorrowRecords_BorrowingRequestId",
                table: "BorrowRecords",
                column: "BorrowingRequestId",
                unique: true,
                filter: "\"BorrowingRequestId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BorrowRecords_UserId_ReturnDate",
                table: "BorrowRecords",
                columns: new[] { "UserId", "ReturnDate" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Books_AvailableCopies_NonNegative",
                table: "Books",
                sql: "\"AvailableCopies\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Books_AvailableCopies_WithinTotal",
                table: "Books",
                sql: "\"AvailableCopies\" <= \"TotalCopies\"");

            migrationBuilder.CreateIndex(
                name: "IX_BorrowingRequests_BookId_Status",
                table: "BorrowingRequests",
                columns: new[] { "BookId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BorrowingRequests_UserId_BookId",
                table: "BorrowingRequests",
                columns: new[] { "UserId", "BookId" },
                unique: true,
                filter: "\"Status\" IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_BorrowingRequests_UserId_Status",
                table: "BorrowingRequests",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PickupPasses_BorrowingRequestId",
                table: "PickupPasses",
                column: "BorrowingRequestId",
                unique: true,
                filter: "\"RevokedAt\" IS NULL AND \"UsedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PickupPasses_TokenHash",
                table: "PickupPasses",
                column: "TokenHash",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BorrowRecords_BorrowingRequests_BorrowingRequestId",
                table: "BorrowRecords",
                column: "BorrowingRequestId",
                principalTable: "BorrowingRequests",
                principalColumn: "BorrowingRequestId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BorrowRecords_BorrowingRequests_BorrowingRequestId",
                table: "BorrowRecords");

            migrationBuilder.DropTable(
                name: "PickupPasses");

            migrationBuilder.DropTable(
                name: "BorrowingRequests");

            migrationBuilder.DropIndex(
                name: "IX_BorrowRecords_BookId_ReturnDate",
                table: "BorrowRecords");

            migrationBuilder.DropIndex(
                name: "IX_BorrowRecords_BorrowingRequestId",
                table: "BorrowRecords");

            migrationBuilder.DropIndex(
                name: "IX_BorrowRecords_UserId_ReturnDate",
                table: "BorrowRecords");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Books_AvailableCopies_NonNegative",
                table: "Books");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Books_AvailableCopies_WithinTotal",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "BorrowingRequestId",
                table: "BorrowRecords");

            migrationBuilder.DropColumn(
                name: "ProcessedByUserId",
                table: "BorrowRecords");

            migrationBuilder.DropColumn(
                name: "ReturnedByUserId",
                table: "BorrowRecords");

            migrationBuilder.CreateIndex(
                name: "IX_BorrowRecords_BookId",
                table: "BorrowRecords",
                column: "BookId");
        }
    }
}
