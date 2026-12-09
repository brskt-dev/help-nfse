using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;
using HelpNfse.Core.Validacao;
using HelpNfse.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace HelpNfse.Tests;

/// <summary>Validação antes de marcar como pronta.</summary>
public class ValidacaoTests(PostgresServidor servidor) : TesteComBanco(servidor)
{
    [Fact]
    public async Task Linha_sem_valor_nao_pode_ficar_pronta()
    {
        await A.CriarRecorrenciaAsync("A");
        var comp = await A.AbrirAsync();

        var r = await A.MarcarProntasAsync(comp.Linhas[0].Id);

        Assert.Equal(1, r.Falhas);
        Assert.Contains("Informe o valor deste mês.", r.Itens[0].Erros);
        Assert.Equal(SituacaoNota.Pendente, (await A.NotaAsync(comp.Linhas[0].Id)).Situacao);
    }

    [Fact]
    public async Task Campo_variavel_precisa_ser_revisado_na_competencia()
    {
        await A.CriarRecorrenciaAsync("A", CamposVariaveis.Descricao, "Serviço de {mes_ano}");
        var comp = await A.AbrirAsync();
        var id = comp.Linhas[0].Id;
        await A.DefinirValorAsync(id, 10m);

        var antes = await A.MarcarProntasAsync(id);
        Assert.Contains(antes.Itens[0].Erros, e => e.Contains("Descrição do serviço"));

        var nota = await A.NotaAsync(id);
        await A.Com<NotaServico>(s => s.AtualizarAsync(id,
            new AtualizarNotaDto(nota.Versao, 10m, null, "Serviço de novembro/2026 — revisado", null, null, null, null, null), default));
        var depois = await A.MarcarProntasAsync(id);

        Assert.Equal(1, depois.Sucessos);
        Assert.Equal(SituacaoNota.Pronta, (await A.NotaAsync(id)).Situacao);
    }

    [Fact]
    public async Task Campo_nao_variavel_nao_pode_ser_editado_na_linha_de_recorrencia()
    {
        await A.CriarRecorrenciaAsync("A", CamposVariaveis.Nenhum, "Descrição fixa");
        var comp = await A.AbrirAsync();
        var nota = await A.NotaAsync(comp.Linhas[0].Id);

        await A.Com<NotaServico>(s => s.AtualizarAsync(nota.Id,
            new AtualizarNotaDto(nota.Versao, 10m, null, "Tentativa de alterar", null, null, null, null, null), default));

        Assert.Equal("Descrição fixa", (await A.NotaAsync(nota.Id)).Servico.Descricao);
    }

    [Fact]
    public async Task Lote_misto_marca_apenas_linhas_validas()
    {
        await A.CriarRecorrenciaAsync("Com valor");
        await A.CriarRecorrenciaAsync("Sem valor");
        await A.CriarRecorrenciaAsync("Valor negativo");
        var comp = await A.AbrirAsync();
        var comValor = comp.Linhas.Single(l => l.TomadorNome == "Com valor").Id;
        var semValor = comp.Linhas.Single(l => l.TomadorNome == "Sem valor").Id;
        await A.DefinirValorAsync(comValor, 10m);

        var r = await A.MarcarProntasAsync(comValor, semValor);

        Assert.Equal(1, r.Sucessos);
        Assert.Equal(SituacaoNota.Pronta, (await A.NotaAsync(comValor)).Situacao);
        Assert.Equal(SituacaoNota.Pendente, (await A.NotaAsync(semValor)).Situacao);
        var negativo = comp.Linhas.Single(l => l.TomadorNome == "Valor negativo").Id;
        await Assert.ThrowsAsync<ErroNegocio>(() => A.DefinirValorAsync(negativo, -5m));
    }

    [Fact]
    public async Task Editar_linha_pronta_volta_para_pendente()
    {
        var (_, notas) = await A.PrepararProntasAsync(1);

        await A.DefinirValorAsync(notas[0], 999m);

        Assert.Equal(SituacaoNota.Pendente, (await A.NotaAsync(notas[0])).Situacao);
    }

