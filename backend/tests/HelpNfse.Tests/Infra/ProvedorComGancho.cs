using HelpNfse.Core.Provedores;
using HelpNfse.Core.Provedores.Simulacao;

namespace HelpNfse.Tests.Infra;

/// <summary>Decora o simulador para executar uma ação no meio da chamada (ex.: expirar o bloqueio).</summary>
public sealed class ProvedorComGancho(ProvedorSimulado interno, ProvedorComGancho.Gancho gancho) : IProvedorNfse
{
    public sealed class Gancho
    {
        public Func<Task>? AntesDoEnvio { get; set; }
        public Func<ResultadoEnvio, ResultadoEnvio>? DepoisDoEnvio { get; set; }
        public Func<ResultadoConsulta, ResultadoConsulta>? DepoisDaConsulta { get; set; }
    }

    public string Nome => interno.Nome;
    public bool Simulado => interno.Simulado;
    public string GerarIdentificadorDps(PrestadorDps prestador, string serie, long numero) => interno.GerarIdentificadorDps(prestador, serie, numero);
    public IReadOnlyList<string> VerificarConfiguracao(HelpNfse.Core.Dominio.Emissor? emissor) => interno.VerificarConfiguracao(emissor);

    public async Task<ResultadoEnvio> EmitirAsync(DadosDps dps, ContextoEnvio contexto, CancellationToken ct)
    {
        if (gancho.AntesDoEnvio is { } g) await g();
        var r = await interno.EmitirAsync(dps, contexto, ct);
        return gancho.DepoisDoEnvio is { } d ? d(r) : r;
    }

    public async Task<ResultadoConsulta> ConsultarPorDpsAsync(string identificadorDps, CancellationToken ct)
    {
        var r = await interno.ConsultarPorDpsAsync(identificadorDps, ct);
        return gancho.DepoisDaConsulta is { } d ? d(r) : r;
    }
}
