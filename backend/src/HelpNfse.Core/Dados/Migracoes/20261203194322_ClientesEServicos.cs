using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace HelpNfse.Core.Dados.Migracoes
{
    /// <inheritdoc />
    public partial class ClientesEServicos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "cliente_id",
                table: "recorrencias",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "descricao_personalizada",
                table: "recorrencias",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "informacoes_complementares_personalizadas",
                table: "recorrencias",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "servico_catalogo_id",
                table: "recorrencias",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "cliente_id",
                table: "notas",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "servico_catalogo_id",
                table: "notas",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "clientes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    documento = table.Column<string>(type: "character varying(14)", maxLength: 14, nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    telefone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    inscricao_municipal = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    iss_retido = table.Column<bool>(type: "boolean", nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    observacoes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    endereco_bairro = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    endereco_cep = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    endereco_codigo_municipio = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    endereco_complemento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    endereco_logradouro = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    endereco_nome_municipio = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    endereco_numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    endereco_uf = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clientes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "servicos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    descricao = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    codigo_tributacao_nacional = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true),
                    codigo_tributacao_municipal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    codigo_nbs = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: true),
                    codigo_municipio_prestacao = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    tributacao_issqn = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    aliquota_iss = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    cst_ibs_cbs = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    classificacao_tributaria_ibs_cbs = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true),
                    indicador_operacao_ibs_cbs = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: true),
                    informacoes_complementares = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_servicos", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_recorrencias_cliente_id",
                table: "recorrencias",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "ix_recorrencias_servico_catalogo_id",
                table: "recorrencias",
                column: "servico_catalogo_id");

            migrationBuilder.CreateIndex(
                name: "ix_notas_cliente_id",
                table: "notas",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "ix_notas_servico_catalogo_id",
                table: "notas",
                column: "servico_catalogo_id");

            migrationBuilder.CreateIndex(
                name: "ix_clientes_documento",
                table: "clientes",
                column: "documento",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_servicos_nome",
                table: "servicos",
                column: "nome",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_notas_clientes_cliente_id",
                table: "notas",
                column: "cliente_id",
                principalTable: "clientes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_notas_servicos_servico_catalogo_id",
                table: "notas",
                column: "servico_catalogo_id",
                principalTable: "servicos",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_recorrencias_clientes_cliente_id",
                table: "recorrencias",
                column: "cliente_id",
                principalTable: "clientes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_recorrencias_servicos_catalogo_servico_catalogo_id",
                table: "recorrencias",
                column: "servico_catalogo_id",
                principalTable: "servicos",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            // ---- Migração de dados (expand): recorrências existentes passam a referenciar clientes e serviços.
            // As colunas copiadas (tomador_*/servico_*) continuam existindo e sincronizadas, para que a versão
            // anterior siga funcionando durante o deploy ou em caso de rollback.
            migrationBuilder.Sql("""
                -- 1. Clientes a partir dos tomadores das recorrências (o cadastro mais recente de cada documento).
                INSERT INTO clientes (documento, nome, email, telefone, inscricao_municipal,
                    endereco_cep, endereco_logradouro, endereco_numero, endereco_complemento, endereco_bairro,
                    endereco_codigo_municipio, endereco_nome_municipio, endereco_uf, iss_retido, ativo, observacoes,
                    criado_em, atualizado_em)
                SELECT DISTINCT ON (r.tomador_documento)
                    r.tomador_documento, r.tomador_nome, r.tomador_email, r.tomador_telefone, r.tomador_inscricao_municipal,
                    r.tomador_endereco_cep, r.tomador_endereco_logradouro, r.tomador_endereco_numero, r.tomador_endereco_complemento,
                    r.tomador_endereco_bairro, r.tomador_endereco_codigo_municipio, r.tomador_endereco_nome_municipio,
                    r.tomador_endereco_uf, r.servico_iss_retido, true, 'Criado automaticamente a partir das recorrências.',
                    now(), now()
                FROM recorrencias r
                WHERE r.tomador_documento <> ''
                ORDER BY r.tomador_documento, r.ativa DESC, r.atualizada_em DESC;

                -- 2. Clientes a partir de tomadores de notas avulsas ainda não cadastrados.
                INSERT INTO clientes (documento, nome, email, telefone, inscricao_municipal,
                    endereco_cep, endereco_logradouro, endereco_numero, endereco_complemento, endereco_bairro,
                    endereco_codigo_municipio, endereco_nome_municipio, endereco_uf, iss_retido, ativo, observacoes,
                    criado_em, atualizado_em)
                SELECT DISTINCT ON (n.tomador_documento)
                    n.tomador_documento, n.tomador_nome, n.tomador_email, n.tomador_telefone, n.tomador_inscricao_municipal,
                    n.tomador_endereco_cep, n.tomador_endereco_logradouro, n.tomador_endereco_numero, n.tomador_endereco_complemento,
                    n.tomador_endereco_bairro, n.tomador_endereco_codigo_municipio, n.tomador_endereco_nome_municipio,
                    n.tomador_endereco_uf, n.servico_iss_retido, true, 'Criado automaticamente a partir de notas avulsas.',
                    now(), now()
                FROM notas n
                WHERE n.origem = 'Avulsa' AND n.tomador_documento <> ''
                  AND NOT EXISTS (SELECT 1 FROM clientes c WHERE c.documento = n.tomador_documento)
                ORDER BY n.tomador_documento, n.atualizada_em DESC;

                -- 3. Serviços: um por combinação de parâmetros fiscais; descrição padrão = a mais frequente.
                WITH grupos AS (
                    SELECT servico_codigo_tributacao_nacional AS ctn, servico_codigo_tributacao_municipal AS ctm,
                           servico_codigo_nbs AS nbs, servico_codigo_municipio_prestacao AS mun,
                           servico_tributacao_issqn AS trib, servico_aliquota_iss AS aliq, servico_cst_ibs_cbs AS cst,
                           servico_classificacao_tributaria_ibs_cbs AS cct, servico_indicador_operacao_ibs_cbs AS ind,
                           mode() WITHIN GROUP (ORDER BY servico_descricao) AS descricao, count(*) AS qtd
                    FROM recorrencias
                    GROUP BY 1, 2, 3, 4, 5, 6, 7, 8, 9
                ), nomeados AS (
                    SELECT g.*, row_number() OVER (PARTITION BY ctn ORDER BY qtd DESC, descricao) AS rn
                    FROM grupos g
                )
                INSERT INTO servicos (nome, descricao, codigo_tributacao_nacional, codigo_tributacao_municipal, codigo_nbs,
                    codigo_municipio_prestacao, tributacao_issqn, aliquota_iss, cst_ibs_cbs, classificacao_tributaria_ibs_cbs,
                    indicador_operacao_ibs_cbs, informacoes_complementares, ativo, criado_em, atualizado_em)
                SELECT 'Serviço ' || CASE WHEN length(ctn) = 6 THEN substr(ctn, 1, 2) || '.' || substr(ctn, 3, 2) || '.' || substr(ctn, 5, 2)
                                          ELSE coalesce(ctn, 'sem código') END
                                  || CASE WHEN rn > 1 THEN ' (' || rn || ')' ELSE '' END,
                       descricao, ctn, ctm, nbs, mun, trib, aliq, cst, cct, ind, NULL, true, now(), now()
                FROM nomeados;

                -- 4. Vínculos das recorrências e personalizações (mantêm exatamente os dados atuais).
                UPDATE recorrencias r SET servico_catalogo_id = s.id
                FROM servicos s
                WHERE s.codigo_tributacao_nacional IS NOT DISTINCT FROM r.servico_codigo_tributacao_nacional
                  AND s.codigo_tributacao_municipal IS NOT DISTINCT FROM r.servico_codigo_tributacao_municipal
                  AND s.codigo_nbs IS NOT DISTINCT FROM r.servico_codigo_nbs
                  AND s.codigo_municipio_prestacao IS NOT DISTINCT FROM r.servico_codigo_municipio_prestacao
                  AND s.tributacao_issqn IS NOT DISTINCT FROM r.servico_tributacao_issqn
                  AND s.aliquota_iss IS NOT DISTINCT FROM r.servico_aliquota_iss
                  AND s.cst_ibs_cbs IS NOT DISTINCT FROM r.servico_cst_ibs_cbs
                  AND s.classificacao_tributaria_ibs_cbs IS NOT DISTINCT FROM r.servico_classificacao_tributaria_ibs_cbs
                  AND s.indicador_operacao_ibs_cbs IS NOT DISTINCT FROM r.servico_indicador_operacao_ibs_cbs;

                UPDATE recorrencias r
                   SET descricao_personalizada = CASE WHEN r.servico_descricao <> s.descricao THEN r.servico_descricao END,
                       informacoes_complementares_personalizadas = r.servico_informacoes_complementares
                FROM servicos s
                WHERE s.id = r.servico_catalogo_id;

                UPDATE recorrencias r SET cliente_id = c.id FROM clientes c WHERE c.documento = r.tomador_documento;

                -- 5. Referências nas notas (somente para histórico; os dados usados continuam na cópia da nota).
                UPDATE notas n SET cliente_id = c.id FROM clientes c WHERE c.documento = n.tomador_documento;
                UPDATE notas n SET servico_catalogo_id = r.servico_catalogo_id FROM recorrencias r WHERE r.id = n.recorrencia_id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_notas_clientes_cliente_id",
                table: "notas");

            migrationBuilder.DropForeignKey(
                name: "fk_notas_servicos_servico_catalogo_id",
                table: "notas");

            migrationBuilder.DropForeignKey(
                name: "fk_recorrencias_clientes_cliente_id",
                table: "recorrencias");

            migrationBuilder.DropForeignKey(
                name: "fk_recorrencias_servicos_catalogo_servico_catalogo_id",
                table: "recorrencias");

            migrationBuilder.DropTable(
                name: "clientes");

            migrationBuilder.DropTable(
                name: "servicos");

            migrationBuilder.DropIndex(
                name: "ix_recorrencias_cliente_id",
                table: "recorrencias");

            migrationBuilder.DropIndex(
                name: "ix_recorrencias_servico_catalogo_id",
                table: "recorrencias");

            migrationBuilder.DropIndex(
                name: "ix_notas_cliente_id",
                table: "notas");

            migrationBuilder.DropIndex(
                name: "ix_notas_servico_catalogo_id",
                table: "notas");

            migrationBuilder.DropColumn(
                name: "cliente_id",
                table: "recorrencias");

            migrationBuilder.DropColumn(
                name: "descricao_personalizada",
                table: "recorrencias");

            migrationBuilder.DropColumn(
                name: "informacoes_complementares_personalizadas",
                table: "recorrencias");

            migrationBuilder.DropColumn(
                name: "servico_catalogo_id",
                table: "recorrencias");

            migrationBuilder.DropColumn(
                name: "cliente_id",
                table: "notas");

            migrationBuilder.DropColumn(
                name: "servico_catalogo_id",
                table: "notas");
        }
    }
}
