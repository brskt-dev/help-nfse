using System.Globalization;
using System.IO.Compression;
using System.Text;
using HelpNfse.Core.Dados;
using HelpNfse.Core.Documentos.Danfse;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HelpNfse.Core.Documentos;

public sealed record ArquivoGerado(string Nome, string TipoConteudo, byte[] Conteudo);

/// <summary>
/// Documentos das notas emitidas, gerados sob demanda a partir dos dados congelados da nota:
/// DANFSe (NT 008) a partir do XML autorizado da NFS-e, ou o PDF de simulação; e o ZIP do mês de emissão.
/// Os endpoints que expõem estes arquivos exigem autenticação (política padrão da API).
/// </summary>
public sealed class DocumentosServico(AppDbContext db, TimeProvider relogio, ILogger<DocumentosServico> log)
{
    public async Task<ArquivoGerado> PdfAsync(long notaId, CancellationToken ct)
    {
        var n = await db.Notas.AsNoTracking().Include(x => x.Tentativas).SingleOrDefaultAsync(x => x.Id == notaId, ct)
                ?? throw ErroNegocio.NaoEncontrado("Nota");
        return Pdf(n);
    }

    public async Task<ArquivoGerado> XmlAsync(long notaId, CancellationToken ct)
    {
        var n = await db.Notas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == notaId, ct) ?? throw ErroNegocio.NaoEncontrado("Nota");
        if (n.XmlAutorizado is null)
            throw new ErroNegocio(n.EmissaoSimulada
                ? "Notas simuladas não possuem XML fiscal."
                : "XML autorizado não disponível para esta nota.", 404);
        return Xml(n);
    }

    /// <summary>
    /// ZIP com todas as notas emitidas no mês de emissão: DANFSe + XML de cada NFS-e (ou o PDF de simulação).
    /// Notas emitidas sem XML autorizado guardado entram na lista "LEIA-ME.txt" em vez de serem omitidas em silêncio.
    /// </summary>
    public async Task<ArquivoGerado> ZipDoMesAsync(int ano, int mes, CancellationToken ct)
    {
        if (mes is < 1 or > 12) throw new ErroNegocio("Mês inválido.");
        var notas = await db.Notas.AsNoTracking().Include(x => x.Tentativas)
            .Where(x => x.Competencia!.Ano == ano && x.Competencia.Mes == mes && x.Situacao == SituacaoNota.Emitida)
            .OrderBy(x => x.EmitidaEm).ThenBy(x => x.Id)
            .ToListAsync(ct);
        if (notas.Count == 0) throw new ErroNegocio($"Nenhuma nota emitida em {mes:00}/{ano}.", 404);

        var semXml = new List<Nota>();
        var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var n in notas)
            {
                if (!n.EmissaoSimulada && n.XmlAutorizado is null)
                {
                    semXml.Add(n);
                    continue;
                }
                Adicionar(zip, nomes, Pdf(n));
                if (n.XmlAutorizado is not null) Adicionar(zip, nomes, Xml(n));
            }
            if (semXml.Count > 0)
            {
                var texto = new StringBuilder()
                    .AppendLine($"Notas emitidas em {mes:00}/{ano} sem XML autorizado guardado (DANFSe não gerado):")
                    .AppendLine();
                foreach (var n in semXml)
                    texto.AppendLine($"- NFS-e {n.NumeroNfse} · {n.Tomador.Nome} · chave {n.ChaveAcesso}");
                texto.AppendLine().AppendLine("Consulte essas notas no Portal Nacional da NFS-e pela chave de acesso.");
                Adicionar(zip, nomes, new ArquivoGerado("LEIA-ME.txt", "text/plain", Encoding.UTF8.GetBytes(texto.ToString())));
            }
        }
        log.LogInformation("ZIP das notas emitidas de {Mes:00}/{Ano}: {Notas} notas, {SemXml} sem XML", mes, ano, notas.Count, semXml.Count);
        return new ArquivoGerado($"NFS-e emitidas {ano}-{mes:00}.zip", "application/zip", ms.ToArray());
    }

    private ArquivoGerado Pdf(Nota n)
    {
        if (n.Situacao != SituacaoNota.Emitida)
            throw new ErroNegocio("O documento só está disponível para notas emitidas.", 404);
        if (n.EmissaoSimulada)
            return new ArquivoGerado($"SIMULACAO-sem-validade-fiscal-{n.NumeroNfse}.pdf", "application/pdf",
                GeradorPdf.GerarSimulacao(n, n.Tentativas, relogio.GetUtcNow()));
        if (n.XmlAutorizado is null)
            throw new ErroNegocio("O DANFSe é gerado a partir do XML autorizado da NFS-e, que não está disponível para esta nota. "
                                  + "Consulte a nota no Portal Nacional da NFS-e pela chave de acesso.", 404);
        return new ArquivoGerado(NomeBase(n) + ".pdf", "application/pdf", GeradorDanfse.Gerar(n.XmlAutorizado));
    }

    private static ArquivoGerado Xml(Nota n) =>
        new(NomeBase(n) + ".xml", "application/xml", Encoding.UTF8.GetBytes(n.XmlAutorizado!));

    /// <summary>
    /// "NFS-e 132 - Nome do Tomador", só com caracteres ASCII seguros: sem acentos (nomes com acento chegam como
    /// "download" em alguns navegadores e aparecem trocados em descompactadores antigos) e sem caracteres inválidos.
    /// </summary>
    public static string NomeBase(Nota n)
    {
        var tomador = LimparNomeArquivo(n.Tomador.Nome);
        if (tomador.Length > 60) tomador = tomador[..60].TrimEnd();
        var numero = LimparNomeArquivo(n.NumeroNfse ?? n.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return tomador.Length == 0 ? $"NFS-e {numero}" : $"NFS-e {numero} - {tomador}";
    }

    private static string LimparNomeArquivo(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var semAcento = new string(s.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        const string invalidos = "\\/:*?\"<>|";
        var limpo = new string(semAcento.Select(c => c is < ' ' or > '~' || invalidos.Contains(c) ? ' ' : c).ToArray());
        return string.Join(' ', limpo.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');
    }

    private static void Adicionar(ZipArchive zip, HashSet<string> nomes, ArquivoGerado arquivo)
    {
        var nome = arquivo.Nome;
        for (var i = 2; !nomes.Add(nome); i++)
            nome = $"{Path.GetFileNameWithoutExtension(arquivo.Nome)} ({i}){Path.GetExtension(arquivo.Nome)}";
        var entrada = zip.CreateEntry(nome, CompressionLevel.Optimal);
        using var s = entrada.Open();
        s.Write(arquivo.Conteudo);
    }
}
