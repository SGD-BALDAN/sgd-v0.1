using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SgdBaldan.Data.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarReplicacaoLaudo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "replicar_para_liberacao",
                table: "medidas_especificacoes",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "replicar_para_preventiva",
                table: "medidas_especificacoes",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "replicar_para_corretiva",
                table: "medidas_especificacoes",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "replicar_para_liberacao",
                table: "checklist",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "replicar_para_preventiva",
                table: "checklist",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "replicar_para_corretiva",
                table: "checklist",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "replicar_para_liberacao",
                table: "medidas_especificacoes");

            migrationBuilder.DropColumn(
                name: "replicar_para_preventiva",
                table: "medidas_especificacoes");

            migrationBuilder.DropColumn(
                name: "replicar_para_corretiva",
                table: "medidas_especificacoes");

            migrationBuilder.DropColumn(
                name: "replicar_para_liberacao",
                table: "checklist");

            migrationBuilder.DropColumn(
                name: "replicar_para_preventiva",
                table: "checklist");

            migrationBuilder.DropColumn(
                name: "replicar_para_corretiva",
                table: "checklist");
        }
    }
}
