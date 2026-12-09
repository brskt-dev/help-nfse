using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;
using HelpNfse.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace HelpNfse.Tests;

/// <summary>Limpeza dos dados de teste mantendo o emissor.</summary>
public class ManutencaoTests(PostgresServidor servidor) : TesteComBanco(servidor)
{
    private Task<ResumoDadosDto> ApagarAsync(string? confirmacao = ManutencaoServico.TextoConfirmacao) =>
        A.Com<ManutencaoServico, ResumoDadosDto>(s => s.ApagarDadosAsync(new ApagarDadosDto(confirmacao), "teste", default));

    private Task<ResumoDadosDto> ResumoAsync() => A.Com<ManutencaoServico, ResumoDadosDto>(s => s.ResumoAsync(default));

    [Fact]
    public async Task Apaga_cadastros_meses_e_notas_e_mantem_o_emissor_e_a_numeracao()
    {
        var (compId, _) = await A.PrepararProntasAsync(2);
        await A.SolicitarEmissaoAsync(compId);
        await A.ProcessarDisponiveisAsync();

        long proximoAntes;
        long maiorNumeroAntes;
        await using (var db = A.NovoDb())
        {
            proximoAntes = (await db.Emissores.SingleAsync()).ProximoNumeroDps;
            maiorNumeroAntes = (await db.Notas.MaxAsync(n => n.NumeroDps))!.Value;
        }

        var apagados = await ApagarAsync();

        Assert.Equal(new ResumoDadosDto(2, 2, 2, 1, 2, apagados.Envios), apagados);
        Assert.True(apagados.Envios >= 2);
        Assert.Equal(new ResumoDadosDto(0, 0, 0, 0, 0, 0), await ResumoAsync());
        await using (var db = A.NovoDb())
        {
            Assert.Equal(0, await db.Trabalhos.CountAsync());
            Assert.Equal(0, await db.Lotes.CountAsync());
            Assert.Equal(0, await db.SimuladorRegistros.CountAsync());
            var emissor = await db.Emissores.SingleAsync();
            Assert.Equal("Prestador Teste Ltda", emissor.RazaoSocial);
            Assert.Equal(proximoAntes, emissor.ProximoNumeroDps);
        }

        // Depois da limpeza, o mesmo mês pode ser aberto de novo e a numeração da DPS continua de onde parou.
        await A.CriarRecorrenciaAsync("Cliente Novo");
        var comp = await A.AbrirAsync();
        foreach (var l in comp.Linhas) await A.DefinirValorAsync(l.Id, 50m);
        await A.MarcarProntasAsync(comp.Linhas.Select(l => l.Id).ToArray());
        await A.SolicitarEmissaoAsync(comp.Id!.Value);
        await A.ProcessarDisponiveisAsync();

        var nota = await A.NotaAsync(comp.Linhas.Single().Id);
        Assert.Equal(SituacaoNota.Emitida, nota.Situacao);
        Assert.True(nota.NumeroDps > maiorNumeroAntes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("apagar")]
    [InlineData("SIM")]
    public async Task Sem_a_confirmacao_exata_nada_e_apagado(string? confirmacao)
    {
        await A.CriarEmissorAsync();
        await A.CriarRecorrenciaAsync("Cliente");

        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => ApagarAsync(confirmacao));

        Assert.Equal(400, erro.Status);
        Assert.Equal(1, (await ResumoAsync()).Recorrencias);
    }

    [Fact]
    public async Task Recusa_enquanto_ha_trabalho_na_fila()
    {
        var (compId, _) = await A.PrepararProntasAsync(1);
        await A.SolicitarEmissaoAsync(compId);

        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => ApagarAsync());

        Assert.Equal(409, erro.Status);
        Assert.Equal(1, (await ResumoAsync()).Notas);
    }

    [Fact]
    public async Task Recusa_quando_ha_envio_a_ambiente_com_validade_fiscal()
    {
        var (compId, _) = await A.PrepararProntasAsync(1);
        await A.SolicitarEmissaoAsync(compId);
        await A.ProcessarDisponiveisAsync();
        await using (var db = A.NovoDb())
            await db.Tentativas.ExecuteUpdateAsync(s => s.SetProperty(t => t.Provedor, "OutroAmbiente"));

        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => ApagarAsync());

        Assert.Equal(409, erro.Status);
        Assert.Equal(1, (await ResumoAsync()).Notas);
    }
}
