using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;
using System.Xml.Schema;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;
using HelpNfse.Core.Validacao;

namespace HelpNfse.Core.Provedores.NfseNacional;

/// <summary>
/// Leiaute da DPS da NFS-e Nacional (versão 1.02, Produção Restrita de 08/12/2026).
/// A Sefin aceita só a versão do pacote XSD vigente: com versão antiga, rejeita com E1235.
/// Fontes: Anexo I (leiaute e regras de negócio) e esquemas XSD oficiais em
/// https://www.gov.br/nfse/pt-br/biblioteca/documentacao-tecnica — ver docs/integracao-nfse-nacional.md.
/// </summary>
public static class LeiauteDps
{
    public const string Namespace = "http://www.sped.fazenda.gov.br/nfse";
    public const string Versao = "1.02";
    /// <summary>Faixa de série reservada a aplicativo próprio/API (E0010). Emissor Web usa 70000–79999.</summary>
    public const int SerieMinimaApi = 1, SerieMaximaApi = 49999;

    /// <summary>"DPS" + cMun emissor (7) + tipo inscrição (1=CPF, 2=CNPJ) + inscrição (14) + série (5) + número (15).</summary>
    public static string Identificador(string codigoMunicipioEmissor, string documentoPrestador, string serie, long numero)
    {
        var doc = DocumentoFiscal.Normalizar(documentoPrestador);
        var tipo = doc.Length == 11 ? "1" : "2";
        return $"DPS{codigoMunicipioEmissor}{tipo}{doc.PadLeft(14, '0')}{int.Parse(serie, CultureInfo.InvariantCulture):D5}{numero:D15}";
    }

    public static string OpSimpNac(OpcaoSimplesNacional v) => v switch
    {
        OpcaoSimplesNacional.NaoOptante => "1",
        OpcaoSimplesNacional.Mei => "2",
        OpcaoSimplesNacional.MeEpp => "3",
        _ => throw new ErroNegocio("Informe a opção pelo Simples Nacional na configuração do emissor."),
    };

    public static string RegApTribSN(RegimeApuracaoSimples v) => v switch
    {
        RegimeApuracaoSimples.TributosFederaisEMunicipalPeloSimples => "1",
        RegimeApuracaoSimples.TributosFederaisPeloSimplesIssqnFora => "2",
        RegimeApuracaoSimples.TributosFederaisEMunicipalFora => "3",
        _ => throw new ErroNegocio("Informe o regime de apuração do Simples Nacional na configuração do emissor (E0166)."),
    };

    public static string RegEspTrib(RegimeEspecialTributacao v) => v switch
    {
        RegimeEspecialTributacao.Nenhum => "0",
        RegimeEspecialTributacao.AtoCooperado => "1",
        RegimeEspecialTributacao.Estimativa => "2",
        RegimeEspecialTributacao.MicroempresaMunicipal => "3",
        RegimeEspecialTributacao.NotarioOuRegistrador => "4",
        RegimeEspecialTributacao.ProfissionalAutonomo => "5",
        RegimeEspecialTributacao.SociedadeDeProfissionais => "6",
        _ => throw new ErroNegocio("Informe o regime especial de tributação na configuração do emissor."),
    };

    public static string TribIssqn(TributacaoIssqn v) => v switch
    {
        TributacaoIssqn.OperacaoTributavel => "1",
        TributacaoIssqn.Imunidade => "2",
        TributacaoIssqn.ExportacaoDeServico => "3",
        TributacaoIssqn.NaoIncidencia => "4",
        _ => throw new ErroNegocio("Informe a tributação do ISSQN no serviço."),
    };

