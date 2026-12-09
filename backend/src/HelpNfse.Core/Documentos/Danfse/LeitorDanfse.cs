using System.Globalization;
using System.Xml;
using HelpNfse.Core.Provedores.NfseNacional;
using HelpNfse.Core.Servicos;
using HelpNfse.Core.Validacao;

namespace HelpNfse.Core.Documentos.Danfse;

/// <summary>Identificação de uma pessoa (prestador, tomador, destinatário ou intermediário) já formatada.</summary>
public sealed record ParteDanfse(
    string Documento,
    string? InscricaoMunicipal,
    string Telefone,
    string Nome,
    string MunicipioUf,
    string IbgeCep,
    string Endereco,
    string Email);

/// <summary>
/// Conteúdo do DANFSe, já formatado conforme a NT 008 (Anexo I). Campos sem informação no XML vêm como "-"
/// (item 2.4.5, nota 12). Blocos opcionais vêm nulos quando o XML não traz os dados.
/// </summary>
public sealed class DadosDanfse
{
    // Cabeçalho
    public required bool Homologacao { get; init; }
    /// <summary>"Município: Nome / UF". Nulo quando o item do código de tributação nacional é 99.</summary>
    public required string? Municipio { get; init; }
    public required string AmbienteGerador { get; init; }
    public required string TipoAmbiente { get; init; }

    // Identificação
    public required string ChaveAcesso { get; init; }
    public required string UrlConsulta { get; init; }
    public required string NumeroNfse { get; init; }
    public required string Competencia { get; init; }
    public required string EmissaoNfse { get; init; }
    public required string NumeroDps { get; init; }
    public required string SerieDps { get; init; }
    public required string EmissaoDps { get; init; }
    public required string Emitente { get; init; }
    public required string Situacao { get; init; }
    public required string Finalidade { get; init; }

    // Pessoas
    public required ParteDanfse Prestador { get; init; }
    public required string SimplesNacional { get; init; }
    public required string RegimeApuracaoSn { get; init; }
    public required ParteDanfse? Tomador { get; init; }
    public required ParteDanfse? Destinatario { get; init; }
    public required bool DestinatarioEhTomador { get; init; }
    public required ParteDanfse? Intermediario { get; init; }

    // Serviço
    public required string CodigoTributacao { get; init; }
    public required string CodigoNbs { get; init; }
    public required string LocalPrestacao { get; init; }
    public required string DescricaoCodigo { get; init; }
    public required string DescricaoServico { get; init; }

    // Tributação municipal (nulo = operação não sujeita ao ISSQN)
    public required IssqnDanfse? Issqn { get; init; }

    // Tributação federal
    public required string Irrf { get; init; }
    public required string ContribuicaoPrevidenciaria { get; init; }
    public required string ContribuicoesSociaisRetidas { get; init; }
    /// <summary>Linha de PIS/COFINS próprios: impressa para competência até 2026 (nota 6).</summary>
    public required bool ImprimirPisCofins { get; init; }
    public required string PisProprio { get; init; }
    public required string CofinsProprio { get; init; }
    public required string DescricaoContribuicoesSociais { get; init; }

    // IBS/CBS
    public required string CstClassTrib { get; init; }
    public required string IndicadorOperacao { get; init; }
    public required string ExclusoesReducoes { get; init; }
    public required string BaseCalculoIbsCbs { get; init; }
    public required string ReducoesAliquota { get; init; }
    public required string AliquotasIbs { get; init; }
    public required string AliquotaEfetivaMun { get; init; }
    public required string ValorIbsMun { get; init; }
    public required string AliquotaEfetivaUf { get; init; }
    public required string ValorIbsUf { get; init; }
    public required string ValorIbsTotal { get; init; }
    public required string AliquotaCbs { get; init; }
    public required string AliquotaEfetivaCbs { get; init; }
    public required string ValorCbs { get; init; }

    // Valor total
    public required string ValorServico { get; init; }
    public required string DescontoIncondicionado { get; init; }
    public required string DescontoCondicionado { get; init; }
    public required string TotalRetencoes { get; init; }
    public required string ValorLiquido { get; init; }
    public required string TotalIbsCbs { get; init; }
    public required string ValorLiquidoMaisIbsCbs { get; init; }

