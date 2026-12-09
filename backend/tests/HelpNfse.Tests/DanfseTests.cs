using System.Text;
using System.Text.RegularExpressions;
using HelpNfse.Core.Documentos.Danfse;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;
using HelpNfse.Tests.Infra;

namespace HelpNfse.Tests;

/// <summary>
/// DANFSe (NT 008 v1.02): conteúdo lido do XML autorizado e PDF em página única.
/// Usa só NFS-e fictícias (Infra/NfseFicticia), validadas contra o XSD oficial da NFS-e.
/// Com HELPNFSE_DANFSE_SAIDA definida, grava os PDFs nessa pasta para conferência visual.
/// </summary>
public partial class DanfseTests
{
    [Fact]
    public void Le_identificacao_prestador_tomador_e_servico_do_xml_autorizado()
    {
        var d = LeitorDanfse.Ler(NfseFicticia.Gerar(NfseNacionalXmlTests.Dps()));

        Assert.True(d.Homologacao);
        Assert.Equal("Município: Americana / SP", d.Municipio);
        Assert.Equal("Ambiente Gerador: Sistema Nacional da NFS-e", d.AmbienteGerador);
        Assert.Equal("Tipo de Ambiente: Homologação", d.TipoAmbiente);

        Assert.Equal(NfseFicticia.Chave, d.ChaveAcesso);
        Assert.Equal("https://www.nfse.gov.br/ConsultaPublica/?tpc=1&chave=" + NfseFicticia.Chave, d.UrlConsulta);
        Assert.Equal("132", d.NumeroNfse);
        Assert.Equal("03/12/2026", d.Competencia);
        Assert.Equal("03/12/2026 15:00:05", d.EmissaoNfse); // hora do próprio XML (Brasília)
        Assert.Equal("03/12/2026 15:00:00", d.EmissaoDps);
        Assert.Equal(("132", "1"), (d.NumeroDps, d.SerieDps));
        Assert.Equal(("Prestador", "NFS-e Gerada", "NFS-e regular"), (d.Emitente, d.Situacao, d.Finalidade));

        // Com tpEmit = 1 a DPS não traz nome nem endereço do prestador: vêm do grupo emit da NFS-e.
        Assert.Equal("11.222.333/0001-81", d.Prestador.Documento);
        Assert.Equal("Prestador Teste Ltda", d.Prestador.Nome);
        Assert.Equal("Americana / SP", d.Prestador.MunicipioUf);
        Assert.Equal("3501608 / 13.465-000", d.Prestador.IbgeCep);
        Assert.Equal("Avenida de Teste, 100, Jardim Exemplo", d.Prestador.Endereco);
        Assert.Equal("(19) 99999-0000", d.Prestador.Telefone);
        Assert.Equal("-", d.Prestador.InscricaoMunicipal);
        Assert.Equal("Optante - Microempresa ou Empresa de Pequeno Porte (ME/EPP)", d.SimplesNacional); // descrição oficial completa
        Assert.StartsWith("Regime de apuração dos tributos federais e municipal pelo SN", d.RegimeApuracaoSn);

        var t = d.Tomador!;
        Assert.Equal("12.345.678/0001-95", t.Documento);
        Assert.Equal("Cliente Teste Ltda", t.Nome);
        Assert.Equal("Rua do Exemplo, 298, Anexo 1, Centro", t.Endereco);
        Assert.Equal("3501608 / 13.474-764", t.IbgeCep);
        Assert.Equal("contas@cliente.invalid", t.Email);
        Assert.Null(d.Destinatario);
        Assert.True(d.DestinatarioEhTomador);
        Assert.Null(d.Intermediario);

        Assert.Equal("11.02.01", d.CodigoTributacao);
        Assert.Equal("1.1802.30.00", d.CodigoNbs);
        Assert.Equal("Americana / SP / BR", d.LocalPrestacao);
        Assert.StartsWith("Vigilância, segurança", d.DescricaoCodigo);
        Assert.StartsWith("MONITORAMENTO ELETRÔNICO", d.DescricaoServico);
    }

