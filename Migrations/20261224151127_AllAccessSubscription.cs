using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MagazineServer.Migrations
{
    /// <inheritdoc />
    public partial class AllAccessSubscription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_Magazines_MagazineId",
                table: "OrderItems");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_MagazineId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "MagazineId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "SubscriptionPrice",
                table: "Magazines");

            migrationBuilder.AddColumn<bool>(
                name: "IsSubscription",
                table: "OrderItems",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsSubscription",
                table: "OrderItems");

            migrationBuilder.AddColumn<int>(
                name: "MagazineId",
                table: "OrderItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SubscriptionPrice",
                table: "Magazines",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_MagazineId",
                table: "OrderItems",
                column: "MagazineId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_Magazines_MagazineId",
                table: "OrderItems",
                column: "MagazineId",
                principalTable: "Magazines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