    // Informações complementares
    public required string InformacoesComplementares { get; init; }
    public required string TotaisTributos { get; init; }
}

public sealed class IssqnDanfse
{
    public required string TipoTributacao { get; init; }
    public required string LocalIncidencia { get; init; }
    /// <summary>Linha 2 (regime especial, imunidade, suspensão): nula se todos os campos faltam no XML (nota 5).</summary>
    public required string[]? LinhaRegime { get; init; }
    /// <summary>Linha 3 (benefício municipal, cálculo do BM, deduções, desconto): nula se todos faltam (nota 5).</summary>
    public required string[]? LinhaBeneficio { get; init; }
    public required string BaseCalculo { get; init; }
    public required string AliquotaAplicada { get; init; }
    public required string Retencao { get; init; }
    public required string IssqnApurado { get; init; }
}

/// <summary>
/// Lê o XML da NFS-e autorizada (leiaute 1.02) e produz o conteúdo do DANFSe conforme a NT 008 v1.02.
/// Só imprime informações que constam do XML (item 2.1). Os tamanhos de campo do item 2.4.5 são sugestões: textos livres
/// (nome, endereço, e-mail, descrições) são cortados com reticências nesses tamanhos para garantir a página única;
/// as descrições oficiais dos códigos saem completas, quebrando linha se preciso. Quando a DPS foi emitida pelo prestador (tpEmit = 1),
/// nome e endereço do prestador não vão na DPS; nesse caso vêm do grupo "emit" da própria NFS-e.
/// </summary>
public static class LeitorDanfse
{
    public const string UrlConsultaPublica = "https://www.nfse.gov.br/ConsultaPublica/?tpc=1&chave=";
    public const string Traco = "-";
    public const int LimiteDescricaoServico = 1300, LimiteInformacoes = 2000;

