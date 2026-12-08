using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelpNfse.Core.Dados.Migracoes
{
    /// <inheritdoc />
    public partial class TotaisTributosEmissor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "percentual_tributos_simples",
                table: "emissor",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "totais_tributos",
                table: "emissor",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "NaoInformado");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "percentual_tributos_simples",
                table: "emissor");

            migrationBuilder.DropColumn(
                name: "totais_tributos",
                table: "emissor");
        }
    }
}
