using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HelpNfse.Core.Documentos.Danfse;

/// <summary>
/// Gera o DANFSe v2.0 (Documento Auxiliar da NFS-e) em PDF, conforme a NT 008 v1.02 e o modelo do Anexo I:
/// página única A4 retrato, margens de 0,2 cm, borda da página de 1 ponto, divisórias de blocos de 0,5 ponto,
/// sombreamento cinza 5% no cabeçalho, nos títulos dos blocos e nos campos "Emitente da NFS-e" e
/// "Valor Líquido da NFS-e + IBS/CBS". O canhoto (opcional) não é impresso.
/// Fontes: Liberation Sans no lugar de Arial/Microsoft Sans Serif (métricas equivalentes; ver Recursos/LEIAME.md).
/// </summary>
public static class GeradorDanfse
{
    public const string AvisoHomologacao = "NFS-e SEM VALIDADE JURÍDICA";

    private static readonly Color Sombra = Color.FromHex("#F2F2F2"); // cinza claro, 5% de densidade
    private static readonly Color Vermelho = Color.FromHex("#ED1C24"); // M100/Y100
    private const float Divisoria = 0.5f, Borda = 1f, Respiro = 2f;
    /// <summary>Limite de linhas dos quadros de texto livre, para garantir a página única (item 2.2).</summary>
    private const int LinhasDescricao = 22, LinhasInformacoes = 16;

    static GeradorDanfse()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static byte[] Gerar(string xmlAutorizado) => Gerar(LeitorDanfse.Ler(xmlAutorizado));

