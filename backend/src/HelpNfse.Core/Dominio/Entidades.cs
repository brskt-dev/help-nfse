namespace HelpNfse.Core.Dominio;

/// <summary>Prestador (emissor) único do sistema.</summary>
public class Emissor
{
    public const int IdUnico = 1;

    public int Id { get; set; } = IdUnico;
    public string RazaoSocial { get; set; } = "";
    public string? NomeFantasia { get; set; }
    public string Cnpj { get; set; } = "";
    public string? InscricaoMunicipal { get; set; }
    public string? Email { get; set; }
    public string? Telefone { get; set; }
    public Endereco Endereco { get; set; } = new();

    public OpcaoSimplesNacional OpcaoSimplesNacional { get; set; }
    public RegimeApuracaoSimples RegimeApuracaoSimples { get; set; }
    public RegimeEspecialTributacao RegimeEspecialTributacao { get; set; }

    /// <summary>Série da DPS. A confirmar no leiaute oficial e com o contador.</summary>
    public string SerieDps { get; set; } = "1";
    /// <summary>Próximo número de DPS a ser atribuído. Cada nota recebe um número uma única vez.</summary>
    public long ProximoNumeroDps { get; set; } = 1;
    public RegraDataCompetencia RegraDataCompetencia { get; set; }

    /// <summary>Totais aproximados de tributos (Lei 12.741/2012) na DPS. A confirmar com o contador.</summary>
    public TipoTotaisTributos TotaisTributos { get; set; }
    /// <summary>Percentual aproximado dos tributos do Simples Nacional (pTotTribSN). A confirmar com o contador.</summary>
    public decimal? PercentualTributosSimples { get; set; }

    public DateTimeOffset AtualizadoEm { get; set; }
}

/// <summary>Cliente (tomador do serviço). Cadastrado uma vez e reutilizado em recorrências e notas avulsas.</summary>
public class Cliente
{
    public long Id { get; set; }
    /// <summary>CPF ou CNPJ (numérico ou alfanumérico), sem pontuação. Único.</summary>
    public string Documento { get; set; } = "";
    public string Nome { get; set; } = "";
    public string? Email { get; set; }
    public string? Telefone { get; set; }
    public string? InscricaoMunicipal { get; set; }
    public Endereco Endereco { get; set; } = new();
    /// <summary>O tomador retém o ISS (substituto tributário). A confirmar com o contador para cada cliente.</summary>
    public bool IssRetido { get; set; }
    public bool Ativo { get; set; } = true;
    public string? Observacoes { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset AtualizadoEm { get; set; }
    public uint Versao { get; set; }

    public DadosTomador ParaTomador() => new()
    {
        Documento = Documento,
        Nome = Nome,
        Email = Email,
        Telefone = Telefone,
        InscricaoMunicipal = InscricaoMunicipal,
        Endereco = Endereco.Copiar(),
    };
}

/// <summary>Serviço prestado: descrição padrão e parâmetros fiscais, reutilizados nas recorrências.</summary>
public class ServicoCatalogo
{
    public long Id { get; set; }
    /// <summary>Nome curto para escolha na interface (ex.: "Monitoramento de alarme"). Único.</summary>
    public string Nome { get; set; } = "";
    /// <summary>Descrição padrão do serviço na nota; aceita marcadores ({MES_REFERENCIA} etc.).</summary>
    public string Descricao { get; set; } = "";
    public string? CodigoTributacaoNacional { get; set; }
    public string? CodigoTributacaoMunicipal { get; set; }
    public string? CodigoNbs { get; set; }
    public string? CodigoMunicipioPrestacao { get; set; }
    public TributacaoIssqn TributacaoIssqn { get; set; }
    public decimal? AliquotaIss { get; set; }
    public string? CstIbsCbs { get; set; }
    public string? ClassificacaoTributariaIbsCbs { get; set; }
    public string? IndicadorOperacaoIbsCbs { get; set; }
    public string? InformacoesComplementares { get; set; }
    public bool Ativo { get; set; } = true;
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset AtualizadoEm { get; set; }
    public uint Versao { get; set; }