    public static DadosDanfse Ler(string xml)
    {
        var doc = new XmlDocument { XmlResolver = null };
        using (var leitor = XmlReader.Create(new StringReader(xml),
                   new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            doc.Load(leitor);
        var x = new Navegador(doc);

        var inf = x.No(doc, "NFSe/infNFSe") ?? throw new ErroNegocio("O XML autorizado não é uma NFS-e do padrão nacional.", 422);
        var dps = x.No(inf, "DPS/infDPS") ?? throw new ErroNegocio("O XML autorizado não contém a DPS.", 422);
        var emit = x.No(inf, "emit");
        var prest = x.No(dps, "prest");
        var regTrib = x.No(prest, "regTrib");
        var serv = x.No(dps, "serv");
        var valoresDps = x.No(dps, "valores");
        var tribMun = x.No(valoresDps, "trib/tribMun");
        var tribFed = x.No(valoresDps, "trib/tribFed");
        var pisCofins = x.No(tribFed, "piscofins");
        var valoresNfse = x.No(inf, "valores");
        var ibsDps = x.No(dps, "IBSCBS");
        var ibsNfse = x.No(inf, "IBSCBS");
        var ibsValores = x.No(ibsNfse, "valores");
        var ibsTotais = x.No(ibsNfse, "totCIBS");

        // Chave de acesso = Id da infNFSe sem o prefixo "NFS".
        var id = ((XmlElement)inf).GetAttribute("Id");
        var chave = id.StartsWith("NFS", StringComparison.Ordinal) ? id[3..] : id;
        var tpAmb = x.T(dps, "tpAmb");
        var cTribNac = x.T(serv, "cServ/cTribNac");
        var dCompet = DateOnly.TryParseExact(x.T(dps, "dCompet"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dc) ? dc : (DateOnly?)null;

        // Cabeçalho: "Município: xLocEmi / UF do emitente"; não exibir quando o item do código de tributação for 99.
        var ufEmit = x.T(emit, "enderNac/UF");
        string? municipio = cTribNac?.StartsWith("99", StringComparison.Ordinal) == true
            ? null
            : $"Município: {Ou(x.T(inf, "xLocEmi"))} / {Ou(ufEmit)}";

        // Prestador: DPS/prest e, na falta (tpEmit = 1), o grupo emit da NFS-e.
        var prestador = Parte(x, prest, emit, comInscricao: true);

        // Tributação federal
        var tpRetPisCofins = x.T(pisCofins, "tpRetPisCofins");
        var vPis = x.D(pisCofins, "vPis");
        var vCofins = x.D(pisCofins, "vCofins");
        var vRetCsll = x.D(tribFed, "vRetCSLL");
        decimal? contribRetidas = tpRetPisCofins == "1"
            ? Somar(vRetCsll, vPis, vCofins)
            : vRetCsll;

        // IBS/CBS
        var vDescIncond = x.D(valoresDps, "vDescCondIncond/vDescIncond");
        var vIssqn = x.D(valoresNfse, "vISSQN");
        string exclusoes = ibsValores is null
            ? Traco
            : Moeda(Somar(vDescIncond, x.D(ibsValores, "vCalcAjusteBCIBSCBS") ?? x.D(ibsValores, "vCalcAjusteBCLocImoveis"),
                vIssqn, vPis, vCofins) ?? 0m);
        var vIbsTot = x.D(ibsTotais, "gIBS/vIBSTot");
        var vCbs = x.D(ibsTotais, "gCBS/vCBS");

        var cLocIncidIbs = x.T(ibsNfse, "cLocalidadeIncid");
        var indicador = Juntar(x.T(ibsDps, "cIndOp"), cLocIncidIbs, x.T(ibsNfse, "xLocalidadeIncid"), RecursosDanfse.Municipio(cLocIncidIbs)?.Uf);

        return new DadosDanfse
        {
            Homologacao = tpAmb == "2",
            Municipio = municipio,
            AmbienteGerador = "Ambiente Gerador: " + Descricao(x.T(inf, "ambGer"), Tabelas.AmbienteGerador),
            TipoAmbiente = "Tipo de Ambiente: " + Descricao(tpAmb, Tabelas.TipoAmbiente),

            ChaveAcesso = Ou(chave),
            UrlConsulta = UrlConsultaPublica + chave,
            NumeroNfse = Ou(x.T(inf, "nNFSe")),
            Competencia = dCompet?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? Traco,
            EmissaoNfse = DataHora(x.T(inf, "dhProc")),
            NumeroDps = Ou(x.T(dps, "nDPS")),
            SerieDps = Ou(x.T(dps, "serie")),
            EmissaoDps = DataHora(x.T(dps, "dhEmi")),
            Emitente = Descricao(x.T(dps, "tpEmit"), Tabelas.Emitente),
            Situacao = Descricao(x.T(inf, "cStat"), Tabelas.Situacao),
            Finalidade = Descricao(x.T(dps, "finNFSe"), Tabelas.Finalidade),

            Prestador = prestador,
            SimplesNacional = Descricao(x.T(regTrib, "opSimpNac"), Tabelas.OpcaoSimples),
            RegimeApuracaoSn = Descricao(x.T(regTrib, "regApTribSN"), Tabelas.RegimeApuracaoSn),
            Tomador = x.No(dps, "toma") is { } toma ? Parte(x, toma, null, comInscricao: true) : null,
            Destinatario = x.No(dps, ".//dest") is { } dest ? Parte(x, dest, null, comInscricao: false) : null,
            DestinatarioEhTomador = x.T(dps, ".//indDest") == "0",
            Intermediario = x.No(dps, "interm") is { } interm ? Parte(x, interm, null, comInscricao: true) : null,

            CodigoTributacao = CodigoTributacao(cTribNac, x.T(serv, "cServ/cTribMun")),
            CodigoNbs = Nbs(x.T(serv, "cServ/cNBS")),
            LocalPrestacao = LocalPrestacao(x.T(inf, "xLocPrestacao"), x.T(serv, "locPrest/cLocPrestacao"), x.T(serv, "locPrest/cPaisPrestacao")),
            DescricaoCodigo = Limitar(Ou(x.T(inf, "xTribMun") is { Length: > 0 } xMun ? xMun : x.T(inf, "xTribNac")), 170),
            DescricaoServico = Limitar(Ou(x.T(serv, "cServ/xDescServ")), LimiteDescricaoServico),

            Issqn = tribMun is null ? null : Issqn(x, tribMun, regTrib, valoresNfse, inf, vDescIncond, dps),

            Irrf = Moeda(x.D(tribFed, "vRetIRRF")),
            ContribuicaoPrevidenciaria = Moeda(x.D(tribFed, "vRetCP")),
            ContribuicoesSociaisRetidas = Moeda(contribRetidas),
            ImprimirPisCofins = dCompet is null || dCompet.Value.Year <= 2026,
            PisProprio = tpRetPisCofins == "1" ? Moeda(0m) : Moeda(vPis),
            CofinsProprio = tpRetPisCofins == "1" ? Moeda(0m) : Moeda(vCofins),
            DescricaoContribuicoesSociais = Descricao(tpRetPisCofins, Tabelas.RetencaoPisCofins),

            CstClassTrib = Juntar(x.T(ibsDps, "valores/trib/CST"), x.T(ibsDps, "valores/trib/cClassTrib")),
            IndicadorOperacao = indicador,
            ExclusoesReducoes = exclusoes,
            BaseCalculoIbsCbs = Moeda(x.D(ibsValores, "vBC")),
            ReducoesAliquota = ibsValores is null ? Traco : Juntar(
                Percentual(x.D(ibsValores, "uf/pRedAliqUF")), Percentual(x.D(ibsValores, "mun/pRedAliqMun")),
                Percentual(x.D(ibsValores, "fed/pRedAliqCBS"))),
            AliquotasIbs = ibsValores is null ? Traco : Juntar(
                Percentual(x.D(ibsValores, "uf/pIBSUF")), Percentual(x.D(ibsValores, "mun/pIBSMun"))),
            AliquotaEfetivaMun = Percentual(x.D(ibsValores, "mun/pAliqEfetMun")),
            ValorIbsMun = Moeda(x.D(ibsTotais, "gIBS/gIBSMunTot/vIBSMun")),
            AliquotaEfetivaUf = Percentual(x.D(ibsValores, "uf/pAliqEfetUF")),
            ValorIbsUf = Moeda(x.D(ibsTotais, "gIBS/gIBSUFTot/vIBSUF")),
            ValorIbsTotal = Moeda(vIbsTot),
            AliquotaCbs = Percentual(x.D(ibsValores, "fed/pCBS")),
            AliquotaEfetivaCbs = Percentual(x.D(ibsValores, "fed/pAliqEfetCBS")),
            ValorCbs = Moeda(vCbs),

            ValorServico = Moeda(x.D(valoresDps, "vServPrest/vServ")),
            DescontoIncondicionado = Moeda(vDescIncond),
            DescontoCondicionado = Moeda(x.D(valoresDps, "vDescCondIncond/vDescCond")),
            TotalRetencoes = Moeda(x.D(valoresNfse, "vTotalRet")),
            ValorLiquido = Moeda(x.D(valoresNfse, "vLiq")),
            TotalIbsCbs = Moeda(Somar(vIbsTot, vCbs)),
            ValorLiquidoMaisIbsCbs = Moeda(x.D(ibsTotais, "vTotNF")),

            InformacoesComplementares = Informacoes(x, inf, dps, serv),
            TotaisTributos = TotaisTributos(x, x.No(valoresDps, "trib/totTrib")),
        };
    }

    private static IssqnDanfse Issqn(Navegador x, XmlNode tribMun, XmlNode? regTrib, XmlNode? valoresNfse, XmlNode inf,
        decimal? vDescIncond, XmlNode dps)
    {
        var cLocIncid = x.T(inf, "cLocIncid");
        var cPaisResult = x.T(tribMun, "cPaisResult");
        var local = cLocIncid is not null
            ? $"{Ou(x.T(inf, "xLocIncid"))} / {Ou(RecursosDanfse.Municipio(cLocIncid)?.Uf)} / BR"
            : cPaisResult is not null ? $"{Ou(x.T(inf, "xLocIncid"))} / {cPaisResult}" : Traco;

        var regEsp = x.T(regTrib, "regEspTrib");
        var tpImunidade = x.T(tribMun, "tpImunidade");
        var tpSusp = x.T(tribMun, "exigSusp/tpSusp");
        var nProcesso = x.T(tribMun, "exigSusp/nProcesso");
        string[]? linhaRegime = new[] { regEsp, tpImunidade, tpSusp, nProcesso }.All(v => v is null) ? null :
        [
            Descricao(regEsp, Tabelas.RegimeEspecial),
            Limitar(Descricao(tpImunidade, Tabelas.Imunidade), 120),
            Descricao(tpSusp, Tabelas.Suspensao),
            Limitar(Ou(nProcesso), 30),
        ];

        var tpBm = x.T(valoresNfse, "tpBM");
        var calculoBm = x.D(valoresNfse, "vCalcBM") ?? x.D(tribMun, "BM/vRedBCBM");
        var deducoes = x.D(valoresNfse, "vCalcAjusteBCISSQN");
        string[]? linhaBeneficio = tpBm is null && calculoBm is null && deducoes is null && vDescIncond is null ? null :
        [
            Descricao(tpBm, Tabelas.BeneficioMunicipal),
            Moeda(calculoBm),
            Moeda(deducoes),
            Moeda(vDescIncond),
        ];

        return new IssqnDanfse
        {
            TipoTributacao = Descricao(x.T(tribMun, "tribISSQN"), Tabelas.TributacaoIssqn),
            LocalIncidencia = Limitar(local, 60),
            LinhaRegime = linhaRegime,
            LinhaBeneficio = linhaBeneficio,
            BaseCalculo = Moeda(x.D(valoresNfse, "vBC")),
            AliquotaAplicada = Percentual(x.D(valoresNfse, "pAliqAplic")),
            Retencao = Descricao(x.T(tribMun, "tpRetISSQN"), Tabelas.RetencaoIssqn),
            IssqnApurado = Moeda(x.D(valoresNfse, "vISSQN")),
        };
    }

    /// <summary>Pessoa da DPS; para o prestador, completa com o grupo emit da NFS-e o que a DPS não traz.</summary>
    private static ParteDanfse Parte(Navegador x, XmlNode? p, XmlNode? emit, bool comInscricao)
    {
        var documento = x.T(p, "CNPJ") ?? x.T(p, "CPF") ?? x.T(emit, "CNPJ") ?? x.T(emit, "CPF");
        var nif = x.T(p, "NIF");
        var endNac = x.No(p, "end/endNac");
        var endExt = x.No(p, "end/endExt");
        var end = x.No(p, "end");

        string municipioUf, ibgeCep, endereco;
        if (endNac is not null)
        {
            var cMun = x.T(endNac, "cMun");
            var m = RecursosDanfse.Municipio(cMun);
            municipioUf = m is { } mm ? $"{mm.Nome} / {mm.Uf}" : Traco;
            ibgeCep = $"{Ou(cMun)} / {Cep(x.T(endNac, "CEP"))}";
            endereco = Endereco(x, end);
        }
        else if (endExt is not null)
        {
            municipioUf = Juntar(x.T(endExt, "xCidade"), x.T(endExt, "xEstProvReg"));
            ibgeCep = Juntar(x.T(endExt, "cPais"), x.T(endExt, "cEndPost"));
            endereco = Endereco(x, end);
        }
        else if (x.No(emit, "enderNac") is { } enderEmit)
        {
            var cMun = x.T(enderEmit, "cMun");
            var nome = RecursosDanfse.Municipio(cMun)?.Nome;
            municipioUf = $"{Ou(nome)} / {Ou(x.T(enderEmit, "UF"))}";
            ibgeCep = $"{Ou(cMun)} / {Cep(x.T(enderEmit, "CEP"))}";
            endereco = Endereco(x, enderEmit);
        }
        else
        {
            municipioUf = ibgeCep = endereco = Traco;
        }

        return new ParteDanfse(
            documento is not null ? DocumentoFiscal.Formatar(documento) : Ou(nif),
            comInscricao ? Ou(x.T(p, "IM") ?? x.T(emit, "IM")) : null,
            Telefone(x.T(p, "fone") ?? x.T(emit, "fone")),
            Limitar(Ou(x.T(p, "xNome") ?? x.T(emit, "xNome")), 80),
            Limitar(municipioUf, 37),
            ibgeCep,
            Limitar(endereco, 80),
            Limitar(Ou(x.T(p, "email") ?? x.T(emit, "email")), 80));
    }

    private static string Endereco(Navegador x, XmlNode? end)
    {
        var partes = new[] { x.T(end, "xLgr"), x.T(end, "nro"), x.T(end, "xCpl"), x.T(end, "xBairro") }.Where(s => s is not null);
        var texto = string.Join(", ", partes);
        return texto.Length == 0 ? Traco : texto;
    }

    /// <summary>Ordem da nota do campo (item 2.4.5): Inf. Cont.; NFS-e Subst.; Doc. Ref.; Cod. Obra; Insc. Imob.; Cod. Evt.; Doc. Tec.; Núm. Ped.; Item Ped.; Inf. A. T. Mun.</summary>
    private static string Informacoes(Navegador x, XmlNode inf, XmlNode dps, XmlNode? serv)
    {
        var itens = new List<string>();
        void Item(string rotulo, string? valor)
        {
            if (!string.IsNullOrWhiteSpace(valor)) itens.Add($"{rotulo} {valor.Trim()}");
        }

        Item("Inf. Cont.:", x.T(serv, "infoCompl/xInfComp"));
        Item("NFS-e Subst.:", x.T(dps, "subst/chSubstda"));
        Item("Doc. Ref.:", x.T(serv, "infoCompl/docRef"));
        Item("Cod. Obra:", x.T(serv, "obra/cObra") ?? x.T(dps, "IBSCBS/imovel/cObra"));
        Item("Insc. Imob.:", x.T(serv, "obra/inscImobFisc") ?? x.T(dps, "IBSCBS/imovel/inscImobFisc"));
        Item("Cod. Evt.:", x.T(serv, "atvEvento/idAtvEvt"));
        Item("Doc. Tec.:", x.T(serv, "infoCompl/idDocTec"));
        Item("Núm. Ped.:", x.T(serv, "infoCompl/xPed"));
        Item("Item Ped.:", string.Join(", ", x.Todos(serv, "infoCompl/gItemPed/xItemPed")));
        Item("Inf. A. T. Mun.:", x.T(inf, "xOutInf"));
        return itens.Count == 0 ? Traco : Limitar(string.Join(" | ", itens), LimiteInformacoes);
    }

    /// <summary>
    /// Linha fixa obrigatória (nota 10): "Totais Aproximados dos Tributos cfe. Lei nº 12.741/2012: Federais: R$ ou % ;
    /// Estaduais: R$ ou % ; Municipais: R$ ou %". Com percentual único do Simples Nacional (pTotTribSN), imprime esse
    /// percentual; sem valores (indTotTrib = 0), os campos ficam com traço (nota 12).
    /// </summary>
    private static string TotaisTributos(Navegador x, XmlNode? tot)
    {
        const string prefixo = "Totais Aproximados dos Tributos cfe. Lei nº 12.741/2012: ";
        if (x.No(tot, "vTotTrib") is { } v)
            return prefixo + $"Federais: {Moeda(x.D(v, "vTotTribFed"))} ; Estaduais: {Moeda(x.D(v, "vTotTribEst"))} ; Municipais: {Moeda(x.D(v, "vTotTribMun"))}";
        if (x.No(tot, "pTotTrib") is { } p)
            return prefixo + $"Federais: {Percentual(x.D(p, "pTotTribFed"))} ; Estaduais: {Percentual(x.D(p, "pTotTribEst"))} ; Municipais: {Percentual(x.D(p, "pTotTribMun"))}";
        if (x.D(tot, "pTotTribSN") is { } sn)
            return prefixo + $"Simples Nacional: {Percentual(sn)}";
        return prefixo + "Federais: - ; Estaduais: - ; Municipais: -";
    }

    private static string CodigoTributacao(string? nacional, string? municipal)
    {
        if (nacional is null) return Traco;
        var n = nacional.Length == 6 ? $"{nacional[..2]}.{nacional[2..4]}.{nacional[4..]}" : nacional;
        return municipal is null ? n : $"{n} / {municipal}";
    }

    private static string Nbs(string? nbs) =>
        nbs is { Length: 9 } ? $"{nbs[..1]}.{nbs[1..5]}.{nbs[5..7]}.{nbs[7..]}" : Ou(nbs);

    private static string LocalPrestacao(string? nome, string? cMun, string? cPais)
    {
        if (cMun is not null) return Limitar($"{Ou(nome)} / {Ou(RecursosDanfse.Municipio(cMun)?.Uf)} / BR", 42);
        if (cPais is not null) return Limitar($"{Ou(nome)} / {cPais}", 42);
        return Ou(nome);
    }

    private static string Cep(string? cep) => cep is { Length: 8 } ? $"{cep[..2]}.{cep[2..5]}-{cep[5..]}" : Ou(cep);

    private static string Telefone(string? fone) => fone switch
    {
        { Length: 10 } f when f.All(char.IsAsciiDigit) => $"({f[..2]}) {f[2..6]}-{f[6..]}",
        { Length: 11 } f when f.All(char.IsAsciiDigit) => $"({f[..2]}) {f[2..7]}-{f[7..]}",
        _ => Ou(fone),
    };

    /// <summary>Data e hora no fuso informado no próprio XML (DD/MM/AAAA hh:mm:ss).</summary>
    private static string DataHora(string? valor) =>
        DateTimeOffset.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)
            : Traco;

    private static string Descricao(string? codigo, IReadOnlyDictionary<string, string> tabela) =>
        codigo is null ? Traco : tabela.TryGetValue(codigo, out var d) ? d : codigo;

    public static string Moeda(decimal? v) => v is { } x ? x.ToString("C", Formatos.PtBr) : Traco;

    public static string Percentual(decimal? v) => v is { } x ? x.ToString("0.00", Formatos.PtBr) + "%" : Traco;

    private static decimal? Somar(params decimal?[] valores) =>
        valores.Any(v => v is not null) ? valores.Sum(v => v ?? 0m) : null;

    private static string Juntar(params string?[] partes) =>
        partes.All(string.IsNullOrWhiteSpace) ? Traco : string.Join(" / ", partes.Select(Ou));

    private static string Ou(string? s) => string.IsNullOrWhiteSpace(s) || s == Traco ? Traco : s.Trim();

    /// <summary>Corta com reticências quando o texto não cabe no campo (item 2.1).</summary>
    public static string Limitar(string s, int tamanho) => s.Length <= tamanho ? s : s[..(tamanho - 3)].TrimEnd() + "...";

    /// <summary>Consultas XPath no namespace da NFS-e Nacional, escritas sem prefixo.</summary>
    private sealed class Navegador
    {
        private readonly XmlNamespaceManager _ns;

        public Navegador(XmlDocument doc)
        {
            _ns = new XmlNamespaceManager(doc.NameTable);
            _ns.AddNamespace("n", LeiauteDps.Namespace);
        }

        public XmlNode? No(XmlNode? contexto, string caminho) => contexto?.SelectSingleNode(Prefixar(caminho), _ns);

        public string? T(XmlNode? contexto, string caminho) =>
            No(contexto, caminho)?.InnerText is { } s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

        public decimal? D(XmlNode? contexto, string caminho) =>
            decimal.TryParse(T(contexto, caminho), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : null;

        public IEnumerable<string> Todos(XmlNode? contexto, string caminho) =>
            contexto?.SelectNodes(Prefixar(caminho), _ns)?.Cast<XmlNode>().Select(n => n.InnerText.Trim()).Where(s => s.Length > 0) ?? [];

        private static string Prefixar(string caminho) =>
            string.Join("/", caminho.Split('/').Select(p => p.Length == 0 || p.StartsWith('.') || p.StartsWith('@') ? p : "n:" + p));
    }

    /// <summary>Descrições oficiais dos códigos (esquemas XSD v1.02, tiposSimples).</summary>
    private static class Tabelas
    {
        public static readonly Dictionary<string, string> AmbienteGerador = new() { ["1"] = "Prefeitura", ["2"] = "Sistema Nacional da NFS-e" };
        public static readonly Dictionary<string, string> TipoAmbiente = new() { ["1"] = "Produção", ["2"] = "Homologação" };
        public static readonly Dictionary<string, string> Emitente = new() { ["1"] = "Prestador", ["2"] = "Tomador", ["3"] = "Intermediário" };
        public static readonly Dictionary<string, string> Situacao = new()
        {
            ["100"] = "NFS-e Gerada", ["102"] = "NFS-e de Decisão Judicial", ["103"] = "NFS-e Avulsa", ["107"] = "NFS-e MEI",
        };
        public static readonly Dictionary<string, string> Finalidade = new() { ["0"] = "NFS-e regular" };
        public static readonly Dictionary<string, string> OpcaoSimples = new()
        {
            ["1"] = "Não Optante",
            ["2"] = "Optante - Microempreendedor Individual (MEI)",
            ["3"] = "Optante - Microempresa ou Empresa de Pequeno Porte (ME/EPP)",
        };
        public static readonly Dictionary<string, string> RegimeApuracaoSn = new()
        {
            ["1"] = "Regime de apuração dos tributos federais e municipal pelo SN",
            ["2"] = "Regime de apuração dos tributos federais pelo SN e ISSQN por fora do SN conforme respectiva legislação municipal do tributo",
            ["3"] = "Regime de apuração dos tributos federais e municipal por fora do SN conforme respectivas legislações federal e municipal de cada tributo",
        };
        public static readonly Dictionary<string, string> RegimeEspecial = new()
        {
            ["0"] = "Nenhum", ["1"] = "Ato Cooperado (Cooperativa)", ["2"] = "Estimativa", ["3"] = "Microempresa Municipal",
            ["4"] = "Notário ou Registrador", ["5"] = "Profissional Autônomo", ["6"] = "Sociedade de Profissionais", ["9"] = "Outros",
        };
        public static readonly Dictionary<string, string> TributacaoIssqn = new()
        {
            ["1"] = "Operação tributável", ["2"] = "Imunidade", ["3"] = "Exportação de serviço", ["4"] = "Não Incidência",
        };
        public static readonly Dictionary<string, string> RetencaoIssqn = new()
        {
            ["1"] = "Não Retido", ["2"] = "Retido pelo Tomador", ["3"] = "Retido pelo Intermediario",
        };
        public static readonly Dictionary<string, string> Imunidade = new()
        {
            ["0"] = "Imunidade (tipo não informado na nota de origem)",
            ["1"] = "Patrimônio, renda ou serviços, uns dos outros (CF88, Art 150, VI, a)",
            ["2"] = "Templos de qualquer culto (CF88, Art 150, VI, b)",
            ["3"] = "Patrimônio, renda ou serviços dos partidos políticos, inclusive suas fundações, das entidades sindicais dos trabalhadores, das instituições de educação e de assistência social, sem fins lucrativos, atendidos os requisitos da lei (CF88, Art 150, VI, c)",
            ["4"] = "Livros, jornais, periódicos e o papel destinado a sua impressão (CF88, Art 150, VI, d)",
            ["5"] = "Fonogramas e videofonogramas musicais produzidos no Brasil contendo obras musicais ou literomusicais de autores brasileiros e/ou obras em geral interpretadas por artistas brasileiros bem como os suportes materiais ou arquivos digitais que os contenham, salvo na etapa de replicação industrial de mídias ópticas de leitura a laser. (CF88, Art 150, VI, e)",
        };
        public static readonly Dictionary<string, string> Suspensao = new()
        {
            ["1"] = "Exigibilidade Suspensa por Decisão Judicial", ["2"] = "Exigibilidade Suspensa por Processo Administrativo",
        };
        public static readonly Dictionary<string, string> BeneficioMunicipal = new()
        {
            ["1"] = "Isenção", ["2"] = "Redução da BC em %", ["3"] = "Redução da BC em R$", ["4"] = "Alíquota Diferenciada",
        };
        public static readonly Dictionary<string, string> RetencaoPisCofins = new()
        {
            ["0"] = "PIS/COFINS/CSLL Não Retidos",
            ["1"] = "PIS/COFINS Retidos",
            ["2"] = "PIS/COFINS Não Retidos",
            ["3"] = "PIS/COFINS/CSLL Retidos",
            ["4"] = "PIS/COFINS Retidos, CSLL Não Retido",
            ["5"] = "PIS Retido, COFINS/CSLL Não Retido",
            ["6"] = "COFINS Retido, PIS/CSLL Não Retido",
            ["7"] = "PIS Não Retido, COFINS/CSLL Retidos",
            ["8"] = "PIS/COFINS Não Retidos, CSLL Retido",
            ["9"] = "COFINS Não Retido, PIS/CSLL Retidos",
        };
    }
}
