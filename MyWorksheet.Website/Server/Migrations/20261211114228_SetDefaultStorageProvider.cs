using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyWorksheet.Website.Server.Migrations
{
    /// <inheritdoc />
    public partial class SetDefaultStorageProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Make the hosted provider the global default, unless this instance already has another global default.
            // Defaults chosen by users are separate (Id_AppUser is set) and take precedence over the global one.
            migrationBuilder.Sql(@"
UPDATE ""StorageProvider""
SET ""IsDefaultProvider"" = TRUE
WHERE ""StorageProvider_Id"" = '00000000-0000-0000-0005-000000000001'
  AND ""Id_AppUser"" IS NULL
  AND NOT EXISTS (
      SELECT 1 FROM ""StorageProvider"" other
      WHERE other.""Id_AppUser"" IS NULL
        AND other.""IsDefaultProvider""
  );
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intentionally empty: the previous value is unknown, resetting it could remove a default that was set by hand.
        }
    }
}