    public static string Decimal2(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
}

/// <summary>Parâmetros de geração que não fazem parte dos dados congelados da DPS.</summary>
public sealed record ParametrosGeracaoDps(string TipoAmbiente, string VersaoAplicativo, DateTimeOffset DataHoraEmissao);

/// <summary>Monta o XML da DPS (sem assinatura) a partir dos dados congelados da nota.</summary>
public static class GeradorXmlDps
{
    public static XmlDocument Gerar(DadosDps d, ParametrosGeracaoDps p)
    {
        var erros = Verificar(d, p);
        if (erros.Count > 0) throw new ErroNegocio("A nota não atende às regras do leiaute nacional.", 400, erros);

        var doc = new XmlDocument { PreserveWhitespace = true };
        var dps = doc.CreateElement("DPS", LeiauteDps.Namespace);
        dps.SetAttribute("versao", LeiauteDps.Versao);
        doc.AppendChild(doc.CreateXmlDeclaration("1.0", "UTF-8", null));
        doc.AppendChild(dps);

        var inf = Filho(dps, "infDPS");
        inf.SetAttribute("Id", d.IdentificadorDps);
        Texto(inf, "tpAmb", p.TipoAmbiente);
        Texto(inf, "dhEmi", p.DataHoraEmissao.ToOffset(Formatos.ParaBrasilia(p.DataHoraEmissao).Offset)
            .ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture));
        Texto(inf, "verAplic", p.VersaoAplicativo.Length > 20 ? p.VersaoAplicativo[..20] : p.VersaoAplicativo);
        Texto(inf, "serie", int.Parse(d.Serie, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
        Texto(inf, "nDPS", d.Numero.ToString(CultureInfo.InvariantCulture));
        Texto(inf, "dCompet", d.DataCompetencia.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Texto(inf, "tpEmit", "1"); // emitente = prestador
        Texto(inf, "finNFSe", "0"); // NFS-e regular
        Texto(inf, "cLocEmi", d.Prestador.Endereco.CodigoMunicipio!);

        // Prestador: com tpEmit = 1, nome e endereço NÃO são informados (E0121, E0128).
        var prest = Filho(inf, "prest");
        Documento(prest, d.Prestador.Cnpj);
        if (!string.IsNullOrWhiteSpace(d.Prestador.InscricaoMunicipal)) Texto(prest, "IM", d.Prestador.InscricaoMunicipal!);
        var fonePrest = Formatos.ApenasDigitos(d.Prestador.Telefone);
        if (fonePrest.Length is >= 6 and <= 20) Texto(prest, "fone", fonePrest);
        if (!string.IsNullOrWhiteSpace(d.Prestador.Email)) Texto(prest, "email", Limitar(d.Prestador.Email!, 80));
        var reg = Filho(prest, "regTrib");
        Texto(reg, "opSimpNac", LeiauteDps.OpSimpNac(d.Prestador.OpcaoSimplesNacional));
        if (d.Prestador.OpcaoSimplesNacional == OpcaoSimplesNacional.MeEpp)
            Texto(reg, "regApTribSN", LeiauteDps.RegApTribSN(d.Prestador.RegimeApuracaoSimples));
        Texto(reg, "regEspTrib", LeiauteDps.RegEspTrib(d.Prestador.RegimeEspecialTributacao));

        // Tomador
        var toma = Filho(inf, "toma");
        Documento(toma, d.Tomador.Documento);
        if (!string.IsNullOrWhiteSpace(d.Tomador.InscricaoMunicipal)) Texto(toma, "IM", Limitar(d.Tomador.InscricaoMunicipal!, 15));
        Texto(toma, "xNome", Limitar(d.Tomador.Nome, 300));
        var e = d.Tomador.Endereco;
        if (EnderecoCompleto(e))
        {
            var end = Filho(toma, "end");
            var nac = Filho(end, "endNac");
            Texto(nac, "cMun", e.CodigoMunicipio!);
            Texto(nac, "CEP", e.Cep!);
            Texto(end, "xLgr", Limitar(e.Logradouro!, 255));
            Texto(end, "nro", Limitar(e.Numero!, 60));
            if (!string.IsNullOrWhiteSpace(e.Complemento)) Texto(end, "xCpl", Limitar(e.Complemento!, 156));
            Texto(end, "xBairro", Limitar(e.Bairro!, 60));
        }
        var foneToma = Formatos.ApenasDigitos(d.Tomador.Telefone);
        if (foneToma.Length is >= 6 and <= 20) Texto(toma, "fone", foneToma);
        if (!string.IsNullOrWhiteSpace(d.Tomador.Email)) Texto(toma, "email", Limitar(d.Tomador.Email!, 80));

        Texto(inf, "indDest", "0"); // destinatário = o próprio tomador

        // Serviço
        var s = d.Servico;
        var serv = Filho(inf, "serv");
        Texto(Filho(serv, "locPrest"), "cLocPrestacao", s.CodigoMunicipioPrestacao!);
        var cServ = Filho(serv, "cServ");
        Texto(cServ, "cTribNac", s.CodigoTributacaoNacional!);
        if (!string.IsNullOrWhiteSpace(s.CodigoTributacaoMunicipal)) Texto(cServ, "cTribMun", s.CodigoTributacaoMunicipal!);
        if (!string.IsNullOrWhiteSpace(s.CodigoNbs)) Texto(cServ, "cNBS", s.CodigoNbs!);
        Texto(cServ, "xDescServ", s.Descricao);
        if (!string.IsNullOrWhiteSpace(s.InformacoesComplementares))
            Texto(Filho(serv, "infoCompl"), "xInfComp", s.InformacoesComplementares!);

        // Valores e tributos (o sistema não calcula tributos: informa apenas o que foi configurado)
        var valores = Filho(inf, "valores");
        Texto(Filho(valores, "vServPrest"), "vServ", LeiauteDps.Decimal2(d.Valor));
        var trib = Filho(valores, "trib");
        var tribMun = Filho(trib, "tribMun");
        Texto(tribMun, "tribISSQN", LeiauteDps.TribIssqn(s.TributacaoIssqn));
        Texto(tribMun, "tpRetISSQN", s.IssRetido ? "2" : "1");
        if (s.IssRetido && s.AliquotaIss is { } aliq) Texto(tribMun, "pAliq", LeiauteDps.Decimal2(aliq));
        var tot = Filho(trib, "totTrib");
        switch (d.Prestador.TotaisTributos)
        {
            case TipoTotaisTributos.PercentualSimplesNacional:
                Texto(tot, "pTotTribSN", LeiauteDps.Decimal2(d.Prestador.PercentualTributosSimples ?? 0));
                break;
            default:
                Texto(tot, "indTotTrib", "0");
                break;
        }

        // IBS/CBS (Reforma Tributária): informado quando o serviço tem CST e cClassTrib.
        if (!string.IsNullOrWhiteSpace(s.CstIbsCbs) && !string.IsNullOrWhiteSpace(s.ClassificacaoTributariaIbsCbs))
        {
            var ibs = Filho(inf, "IBSCBS");
            if (!string.IsNullOrWhiteSpace(s.IndicadorOperacaoIbsCbs)) Texto(ibs, "cIndOp", s.IndicadorOperacaoIbsCbs!);
            var tribIbs = Filho(Filho(ibs, "valores"), "trib");
            Texto(tribIbs, "CST", s.CstIbsCbs!);
            Texto(tribIbs, "cClassTrib", s.ClassificacaoTributariaIbsCbs!);
        }
        return doc;
    }

    /// <summary>Regras de negócio oficiais que o próprio sistema consegue verificar antes do envio.</summary>
    public static List<string> Verificar(DadosDps d, ParametrosGeracaoDps p)
    {
        var erros = new List<string>();
        var serie = int.TryParse(d.Serie, NumberStyles.None, CultureInfo.InvariantCulture, out var sv) ? sv : -1;
        if (serie is < LeiauteDps.SerieMinimaApi or > LeiauteDps.SerieMaximaApi)
            erros.Add($"Série {d.Serie} fora da faixa de aplicativo próprio (1 a 49999) — E0010.");
        if (string.IsNullOrWhiteSpace(d.Prestador.Endereco.CodigoMunicipio))
            erros.Add("Informe o código IBGE do município do emissor.");
        var hojeBrasilia = DateOnly.FromDateTime(Formatos.ParaBrasilia(p.DataHoraEmissao).DateTime);
        if (d.DataCompetencia > hojeBrasilia)
            erros.Add($"A data de competência ({d.DataCompetencia:dd/MM/yyyy}) não pode ser posterior à data de emissão — E0015.");
        var s = d.Servico;
        if (string.IsNullOrWhiteSpace(s.CodigoTributacaoNacional)) erros.Add("Informe o código de tributação nacional do serviço.");
        if (string.IsNullOrWhiteSpace(s.CodigoMunicipioPrestacao)) erros.Add("Informe o município de prestação do serviço.");
        if (!string.IsNullOrWhiteSpace(s.CodigoTributacaoMunicipal) && !(s.CodigoTributacaoMunicipal.Length == 3 && s.CodigoTributacaoMunicipal.All(char.IsAsciiDigit)))
            erros.Add("No leiaute nacional, o código de tributação municipal tem 3 dígitos.");
        if (!string.IsNullOrWhiteSpace(s.CstIbsCbs) && string.IsNullOrWhiteSpace(s.CodigoNbs))
            erros.Add("Com IBS/CBS informado, o código NBS é obrigatório — E0322.");
        if (s.IssRetido && s.AliquotaIss is null)
            erros.Add("Com ISS retido pelo tomador, informe a alíquota do ISS no serviço — E0621.");
        if (s.AliquotaIss is > 5) erros.Add("A alíquota do ISS não pode ser superior a 5% — E0595.");
        if (d.Prestador.OpcaoSimplesNacional == OpcaoSimplesNacional.MeEpp)
        {
            if (d.Prestador.TotaisTributos != TipoTotaisTributos.PercentualSimplesNacional)
                erros.Add("Para ME/EPP, configure no emissor o percentual aproximado de tributos do Simples Nacional (indTotTrib não é permitido — E0712).");
            if (d.Prestador.RegimeApuracaoSimples == RegimeApuracaoSimples.TributosFederaisEMunicipalPeloSimples
                && d.Prestador.RegimeEspecialTributacao != RegimeEspecialTributacao.Nenhum)
                erros.Add("Com apuração federal e municipal pelo Simples, o regime especial deve ser \"Nenhum\" — E0175.");
        }
        else if (d.Prestador.TotaisTributos == TipoTotaisTributos.NaoInformado)
        {
            erros.Add("Configure no emissor como informar os totais aproximados de tributos (Lei 12.741/2012).");
        }
        return erros;
    }

    private static bool EnderecoCompleto(Endereco e) =>
        new[] { e.CodigoMunicipio, e.Cep, e.Logradouro, e.Numero, e.Bairro }.All(x => !string.IsNullOrWhiteSpace(x));

    private static void Documento(XmlElement pai, string documento)
    {
        var d = DocumentoFiscal.Normalizar(documento);
        Texto(pai, d.Length == 11 ? "CPF" : "CNPJ", d);
    }

    private static string Limitar(string s, int max) => s.Length > max ? s[..max] : s;

    private static XmlElement Filho(XmlElement pai, string nome)
    {
        var el = pai.OwnerDocument.CreateElement(nome, LeiauteDps.Namespace);
        pai.AppendChild(el);
        return el;
    }

    private static void Texto(XmlElement pai, string nome, string valor) => Filho(pai, nome).InnerText = valor;
}

public enum AlgoritmoAssinatura
{
    /// <summary>RSA-SHA1 + digest SHA-1: único documentado (Manual Integrado, item 6.1.4).</summary>
    Sha1,
    /// <summary>RSA-SHA256 + digest SHA-256: aceitação a confirmar na Produção Restrita.</summary>
    Sha256,
}

/// <summary>Assinatura XMLDSig "enveloped" sobre infDPS (Reference URI = #Id), com o certificado no KeyInfo.</summary>
public static class AssinadorDps
{
    public static void Assinar(XmlDocument doc, X509Certificate2 certificado, AlgoritmoAssinatura algoritmo = AlgoritmoAssinatura.Sha1)
    {
        var rsa = certificado.GetRSAPrivateKey() ?? throw new ErroNegocio("O certificado não tem chave privada RSA.");
        var inf = (XmlElement)doc.GetElementsByTagName("infDPS", LeiauteDps.Namespace)[0]!;
        var id = inf.GetAttribute("Id");

        var signed = new SignedXml(doc) { SigningKey = rsa };
        signed.SignedInfo!.CanonicalizationMethod = SignedXml.XmlDsigC14NTransformUrl;
        signed.SignedInfo.SignatureMethod = algoritmo == AlgoritmoAssinatura.Sha1 ? SignedXml.XmlDsigRSASHA1Url : SignedXml.XmlDsigRSASHA256Url;
        var referencia = new Reference("#" + id)
        {
            DigestMethod = algoritmo == AlgoritmoAssinatura.Sha1 ? SignedXml.XmlDsigSHA1Url : SignedXml.XmlDsigSHA256Url,
        };
        referencia.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        referencia.AddTransform(new XmlDsigC14NTransform());
        signed.AddReference(referencia);
        var keyInfo = new KeyInfo();
        keyInfo.AddClause(new KeyInfoX509Data(certificado)); // somente X509Certificate
        signed.KeyInfo = keyInfo;
        signed.ComputeSignature();

        doc.DocumentElement!.AppendChild(doc.ImportNode(signed.GetXml(), true)); // irmã de infDPS, sem prefixo
    }

    /// <summary>Confere a assinatura com o certificado do próprio KeyInfo (uso em testes e diagnóstico).</summary>
    public static bool Verificar(XmlDocument doc)
    {
        var assinatura = (XmlElement?)doc.GetElementsByTagName("Signature", SignedXml.XmlDsigNamespaceUrl)[0];
        if (assinatura is null) return false;
        var signed = new SignedXmlComId(doc);
        signed.LoadXml(assinatura);
        var cert = signed.KeyInfo.OfType<KeyInfoX509Data>().SelectMany(k => (k.Certificates ?? new System.Collections.ArrayList()).Cast<X509Certificate2>()).First();
        return signed.CheckSignature(cert, verifySignatureOnly: true);
    }

    /// <summary>Resolve o atributo "Id" (com I maiúsculo) usado pelo leiaute.</summary>
    private sealed class SignedXmlComId(XmlDocument doc) : SignedXml(doc)
    {
        public override XmlElement? GetIdElement(XmlDocument? document, string idValue) =>
            base.GetIdElement(document, idValue)
            ?? document?.SelectSingleNode($"//*[@Id='{idValue}']") as XmlElement;
    }
}

/// <summary>Validação do XML contra os esquemas XSD oficiais embutidos no sistema.</summary>
public static class ValidadorEsquemaDps
{
    private static readonly Lazy<XmlSchemaSet> _esquemas = new(Carregar);

    public static List<string> Validar(XmlDocument doc)
    {
        var erros = new List<string>();
        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = _esquemas.Value, DtdProcessing = DtdProcessing.Prohibit };
        settings.ValidationEventHandler += (_, e) => erros.Add($"{e.Severity}: {e.Message}");
        using var reader = XmlReader.Create(new StringReader(doc.OuterXml), settings);
        while (reader.Read()) { }
        return erros;
    }

    private static XmlSchemaSet Carregar()
    {
        var set = new XmlSchemaSet { XmlResolver = new ResolvedorEmbutido() };
        using var dps = Abrir("DPS_v1.02.xsd");
        set.Add(LeiauteDps.Namespace, XmlReader.Create(dps, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = new ResolvedorEmbutido() },
            "embutido:///DPS_v1.02.xsd"));
        set.Compile();
        return set;
    }

