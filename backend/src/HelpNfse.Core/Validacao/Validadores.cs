using System.Text.RegularExpressions;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Servicos;

namespace HelpNfse.Core.Validacao;

public static partial class Validadores
{
    public const decimal ValorMaximo = 999_999_999.99m;
    public const int TamanhoMaximoDescricao = 2000;

    [GeneratedRegex(@"^\d{3}$")] private static partial Regex TresDigitos();
    [GeneratedRegex(@"^\d{6}$")] private static partial Regex SeisDigitos();
    [GeneratedRegex(@"^\d{7}$")] private static partial Regex SeteDigitos();
    [GeneratedRegex(@"^\d{8}$")] private static partial Regex OitoDigitos();
    [GeneratedRegex(@"^\d{9}$")] private static partial Regex NoveDigitos();
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")] private static partial Regex Email();
    [GeneratedRegex(@"^\d{1,5}$")] private static partial Regex Serie();
    [GeneratedRegex(@"\{[a-z_]+\}", RegexOptions.IgnoreCase)] private static partial Regex Marcador();

    public static string NomeCampo(CamposVariaveis campo) => campo switch
    {
        CamposVariaveis.Descricao => "Descrição do serviço",
        CamposVariaveis.InformacoesComplementares => "Informações complementares",
        _ => campo.ToString(),
    };

    public static IEnumerable<CamposVariaveis> Separar(CamposVariaveis campos) =>
        Enum.GetValues<CamposVariaveis>().Where(c => c != CamposVariaveis.Nenhum && campos.HasFlag(c));

    /// <summary>Regras para uma linha poder ser marcada como pronta.</summary>
    public static List<string> ValidarNotaParaPronta(Nota nota)
    {
        var erros = new List<string>();

        if (nota.Valor is null) erros.Add("Informe o valor deste mês.");
        else ValidarValor(nota.Valor.Value, erros);

        ValidarTomador(nota.Tomador, erros);
        ValidarServico(nota.Servico, erros, exigirCodigos: true, textoFinal: true);
        if (nota.Servico.IssRetido && nota.Servico.AliquotaIss is null)
            erros.Add("Este cliente retém o ISS: informe a alíquota do ISS (E0621).");

        foreach (var campo in Separar(nota.CamposPendentesDeRevisao))
            erros.Add($"Revise o campo \"{NomeCampo(campo)}\" neste mês.");

        return erros;
    }

    public static void ValidarValor(decimal valor, List<string> erros)
    {
        if (valor <= 0) erros.Add("O valor deve ser maior que zero.");
        else if (valor > ValorMaximo) erros.Add("O valor excede o limite permitido.");
        else if (decimal.Round(valor, 2) != valor) erros.Add("O valor deve ter no máximo duas casas decimais.");
    }

    public static void ValidarTomador(DadosTomador t, List<string> erros)
    {
        if (string.IsNullOrWhiteSpace(t.Documento)) erros.Add("Informe o CPF ou CNPJ do tomador.");
        else if (!DocumentoFiscal.Valido(t.Documento)) erros.Add("CPF/CNPJ do tomador inválido.");
        if (string.IsNullOrWhiteSpace(t.Nome)) erros.Add("Informe o nome ou razão social do tomador.");
        if (!string.IsNullOrWhiteSpace(t.Email) && !Email().IsMatch(t.Email)) erros.Add("E-mail do tomador inválido.");
        ValidarEndereco(t.Endereco, "do tomador", erros);
    }

    public static void ValidarEndereco(Endereco e, string sufixo, List<string> erros, bool obrigatorio = false)
    {
        var algum = new[] { e.Cep, e.Logradouro, e.Numero, e.Bairro, e.CodigoMunicipio, e.Uf }.Any(x => !string.IsNullOrWhiteSpace(x));
        if (!algum && !obrigatorio) return;
        if (!string.IsNullOrWhiteSpace(e.Cep) && !OitoDigitos().IsMatch(e.Cep)) erros.Add($"CEP {sufixo} deve ter 8 dígitos.");
        if (string.IsNullOrWhiteSpace(e.CodigoMunicipio)) erros.Add($"Informe o código IBGE do município {sufixo}.");
        else if (!SeteDigitos().IsMatch(e.CodigoMunicipio)) erros.Add($"Código IBGE do município {sufixo} deve ter 7 dígitos.");
        if (!string.IsNullOrWhiteSpace(e.Uf) && e.Uf.Length != 2) erros.Add($"UF {sufixo} deve ter 2 letras.");
    }

