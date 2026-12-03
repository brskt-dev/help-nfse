using HelpNfse.Core;
using HelpNfse.Core.Dados;
using HelpNfse.Tests.Infra;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HelpNfse.Tests;

/// <summary>
/// A migração ClientesEServicos roda em produção sobre dados reais: recorrências antigas (tomador e serviço
/// embutidos) precisam virar clientes e serviços sem alterar o que as próximas notas usariam.
/// </summary>
public class MigracaoClientesServicosTests(PostgresServidor servidor)
{
    [Fact]
    public async Task Recorrencias_existentes_viram_clientes_e_servicos_sem_mudar_os_dados()
    {
        var cs = await servidor.CriarBancoVazioAsync();
        var opts = new DbContextOptionsBuilder<AppDbContext>();
        ConfiguracaoServicos.ConfigurarBanco(opts, cs);
        await using var db = new AppDbContext(opts.Options);
        var migrator = db.GetService<IMigrator>();
        var todas = db.Database.GetMigrations().ToList();
        var inicial = todas.Single(m => m.EndsWith("_Inicial"));
        await migrator.MigrateAsync(inicial);

        // Dados legados: mesmo cliente com duas recorrências (descrições diferentes), outro cliente com ISS retido,
        // uma recorrência com código de tributação diferente e uma nota avulsa de um tomador sem recorrência.
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO recorrencias (identificacao, ativa, campos_variaveis, referencia_servico, criada_em, atualizada_em,
                tomador_documento, tomador_nome, servico_descricao, servico_codigo_tributacao_nacional, servico_codigo_municipio_prestacao,
                servico_tributacao_issqn, servico_iss_retido, servico_informacoes_complementares)
            VALUES
             ('A1', true, 0, 'MesAnterior', now(), now(), '11222333000181', 'Cliente A', 'Monitoramento', '110201', '3501608', 'OperacaoTributavel', false, NULL),
             ('A2', true, 0, 'MesAnterior', now(), now(), '11222333000181', 'Cliente A', 'Monitoramento de incêndio', '110201', '3501608', 'OperacaoTributavel', false, 'Pedido 1'),
             ('B1', true, 0, 'MesAnterior', now(), now(), '12345678000195', 'Cliente B', 'Monitoramento', '110201', '3501608', 'OperacaoTributavel', true, NULL),
             ('C1', false, 0, 'MesAnterior', now(), now(), '52998224725', 'Pessoa C', 'Consultoria', '170101', '3501608', 'OperacaoTributavel', false, NULL);
            INSERT INTO competencias (ano, mes, aberta_em) VALUES (2026, 11, now());
            INSERT INTO notas (competencia_id, recorrencia_id, origem, identificacao, campos_variaveis, campos_revisados, situacao,
                cenario_simulacao, emissao_simulada, criada_em, atualizada_em, mes_referencia, servico_descricao, servico_iss_retido,
                servico_tributacao_issqn, tomador_documento, tomador_nome)
            SELECT c.id, r.id, 'Recorrencia', r.identificacao, 0, 0, 'Pendente', 'Sucesso', false, now(), now(), '2026-10-01',
                   r.servico_descricao, r.servico_iss_retido, 'OperacaoTributavel', r.tomador_documento, r.tomador_nome
            FROM recorrencias r, competencias c;
            INSERT INTO notas (competencia_id, origem, identificacao, campos_variaveis, campos_revisados, situacao, cenario_simulacao,
                emissao_simulada, criada_em, atualizada_em, mes_referencia, servico_descricao, servico_iss_retido, servico_tributacao_issqn,
                tomador_documento, tomador_nome)
            SELECT c.id, 'Avulsa', 'Avulsa D', 0, 0, 'Pendente', 'Sucesso', false, now(), now(), '2026-10-01', 'Avulso', false,
                   'OperacaoTributavel', '23456789000195', 'Tomador D'
            FROM competencias c;
            """);

        await migrator.MigrateAsync(todas.Last());

        var clientes = await db.Clientes.AsNoTracking().OrderBy(c => c.Nome).ToListAsync();
        Assert.Equal(["Cliente A", "Cliente B", "Pessoa C", "Tomador D"], clientes.Select(c => c.Nome));
        Assert.True(clientes.Single(c => c.Nome == "Cliente B").IssRetido);

        var servicos = await db.ServicosCatalogo.AsNoTracking().ToListAsync();
        Assert.Equal(2, servicos.Count);
        Assert.Contains(servicos, s => s.Nome == "Serviço 11.02.01" && s.Descricao == "Monitoramento");
        Assert.Contains(servicos, s => s.Nome == "Serviço 17.01.01");

        var recs = await db.Recorrencias.AsNoTracking().Include(r => r.Cliente).Include(r => r.ServicoCatalogo).ToListAsync();
        Assert.All(recs, r => Assert.NotNull(r.ClienteId));
        Assert.All(recs, r => Assert.NotNull(r.ServicoCatalogoId));
        foreach (var r in recs)
        {
            // A composição a partir do cadastro reproduz exatamente os dados que a recorrência já tinha.
            var antes = (r.Tomador.Nome, r.Servico.Descricao, r.Servico.IssRetido, r.Servico.InformacoesComplementares);
            var copia = new HelpNfse.Core.Dominio.Recorrencia
            {
                DescricaoPersonalizada = r.DescricaoPersonalizada,
                InformacoesComplementaresPersonalizadas = r.InformacoesComplementaresPersonalizadas,
            };
            HelpNfse.Core.Servicos.ComposicaoRecorrencia.Aplicar(copia, r.Cliente!, r.ServicoCatalogo!);
            Assert.Equal(antes, (copia.Tomador.Nome, copia.Servico.Descricao, copia.Servico.IssRetido, copia.Servico.InformacoesComplementares));
        }
        Assert.Equal("Monitoramento de incêndio", recs.Single(r => r.Identificacao == "A2").DescricaoPersonalizada);
        Assert.Null(recs.Single(r => r.Identificacao == "A1").DescricaoPersonalizada);

        var notas = await db.Notas.AsNoTracking().ToListAsync();
        Assert.All(notas, n => Assert.NotNull(n.ClienteId));
        Assert.Equal(4, notas.Count(n => n.ServicoCatalogoId != null));
    }
}
