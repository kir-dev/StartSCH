using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StartSch.Data.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class AddCinemaCity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FilmId",
                table: "Events",
                type: "TEXT",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ScreeningTimeFetched",
                table: "Events",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TicketsAvailable",
                table: "Events",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CinemaCityFilmId",
                table: "BackgroundTasks",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Events_FilmId",
                table: "Events",
                column: "FilmId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BackgroundTasks_CinemaCityFilmId",
                table: "BackgroundTasks",
                column: "CinemaCityFilmId");

            migrationBuilder.AddForeignKey(
                name: "FK_BackgroundTasks_Events_CinemaCityFilmId",
                table: "BackgroundTasks",
                column: "CinemaCityFilmId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BackgroundTasks_Events_CinemaCityFilmId",
                table: "BackgroundTasks");

            migrationBuilder.DropIndex(
                name: "IX_Events_FilmId",
                table: "Events");

            migrationBuilder.DropIndex(
                name: "IX_BackgroundTasks_CinemaCityFilmId",
                table: "BackgroundTasks");

            migrationBuilder.DropColumn(
                name: "FilmId",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "ScreeningTimeFetched",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "TicketsAvailable",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "CinemaCityFilmId",
                table: "BackgroundTasks");
        }
    }
}
