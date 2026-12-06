using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LibraryMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueActiveBorrowRecordIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_BorrowRecords_UserId_BookId_Active",
                table: "BorrowRecords",
                columns: new[] { "UserId", "BookId" },
                unique: true,
                filter: "\"ReturnDate\" IS NULL AND \"DeletedAt\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BorrowRecords_UserId_BookId_Active",
                table: "BorrowRecords");
        }
    }
}