    /// <summary>
    /// Regras do serviço.
    /// </summary>
    /// <param name="exigirCodigos">Exige os campos sem os quais a DPS não pode ser gerada (cadastro de serviço e
    /// "marcar como pronta").</param>
    /// <param name="textoFinal">O texto já é o da nota, sem marcadores como {mes} (só ao marcar como pronta).</param>
    public static void ValidarServico(DadosServico s, List<string> erros, bool exigirCodigos, bool textoFinal = false)
    {
        if (string.IsNullOrWhiteSpace(s.Descricao)) erros.Add("Informe a descrição do serviço.");
        else
        {
            if (s.Descricao.Length > TamanhoMaximoDescricao) erros.Add($"A descrição deve ter no máximo {TamanhoMaximoDescricao} caracteres.");
            if (textoFinal && Marcador().IsMatch(s.Descricao)) erros.Add("A descrição contém um marcador não substituído (ex.: {mes}).");
        }

        if (string.IsNullOrWhiteSpace(s.CodigoTributacaoNacional))
        {
            if (exigirCodigos) erros.Add("Informe o código de tributação nacional.");
        }
        else if (!SeisDigitos().IsMatch(s.CodigoTributacaoNacional)) erros.Add("Código de tributação nacional deve ter 6 dígitos.");

        if (string.IsNullOrWhiteSpace(s.CodigoMunicipioPrestacao))
        {
            if (exigirCodigos) erros.Add("Informe o município de prestação (código IBGE).");
        }
        else if (!SeteDigitos().IsMatch(s.CodigoMunicipioPrestacao)) erros.Add("Código IBGE do município de prestação deve ter 7 dígitos.");

        if (exigirCodigos && s.TributacaoIssqn == TributacaoIssqn.NaoInformado) erros.Add("Informe a tributação do ISSQN.");

        if (!string.IsNullOrWhiteSpace(s.CodigoNbs) && !NoveDigitos().IsMatch(s.CodigoNbs)) erros.Add("Código NBS deve ter 9 dígitos.");
        if (!string.IsNullOrWhiteSpace(s.CodigoTributacaoMunicipal) && !TresDigitos().IsMatch(s.CodigoTributacaoMunicipal))
            erros.Add("Código de tributação municipal deve ter 3 dígitos.");
        if (s.AliquotaIss is { } a && (a < 0 || a > 5)) erros.Add("Alíquota do ISS deve estar entre 0 e 5% (E0595).");

        // IBS/CBS: opcional, mas, se informado, precisa do CST e do cClassTrib (sem eles o grupo não é enviado) e do
        // código NBS (E0322).
        var temIbsCbs = !string.IsNullOrWhiteSpace(s.CstIbsCbs) || !string.IsNullOrWhiteSpace(s.ClassificacaoTributariaIbsCbs)
                        || !string.IsNullOrWhiteSpace(s.IndicadorOperacaoIbsCbs);
        if (!string.IsNullOrWhiteSpace(s.CstIbsCbs) && !TresDigitos().IsMatch(s.CstIbsCbs)) erros.Add("CST do IBS/CBS deve ter 3 dígitos.");
        if (!string.IsNullOrWhiteSpace(s.ClassificacaoTributariaIbsCbs) && !SeisDigitos().IsMatch(s.ClassificacaoTributariaIbsCbs))
            erros.Add("Classificação tributária do IBS/CBS (cClassTrib) deve ter 6 dígitos.");
        if (!string.IsNullOrWhiteSpace(s.IndicadorOperacaoIbsCbs) && !SeisDigitos().IsMatch(s.IndicadorOperacaoIbsCbs))
            erros.Add("Indicador de operação do IBS/CBS deve ter 6 dígitos.");
        if (temIbsCbs && (string.IsNullOrWhiteSpace(s.CstIbsCbs) || string.IsNullOrWhiteSpace(s.ClassificacaoTributariaIbsCbs)))
            erros.Add("Para informar IBS/CBS, preencha o CST e a classificação tributária (cClassTrib), ou deixe a seção em branco.");
        if (temIbsCbs && string.IsNullOrWhiteSpace(s.CodigoNbs)) erros.Add("Com IBS/CBS informado, o código NBS é obrigatório (E0322).");

        if (s.InformacoesComplementares?.Length > TamanhoMaximoDescricao)
            erros.Add($"Informações complementares devem ter no máximo {TamanhoMaximoDescricao} caracteres.");
    }