    internal static Stream Abrir(string nome) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream("NfseNacional.Esquemas." + nome)
        ?? throw new InvalidOperationException($"Esquema {nome} não embutido.");

    private sealed class ResolvedorEmbutido : XmlResolver
    {
        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) => Abrir(Path.GetFileName(absoluteUri.AbsolutePath));
        public override Uri ResolveUri(Uri? baseUri, string? relativeUri) => new("embutido:///" + Path.GetFileName(relativeUri ?? ""));
    }
}

/// <summary>Compactação GZip + Base64 do XML (padrão de transporte da NFS-e Nacional).</summary>
public static class CodificacaoDps
{
    public static string GZipBase64(XmlDocument doc)
    {
        // UTF-8 sem BOM (E1229) e sem prefixos de namespace (E1228).
        var bytes = new UTF8Encoding(false).GetBytes(doc.OuterXml);
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true)) gz.Write(bytes);
        return Convert.ToBase64String(ms.ToArray());
    }

    public static string DecodificarGZipBase64(string base64)
    {
        using var entrada = new MemoryStream(Convert.FromBase64String(base64));
        using var gz = new GZipStream(entrada, CompressionMode.Decompress);
        using var leitor = new StreamReader(gz, Encoding.UTF8);
        return leitor.ReadToEnd();
    }
}