    /// <summary>Dados do serviço para a nota; a retenção do ISS vem do cliente.</summary>
    public DadosServico ParaDadosServico(bool issRetido, string? descricao = null, string? informacoesComplementares = null) => new()
    {
        Descricao = descricao ?? Descricao,
        CodigoTributacaoNacional = CodigoTributacaoNacional,
        CodigoTributacaoMunicipal = CodigoTributacaoMunicipal,
        CodigoNbs = CodigoNbs,
        CodigoMunicipioPrestacao = CodigoMunicipioPrestacao,
        TributacaoIssqn = TributacaoIssqn,
        AliquotaIss = AliquotaIss,
        IssRetido = issRetido,
        CstIbsCbs = CstIbsCbs,
        ClassificacaoTributariaIbsCbs = ClassificacaoTributariaIbsCbs,
        IndicadorOperacaoIbsCbs = IndicadorOperacaoIbsCbs,
        InformacoesComplementares = informacoesComplementares ?? InformacoesComplementares,
    };
}

/// <summary>Cadastro de uma cobrança recorrente mensal: um cliente + um serviço + o que varia por mês.</summary>
public class Recorrencia
{
    public long Id { get; set; }
    public string Identificacao { get; set; } = "";
    public bool Ativa { get; set; } = true;

    public long? ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public long? ServicoCatalogoId { get; set; }
    public ServicoCatalogo? ServicoCatalogo { get; set; }
    /// <summary>Descrição própria desta recorrência; vazio usa a descrição padrão do serviço.</summary>
    public string? DescricaoPersonalizada { get; set; }
    /// <summary>Informações complementares próprias; vazio usa as do serviço.</summary>
    public string? InformacoesComplementaresPersonalizadas { get; set; }

    /// <summary>
    /// Composição atual (cliente + serviço + personalizações), mantida sincronizada pelo sistema.
    /// É a fonte das linhas geradas e mantém compatibilidade com a versão anterior do esquema.
    /// </summary>
    public DadosTomador Tomador { get; set; } = new();
    public DadosServico Servico { get; set; } = new();
    public CamposVariaveis CamposVariaveis { get; set; }
    /// <summary>Mês de referência do serviço usado por padrão nas linhas geradas.</summary>
    public ReferenciaServico ReferenciaServico { get; set; }
    public string? Observacoes { get; set; }
    public DateTimeOffset CriadaEm { get; set; }
    public DateTimeOffset AtualizadaEm { get; set; }
    public DateTimeOffset? DesativadaEm { get; set; }
    public uint Versao { get; set; }
}

/// <summary>
/// Mês de EMISSÃO aberto no sistema (quando as notas saem). É por ele que o app organiza e exibe as notas.
/// O mês em que o serviço foi prestado fica em <see cref="Nota.MesReferencia"/>.
/// </summary>
public class Competencia
{
    public long Id { get; set; }
    public int Ano { get; set; }
    public int Mes { get; set; }
    public DateTimeOffset AbertaEm { get; set; }
    public List<Nota> Notas { get; set; } = [];

    public int Chave => ChaveDe(Ano, Mes);
    public static int ChaveDe(int ano, int mes) => ano * 100 + mes;
    public string Rotulo => $"{Mes:00}/{Ano}";
}

/// <summary>
/// Linha de uma competência: uma nota a emitir. Guarda uma cópia (snapshot) dos dados usados na competência,
/// independente de alterações posteriores no cadastro.
/// </summary>
public class Nota
{
    public long Id { get; set; }
    public long CompetenciaId { get; set; }
    public Competencia? Competencia { get; set; }
    public long? RecorrenciaId { get; set; }
    public Recorrencia? Recorrencia { get; set; }
    /// <summary>Cliente e serviço de origem (referência para histórico); os dados usados ficam na cópia abaixo.</summary>
    public long? ClienteId { get; set; }
    public long? ServicoCatalogoId { get; set; }
    public OrigemNota Origem { get; set; }

    public string Identificacao { get; set; } = "";
    public DadosTomador Tomador { get; set; } = new();
    public DadosServico Servico { get; set; } = new();
    public CamposVariaveis CamposVariaveis { get; set; }
    public CamposVariaveis CamposRevisados { get; set; }

    /// <summary>Mês de referência do serviço (primeiro dia do mês). Pode diferir do mês de emissão.</summary>
    public DateOnly MesReferencia { get; set; }
    /// <summary>Texto-fonte da descrição, com marcadores; a descrição resolvida fica em Servico.Descricao.</summary>
    public string? DescricaoModelo { get; set; }
    /// <summary>Texto-fonte das informações complementares, com marcadores.</summary>
    public string? InformacoesComplementaresModelo { get; set; }

