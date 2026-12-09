using System.Globalization;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;
using System.Xml.Schema;
using HelpNfse.Core.Provedores.NfseNacional;
using HelpNfse.Core.Provedores;
using HelpNfse.Core.Servicos;

namespace HelpNfse.Tests.Infra;

/// <summary>
/// Monta uma NFS-e FICTÍCIA no leiaute 1.02 (Produção Restrita), embrulhando uma DPS gerada e assinada pelo sistema.
/// Os dados são inventados (CNPJ de teste, nomes genéricos): nenhum documento real de cliente entra nos testes.
/// O resultado é validado contra o esquema oficial NFSe_v1.02.xsd.
/// </summary>
public static class NfseFicticia
{
    public const string Chave = "35016082211222333000181000000000013226120000112345";

    public sealed class Opcoes
    {
        public string Numero { get; set; } = "132";
        public bool ComIbsCbs { get; set; } = true;
        public string? XOutInf { get; set; }
        public Action<XmlElement, Func<XmlElement, string, string, XmlElement>>? AjustarValores { get; set; }
    }

    public static string Gerar(DadosDps dados, Opcoes? opcoes = null)
    {
        opcoes ??= new Opcoes();
        using var cert = NfseNacionalXmlTests.CertificadoDeTeste();
        var dps = GeradorXmlDps.Gerar(dados, new ParametrosGeracaoDps("2", "help-nfse-1.0",
            new DateTimeOffset(2026, 12, 3, 18, 0, 0, TimeSpan.Zero)));
        AssinadorDps.Assinar(dps, cert);

        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.AppendChild(doc.CreateXmlDeclaration("1.0", "UTF-8", null));
        var nfse = doc.CreateElement("NFSe", LeiauteDps.Namespace);
        nfse.SetAttribute("versao", "1.02");
        doc.AppendChild(nfse);
        var inf = Filho(nfse, "infNFSe");
        inf.SetAttribute("Id", "NFS" + Chave);

        Texto(inf, "xLocEmi", "Americana");
        Texto(inf, "xLocPrestacao", "Americana");
        Texto(inf, "nNFSe", opcoes.Numero);
        Texto(inf, "cLocIncid", "3501608");
        Texto(inf, "xLocIncid", "Americana");
        Texto(inf, "xTribNac", "Vigilância, segurança ou monitoramento de bens, pessoas e semoventes.");
        Texto(inf, "xNBS", "Serviços de monitoramento de sistemas de segurança");
        Texto(inf, "verAplic", "SefinNac_Pre_1.5.0");
        Texto(inf, "ambGer", "2");
        Texto(inf, "tpEmis", "1");
        Texto(inf, "procEmi", "1");
        Texto(inf, "cStat", "100");
        Texto(inf, "dhProc", "2026-12-03T15:00:05-03:00");
        Texto(inf, "nDFSe", "12345");

        var emit = Filho(inf, "emit");
        Texto(emit, "CNPJ", dados.Prestador.Cnpj);
        Texto(emit, "xNome", dados.Prestador.RazaoSocial);
        var ender = Filho(emit, "enderNac");
        Texto(ender, "xLgr", "Avenida de Teste");
        Texto(ender, "nro", "100");
        Texto(ender, "xBairro", "Jardim Exemplo");
        Texto(ender, "cMun", "3501608");
        Texto(ender, "UF", "SP");
        Texto(ender, "CEP", "13465000");
        Texto(emit, "fone", "19999990000");
        Texto(emit, "email", "financeiro@exemplo.invalid");

        var valores = Filho(inf, "valores");
        if (opcoes.AjustarValores is { } ajustar) ajustar(valores, Texto);
        else
        {
            Texto(valores, "vBC", V(dados.Valor));
            Texto(valores, "pAliqAplic", "2.00");
            Texto(valores, "vISSQN", V(Math.Round(dados.Valor * 0.02m, 2)));
            Texto(valores, "vTotalRet", "0.00");
            Texto(valores, "vLiq", V(dados.Valor));
        }
        if (opcoes.XOutInf is { } outInf) Texto(inf, "xOutInf", outInf);

        if (opcoes.ComIbsCbs)
        {
            var ibs = Filho(inf, "IBSCBS");
            Texto(ibs, "cLocalidadeIncid", "3501608");
            Texto(ibs, "xLocalidadeIncid", "Americana");
            var v = Filho(ibs, "valores");
            Texto(v, "vBC", V(dados.Valor - Math.Round(dados.Valor * 0.02m, 2)));
            var uf = Filho(v, "uf");
            Texto(uf, "pIBSUF", "0.10");
            Texto(uf, "pAliqEfetUF", "0.10");
            var mun = Filho(v, "mun");
            Texto(mun, "pIBSMun", "0.00");
            Texto(mun, "pAliqEfetMun", "0.00");
            var fed = Filho(v, "fed");
            Texto(fed, "pCBS", "0.90");
            Texto(fed, "pAliqEfetCBS", "0.90");
            var tot = Filho(ibs, "totCIBS");
            Texto(tot, "vTotNF", V(dados.Valor));
            var gIbs = Filho(tot, "gIBS");
            Texto(gIbs, "vIBSTot", "0.15");
            Texto(Filho(gIbs, "gIBSUFTot"), "vIBSUF", "0.15");
            Texto(Filho(gIbs, "gIBSMunTot"), "vIBSMun", "0.00");
            Texto(Filho(tot, "gCBS"), "vCBS", "1.34");
        }

        inf.AppendChild(doc.ImportNode(dps.DocumentElement!, true));
        AssinarInfNfse(doc, cert);

        var erros = Validar(doc);
        if (erros.Count > 0) throw new InvalidOperationException("NFS-e fictícia fora do XSD: " + string.Join(" | ", erros));
        return doc.OuterXml;
    }

