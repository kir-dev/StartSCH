using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StartSch.Data.Migrations.Postgres
{
    /// <inheritdoc />
    public partial class AddCinemaCity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Discriminator",
                table: "Interests",
                type: "character varying(55)",
                maxLength: 55,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(34)",
                oldMaxLength: 34);

            migrationBuilder.AlterColumn<string>(
                name: "Discriminator",
                table: "Events",
                type: "character varying(21)",
                maxLength: 21,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(13)",
                oldMaxLength: 13);

            migrationBuilder.AddColumn<string>(
                name: "FilmId",
                table: "Events",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ScreeningTimeFetched",
                table: "Events",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TicketsAvailable",
                table: "Events",
                type: "boolean",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Discriminator",
                table: "BackgroundTasks",
                type: "character varying(55)",
                maxLength: 55,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(34)",
                oldMaxLength: 34);

            migrationBuilder.AddColumn<int>(
                name: "CinemaCityFilmId",
                table: "BackgroundTasks",
                type: "integer",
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

            migrationBuilder.AlterColumn<string>(
                name: "Discriminator",
                table: "Interests",
                type: "character varying(34)",
                maxLength: 34,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(55)",
                oldMaxLength: 55);

            migrationBuilder.AlterColumn<string>(
                name: "Discriminator",
                table: "Events",
                type: "character varying(13)",
                maxLength: 13,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(21)",
                oldMaxLength: 21);

            migrationBuilder.AlterColumn<string>(
                name: "Discriminator",
                table: "BackgroundTasks",
                type: "character varying(34)",
                maxLength: 34,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(55)",
                oldMaxLength: 55);
        }
    }
}