    [Fact]
    public async Task Tomador_com_documento_invalido_nao_fica_pronto()
    {
        await A.CriarEmissorAsync();
        await A.CriarRecorrenciaAsync("A");
        var comp = await A.AbrirAsync();
        await using (var db = A.NovoDb())
        {
            // Simula dado legado inválido na cópia da linha.
            await db.Database.ExecuteSqlAsync($"UPDATE notas SET tomador_documento = '11111111111111'");
        }
        await A.DefinirValorAsync(comp.Linhas[0].Id, 10m);

        var r = await A.MarcarProntasAsync(comp.Linhas[0].Id);
        Assert.Contains("CPF/CNPJ do tomador inválido.", r.Itens[0].Erros);
    }

    [Fact]
    public async Task Copiar_valor_anterior_e_explicito_e_nao_sobrescreve_sem_pedido()
    {
        await A.CriarRecorrenciaAsync("A");
        var out_ = await A.AbrirAsync(2026, 10);
        await A.DefinirValorAsync(out_.Linhas[0].Id, 700m);
        var nov = await A.AbrirAsync(2026, 11);
        var id = nov.Linhas[0].Id;
        await A.DefinirValorAsync(id, 50m);

        var semSobrescrever = await A.Com<NotaServico, ResultadoLoteDto>(s =>
            s.CopiarValorAnteriorAsync(new CopiarValorAnteriorDto([id], false), default));
        Assert.Equal(1, semSobrescrever.Falhas);
        Assert.Equal(50m, (await A.NotaAsync(id)).Valor);

        var sobrescrevendo = await A.Com<NotaServico, ResultadoLoteDto>(s =>
            s.CopiarValorAnteriorAsync(new CopiarValorAnteriorDto([id], true), default));
        Assert.Equal(1, sobrescrevendo.Sucessos);
        Assert.Equal(700m, (await A.NotaAsync(id)).Valor);
        Assert.Equal(SituacaoNota.Pendente, (await A.NotaAsync(id)).Situacao);
    }