    public static byte[] Gerar(DadosDanfse d)
    {
        RecursosDanfse.GarantirFontes();
        var qr = QrCode(d.UrlConsulta);

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(0.2f, Unit.Centimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontFamily(RecursosDanfse.Fonte).FontSize(7).FontColor(Colors.Black).LineHeight(1.05f));

            page.Content().Border(Borda).Column(c =>
            {
                c.Item().Element(e => Cabecalho(e, d));
                Bloco(c, b => Identificacao(b, d, qr));
                Parte(c, "PRESTADOR / FORNECEDOR", d.Prestador, null, b =>
                    Linha(b, (1, Campo("Simples Nacional na Data de Competência", d.SimplesNacional)),
                        (3, Campo("Regime de Apuração Tributária pelo SN", d.RegimeApuracaoSn))));
                Parte(c, "TOMADOR / ADQUIRENTE", d.Tomador, "TOMADOR/ADQUIRENTE DA OPERAÇÃO NÃO IDENTIFICADO NA NFS-e");
                Parte(c, "DESTINATÁRIO DA OPERAÇÃO", d.Destinatario, d.DestinatarioEhTomador
                    ? "O DESTINATÁRIO É O PRÓPRIO TOMADOR/ADQUIRENTE DA OPERAÇÃO"
                    : "DESTINATÁRIO DA OPERAÇÃO NÃO IDENTIFICADO NA NFS-e");
                Parte(c, "INTERMEDIÁRIO DA OPERAÇÃO", d.Intermediario, "INTERMEDIÁRIO DA OPERAÇÃO NÃO IDENTIFICADO NA NFS-e");
                Bloco(c, b => Servico(b, d));
                if (d.Issqn is { } iss) Bloco(c, b => Issqn(b, iss));
                else Mensagem(c, "TRIBUTAÇÃO MUNICIPAL (ISSQN) - OPERAÇÃO NÃO SUJEITA AO ISSQN");
                Bloco(c, b => Federal(b, d));
                Bloco(c, b => IbsCbs(b, d));
                Bloco(c, b => Totais(b, d));
                c.Item().Extend().BorderTop(Divisoria).PaddingHorizontal(0.1f, Unit.Centimetre).PaddingTop(Respiro).Column(b =>
                {
                    b.Item().Text("INFORMAÇÕES COMPLEMENTARES").FontSize(7).Bold();
                    if (d.InformacoesComplementares != LeitorDanfse.Traco)
                        b.Item().PaddingTop(1).Text(d.InformacoesComplementares).ClampLines(LinhasInformacoes);
                    b.Item().PaddingTop(1).Text(d.TotaisTributos);
                });
            });
        }))
        .WithMetadata(new DocumentMetadata
        {
            Title = $"DANFSe {d.NumeroNfse}",
            Subject = $"Documento Auxiliar da NFS-e - chave {d.ChaveAcesso}",
            Creator = "help-nfse",
            Producer = "help-nfse",
        })
        .GeneratePdf();
    }

    private static void Cabecalho(IContainer e, DadosDanfse d) =>
        e.Background(Sombra).MinHeight(1.16f, Unit.Centimetre).PaddingHorizontal(0.1f, Unit.Centimetre).Row(r =>
        {
            r.RelativeItem().AlignMiddle().PaddingLeft(0.09f, Unit.Centimetre)
                .Width(4f, Unit.Centimetre).Image(RecursosDanfse.Logo).FitWidth();
            r.RelativeItem(2).AlignCenter().AlignMiddle().Column(c =>
            {
                c.Item().AlignCenter().Text("DANFSe v2.0").FontSize(9).Bold();
                c.Item().AlignCenter().Text("Documento Auxiliar da NFS-e").FontSize(9).Bold();
                if (d.Homologacao)
                    c.Item().AlignCenter().Text(AvisoHomologacao).FontSize(9).Bold().FontColor(Vermelho);
            });
            r.RelativeItem().AlignMiddle().PaddingVertical(Respiro).Column(c =>
            {
                if (d.Municipio is not null) c.Item().Text(d.Municipio).FontSize(8);
                c.Item().Text(d.AmbienteGerador).FontSize(6);
                c.Item().Text(d.TipoAmbiente).FontSize(6);
            });
        });

    private static void Identificacao(ColumnDescriptor b, DadosDanfse d, byte[] qr)
    {
        b.Item().Row(r =>
        {
            r.RelativeItem(3).Column(c =>
            {
                c.Item().Element(CampoIdentificacao("CHAVE DE ACESSO DA NFS-E", d.ChaveAcesso));
                c.Item().Row(l =>
                {
                    l.RelativeItem().Element(CampoIdentificacao("NÚMERO DA NFS-E", d.NumeroNfse));
                    l.RelativeItem().Element(CampoIdentificacao("COMPETÊNCIA DA NFS-E", d.Competencia));
                    l.RelativeItem().Element(CampoIdentificacao("DATA E HORA DA EMISSÃO DA NFS-E", d.EmissaoNfse));
                });
                c.Item().Row(l =>
                {
                    l.RelativeItem().Element(CampoIdentificacao("NÚMERO DA DPS", d.NumeroDps));
                    l.RelativeItem().Element(CampoIdentificacao("SÉRIE DA DPS", d.SerieDps));
                    l.RelativeItem().Element(CampoIdentificacao("DATA E HORA DA EMISSÃO DA DPS", d.EmissaoDps));
                });
                c.Item().Row(l =>
                {
                    l.RelativeItem().Element(CampoIdentificacao("EMITENTE DA NFS-E", d.Emitente, sombra: true));
                    l.RelativeItem().Element(CampoIdentificacao("SITUAÇÃO DA NFS-E", d.Situacao));
                    l.RelativeItem().Element(CampoIdentificacao("FINALIDADE", d.Finalidade));
                });
            });
            r.RelativeItem().PaddingTop(0.15f, Unit.Centimetre).Column(c =>
            {
                c.Item().AlignCenter().Width(1.8f, Unit.Centimetre).Height(1.8f, Unit.Centimetre).Image(qr).FitArea();
                c.Item().PaddingTop(Respiro).PaddingHorizontal(0.18f, Unit.Centimetre)
                    .Text("A autenticidade desta NFS-e pode ser verificada pela leitura deste código QR ou pela consulta da chave de acesso no portal nacional da NFS-e")
                    .FontSize(6).Justify();
            });
        });
    }

    private static void Parte(ColumnDescriptor c, string titulo, ParteDanfse? p, string? ausente,
        Action<ColumnDescriptor>? extra = null)
    {
        if (p is null)
        {
            Mensagem(c, ausente!);
            return;
        }
        Bloco(c, b =>
        {
            Linha(b, (1, Titulo(titulo)), (1, Campo("CNPJ / CPF / NIF", p.Documento)),
                (1, p.InscricaoMunicipal is null ? Vazio : Campo("Indicador Municipal (Inscrição)", p.InscricaoMunicipal)),
                (1, Campo("Telefone", p.Telefone)));
            Linha(b, (2, Campo("Nome / Nome Empresarial", p.Nome)), (1, Campo("Município / Sigla UF", p.MunicipioUf)),
                (1, Campo("Código IBGE / CEP", p.IbgeCep)));
            Linha(b, (2, Campo("Endereço", p.Endereco)), (2, Campo("E-mail", p.Email)));
            extra?.Invoke(b);
        });
    }

    private static void Servico(ColumnDescriptor b, DadosDanfse d)
    {
        Linha(b, (1, Titulo("SERVIÇO PRESTADO")), (1, Campo("Código de Tributação Nacional / Municipal", d.CodigoTributacao)),
            (1, Campo("Código da NBS", d.CodigoNbs)), (1, Campo("Local da Prestação / Sigla UF / País", d.LocalPrestacao)));
        b.Item().PaddingVertical(1).Text(d.DescricaoCodigo).ClampLines(3);
        b.Item().MinHeight(1.5f, Unit.Centimetre).PaddingBottom(Respiro).Column(c =>
        {
            c.Item().Text("Descrição do Serviço").FontSize(6).Bold();
            c.Item().Text(d.DescricaoServico).ClampLines(LinhasDescricao);
        });
    }

    private static void Issqn(ColumnDescriptor b, IssqnDanfse i)
    {
        Linha(b, (1, Titulo("TRIBUTAÇÃO MUNICIPAL (ISSQN)")), (1, Campo("Tipo de Tributação do ISSQN", i.TipoTributacao)),
            (2, Campo("Município / Sigla UF / País de Incidência do ISSQN", i.LocalIncidencia)));
        if (i.LinhaRegime is { } reg)
            Linha(b, (1, Campo("Regime Especial de Tributação do ISSQN", reg[0])), (1, Campo("Tipo de Imunidade do ISSQN", reg[1])),
                (1, Campo("Suspensão da Exigibilidade do ISSQN", reg[2])), (1, Campo("Número Processo Suspensão", reg[3])));
        if (i.LinhaBeneficio is { } ben)
            Linha(b, (1, Campo("Benefício Municipal", ben[0])), (1, Campo("Cálculo do BM", ben[1])),
                (1, Campo("Total Deduções/Reduções", ben[2])), (1, Campo("Desconto Incondicionado", ben[3])));
        Linha(b, (1, Campo("BC ISSQN", i.BaseCalculo)), (1, Campo("Alíquota Aplicada", i.AliquotaAplicada)),
            (1, Campo("Retenção do ISSQN", i.Retencao)), (1, Campo("ISSQN Apurado", i.IssqnApurado)));
    }

    private static void Federal(ColumnDescriptor b, DadosDanfse d)
    {
        Linha(b, (1, Titulo("TRIBUTAÇÃO FEDERAL (EXCETO CBS)")), (1, Campo("IRRF", d.Irrf)),
            (1, Campo("Contribuição Previdenciária - Retida", d.ContribuicaoPrevidenciaria)),
            (1, Campo("Contribuições Sociais - Retidas", d.ContribuicoesSociaisRetidas)));
        if (d.ImprimirPisCofins)
            Linha(b, (1, Campo("PIS - Débito Apuração Própria", d.PisProprio)), (1, Campo("COFINS - Débito Apuração Própria", d.CofinsProprio)),
                (2, Campo("Descrição Contrib. Sociais - Retidas", d.DescricaoContribuicoesSociais)));
    }

    private static void IbsCbs(ColumnDescriptor b, DadosDanfse d)
    {
        Linha(b, (1, Titulo("TRIBUTAÇÃO IBS / CBS")), (1, Campo("CST / cClassTrib", d.CstClassTrib)),
            (2, Campo("Indicador de Operação / Código IBGE Incidência / Município Incidência / Sigla UF", d.IndicadorOperacao)));
        Linha(b, (1, Campo("Exclusões e Reduções da Base de Cálculo", d.ExclusoesReducoes)),
            (1, Campo("Base de Cálculo Após Exclusões e Reduções", d.BaseCalculoIbsCbs)),
            (1, Campo("Red. Alíquota IBS / Red. Alíquota CBS", d.ReducoesAliquota)),
            (1, Campo("Alíquota - IBS UF / IBS Mun", d.AliquotasIbs)));
        Linha(b, (1, Campo("Alíq. Efetiva Municipal - IBS", d.AliquotaEfetivaMun)), (1, Campo("Valor Apurado Municipal - IBS", d.ValorIbsMun)),
            (1, Campo("Alíq. Efetiva Estadual - IBS", d.AliquotaEfetivaUf)), (1, Campo("Valor Apurado Estadual - IBS", d.ValorIbsUf)));
        Linha(b, (1, Campo("Valor Total Apurado - IBS", d.ValorIbsTotal)), (1, Campo("Alíquota - CBS", d.AliquotaCbs)),
            (1, Campo("Alíquota Efetiva - CBS", d.AliquotaEfetivaCbs)), (1, Campo("Valor Total Apurado - CBS", d.ValorCbs)));
    }

    private static void Totais(ColumnDescriptor b, DadosDanfse d)
    {
        Linha(b, (1, Titulo("VALOR TOTAL DA NFS-E")), (1, Campo("VALOR DA OPERAÇÃO / SERVIÇO", d.ValorServico, destaque: true)),
            (1, Campo("Desconto Incondicionado", d.DescontoIncondicionado)), (1, Campo("Desconto Condicionado", d.DescontoCondicionado)));
        Linha(b, (1, Campo("Total das Retenções (ISSQN / Federais)", d.TotalRetencoes)),
            (1, Campo("VALOR LÍQUIDO DA NFS-e", d.ValorLiquido, destaque: true)),
            (1, Campo("Total do IBS/CBS", d.TotalIbsCbs)),
            (1, Campo("VALOR LÍQUIDO DA NFS-e + IBS/CBS", d.ValorLiquidoMaisIbsCbs, destaque: true, sombra: true)));
    }

    // ---- elementos ----

    private static void Bloco(ColumnDescriptor c, Action<ColumnDescriptor> conteudo) =>
        c.Item().BorderTop(Divisoria).PaddingHorizontal(0.1f, Unit.Centimetre).PaddingVertical(1).Column(conteudo);

    /// <summary>Bloco reduzido a uma mensagem (itens 2.3.1 e 2.3.2; altura mínima de 0,32 cm).</summary>
    private static void Mensagem(ColumnDescriptor c, string texto) =>
        c.Item().BorderTop(Divisoria).MinHeight(0.32f, Unit.Centimetre).PaddingHorizontal(0.1f, Unit.Centimetre).AlignMiddle()
            .Text(texto).FontSize(7).Bold();

    private static void Linha(ColumnDescriptor b, params (int Colunas, Action<IContainer> Celula)[] celulas) =>
        b.Item().Row(r =>
        {
            foreach (var (colunas, celula) in celulas) r.RelativeItem(colunas).Element(celula);
        });

    private static Action<IContainer> Titulo(string titulo) => e =>
        e.Background(Sombra).PaddingVertical(Respiro).PaddingLeft(Respiro).Text(titulo).FontSize(7).Bold();

    private static Action<IContainer> Campo(string rotulo, string valor, bool destaque = false, bool sombra = false) => e =>
    {
        if (sombra) e = e.Background(Sombra);
        e.PaddingVertical(Respiro).PaddingHorizontal(Respiro).Column(c =>
        {
            c.Item().Text(rotulo).FontSize(destaque ? 7 : 6).Bold();
            c.Item().Text(valor);
        });
    };

    private static Action<IContainer> CampoIdentificacao(string rotulo, string valor, bool sombra = false) => e =>
    {
        if (sombra) e = e.Background(Sombra);
        e.PaddingVertical(Respiro).PaddingHorizontal(Respiro).Column(c =>
        {
            c.Item().Text(rotulo).FontSize(7).Bold();
            c.Item().Text(valor);
        });
    };

    private static void Vazio(IContainer e) { }

    private static byte[] QrCode(string url)
    {
        using var gerador = new QRCodeGenerator();
        using var dados = gerador.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(dados).GetGraphic(12);
    }
}
