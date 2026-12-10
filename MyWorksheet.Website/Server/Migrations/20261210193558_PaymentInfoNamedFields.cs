using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyWorksheet.Website.Server.Migrations
{
    /// <inheritdoc />
    public partial class PaymentInfoNamedFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccountName",
                table: "PaymentInfo",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BankName",
                table: "PaymentInfo",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Bic",
                table: "PaymentInfo",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Iban",
                table: "PaymentInfo",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TaxNumber",
                table: "PaymentInfo",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VatId",
                table: "PaymentInfo",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccountName",
                table: "PaymentInfo");

            migrationBuilder.DropColumn(
                name: "BankName",
                table: "PaymentInfo");

            migrationBuilder.DropColumn(
                name: "Bic",
                table: "PaymentInfo");

            migrationBuilder.DropColumn(
                name: "Iban",
                table: "PaymentInfo");

            migrationBuilder.DropColumn(
                name: "TaxNumber",
                table: "PaymentInfo");

            migrationBuilder.DropColumn(
                name: "VatId",
                table: "PaymentInfo");
        }
    }
}
