using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SgdBaldan.Data.Migrations
{
    /// <inheritdoc />
    public partial class CatalogoDescricoesMetodos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "descricao",
                table: "medidas_especificacoes",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "metodo_instrumento",
                table: "medidas_especificacoes",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "descricoes_medida",
                columns: table => new
                {
                    id_descricao = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    nome = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ativo = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_descricoes_medida", x => x.id_descricao);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_descricoes_medida_nome",
                table: "descricoes_medida",
                column: "nome",
                unique: true);

            migrationBuilder.CreateTable(
                name: "metodos_instrumento",
                columns: table => new
                {
                    id_metodo = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    nome = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ativo = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_metodos_instrumento", x => x.id_metodo);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_metodos_instrumento_nome",
                table: "metodos_instrumento",
                column: "nome",
                unique: true);

            migrationBuilder.InsertData(
                table: "descricoes_medida",
                columns: new[] { "nome", "ativo" },
                values: new object[,]
                {
                    { "Altura", true },
                    { "Largura", true },
                    { "Comprimento", true },
                    { "Diâmetro", true },
                    { "Posição", true },
                    { "Outros", true }
                });

            migrationBuilder.InsertData(
                table: "metodos_instrumento",
                columns: new[] { "nome", "ativo" },
                values: new object[,]
                {
                    { "Paquímetro", true },
                    { "Trena", true },
                    { "Tridimensional", true },
                    { "Outros", true }
                });

            // Os laudos antigos guardavam o nome do enum sem acento; passa a valer o nome do Catálogo.
            migrationBuilder.Sql("UPDATE medidas_especificacoes SET descricao = 'Diâmetro' WHERE descricao = 'Diametro';");
            migrationBuilder.Sql("UPDATE medidas_especificacoes SET descricao = 'Posição' WHERE descricao = 'Posicao';");
            migrationBuilder.Sql("UPDATE medidas_especificacoes SET metodo_instrumento = 'Paquímetro' WHERE metodo_instrumento = 'Paquimetro';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE medidas_especificacoes SET descricao = 'Diametro' WHERE descricao = 'Diâmetro';");
            migrationBuilder.Sql("UPDATE medidas_especificacoes SET descricao = 'Posicao' WHERE descricao = 'Posição';");
            migrationBuilder.Sql("UPDATE medidas_especificacoes SET metodo_instrumento = 'Paquimetro' WHERE metodo_instrumento = 'Paquímetro';");

            migrationBuilder.DropTable(name: "descricoes_medida");

            migrationBuilder.DropTable(name: "metodos_instrumento");

            migrationBuilder.AlterColumn<string>(
                name: "descricao",
                table: "medidas_especificacoes",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(30)",
                oldMaxLength: 30,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "metodo_instrumento",
                table: "medidas_especificacoes",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(30)",
                oldMaxLength: 30,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