    public decimal? Valor { get; set; }
    public SituacaoNota Situacao { get; set; } = SituacaoNota.Pendente;
    public string? MotivoIgnorada { get; set; }
    public CenarioSimulacao CenarioSimulacao { get; set; }

    // Identificação da DPS: atribuída uma única vez, no primeiro pedido de emissão, e reutilizada.
    public string? SerieDps { get; set; }
    public long? NumeroDps { get; set; }
    public string? IdentificadorDps { get; set; }
    public DateOnly? DataCompetencia { get; set; }
    /// <summary>Dados congelados da DPS (prestador, tomador, serviço, valores) no momento da confirmação.</summary>
    public string? DpsJson { get; set; }

    // Resultado da emissão
    public string? NumeroNfse { get; set; }
    public string? ChaveAcesso { get; set; }
    public DateTimeOffset? EmitidaEm { get; set; }
    public bool EmissaoSimulada { get; set; }
    /// <summary>XML autorizado retornado pelo provedor real. Nunca preenchido na simulação.</summary>
    public string? XmlAutorizado { get; set; }

    public string? UltimaMensagem { get; set; }
    public DateTimeOffset CriadaEm { get; set; }
    public DateTimeOffset AtualizadaEm { get; set; }
    public uint Versao { get; set; }

    public List<TentativaEmissao> Tentativas { get; set; } = [];

    public bool EstaBloqueadaParaEdicao =>
        Situacao is SituacaoNota.Processando or SituacaoNota.Emitida or SituacaoNota.ResultadoAConfirmar;

    /// <summary>Campos variáveis que ainda precisam de revisão nesta competência.</summary>
    public CamposVariaveis CamposPendentesDeRevisao => CamposVariaveis & ~CamposRevisados;
}

/// <summary>Pedido de emissão confirmado pelo usuário (um clique em "Emitir notas prontas").</summary>
public class LoteEmissao
{
    public long Id { get; set; }
    public long CompetenciaId { get; set; }
    public Guid ChaveIdempotencia { get; set; }
    public int Quantidade { get; set; }
    public decimal ValorTotal { get; set; }
    public string? SolicitadoPor { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
}

/// <summary>Item da fila de processamento (banco de dados como fila).</summary>
public class TrabalhoEmissao
{
    public long Id { get; set; }
    public long NotaId { get; set; }
    public Nota? Nota { get; set; }
    public long? LoteId { get; set; }
    public StatusTrabalho Status { get; set; }
    public DateTimeOffset ProximaExecucaoEm { get; set; }
    public string? BloqueadoPor { get; set; }
    public DateTimeOffset? BloqueadoAte { get; set; }
    public Guid? TokenBloqueio { get; set; }
    public int Execucoes { get; set; }
    public int FalhasTemporarias { get; set; }
    public int ConsultasIndisponiveis { get; set; }
    public string? UltimaMensagem { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset AtualizadoEm { get; set; }
    public DateTimeOffset? ConcluidoEm { get; set; }
}

public sealed record MensagemProvedor(string Codigo, string Descricao, string? Complemento = null);

/// <summary>Registro histórico de cada envio ou consulta feito ao provedor. Nunca é apagado.</summary>
public class TentativaEmissao
{
    public long Id { get; set; }
    public long NotaId { get; set; }
    public long? TrabalhoId { get; set; }
    public int Sequencia { get; set; }
    public TipoTentativa Tipo { get; set; }
    public ResultadoTentativa Resultado { get; set; }
    public DateTimeOffset IniciadaEm { get; set; }
    public DateTimeOffset? FinalizadaEm { get; set; }
    public string? IdentificadorDps { get; set; }
    public string Provedor { get; set; } = "";
    public string? WorkerId { get; set; }
    public string? Detalhe { get; set; }
    public List<MensagemProvedor> Mensagens { get; set; } = [];
    /// <summary>Cópia dos dados enviados (somente em envios).</summary>
    public string? DadosEnviadosJson { get; set; }
    public string? NumeroNfse { get; set; }
    public string? ChaveAcesso { get; set; }
}

/// <summary>Sinal de vida do worker, para exibição na interface.</summary>
public class StatusWorker
{
    public string WorkerId { get; set; } = "";
    public DateTimeOffset IniciadoEm { get; set; }
    public DateTimeOffset UltimoSinal { get; set; }
    public string? Provedor { get; set; }
}
