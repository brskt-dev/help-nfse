using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using HelpNfse.Core.Configuracao;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HelpNfse.Core.Provedores.NfseNacional;

/// <summary>
/// Endereços e formatos da API da Sefin Nacional. Fonte: Swagger oficial da Produção Restrita
/// (<c>/SefinNacional/swagger/docs/v1</c>, obtido com mTLS em 09/12/2026) e testes reais — ver
/// docs/integracao-nfse-nacional.md.
/// </summary>
public static class SefinNacional
{
    /// <summary>
    /// Única base aceita nesta versão: Produção Restrita (homologação). Não existe configuração para apontar
    /// para a produção; isso exigirá uma mudança de código revisada.
    /// </summary>
    public static readonly Uri BaseProducaoRestrita = new("https://sefin.producaorestrita.nfse.gov.br/SefinNacional/");

    /// <summary>tpAmb da DPS: 2 = homologação.</summary>
    public const string TipoAmbienteHomologacao = "2";

    /// <summary>Código de rejeição de DPS já convertida em NFS-e (série + número + município + inscrição).</summary>
    public const string CodigoDuplicidade = "E0014";

    /// <summary>
    /// A rota <c>/dps/{id}</c> recebe os 42 números do Id, sem o literal "DPS": com o prefixo a Sefin responde
    /// E2400 ("O ID da DPS deve conter 42 números"); sem ele, 404/E2404 para DPS inexistente (teste real).
    /// </summary>
    public static bool TentarIdParaRota(string identificadorDps, out string id)
    {
        id = identificadorDps.StartsWith("DPS", StringComparison.Ordinal) ? identificadorDps[3..] : identificadorDps;
        return id.Length == 42 && id.All(char.IsAsciiLetterOrDigit);
    }

    /// <summary>
    /// Número da NFS-e contido na chave de acesso (50 posições, sem o literal "NFS"): município (7) + ambiente (1) +
    /// tipo de inscrição (1) + inscrição (14) + número da NFS-e (13) + ano/mês (4) + código (9) + DV (1).
    /// Fonte: tipo TSIdNFSe do XSD oficial.
    /// </summary>
    public static string? NumeroNaChave(string chave)
    {
        if (chave.Length != 50) return null;
        var numero = chave.Substring(23, 13).TrimStart('0');
        return numero.Length == 0 ? null : numero;
    }
}

/// <summary>
/// Provedor real da NFS-e Nacional, restrito à Produção Restrita (homologação, tpAmb = 2, sem validade jurídica).
/// Gera, valida no XSD, assina e envia a DPS (POST /nfse) com autenticação mútua (certificado A1 do servidor),
/// e reconcilia resultados incertos por GET /dps/{id} + GET /nfse/{chave}.
/// Nunca registra em log o XML, o certificado ou a senha.
/// </summary>
public sealed class ProvedorNfseNacional : IProvedorNfse, IDisposable
{
    public const string NomeProvedor = "NfseNacionalHomologacao";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IOptions<OpcoesCertificado> _certificado;
    private readonly IOptions<OpcoesNfseNacional> _opcoes;
    private readonly TimeProvider _relogio;
    private readonly ILogger<ProvedorNfseNacional> _log;
    private readonly Func<X509Certificate2, HttpMessageHandler> _criarHandler;
    private readonly Lock _trava = new();
    private Conexao? _conexao;

    private sealed record Conexao(X509Certificate2 Certificado, HttpClient Http);

    public ProvedorNfseNacional(IOptions<OpcoesCertificado> certificado, IOptions<OpcoesNfseNacional> opcoes,
        TimeProvider relogio, ILogger<ProvedorNfseNacional> log)
        : this(certificado, opcoes, relogio, log, CriarHandlerMtls) { }

    /// <summary>Permite substituir o transporte HTTP nos testes.</summary>
    internal ProvedorNfseNacional(IOptions<OpcoesCertificado> certificado, IOptions<OpcoesNfseNacional> opcoes,
        TimeProvider relogio, ILogger<ProvedorNfseNacional> log, Func<X509Certificate2, HttpMessageHandler> criarHandler)
    {
        _certificado = certificado;
        _opcoes = opcoes;
        _relogio = relogio;
        _log = log;
        _criarHandler = criarHandler;
    }

    public string Nome => NomeProvedor;
    public bool Simulado => false;

