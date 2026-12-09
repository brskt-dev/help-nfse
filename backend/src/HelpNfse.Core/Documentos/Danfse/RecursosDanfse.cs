using System.Collections.Frozen;
using System.Reflection;
using QuestPDF.Drawing;

namespace HelpNfse.Core.Documentos.Danfse;

/// <summary>
/// Recursos embutidos do DANFSe: logomarca oficial da NFS-e, fontes Liberation Sans (métricas compatíveis com
/// Arial/Microsoft Sans Serif, licença OFL) e a tabela de municípios do IBGE. Ver Recursos/LEIAME.md.
/// </summary>
public static class RecursosDanfse
{
    public const string Fonte = "Liberation Sans";

    private static readonly Lazy<byte[]> _logo = new(() => Ler("nfse-logo-horizontal.png"));
    private static readonly Lazy<FrozenDictionary<string, (string Nome, string Uf)>> _municipios = new(CarregarMunicipios);
    private static readonly Lazy<bool> _fontes = new(() =>
    {
        foreach (var arquivo in new[] { "LiberationSans-Regular.ttf", "LiberationSans-Bold.ttf" })
        {
            using var s = Abrir(arquivo);
            FontManager.RegisterFontFromStream(s);
        }
        return true;
    });

    public static byte[] Logo => _logo.Value;

    /// <summary>Registra as fontes no QuestPDF (uma vez por processo).</summary>
    public static void GarantirFontes() => _ = _fontes.Value;

    /// <summary>Nome e UF do município pelo código IBGE de 7 dígitos; null se não constar da tabela.</summary>
    public static (string Nome, string Uf)? Municipio(string? codigoIbge) =>
        codigoIbge is not null && _municipios.Value.TryGetValue(codigoIbge, out var m) ? m : null;

    private static FrozenDictionary<string, (string, string)> CarregarMunicipios()
    {
        using var leitor = new StreamReader(Abrir("municipios-ibge.tsv"));
        var mapa = new Dictionary<string, (string, string)>(5600);
        while (leitor.ReadLine() is { } linha)
        {
            var partes = linha.Split('\t');
            if (partes.Length == 3) mapa[partes[0]] = (partes[1], partes[2]);
        }
        return mapa.ToFrozenDictionary();
    }

    private static byte[] Ler(string nome)
    {
        using var s = Abrir(nome);
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    private static Stream Abrir(string nome) =>
        Assembly.GetExecutingAssembly().GetManifestResourceStream("Danfse." + nome)
        ?? throw new InvalidOperationException($"Recurso do DANFSe {nome} não embutido.");
}
