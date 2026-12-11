using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyWorksheet.Website.Server.Migrations
{
    /// <inheritdoc />
    public partial class EnforceGuidForeignKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_WorksheetGeoFence_Id_Project",
                table: "WorksheetGeoFence",
                column: "Id_Project");

            migrationBuilder.CreateIndex(
                name: "IX_UserActivity_Id_Creator",
                table: "UserActivity",
                column: "Id_Creator");

            migrationBuilder.CreateIndex(
                name: "IX_PromisedFeatureToAppUserMap_Id_Feature",
                table: "PromisedFeatureToAppUserMap",
                column: "Id_Feature");

            migrationBuilder.CreateIndex(
                name: "IX_DashboardPlugin_Id_AppUser",
                table: "DashboardPlugin",
                column: "Id_AppUser");

            migrationBuilder.AddForeignKey(
                name: "FK_DashboardPlugin_AppUser",
                table: "DashboardPlugin",
                column: "Id_AppUser",
                principalTable: "AppUser",
                principalColumn: "AppUser_ID");

            migrationBuilder.AddForeignKey(
                name: "FK_PromisedFeatureToAppUserMap_PromisedFeature",
                table: "PromisedFeatureToAppUserMap",
                column: "Id_Feature",
                principalTable: "PromisedFeature",
                principalColumn: "PromisedFeature_Id");

            migrationBuilder.AddForeignKey(
                name: "FK_UserActivity_AppUser_Creator",
                table: "UserActivity",
                column: "Id_Creator",
                principalTable: "AppUser",
                principalColumn: "AppUser_ID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_WorksheetGeoFence_Project",
                table: "WorksheetGeoFence",
                column: "Id_Project",
                principalTable: "Project",
                principalColumn: "Project_Id");

            // This key already exists, but Postgres never rechecks rows that were imported while its triggers were off.
            // Recreating it verifies every AppUser.Id_Country and fails if one points to a missing region.
            migrationBuilder.DropForeignKey(
                name: "FK_Users_Country",
                table: "AppUser");

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Country",
                table: "AppUser",
                column: "Id_Country",
                principalTable: "PromisedFeatureRegion",
                principalColumn: "PromisedFeatureRegion_Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DashboardPlugin_AppUser",
                table: "DashboardPlugin");

            migrationBuilder.DropForeignKey(
                name: "FK_PromisedFeatureToAppUserMap_PromisedFeature",
                table: "PromisedFeatureToAppUserMap");

            migrationBuilder.DropForeignKey(
                name: "FK_UserActivity_AppUser_Creator",
                table: "UserActivity");

            migrationBuilder.DropForeignKey(
                name: "FK_WorksheetGeoFence_Project",
                table: "WorksheetGeoFence");

            migrationBuilder.DropIndex(
                name: "IX_WorksheetGeoFence_Id_Project",
                table: "WorksheetGeoFence");

            migrationBuilder.DropIndex(
                name: "IX_UserActivity_Id_Creator",
                table: "UserActivity");

            migrationBuilder.DropIndex(
                name: "IX_PromisedFeatureToAppUserMap_Id_Feature",
                table: "PromisedFeatureToAppUserMap");

            migrationBuilder.DropIndex(
                name: "IX_DashboardPlugin_Id_AppUser",
                table: "DashboardPlugin");
        }
    }
}
