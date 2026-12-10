using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SgdBaldan.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarReservaEdicaoLaudo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "edicao_expira_em",
                table: "laudos",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "id_editor_atual",
                table: "laudos",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "versao",
                table: "laudos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_laudos_id_editor_atual",
                table: "laudos",
                column: "id_editor_atual");

            migrationBuilder.AddForeignKey(
                name: "FK_laudos_usuarios_id_editor_atual",
                table: "laudos",
                column: "id_editor_atual",
                principalTable: "usuarios",
                principalColumn: "id_usuario",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_laudos_usuarios_id_editor_atual",
                table: "laudos");

            migrationBuilder.DropIndex(
                name: "IX_laudos_id_editor_atual",
                table: "laudos");

            migrationBuilder.DropColumn(
                name: "edicao_expira_em",
                table: "laudos");

            migrationBuilder.DropColumn(
                name: "id_editor_atual",
                table: "laudos");

            migrationBuilder.DropColumn(
                name: "versao",
                table: "laudos");
        }
    }
}