    public string GerarIdentificadorDps(PrestadorDps prestador, string serie, long numero) =>
        LeiauteDps.Identificador(prestador.Endereco.CodigoMunicipio
                                 ?? throw new ErroNegocio("Informe o código IBGE do município do emissor."),
            prestador.Cnpj, serie, numero);

    public IReadOnlyList<string> VerificarConfiguracao(Emissor? emissor)
    {
        var erros = new List<string>();
        if (!_certificado.Value.Configurado)
            erros.Add("Certificado A1 não configurado no servidor (Certificado__ConteudoBase64 e Certificado__SenhaBase64).");
        if (emissor is null) return erros;
        if (!int.TryParse(emissor.SerieDps, NumberStyles.None, CultureInfo.InvariantCulture, out var serie)
            || serie is < LeiauteDps.SerieMinimaApi or > LeiauteDps.SerieMaximaApi)
            erros.Add($"Série da DPS {emissor.SerieDps} fora da faixa de aplicativo próprio (1 a 49999) — E0010. Ajuste em Emissor.");
        if (string.IsNullOrWhiteSpace(emissor.Endereco.CodigoMunicipio))
            erros.Add("Informe o código IBGE do município do emissor.");
        return erros;
    }

    public async Task<ResultadoEnvio> EmitirAsync(DadosDps dps, ContextoEnvio contexto, CancellationToken ct)
    {
        Conexao conexao;
        try
        {
            conexao = ObterConexao();
        }
        catch (ErroNegocio e)
        {
            return new ResultadoEnvio.FalhaTemporaria($"{e.Message} Nada foi enviado.");
        }

        // Etapas locais: qualquer recusa aqui garante que nada foi enviado.
        string corpo;
        try
        {
            var parametros = new ParametrosGeracaoDps(SefinNacional.TipoAmbienteHomologacao, _opcoes.Value.VersaoAplicativo, _relogio.GetUtcNow());
            var doc = GeradorXmlDps.Gerar(dps, parametros);
            var esquema = ValidadorEsquemaDps.Validar(doc);
            if (esquema.Count > 0)
                return new ResultadoEnvio.Rejeitada(esquema.Select(e => new MensagemProvedor("XSD", e, "Validação local; nada foi enviado.")).ToList());
            AssinadorDps.Assinar(doc, conexao.Certificado, _opcoes.Value.AlgoritmoAssinatura);
            corpo = JsonSerializer.Serialize(new RequisicaoNfse(CodificacaoDps.GZipBase64(doc)), Json);
        }
        catch (ErroNegocio e)
        {
            var mensagens = e.Detalhes.Count > 0
                ? e.Detalhes.Select(d => new MensagemProvedor("LOCAL", d, "Verificação local; nada foi enviado.")).ToList()
                : [new MensagemProvedor("LOCAL", e.Message, "Verificação local; nada foi enviado.")];
            return new ResultadoEnvio.Rejeitada(mensagens);
        }

        HttpResponseMessage resposta;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "nfse")
            {
                Content = new StringContent(corpo, new UTF8Encoding(false), "application/json"),
            };
            resposta = await conexao.Http.SendAsync(req, ct);
        }
        catch (HttpRequestException e) when (NaoChegouAoServidor(e))
        {
            _log.LogWarning("Sem conexão com a Sefin Nacional ao enviar a DPS {Dps}: {Erro}", dps.IdentificadorDps, e.HttpRequestError);
            return new ResultadoEnvio.FalhaTemporaria($"Sem conexão com a Sefin Nacional ({e.HttpRequestError}). Nada foi enviado.");
        }
        catch (HttpRequestException e)
        {
            _log.LogWarning("Conexão interrompida ao enviar a DPS {Dps}: {Erro}", dps.IdentificadorDps, e.HttpRequestError);
            return new ResultadoEnvio.Incerto($"Conexão interrompida durante o envio ({e.HttpRequestError}).");
        }

        using (resposta)
        {
            var texto = await resposta.Content.ReadAsStringAsync(ct);
            var status = (int)resposta.StatusCode;
            _log.LogInformation("POST /nfse da DPS {Dps}: HTTP {Status}", dps.IdentificadorDps, status);

            if (resposta.IsSuccessStatusCode)
            {
                var ok = Ler<RespostaNfse>(texto);
                if (ok?.ChaveAcesso is not { Length: > 0 } chave || ok.NfseXmlGZipB64 is not { Length: > 0 } xml)
                    return new ResultadoEnvio.Incerto($"HTTP {status} sem chave de acesso ou XML da NFS-e na resposta.");
                return new ResultadoEnvio.Autorizada(ParaNfse(chave, xml, ok.DataHoraProcessamento));
            }

            if (status is (int)HttpStatusCode.RequestTimeout or (int)HttpStatusCode.TooManyRequests)
                return new ResultadoEnvio.FalhaTemporaria($"HTTP {status}: a Sefin não aceitou a requisição agora. Nada foi emitido.");

            if (status is >= 400 and < 500)
            {
                var mensagens = Ler<RespostaErros>(texto)?.Erros?.Where(m => m is not null).ToList() ?? [];
                if (mensagens.Count == 0) mensagens = [new MensagemProvedor($"HTTP {status}", Resumir(texto))];
                _log.LogWarning("DPS {Dps} recusada: {Codigos}", dps.IdentificadorDps, string.Join(", ", mensagens.Select(m => m.Codigo)));
                if (mensagens.Any(m => m.Codigo == SefinNacional.CodigoDuplicidade))
                    return new ResultadoEnvio.JaProcessada($"{SefinNacional.CodigoDuplicidade}: a DPS já gerou uma NFS-e.");
                return new ResultadoEnvio.Rejeitada(mensagens);
            }

            // 5xx ou status inesperado: a DPS pode ter sido processada.
            var erros = Ler<RespostaErros>(texto)?.Erros;
            var detalhe = erros is { Count: > 0 } ? string.Join(" | ", erros.Select(m => $"{m.Codigo} - {m.Descricao}")) : Resumir(texto);
            return new ResultadoEnvio.Incerto($"HTTP {status} da Sefin Nacional: {detalhe}");
        }
    }

    public async Task<ResultadoConsulta> ConsultarPorDpsAsync(string identificadorDps, CancellationToken ct)
    {
        if (!SefinNacional.TentarIdParaRota(identificadorDps, out var id))
            return new ResultadoConsulta.Indisponivel("O identificador da DPS não está no formato da NFS-e Nacional. Verifique manualmente.");

        Conexao conexao;
        try
        {
            conexao = ObterConexao();
        }
        catch (ErroNegocio e)
        {
            return new ResultadoConsulta.Indisponivel(e.Message);
        }

        try
        {
            using var dps = await conexao.Http.GetAsync($"dps/{id}", ct);
            var texto = await dps.Content.ReadAsStringAsync(ct);
            _log.LogInformation("GET /dps da DPS {Dps}: HTTP {Status}", identificadorDps, (int)dps.StatusCode);
            switch (dps.StatusCode)
            {
                case HttpStatusCode.NotFound:
                    var erro = Ler<RespostaErro>(texto)?.Erro;
                    return new ResultadoConsulta.NaoEncontrada(erro is null
                        ? "Não foi gerada uma NFS-e com este identificador de DPS."
                        : $"{erro.Codigo} - {erro.Descricao}");
                case HttpStatusCode.OK:
                    break;
                default:
                    var e = Ler<RespostaErro>(texto)?.Erro;
                    return new ResultadoConsulta.Indisponivel(
                        $"HTTP {(int)dps.StatusCode} na consulta: {(e is null ? Resumir(texto) : $"{e.Codigo} - {e.Descricao}")}");
            }

            if (Ler<RespostaDps>(texto)?.ChaveAcesso is not { Length: > 0 } chave)
                return new ResultadoConsulta.Indisponivel("A consulta encontrou a DPS, mas a resposta veio sem chave de acesso.");

            using var nfse = await conexao.Http.GetAsync($"nfse/{chave}", ct);
            var textoNfse = await nfse.Content.ReadAsStringAsync(ct);
            _log.LogInformation("GET /nfse da DPS {Dps}: HTTP {Status}", identificadorDps, (int)nfse.StatusCode);
            if (nfse.IsSuccessStatusCode && Ler<RespostaNfse>(textoNfse) is { NfseXmlGZipB64: { Length: > 0 } xml } r)
                return new ResultadoConsulta.Encontrada(ParaNfse(chave, xml, r.DataHoraProcessamento));
            if ((int)nfse.StatusCode >= 500)
                return new ResultadoConsulta.Indisponivel($"NFS-e {chave} existe, mas o XML não pôde ser obtido agora (HTTP {(int)nfse.StatusCode}).");
            // A nota existe (a Sefin devolveu a chave); sem o XML, registra a emissão com o número contido na chave.
            return new ResultadoConsulta.Encontrada(new NfseAutorizada(
                SefinNacional.NumeroNaChave(chave) ?? chave, chave, _relogio.GetUtcNow(), XmlAutorizado: null, Simulada: false));
        }
        catch (HttpRequestException e)
        {
            _log.LogWarning("Consulta da DPS {Dps} sem resposta: {Erro}", identificadorDps, e.HttpRequestError);
            return new ResultadoConsulta.Indisponivel($"Sem resposta da Sefin Nacional ({e.HttpRequestError}).");
        }
    }

    private NfseAutorizada ParaNfse(string chave, string nfseXmlGZipB64, DateTimeOffset? processadaEm)
    {
        string? xml = null, numero = null;
        DateTimeOffset? dhProc = null;
        try
        {
            xml = CodificacaoDps.DecodificarGZipBase64(nfseXmlGZipB64);
            var doc = new XmlDocument { XmlResolver = null };
            using (var leitor = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                doc.Load(leitor);
            numero = doc.SelectSingleNode("//*[local-name()='infNFSe']/*[local-name()='nNFSe']")?.InnerText;
            if (DateTimeOffset.TryParse(doc.SelectSingleNode("//*[local-name()='infNFSe']/*[local-name()='dhProc']")?.InnerText,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                dhProc = d;
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or XmlException)
        {
            _log.LogWarning("XML da NFS-e {Chave} não pôde ser lido: {Erro}", chave, e.GetType().Name);
        }
        // A Sefin informa o horário com fuso (ex.: -03:00); o banco grava timestamptz só em UTC.
        return new NfseAutorizada(numero ?? SefinNacional.NumeroNaChave(chave) ?? chave, chave,
            (dhProc ?? processadaEm ?? _relogio.GetUtcNow()).ToUniversalTime(), xml, Simulada: false);
    }

    private Conexao ObterConexao()
    {
        lock (_trava)
        {
            if (_conexao is not null) return _conexao;
            var cert = CarregadorCertificado.Carregar(_certificado.Value, _relogio);
            var http = new HttpClient(_criarHandler(cert), disposeHandler: true)
            {
                BaseAddress = SefinNacional.BaseProducaoRestrita,
                // O limite de tempo vem do CancellationToken do processador (timeout => resultado incerto).
                Timeout = Timeout.InfiniteTimeSpan,
            };
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("help-nfse", "1.0"));
            var info = CarregadorCertificado.Resumir(cert);
            _log.LogInformation("Certificado carregado para a Produção Restrita: válido até {Validade:dd/MM/yyyy}.", info.ValidoAte);
            return _conexao = new Conexao(cert, http);
        }
    }

    private static HttpMessageHandler CriarHandlerMtls(X509Certificate2 cert) => new SocketsHttpHandler
    {
        SslOptions = new SslClientAuthenticationOptions { ClientCertificates = new X509CertificateCollection { cert } },
        ConnectTimeout = TimeSpan.FromSeconds(15),
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
    };

    /// <summary>Falhas em que a requisição comprovadamente não chegou à aplicação remota.</summary>
    private static bool NaoChegouAoServidor(HttpRequestException e) =>
        e.HttpRequestError is HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError or HttpRequestError.SecureConnectionError;

    private static T? Ler<T>(string texto) where T : class
    {
        try { return string.IsNullOrWhiteSpace(texto) ? null : JsonSerializer.Deserialize<T>(texto, Json); }
        catch (JsonException) { return null; }
    }

    private static string Resumir(string texto)
    {
        var t = texto.Trim();
        if (t.Length == 0) return "resposta vazia";
        if (t.StartsWith('<')) return "resposta em HTML (não é da API)";
        return t.Length > 300 ? t[..300] + "…" : t;
    }

    public void Dispose()
    {
        lock (_trava)
        {
            _conexao?.Http.Dispose();
            _conexao?.Certificado.Dispose();
            _conexao = null;
        }
    }

    // Contrato JSON da Sefin Nacional (Swagger oficial da Produção Restrita).
    private sealed record RequisicaoNfse([property: JsonPropertyName("dpsXmlGZipB64")] string DpsXmlGZipB64);

    private sealed record RespostaNfse(string? ChaveAcesso, string? NfseXmlGZipB64, DateTimeOffset? DataHoraProcessamento);

    private sealed record RespostaErros(List<MensagemProvedor>? Erros);

    private sealed record RespostaErro(MensagemProvedor? Erro);

    private sealed record RespostaDps(string? ChaveAcesso);
}