    [Fact]
    public async Task Emissao_exige_emissor_configurado()
    {
        await A.CriarRecorrenciaAsync("A");
        var comp = await A.AbrirAsync();
        await A.DefinirValorAsync(comp.Linhas[0].Id, 10m);
        await A.MarcarProntasAsync(comp.Linhas[0].Id);

        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => A.SolicitarEmissaoAsync(comp.Id!.Value));
        Assert.Contains("emissor", erro.Message);
        Assert.Equal(SituacaoNota.Pronta, (await A.NotaAsync(comp.Linhas[0].Id)).Situacao);
    }

    private static DadosServico ServicoCompleto() => new()
    {
        Descricao = "Monitoramento", CodigoTributacaoNacional = "010701", CodigoMunicipioPrestacao = "3550308",
        TributacaoIssqn = TributacaoIssqn.OperacaoTributavel,
    };

    private Task<ServicoDto> SalvarServicoAsync(DadosServico d) =>
        A.Com<ServicoCatalogoServico, ServicoDto>(s => s.CriarAsync(new SalvarServicoDto($"Serviço {Guid.NewGuid():N}", d, null), default));

    [Fact]
    public async Task Cadastro_de_servico_exige_o_que_a_DPS_precisa()
    {
        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => SalvarServicoAsync(new DadosServico { Descricao = "Monitoramento" }));

        Assert.Contains("Informe o código de tributação nacional.", erro.Detalhes);
        Assert.Contains("Informe o município de prestação (código IBGE).", erro.Detalhes);
        Assert.Contains("Informe a tributação do ISSQN.", erro.Detalhes);
        Assert.NotNull(await SalvarServicoAsync(ServicoCompleto()));
    }

    [Fact]
    public async Task Cadastro_de_servico_mantem_marcadores_na_descricao()
    {
        var s = await SalvarServicoAsync(ServicoCompleto() with { Descricao = "Monitoramento de {mes_referencia}" });
        Assert.Equal("Monitoramento de {mes_referencia}", s.Dados.Descricao);
    }

    [Theory]
    [InlineData("000", null, "118023000", "Para informar IBS/CBS")]
    [InlineData(null, "000001", "118023000", "Para informar IBS/CBS")]
    [InlineData("000", "000001", null, "o código NBS é obrigatório")]
    public async Task IBS_CBS_e_tudo_ou_nada_e_exige_NBS(string? cst, string? cClassTrib, string? nbs, string mensagem)
    {
        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => SalvarServicoAsync(ServicoCompleto() with
        {
            CstIbsCbs = cst, ClassificacaoTributariaIbsCbs = cClassTrib, CodigoNbs = nbs,
        }));
        Assert.Contains(erro.Detalhes, e => e.Contains(mensagem));
    }

    [Fact]
    public async Task IBS_CBS_em_branco_ou_completo_e_aceito()
    {
        Assert.NotNull(await SalvarServicoAsync(ServicoCompleto()));
        var completo = await SalvarServicoAsync(ServicoCompleto() with
        {
            CodigoNbs = "1.1802.30.00", CstIbsCbs = "000", ClassificacaoTributariaIbsCbs = "000001", IndicadorOperacaoIbsCbs = "030101",
        });
        Assert.Equal("118023000", completo.Dados.CodigoNbs);
    }

    [Theory]
    [InlineData("12345678", null, null, "Código NBS deve ter 9 dígitos.")]
    [InlineData(null, "1234", null, "Código de tributação municipal deve ter 3 dígitos.")]
    [InlineData(null, null, 5.01, "Alíquota do ISS deve estar entre 0 e 5% (E0595).")]
    public async Task Formatos_dos_codigos_do_servico(string? nbs, string? cTribMun, double? aliquota, string mensagem)
    {
        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => SalvarServicoAsync(ServicoCompleto() with
        {
            CodigoNbs = nbs, CodigoTributacaoMunicipal = cTribMun, AliquotaIss = (decimal?)aliquota,
        }));
        Assert.Contains(mensagem, erro.Detalhes);
    }

    [Fact]
    public async Task Cliente_que_retem_ISS_exige_aliquota_para_ficar_pronta()
    {
        var cliente = await A.CriarClienteAsync("Retém", issRetido: true);
        var servico = await A.CriarServicoAsync();
        await A.CriarRecorrenciaAsync(cliente.Id, servico.Id);
        var comp = await A.AbrirAsync();
        var id = comp.Linhas[0].Id;
        await A.DefinirValorAsync(id, 10m);

        var r = await A.MarcarProntasAsync(id);

        Assert.Contains("Este cliente retém o ISS: informe a alíquota do ISS (E0621).", r.Itens[0].Erros);
    }

    [Fact]
    public async Task Linha_com_tributacao_do_ISSQN_nao_informada_nao_fica_pronta()
    {
        await A.CriarRecorrenciaAsync("A");
        var comp = await A.AbrirAsync();
        var id = comp.Linhas[0].Id;
        await A.DefinirValorAsync(id, 10m);
        await using (var db = A.NovoDb())
        {
            // Simula serviço cadastrado antes da regra, copiado para a linha.
            await db.Database.ExecuteSqlAsync($"UPDATE notas SET servico_tributacao_issqn = 'NaoInformado'");
        }

        var r = await A.MarcarProntasAsync(id);

        Assert.Contains("Informe a tributação do ISSQN.", r.Itens[0].Erros);
    }

    [Fact]
    public async Task Telefone_e_documento_sao_gravados_sem_pontuacao()
    {
        var c = await A.Com<ClienteServico, ClienteDto>(s => s.CriarAsync(new SalvarClienteDto(
            new DadosTomador { Documento = "11.222.333/0001-81", Nome = "Pontuado", Telefone = "(11) 98765-4321" }, false, null, null), default));

        Assert.Equal("11222333000181", c.Dados.Documento);
        Assert.Equal("11987654321", c.Dados.Telefone);
    }
}

public class DocumentoFiscalTests
{
    [Theory]
    [InlineData("529.982.247-25", true)]
    [InlineData("52998224725", true)]
    [InlineData("52998224724", false)]
    [InlineData("111.111.111-11", false)]
    [InlineData("11.222.333/0001-81", true)]
    [InlineData("11222333000182", false)]
    [InlineData("00000000000000", false)]
    [InlineData("12.ABC.345/01DE-35", true)] // exemplo oficial de CNPJ alfanumérico
    [InlineData("12ABC34501DE34", false)]
    [InlineData("123", false)]
    public void Valida_cpf_e_cnpj(string doc, bool valido) => Assert.Equal(valido, DocumentoFiscal.Valido(doc));

    [Fact]
    public void Formata_documentos()
    {
        Assert.Equal("529.982.247-25", DocumentoFiscal.Formatar("52998224725"));
        Assert.Equal("12.ABC.345/01DE-35", DocumentoFiscal.Formatar("12abc34501de35"));
    }
}