    [Fact]
    public void Le_tributos_e_totais_conforme_as_regras_da_nt_008()
    {
        var d = LeitorDanfse.Ler(NfseFicticia.Gerar(NfseNacionalXmlTests.Dps()));

        var iss = d.Issqn!;
        Assert.Equal("Operação tributável", iss.TipoTributacao);
        Assert.Equal("Americana / SP / BR", iss.LocalIncidencia);
        Assert.Equal("Nenhum", iss.LinhaRegime![0]);
        Assert.Null(iss.LinhaBeneficio); // nota 5: linha sem nenhum dado no XML é suprimida
        Assert.Equal(Moeda("152,68"), iss.BaseCalculo);
        Assert.Equal("2,00%", iss.AliquotaAplicada);
        Assert.Equal("Não Retido", iss.Retencao);
        Assert.Equal(Moeda("3,05"), iss.IssqnApurado);

        Assert.Equal("-", d.Irrf);
        Assert.True(d.ImprimirPisCofins); // competência até 2026 (nota 6)

        Assert.Equal("000 / 000001", d.CstClassTrib);
        Assert.Equal("030101 / 3501608 / Americana / SP", d.IndicadorOperacao);
        Assert.Equal(Moeda("3,05"), d.ExclusoesReducoes); // vDescIncond + ajustes + vISSQN + vPIS + vCOFINS
        Assert.Equal(Moeda("149,63"), d.BaseCalculoIbsCbs);
        Assert.Equal("- / - / -", d.ReducoesAliquota);
        Assert.Equal("0,10% / 0,00%", d.AliquotasIbs);
        Assert.Equal(Moeda("0,15"), d.ValorIbsTotal);
        Assert.Equal(Moeda("1,34"), d.ValorCbs);

        Assert.Equal(Moeda("152,68"), d.ValorServico);
        Assert.Equal("-", d.DescontoIncondicionado);
        Assert.Equal(Moeda("0,00"), d.TotalRetencoes);
        Assert.Equal(Moeda("152,68"), d.ValorLiquido);
        Assert.Equal(Moeda("1,49"), d.TotalIbsCbs);
        Assert.Equal(Moeda("152,68"), d.ValorLiquidoMaisIbsCbs);

        Assert.Equal("-", d.InformacoesComplementares);
        Assert.Equal("Totais Aproximados dos Tributos cfe. Lei nº 12.741/2012: Simples Nacional: 6,00%", d.TotaisTributos);
    }

    [Fact]
    public void Informacoes_complementares_seguem_a_ordem_oficial_separadas_por_pipe()
    {
        var xml = NfseFicticia.Gerar(NfseNacionalXmlTests.Dps(s => s.InformacoesComplementares = "Contrato 12/2026"),
            new NfseFicticia.Opcoes { XOutInf = "Mensagem do município" });

        var d = LeitorDanfse.Ler(xml);

        Assert.Equal("Inf. Cont.: Contrato 12/2026 | Inf. A. T. Mun.: Mensagem do município", d.InformacoesComplementares);
    }

    [Fact]
    public void Sem_ibs_cbs_e_sem_totais_de_tributos_os_campos_saem_com_traco()
    {
        var dps = NfseNacionalXmlTests.Dps(s => { s.CstIbsCbs = null; s.ClassificacaoTributariaIbsCbs = null; s.IndicadorOperacaoIbsCbs = null; },
            p => p with
            {
                OpcaoSimplesNacional = OpcaoSimplesNacional.NaoOptante,
                RegimeApuracaoSimples = RegimeApuracaoSimples.NaoInformado,
                TotaisTributos = TipoTotaisTributos.NaoInformar,
            });
        var d = LeitorDanfse.Ler(NfseFicticia.Gerar(dps, new NfseFicticia.Opcoes { ComIbsCbs = false }));

        Assert.Equal("Não Optante", d.SimplesNacional);
        Assert.Equal("-", d.RegimeApuracaoSn);
        Assert.Equal("-", d.CstClassTrib);
        Assert.Equal("-", d.IndicadorOperacao);
        Assert.Equal("-", d.ExclusoesReducoes);
        Assert.Equal("-", d.ReducoesAliquota);
        Assert.Equal("-", d.TotalIbsCbs);
        Assert.Equal("-", d.ValorLiquidoMaisIbsCbs);
        Assert.Equal("Totais Aproximados dos Tributos cfe. Lei nº 12.741/2012: Federais: - ; Estaduais: - ; Municipais: -", d.TotaisTributos);
        Assert.Equal(1, Paginas(Salvar("sem-ibscbs", GeradorDanfse.Gerar(d))));
    }

