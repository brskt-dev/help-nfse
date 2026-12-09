using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Xml;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Provedores;
using HelpNfse.Core.Provedores.NfseNacional;
using HelpNfse.Core.Servicos;

namespace HelpNfse.Tests;

/// <summary>
/// DPS da NFS-e Nacional: o XML gerado precisa passar no XSD oficial (Produção Restrita, leiaute 1.02), a assinatura
/// precisa conferir e as regras oficiais que o sistema consegue verificar precisam barrar o envio antes da Sefin.
/// </summary>
public class NfseNacionalXmlTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 3, 18, 0, 0, TimeSpan.Zero);
    private static readonly ParametrosGeracaoDps Parametros = new("2", "help-nfse-1.0", Agora);

    internal static DadosDps Dps(Action<DadosServico>? servico = null, Func<PrestadorDps, PrestadorDps>? prestador = null,
        Func<DadosTomador, DadosTomador>? tomador = null, string serie = "1", DateOnly? competencia = null)
    {
        var s = new DadosServico
        {
            Descricao = "MONITORAMENTO ELETRÔNICO DE ALARME — MÊS DE REFERÊNCIA NOVEMBRO",
            CodigoTributacaoNacional = "110201",
            CodigoNbs = "118023000",
            CodigoMunicipioPrestacao = "3501608",
            TributacaoIssqn = TributacaoIssqn.OperacaoTributavel,
            IssRetido = false,
            CstIbsCbs = "000",
            ClassificacaoTributariaIbsCbs = "000001",
            IndicadorOperacaoIbsCbs = "030101",
        };
        servico?.Invoke(s);
        var p = new PrestadorDps
        {
            Cnpj = "11222333000181",
            RazaoSocial = "Prestador Teste Ltda",
            Endereco = new Endereco { CodigoMunicipio = "3501608", NomeMunicipio = "Americana", Uf = "SP" },
            OpcaoSimplesNacional = OpcaoSimplesNacional.MeEpp,
            RegimeApuracaoSimples = RegimeApuracaoSimples.TributosFederaisEMunicipalPeloSimples,
            RegimeEspecialTributacao = RegimeEspecialTributacao.Nenhum,
            TotaisTributos = TipoTotaisTributos.PercentualSimplesNacional,
            PercentualTributosSimples = 6.00m,
            Telefone = "(19) 99999-0000",
            Email = "financeiro@exemplo.invalid",
        };
        p = prestador?.Invoke(p) ?? p;
        var t = new DadosTomador
        {
            Documento = "12345678000195",
            Nome = "Cliente Teste Ltda",
            Email = "contas@cliente.invalid",
            Endereco = new Endereco
            {
                Cep = "13474764", Logradouro = "Rua do Exemplo", Numero = "298", Complemento = "Anexo 1", Bairro = "Centro",
                CodigoMunicipio = "3501608", NomeMunicipio = "Americana", Uf = "SP",
            },
        };
        t = tomador?.Invoke(t) ?? t;
        return new DadosDps
        {
            IdentificadorDps = LeiauteDps.Identificador("3501608", p.Cnpj, serie, 132),
            Serie = serie,
            Numero = 132,
            DataCompetencia = competencia ?? new DateOnly(2026, 12, 3),
            CompetenciaAno = 2026,
            CompetenciaMes = 12,
            ConfirmadaEm = Agora,
            Prestador = p,
            Tomador = t,
            Servico = s,
            Valor = 152.68m,
            Provedor = "NfseNacional",
            Simulacao = false,
        };
    }

    internal static X509Certificate2 CertificadoDeTeste()
    {
        using var rsa = RSA.Create(2048);
        var req = new CertificateRequest("CN=PRESTADOR TESTE LTDA:11222333000181, O=ICP-Brasil (teste)", rsa,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx, "senha"), "senha", X509KeyStorageFlags.EphemeralKeySet);
    }

    [Fact]
    public void Identificador_segue_o_formato_oficial()
    {
        var id = LeiauteDps.Identificador("3501608", "11222333000181", "1", 132);
        Assert.Equal("DPS350160821122233300018100001000000000000132", id);
        Assert.Equal(45, id.Length);
        Assert.Matches(new Regex(@"^DPS[0-9]{7}(1[0-9]{14}|2[0-9A-Z]{14})[0-9]{20}$"), id);
        Assert.StartsWith("DPS35016081000", LeiauteDps.Identificador("3501608", "52998224725", "1", 1));
    }

    [Fact]
    public void Xml_completo_passa_no_xsd_oficial()
    {
        var doc = GeradorXmlDps.Gerar(Dps(s => { s.IssRetido = true; s.AliquotaIss = 3.12m; s.InformacoesComplementares = "Pedido 4503"; }), Parametros);

        Assert.Empty(ValidadorEsquemaDps.Validar(doc));
        var ns = new XmlNamespaceManager(doc.NameTable);
        ns.AddNamespace("n", LeiauteDps.Namespace);
        Assert.Equal("2", doc.SelectSingleNode("//n:tpAmb", ns)!.InnerText);
        Assert.Equal("2026-12-03T15:00:00-03:00", doc.SelectSingleNode("//n:dhEmi", ns)!.InnerText);
        Assert.Equal("2", doc.SelectSingleNode("//n:tpRetISSQN", ns)!.InnerText);
        Assert.Equal("3.12", doc.SelectSingleNode("//n:pAliq", ns)!.InnerText);
        Assert.Equal("152.68", doc.SelectSingleNode("//n:vServ", ns)!.InnerText);
        Assert.Equal("6.00", doc.SelectSingleNode("//n:pTotTribSN", ns)!.InnerText);
        Assert.Equal("000001", doc.SelectSingleNode("//n:IBSCBS/n:valores/n:trib/n:cClassTrib", ns)!.InnerText);
        // Com o prestador como emitente, nome e endereço do prestador não são informados (E0121/E0128).
        Assert.Null(doc.SelectSingleNode("//n:prest/n:xNome", ns));
        Assert.Null(doc.SelectSingleNode("//n:prest/n:end", ns));
        Assert.Equal("3", doc.SelectSingleNode("//n:opSimpNac", ns)!.InnerText);
        Assert.Equal("1", doc.SelectSingleNode("//n:regApTribSN", ns)!.InnerText);
        Assert.Equal("0", doc.SelectSingleNode("//n:regEspTrib", ns)!.InnerText);
    }

    [Fact]
    public void Dps_sai_na_versao_do_esquema_vigente_e_a_versao_antiga_e_recusada()
    {
        // Em 08/12/2026 a Produção Restrita passou a aceitar só o leiaute 1.02; a DPS 1.01 voltava E1235.
        var doc = GeradorXmlDps.Gerar(Dps(), Parametros);
        Assert.Equal("1.02", doc.DocumentElement!.GetAttribute("versao"));
        Assert.Empty(ValidadorEsquemaDps.Validar(doc));

        doc.DocumentElement.SetAttribute("versao", "1.01");
        Assert.NotEmpty(ValidadorEsquemaDps.Validar(doc));
    }

    [Fact]
    public void Tomador_sem_endereco_e_cpf_tambem_passam_no_xsd()
    {
        var doc = GeradorXmlDps.Gerar(Dps(tomador: t => t with { Documento = "52998224725", Endereco = new Endereco(), Email = null }), Parametros);
        Assert.Empty(ValidadorEsquemaDps.Validar(doc));
        Assert.Contains("<CPF>52998224725</CPF>", doc.OuterXml);
        Assert.DoesNotContain("<end>", doc.OuterXml);
        Assert.DoesNotContain("<pAliq>", doc.OuterXml);
    }

    [Theory]
    [InlineData(AlgoritmoAssinatura.Sha1)]
    [InlineData(AlgoritmoAssinatura.Sha256)]
    public void Assinatura_confere_e_xml_assinado_continua_valido(AlgoritmoAssinatura algoritmo)
    {
        using var cert = CertificadoDeTeste();
        var doc = GeradorXmlDps.Gerar(Dps(), Parametros);

        AssinadorDps.Assinar(doc, cert, algoritmo);

        Assert.Empty(ValidadorEsquemaDps.Validar(doc));
        Assert.True(AssinadorDps.Verificar(doc));
        Assert.Contains("<Signature xmlns=\"http://www.w3.org/2000/09/xmldsig#\">", doc.OuterXml);
        Assert.Contains("<Reference URI=\"#" + Dps().IdentificadorDps + "\">", doc.OuterXml);
        Assert.DoesNotContain("<X509IssuerSerial>", doc.OuterXml);

        // Qualquer alteração após a assinatura invalida o documento.
        var vServ = doc.GetElementsByTagName("vServ", LeiauteDps.Namespace)[0]!;
        vServ.InnerText = "999.99";
        Assert.False(AssinadorDps.Verificar(doc));
    }

    [Fact]
    public void Codificacao_gzip_base64_preserva_o_xml_em_utf8_sem_bom()
    {
        var doc = GeradorXmlDps.Gerar(Dps(), Parametros);
        var codificado = CodificacaoDps.GZipBase64(doc);
        var xml = CodificacaoDps.DecodificarGZipBase64(codificado);
        Assert.Equal(doc.OuterXml, xml);
        Assert.StartsWith("<?xml", xml);
        Assert.Contains("ELETRÔNICO", xml);
    }

    [Fact]
    public void Regras_oficiais_barram_o_envio_antes_da_sefin()
    {
        Assert.Contains(GeradorXmlDps.Verificar(Dps(serie: "70000"), Parametros), e => e.Contains("E0010"));
        Assert.Contains(GeradorXmlDps.Verificar(Dps(competencia: new DateOnly(2026, 12, 31)), Parametros), e => e.Contains("E0015"));
        Assert.Contains(GeradorXmlDps.Verificar(Dps(prestador: p => p with { TotaisTributos = TipoTotaisTributos.NaoInformar }), Parametros),
            e => e.Contains("E0712"));
        Assert.Contains(GeradorXmlDps.Verificar(Dps(s => s.IssRetido = true), Parametros), e => e.Contains("E0621"));
        Assert.Contains(GeradorXmlDps.Verificar(Dps(s => s.CodigoNbs = null), Parametros), e => e.Contains("E0322"));
        Assert.Contains(GeradorXmlDps.Verificar(Dps(s => s.CodigoTributacaoMunicipal = "12"), Parametros), e => e.Contains("3 dígitos"));
        Assert.Empty(GeradorXmlDps.Verificar(Dps(), Parametros));

        var erro = Assert.Throws<ErroNegocio>(() => GeradorXmlDps.Gerar(Dps(serie: "70000"), Parametros));
        Assert.Contains(erro.Detalhes, e => e.Contains("E0010"));
    }
}