    public static List<string> Validar(XmlDocument doc)
    {
        var erros = new List<string>();
        var settings = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = Esquemas.Value, DtdProcessing = DtdProcessing.Prohibit };
        settings.ValidationEventHandler += (_, e) => erros.Add($"{e.Severity}: {e.Message}");
        using var reader = XmlReader.Create(new StringReader(doc.OuterXml), settings);
        while (reader.Read()) { }
        return erros;
    }

    private static readonly Lazy<XmlSchemaSet> Esquemas = new(() =>
    {
        var resolvedor = new ResolvedorEmbutido();
        var set = new XmlSchemaSet { XmlResolver = resolvedor };
        set.Add(LeiauteDps.Namespace, XmlReader.Create(Abrir("NFSe_v1.02.xsd"),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = resolvedor }, "embutido:///NFSe_v1.02.xsd"));
        set.Compile();
        return set;
    });

    private static Stream Abrir(string nome) =>
        typeof(LeiauteDps).Assembly.GetManifestResourceStream("NfseNacional.Esquemas." + nome)
        ?? throw new InvalidOperationException($"Esquema {nome} não embutido.");

    private sealed class ResolvedorEmbutido : XmlResolver
    {
        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) => Abrir(Path.GetFileName(absoluteUri.AbsolutePath));
        public override Uri ResolveUri(Uri? baseUri, string? relativeUri) => new("embutido:///" + Path.GetFileName(relativeUri ?? ""));
    }

    private static void AssinarInfNfse(XmlDocument doc, X509Certificate2 cert)
    {
        var signed = new SignedXml(doc) { SigningKey = cert.GetRSAPrivateKey() };
        signed.SignedInfo!.CanonicalizationMethod = SignedXml.XmlDsigC14NTransformUrl;
        signed.SignedInfo.SignatureMethod = SignedXml.XmlDsigRSASHA1Url;
        var referencia = new Reference("#NFS" + Chave) { DigestMethod = SignedXml.XmlDsigSHA1Url };
        referencia.AddTransform(new XmlDsigEnvelopedSignatureTransform());
        referencia.AddTransform(new XmlDsigC14NTransform());
        signed.AddReference(referencia);
        var keyInfo = new KeyInfo();
        keyInfo.AddClause(new KeyInfoX509Data(cert));
        signed.KeyInfo = keyInfo;
        signed.ComputeSignature();
        doc.DocumentElement!.AppendChild(doc.ImportNode(signed.GetXml(), true));
    }

    private static string V(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    private static XmlElement Filho(XmlElement pai, string nome)
    {
        var el = pai.OwnerDocument.CreateElement(nome, LeiauteDps.Namespace);
        pai.AppendChild(el);
        return el;
    }

    private static XmlElement Texto(XmlElement pai, string nome, string valor)
    {
        var el = Filho(pai, nome);
        el.InnerText = valor;
        return el;
    }
}