    public static List<string> ValidarRecorrencia(Recorrencia r)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(r.Identificacao)) erros.Add("Informe a identificação interna.");
        ValidarServico(r.Servico, erros, exigirCodigos: false);
        return erros;
    }

    public static List<string> ValidarEmissor(Emissor e)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(e.RazaoSocial)) erros.Add("Informe a razão social.");
        if (!DocumentoFiscal.CnpjValido(e.Cnpj)) erros.Add("CNPJ do emissor inválido.");
        if (!string.IsNullOrWhiteSpace(e.Email) && !Email().IsMatch(e.Email)) erros.Add("E-mail do emissor inválido.");
        ValidarEndereco(e.Endereco, "do emissor", erros, obrigatorio: true);
        if (!Serie().IsMatch(e.SerieDps ?? "")) erros.Add("Série da DPS deve ter de 1 a 5 dígitos.");
        else if (int.Parse(e.SerieDps!) is < 1 or > 49999)
            erros.Add("Série da DPS deve estar entre 1 e 49999 (faixa de aplicativo próprio; 70000–79999 é do Emissor Web).");
        if (e.TotaisTributos == TipoTotaisTributos.PercentualSimplesNacional && e.PercentualTributosSimples is not (>= 0 and < 100))
            erros.Add("Informe o percentual aproximado de tributos do Simples Nacional (0 a 99,99%).");
        if (e.TotaisTributos == TipoTotaisTributos.NaoInformar && e.OpcaoSimplesNacional == OpcaoSimplesNacional.MeEpp)
            erros.Add("Para ME/EPP o leiaute nacional não permite \"não informar\" os totais de tributos (E0712): use o percentual do Simples Nacional.");
        if (e.ProximoNumeroDps < 1) erros.Add("Próximo número da DPS deve ser maior que zero.");
        return erros;
    }

    /// <summary>Requisitos mínimos do emissor para confirmar uma emissão (mesmo simulada).</summary>
    public static List<string> ValidarEmissorParaEmissao(Emissor? e)
    {
        if (e is null) return ["Configure os dados do emissor antes de emitir."];
        var erros = ValidarEmissor(e);
        if (e.RegraDataCompetencia == RegraDataCompetencia.NaoDefinida)
            erros.Add("Defina a regra da data de competência da DPS na configuração do emissor (confirmar com o contador).");
        return erros;
    }

    /// <summary>Campos do emissor que ainda dependem de confirmação com o contador.</summary>
    public static List<string> PendenciasDeConfirmacao(Emissor? e)
    {
        var p = new List<string>();
        if (e is null) return ["Dados do emissor não configurados."];
        if (e.OpcaoSimplesNacional == OpcaoSimplesNacional.NaoInformado) p.Add("Opção pelo Simples Nacional não informada.");
        if (e.OpcaoSimplesNacional == OpcaoSimplesNacional.MeEpp && e.RegimeApuracaoSimples == RegimeApuracaoSimples.NaoInformado)
            p.Add("Regime de apuração do Simples Nacional não informado.");
        if (e.RegimeEspecialTributacao == RegimeEspecialTributacao.NaoInformado) p.Add("Regime especial de tributação não informado.");
        if (e.RegraDataCompetencia == RegraDataCompetencia.NaoDefinida) p.Add("Regra da data de competência da DPS não definida.");
        if (string.IsNullOrWhiteSpace(e.InscricaoMunicipal)) p.Add("Inscrição municipal não informada (só deve ser informada se houver cadastro no CNC do município).");
        if (e.TotaisTributos == TipoTotaisTributos.NaoInformado) p.Add("Forma de informar os totais aproximados de tributos (Lei 12.741/2012) não definida.");
        return p;
    }

    public static string NormalizarDocumento(string? doc) => DocumentoFiscal.Normalizar(doc);

    public static DadosTomador NormalizarTomador(DadosTomador t) => t with
    {
        Documento = DocumentoFiscal.Normalizar(t.Documento),
        Nome = (t.Nome ?? "").Trim(),
        Email = Formatos.Limpar(t.Email),
        Telefone = Formatos.Limpar(Formatos.ApenasDigitos(t.Telefone)),
        InscricaoMunicipal = Formatos.Limpar(t.InscricaoMunicipal),
        Endereco = NormalizarEndereco(t.Endereco ?? new()),
    };

    public static Endereco NormalizarEndereco(Endereco e) => e with
    {
        Cep = Formatos.Limpar(Formatos.ApenasDigitos(e.Cep)),
        Logradouro = Formatos.Limpar(e.Logradouro),
        Numero = Formatos.Limpar(e.Numero),
        Complemento = Formatos.Limpar(e.Complemento),
        Bairro = Formatos.Limpar(e.Bairro),
        CodigoMunicipio = Formatos.Limpar(Formatos.ApenasDigitos(e.CodigoMunicipio)),
        NomeMunicipio = Formatos.Limpar(e.NomeMunicipio),
        Uf = Formatos.Limpar(e.Uf)?.ToUpperInvariant(),
    };

    public static DadosServico NormalizarServico(DadosServico s) => s with
    {
        Descricao = (s.Descricao ?? "").Trim(),
        CodigoTributacaoNacional = Formatos.Limpar(Formatos.ApenasDigitos(s.CodigoTributacaoNacional)),
        CodigoTributacaoMunicipal = Formatos.Limpar(s.CodigoTributacaoMunicipal),
        CodigoNbs = Formatos.Limpar(Formatos.ApenasDigitos(s.CodigoNbs)),
        CodigoMunicipioPrestacao = Formatos.Limpar(Formatos.ApenasDigitos(s.CodigoMunicipioPrestacao)),
        CstIbsCbs = Formatos.Limpar(Formatos.ApenasDigitos(s.CstIbsCbs)),
        ClassificacaoTributariaIbsCbs = Formatos.Limpar(Formatos.ApenasDigitos(s.ClassificacaoTributariaIbsCbs)),
        IndicadorOperacaoIbsCbs = Formatos.Limpar(Formatos.ApenasDigitos(s.IndicadorOperacaoIbsCbs)),
        InformacoesComplementares = Formatos.Limpar(s.InformacoesComplementares),
    };
}
