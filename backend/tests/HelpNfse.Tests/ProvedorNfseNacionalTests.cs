using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Xml;
using HelpNfse.Core.Configuracao;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Provedores;
using HelpNfse.Core.Provedores.NfseNacional;
using HelpNfse.Tests.Infra;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HelpNfse.Tests;

/// <summary>
/// Provedor da NFS-e Nacional (Produção Restrita) contra uma Sefin falsa que responde no contrato do Swagger oficial.
/// O que importa: o que é enviado, para onde, e como cada resposta vira um resultado seguro para a fila
/// (incerto sempre que a DPS pode ter sido processada; falha temporária só quando nada chegou ao servidor).
/// </summary>
public class ProvedorNfseNacionalTests
{
    private const string Base = "https://sefin.producaorestrita.nfse.gov.br/SefinNacional/";
    // Formato do leiaute 1.02: ... + nNFSe(13) + AnoMes(4) + série da DPS(5) + 4 alfanuméricos aleatórios + DV.
    private const string Chave = "350160822112223330001810000000000017261200001A1B20";

    private sealed class SefinFalsa(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(HttpMethod Metodo, string Url, string? Corpo)> Chamadas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Chamadas.Add((r.Method, r.RequestUri!.ToString(), r.Content is null ? null : await r.Content.ReadAsStringAsync(ct)));
            return responder(r);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object corpo) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(corpo), Encoding.UTF8, "application/json") };

    private static string NfseGZip(string numero = "17")
    {
        var doc = new XmlDocument();
        doc.LoadXml($"""
            <NFSe xmlns="http://www.sped.fazenda.gov.br/nfse" versao="1.02">
              <infNFSe Id="NFS{Chave}"><nNFSe>{numero}</nNFSe><dhProc>2026-12-09T10:00:00-03:00</dhProc></infNFSe>
            </NFSe>
            """);
        return CodificacaoDps.GZipBase64(doc);
    }

    private static (ProvedorNfseNacional Provedor, SefinFalsa Sefin) Criar(Func<HttpRequestMessage, HttpResponseMessage> responder,
        bool comCertificado = true)
    {
        using var cert = NfseNacionalXmlTests.CertificadoDeTeste();
        var opCert = comCertificado
            ? new OpcoesCertificado { ConteudoBase64 = Convert.ToBase64String(cert.Export(X509ContentType.Pfx, "senha")), Senha = "senha" }
            : new OpcoesCertificado();
        var sefin = new SefinFalsa(responder);
        var relogio = new RelogioTeste { Agora = new DateTimeOffset(2026, 12, 9, 13, 0, 0, TimeSpan.Zero) };
        var provedor = new ProvedorNfseNacional(Options.Create(opCert), Options.Create(new OpcoesNfseNacional()), relogio,
            NullLogger<ProvedorNfseNacional>.Instance, _ => sefin);
        return (provedor, sefin);
    }

    private static readonly ContextoEnvio Contexto = new(CenarioSimulacao.Sucesso, "teste");

    [Fact]
    public async Task Envio_autorizado_manda_a_DPS_assinada_em_GZip_Base64_para_a_Producao_Restrita()
    {
        var (provedor, sefin) = Criar(_ => Json(HttpStatusCode.Created, new
        {
            tipoAmbiente = 2, versaoAplicativo = "x", dataHoraProcessamento = "2026-12-09T10:00:01-03:00",
            idDps = "DPS350160821122233300018100001000000000000132", chaveAcesso = Chave, nfseXmlGZipB64 = NfseGZip(),
        }));

        var r = await provedor.EmitirAsync(NfseNacionalXmlTests.Dps(), Contexto, TestContext.Current.CancellationToken);

        var a = Assert.IsType<ResultadoEnvio.Autorizada>(r);
        Assert.Equal("17", a.Nfse.NumeroNfse);
        Assert.Equal(Chave, a.Nfse.ChaveAcesso);
        Assert.False(a.Nfse.Simulada);
        Assert.Contains("<nNFSe>17</nNFSe>", a.Nfse.XmlAutorizado);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 13, 0, 0, TimeSpan.Zero), a.Nfse.EmitidaEm);
        Assert.Equal(TimeSpan.Zero, a.Nfse.EmitidaEm.Offset); // dhProc vem com -03:00; o banco só grava UTC

        var (metodo, url, corpo) = Assert.Single(sefin.Chamadas);
        Assert.Equal(HttpMethod.Post, metodo);
        Assert.Equal(Base + "nfse", url);
        using var json = JsonDocument.Parse(corpo!);
        var xml = CodificacaoDps.DecodificarGZipBase64(json.RootElement.GetProperty("dpsXmlGZipB64").GetString()!);
        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.LoadXml(xml);
        Assert.Equal("2", doc.GetElementsByTagName("tpAmb", LeiauteDps.Namespace)[0]!.InnerText);
        Assert.True(AssinadorDps.Verificar(doc));
        Assert.Empty(ValidadorEsquemaDps.Validar(doc));
    }

    [Fact]
    public async Task Duplicidade_E0014_exige_consulta_em_vez_de_rejeicao()
    {
        var (provedor, _) = Criar(_ => Json(HttpStatusCode.BadRequest, new
        {
            tipoAmbiente = 2, erros = new[] { new { codigo = "E0014", descricao = "DPS já convertida em NFS-e." } },
        }));

        var r = await provedor.EmitirAsync(NfseNacionalXmlTests.Dps(), Contexto, TestContext.Current.CancellationToken);

        Assert.IsType<ResultadoEnvio.JaProcessada>(r);
    }

    [Fact]
    public async Task Rejeicao_fiscal_traz_codigos_e_descricoes_da_Sefin()
    {
        var (provedor, _) = Criar(_ => Json(HttpStatusCode.BadRequest, new
        {
            tipoAmbiente = 2,
            erros = new[]
            {
                new { codigo = "E0312", descricao = "Código de tributação nacional inexistente.", complemento = "cTribNac" },
                new { codigo = "E0500", descricao = "Outra regra.", complemento = (string?)null },
            },
        }));

        var r = await provedor.EmitirAsync(NfseNacionalXmlTests.Dps(), Contexto, TestContext.Current.CancellationToken);

        var rej = Assert.IsType<ResultadoEnvio.Rejeitada>(r);
        Assert.Equal(["E0312", "E0500"], rej.Mensagens.Select(m => m.Codigo));
        Assert.Equal("cTribNac", rej.Mensagens[0].Complemento);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Erro_do_servidor_e_incerto_porque_a_DPS_pode_ter_sido_processada(HttpStatusCode status)
    {
        var (provedor, _) = Criar(_ => new HttpResponseMessage(status) { Content = new StringContent("<html>erro</html>") });

        var r = await provedor.EmitirAsync(NfseNacionalXmlTests.Dps(), Contexto, TestContext.Current.CancellationToken);

        Assert.IsType<ResultadoEnvio.Incerto>(r);
    }

    [Fact]
    public async Task Sem_conexao_e_falha_temporaria_mas_queda_no_meio_da_resposta_e_incerta()
    {
        var (semConexao, _) = Criar(_ => throw new HttpRequestException(HttpRequestError.ConnectionError, "recusada"));
        var (quedaNoMeio, _) = Criar(_ => throw new HttpRequestException(HttpRequestError.ResponseEnded, "fim inesperado"));

        Assert.IsType<ResultadoEnvio.FalhaTemporaria>(
            await semConexao.EmitirAsync(NfseNacionalXmlTests.Dps(), Contexto, TestContext.Current.CancellationToken));
        Assert.IsType<ResultadoEnvio.Incerto>(
            await quedaNoMeio.EmitirAsync(NfseNacionalXmlTests.Dps(), Contexto, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Sem_certificado_ou_com_regra_local_violada_nada_e_enviado()
    {
        var (semCertificado, sefin1) = Criar(_ => throw new InvalidOperationException("não deveria chamar"), comCertificado: false);
        var (comRegraVioladas, sefin2) = Criar(_ => throw new InvalidOperationException("não deveria chamar"));

        var r1 = await semCertificado.EmitirAsync(NfseNacionalXmlTests.Dps(), Contexto, TestContext.Current.CancellationToken);
        var r2 = await comRegraVioladas.EmitirAsync(NfseNacionalXmlTests.Dps(serie: "70000"), Contexto, TestContext.Current.CancellationToken);

        Assert.IsType<ResultadoEnvio.FalhaTemporaria>(r1);
        var rej = Assert.IsType<ResultadoEnvio.Rejeitada>(r2);
        Assert.Contains(rej.Mensagens, m => m.Descricao.Contains("E0010"));
        Assert.Empty(sefin1.Chamadas);
        Assert.Empty(sefin2.Chamadas);
    }

    [Fact]
    public async Task Consulta_usa_os_42_numeros_do_Id_e_404_significa_nao_emitida()
    {
        var (provedor, sefin) = Criar(_ => Json(HttpStatusCode.NotFound, new
        {
            tipoAmbiente = 0, erro = new { codigo = "E2404", descricao = "Não foi gerada uma NFS-e com o identificador de DPS informado" },
        }));

        var r = await provedor.ConsultarPorDpsAsync("DPS350160821122233300018100001000000000000132", TestContext.Current.CancellationToken);

        var n = Assert.IsType<ResultadoConsulta.NaoEncontrada>(r);
        Assert.StartsWith("E2404", n.Detalhe);
        Assert.Equal(Base + "dps/350160821122233300018100001000000000000132", Assert.Single(sefin.Chamadas).Url);
    }

    [Fact]
    public async Task Consulta_encontrada_busca_a_NFSe_pela_chave()
    {
        var (provedor, sefin) = Criar(r => r.RequestUri!.AbsolutePath.Contains("/dps/")
            ? Json(HttpStatusCode.OK, new { tipoAmbiente = 2, idDps = "DPS...", chaveAcesso = Chave })
            : Json(HttpStatusCode.OK, new { tipoAmbiente = 2, chaveAcesso = Chave, nfseXmlGZipB64 = NfseGZip("18") }));

        var r = await provedor.ConsultarPorDpsAsync("DPS350160821122233300018100001000000000000132", TestContext.Current.CancellationToken);

        var e = Assert.IsType<ResultadoConsulta.Encontrada>(r);
        Assert.Equal("18", e.Nfse.NumeroNfse);
        Assert.Equal(Chave, e.Nfse.ChaveAcesso);
        Assert.Equal(Base + "nfse/" + Chave, sefin.Chamadas[1].Url);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Consulta_sem_resposta_conclusiva_nunca_libera_reenvio(HttpStatusCode status)
    {
        var (provedor, _) = Criar(_ => Json(status, new { tipoAmbiente = 2, erro = new { codigo = "E2400", descricao = "Identificador mal formado." } }));

        var r = await provedor.ConsultarPorDpsAsync("DPS350160821122233300018100001000000000000132", TestContext.Current.CancellationToken);

        Assert.IsType<ResultadoConsulta.Indisponivel>(r);
    }

    [Fact]
    public void Configuracao_bloqueia_sem_certificado_e_com_serie_do_Emissor_Web()
    {
        var (provedor, _) = Criar(_ => throw new InvalidOperationException(), comCertificado: false);
        var emissor = new Emissor { SerieDps = "70000", Endereco = new Endereco { CodigoMunicipio = "3501608" } };

        var bloqueios = provedor.VerificarConfiguracao(emissor);

        Assert.Contains(bloqueios, b => b.Contains("Certificado A1"));
        Assert.Contains(bloqueios, b => b.Contains("E0010"));
    }

    [Fact]
    public void Senha_do_certificado_em_Base64_preserva_caracteres_especiais()
    {
        // No arquivo de variáveis do Compose, $, # e aspas seriam interpretados; em Base64 a senha chega intacta.
        const string senha = "pa$$ #w'o\"rd ç";
        using var cert = NfseNacionalXmlTests.CertificadoDeTeste();
        var op = new OpcoesCertificado
        {
            ConteudoBase64 = Convert.ToBase64String(cert.Export(X509ContentType.Pfx, senha)),
            SenhaBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(senha)),
        };

        using var carregado = CarregadorCertificado.Carregar(op, TimeProvider.System);

        Assert.True(carregado.HasPrivateKey);
    }

    [Fact]
    public void Numero_da_NFSe_sai_da_chave_de_acesso()
    {
        Assert.Equal("17", SefinNacional.NumeroNaChave(Chave));
        Assert.True(SefinNacional.TentarIdParaRota("DPS350160821122233300018100001000000000000132", out var id));
        Assert.Equal(42, id.Length);
        Assert.False(SefinNacional.TentarIdParaRota("SIM-11222333000181-00001-000000000000001", out _));
    }
}
