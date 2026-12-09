using System.IO.Compression;
using System.Text;
using HelpNfse.Core.Documentos;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;
using HelpNfse.Tests.Infra;
using Microsoft.EntityFrameworkCore;

namespace HelpNfse.Tests;

/// <summary>Download individual (DANFSe ou PDF de simulação, XML) e ZIP das notas emitidas no mês.</summary>
public class DocumentosTests(PostgresServidor servidor) : TesteComBanco(servidor)
{
    /// <summary>Emite 3 notas no simulador e transforma duas em "reais": uma com XML autorizado fictício e outra sem XML.</summary>
    private async Task<(long Simulada, long Real, long RealSemXml, string Xml)> PrepararAsync()
    {
        var (compId, ids) = await A.PrepararProntasAsync(3);
        await A.SolicitarEmissaoAsync(compId);
        await A.ProcessarDisponiveisAsync();

        var xml = NfseFicticia.Gerar(NfseNacionalXmlTests.Dps());
        await using var db = A.NovoDb();
        var notas = await db.Notas.Where(n => ids.Contains(n.Id)).OrderBy(n => n.Id).ToListAsync();
        Assert.All(notas, n => Assert.Equal(SituacaoNota.Emitida, n.Situacao));
        notas[1].EmissaoSimulada = false;
        notas[1].NumeroNfse = "132";
        notas[1].ChaveAcesso = NfseFicticia.Chave;
        notas[1].XmlAutorizado = xml;
        notas[2].EmissaoSimulada = false;
        notas[2].NumeroNfse = "133";
        notas[2].XmlAutorizado = null;
        await db.SaveChangesAsync();
        return (notas[0].Id, notas[1].Id, notas[2].Id, xml);
    }

    private Task<ArquivoGerado> PdfAsync(long id) => A.Com<DocumentosServico, ArquivoGerado>(s => s.PdfAsync(id, default));

    [Fact]
    public async Task Pdf_da_nota_real_e_o_danfse_e_da_simulada_e_o_pdf_de_simulacao()
    {
        var (simulada, real, semXml, _) = await PrepararAsync();

        var danfse = await PdfAsync(real);
        Assert.Equal("NFS-e 132 - Cliente 01.pdf", danfse.Nome);
        Assert.Equal("application/pdf", danfse.TipoConteudo);
        Assert.Equal(1, DanfseTests.Paginas(danfse.Conteudo));

        var sim = await PdfAsync(simulada);
        Assert.StartsWith("SIMULACAO-sem-validade-fiscal-", sim.Nome);

        var erro = await Assert.ThrowsAsync<ErroNegocio>(() => PdfAsync(semXml));
        Assert.Equal(404, erro.Status);

        var detalheReal = await A.Com<NotaServico, NotaDetalheDto>(s => s.ObterAsync(real, default));
        var detalheSemXml = await A.Com<NotaServico, NotaDetalheDto>(s => s.ObterAsync(semXml, default));
        Assert.True(detalheReal.PdfDisponivel);
        Assert.True(detalheReal.XmlDisponivel);
        Assert.False(detalheSemXml.PdfDisponivel);

        var linhas = (await A.ObterAsync()).Linhas;
        Assert.True(linhas.Single(l => l.Id == real).XmlDisponivel);
        Assert.False(linhas.Single(l => l.Id == semXml).XmlDisponivel);
        Assert.False(linhas.Single(l => l.Id == simulada).XmlDisponivel);
    }

    [Fact]
    public async Task Zip_do_mes_traz_danfse_e_xml_das_reais_pdf_das_simuladas_e_lista_as_sem_xml()
    {
        var (simulada, _, _, xml) = await PrepararAsync();
        var numeroSimulada = (await A.NotaAsync(simulada)).NumeroNfse;

        var zip = await A.Com<DocumentosServico, ArquivoGerado>(s => s.ZipDoMesAsync(2026, 11, default));

        Assert.Equal("NFS-e emitidas 2026-11.zip", zip.Nome);
        Assert.Equal("application/zip", zip.TipoConteudo);
        using var arquivo = new ZipArchive(new MemoryStream(zip.Conteudo), ZipArchiveMode.Read);
        var nomes = arquivo.Entries.Select(e => e.FullName).Order().ToList();
        Assert.Equal(new[]
        {
            "LEIA-ME.txt",
            "NFS-e 132 - Cliente 01.pdf",
            "NFS-e 132 - Cliente 01.xml",
            $"SIMULACAO-sem-validade-fiscal-{numeroSimulada}.pdf",
        }.Order(), nomes);

        Assert.Equal(xml, Ler(arquivo, "NFS-e 132 - Cliente 01.xml"));
        var leiame = Ler(arquivo, "LEIA-ME.txt");
        Assert.Contains("NFS-e 133", leiame);
        Assert.Contains("Cliente 02", leiame);
        using var pdf = new MemoryStream();
        arquivo.GetEntry("NFS-e 132 - Cliente 01.pdf")!.Open().CopyTo(pdf);
        Assert.Equal(1, DanfseTests.Paginas(pdf.ToArray()));
    }

    [Fact]
    public async Task Zip_de_mes_sem_notas_emitidas_responde_404()
    {
        await A.PrepararProntasAsync(1); // pronta, mas não emitida
        var erro = await Assert.ThrowsAsync<ErroNegocio>(() =>
            A.Com<DocumentosServico, ArquivoGerado>(s => s.ZipDoMesAsync(2026, 11, default)));
        Assert.Equal(404, erro.Status);
    }

    [Fact]
    public void Nome_do_arquivo_nao_leva_caracteres_invalidos()
    {
        var n = new Nota { NumeroNfse = "77", Tomador = new DadosTomador { Documento = "", Nome = "  ACME/Filial: Sul*  \"Matriz\" " } };
        Assert.Equal("NFS-e 77 - ACME Filial Sul Matriz", DocumentosServico.NomeBase(n));
        n.Tomador.Nome = "Clínica São João — Ação & Cia.";
        Assert.Equal("NFS-e 77 - Clinica Sao Joao Acao & Cia", DocumentosServico.NomeBase(n));
    }

    private static string Ler(ZipArchive zip, string nome)
    {
        using var r = new StreamReader(zip.GetEntry(nome)!.Open(), Encoding.UTF8);
        return r.ReadToEnd();
    }
}
