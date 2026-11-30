using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EShop.CustomerApi.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOutboxProducer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_producer_occurred_at",
                schema: "customer",
                table: "outbox_messages");

            migrationBuilder.DropColumn(
                name: "producer",
                schema: "customer",
                table: "outbox_messages");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_occurred_at",
                schema: "customer",
                table: "outbox_messages",
                column: "occurred_at",
                filter: "processed_at IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_messages_occurred_at",
                schema: "customer",
                table: "outbox_messages");

            migrationBuilder.AddColumn<string>(
                name: "producer",
                schema: "customer",
                table: "outbox_messages",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_producer_occurred_at",
                schema: "customer",
                table: "outbox_messages",
                columns: new[] { "producer", "occurred_at" },
                filter: "processed_at IS NULL");
        }
    }
}