    [Fact]
    public void Pdf_tem_uma_unica_pagina_a4()
    {
        var xml = NfseFicticia.Gerar(NfseNacionalXmlTests.Dps());
        Salvar("padrao.xml", Encoding.UTF8.GetBytes(xml));
        var pdf = Salvar("padrao", GeradorDanfse.Gerar(xml));

        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.Equal(1, Paginas(pdf));
    }

    [Fact]
    public void Textos_no_tamanho_maximo_continuam_em_uma_unica_pagina()
    {
        // Descrição de 2000 caracteres com quebras de linha e informações complementares de 2000 caracteres.
        var linha = "Serviço prestado conforme contrato, item com descrição longa para ocupar a linha inteira do quadro. ";
        var descricao = string.Join("\n", Enumerable.Repeat(linha.Trim(), 25))[..2000];
        var dps = NfseNacionalXmlTests.Dps(s => { s.Descricao = descricao; s.InformacoesComplementares = new string('x', 1000) + " " + linha.Trim(); });
        var xml = NfseFicticia.Gerar(dps, new NfseFicticia.Opcoes { XOutInf = string.Concat(Enumerable.Repeat(linha, 19)).Trim() });

        var d = LeitorDanfse.Ler(xml);
        Assert.Equal(LeitorDanfse.LimiteDescricaoServico, d.DescricaoServico.Length);
        Assert.EndsWith("...", d.DescricaoServico);
        Assert.Equal(LeitorDanfse.LimiteInformacoes, d.InformacoesComplementares.Length);

        Assert.Equal(1, Paginas(Salvar("textos-longos", GeradorDanfse.Gerar(d))));
    }

    [Fact]
    public void Xml_que_nao_e_nfse_e_recusado()
    {
        var erro = Assert.Throws<ErroNegocio>(() => LeitorDanfse.Ler("<?xml version=\"1.0\"?><Outro/>"));
        Assert.Equal(422, erro.Status);
    }

    [Fact]
    public void Xml_com_dtd_e_recusado()
    {
        const string xml = "<?xml version=\"1.0\"?><!DOCTYPE NFSe [<!ENTITY x \"y\">]><NFSe xmlns=\"http://www.sped.fazenda.gov.br/nfse\">&x;</NFSe>";
        Assert.ThrowsAny<System.Xml.XmlException>(() => LeitorDanfse.Ler(xml));
    }

    private static string Moeda(string valor) => decimal.Parse(valor, Formatos.PtBr).ToString("C", Formatos.PtBr);

    [GeneratedRegex(@"/Type\s*/Page[^s]")]
    private static partial Regex ObjetoPagina();

    internal static int Paginas(byte[] pdf) => ObjetoPagina().Matches(Encoding.Latin1.GetString(pdf)).Count;

    private static byte[] Salvar(string nome, byte[] pdf)
    {
        if (Environment.GetEnvironmentVariable("HELPNFSE_DANFSE_SAIDA") is { Length: > 0 } pasta)
        {
            Directory.CreateDirectory(pasta);
            File.WriteAllBytes(Path.Combine(pasta, $"danfse-{nome}{(Path.HasExtension(nome) ? "" : ".pdf")}"), pdf);
        }
        return pdf;
    }
}
