using System.Security.Claims;
using HelpNfse.Core.Configuracao;
using HelpNfse.Core.Dados;
using HelpNfse.Core.Documentos.Danfse;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Provedores;
using HelpNfse.Core.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HelpNfse.Api.Endpoints;

public static class CadastroEndpoints
{
    /// <summary>Faixa permanente do topo: deixa claro que nada emitido aqui tem valor fiscal.</summary>
    private static string Aviso(IProvedorNfse provedor) => provedor.Simulado
        ? "SIMULAÇÃO — SEM VALIDADE FISCAL"
        : "HOMOLOGAÇÃO NFS-e NACIONAL — SEM VALIDADE JURÍDICA";

    public static void MapSistemaEndpoints(this RouteGroupBuilder api)
    {
        // Público (também aparece na tela de login): só informa o tipo de ambiente.
        api.MapGet("/ambiente", (IProvedorNfse provedor) => new AmbienteDto(provedor.Simulado, Aviso(provedor))).AllowAnonymous();

        api.MapGet("/sistema", async (AppDbContext db, IProvedorNfse provedor, IOptions<OpcoesCertificado> cert,
            TimeProvider relogio, CancellationToken ct) =>
        {
            var agora = relogio.GetUtcNow();
            var workers = await db.StatusWorkers.AsNoTracking().OrderByDescending(w => w.UltimoSinal).Take(5).ToListAsync(ct);
            var pendentes = await db.Trabalhos.CountAsync(t => t.Status == StatusTrabalho.Pendente || t.Status == StatusTrabalho.EmExecucao, ct);
            var versao = Environment.GetEnvironmentVariable("APP_VERSION") ?? typeof(Program).Assembly.GetName().Version?.ToString() ?? "dev";
            return new SistemaDto(provedor.Nome, provedor.Simulado, Aviso(provedor),
                cert.Value.Configurado,
                workers.Select(w => new StatusWorkerDto(w.WorkerId, w.IniciadoEm, w.UltimoSinal, agora - w.UltimoSinal < TimeSpan.FromSeconds(45))).ToList(),
                pendentes, versao);
        });
    }

    public static void MapMunicipioEndpoints(this RouteGroupBuilder api)
    {
        // Tabela do IBGE embutida (a mesma do DANFSe): mostra o nome do município ao lado do código digitado.
        api.MapGet("/municipios/{codigo}", (string codigo) =>
        {
            var c = Formatos.ApenasDigitos(codigo);
            return RecursosDanfse.Municipio(c) is { } m
                ? new MunicipioDto(c, true, m.Nome, m.Uf)
                : new MunicipioDto(c, false, null, null);
        });
    }

    public static void MapEmissorEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/emissor");
        g.MapGet("", (EmissorServico s, CancellationToken ct) => s.ObterAsync(ct));
        g.MapPut("", (SalvarEmissorDto dto, EmissorServico s, CancellationToken ct) => s.SalvarAsync(dto, ct));
    }

    /// <summary>Limpeza dos dados de teste. Mantém o emissor e os usuários.</summary>
    public static void MapManutencaoEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/manutencao");
        g.MapGet("/dados", (ManutencaoServico s, CancellationToken ct) => s.ResumoAsync(ct));
        g.MapPost("/apagar-dados", (ApagarDadosDto dto, ManutencaoServico s, ClaimsPrincipal user, CancellationToken ct) =>
            s.ApagarDadosAsync(dto, user.Identity?.Name, ct));
    }

    public static void MapClienteServicoEndpoints(this RouteGroupBuilder api)
    {
        var c = api.MapGroup("/clientes");
        c.MapGet("", (bool? incluirInativos, ClienteServico s, CancellationToken ct) => s.ListarAsync(incluirInativos ?? false, ct));
        c.MapGet("/{id:long}", (long id, ClienteServico s, CancellationToken ct) => s.ObterAsync(id, ct));
        c.MapPost("", async (SalvarClienteDto dto, ClienteServico s, CancellationToken ct) =>
        {
            var r = await s.CriarAsync(dto, ct);
            return Results.Created($"/api/clientes/{r.Id}", r);
        });
        c.MapPut("/{id:long}", (long id, SalvarClienteDto dto, ClienteServico s, CancellationToken ct) => s.AtualizarAsync(id, dto, ct));
        c.MapPost("/{id:long}/desativar", async (long id, ClienteServico s, CancellationToken ct) =>
        {
            await s.DefinirAtivoAsync(id, false, ct);
            return Results.NoContent();
        });
        c.MapPost("/{id:long}/reativar", async (long id, ClienteServico s, CancellationToken ct) =>
        {
            await s.DefinirAtivoAsync(id, true, ct);
            return Results.NoContent();
        });

        var sv = api.MapGroup("/servicos");
        sv.MapGet("", (bool? incluirInativos, ServicoCatalogoServico s, CancellationToken ct) => s.ListarAsync(incluirInativos ?? false, ct));
        sv.MapGet("/{id:long}", (long id, ServicoCatalogoServico s, CancellationToken ct) => s.ObterAsync(id, ct));
        sv.MapPost("", async (SalvarServicoDto dto, ServicoCatalogoServico s, CancellationToken ct) =>
        {
            var r = await s.CriarAsync(dto, ct);
            return Results.Created($"/api/servicos/{r.Id}", r);
        });
        sv.MapPut("/{id:long}", (long id, SalvarServicoDto dto, ServicoCatalogoServico s, CancellationToken ct) => s.AtualizarAsync(id, dto, ct));
        sv.MapPost("/{id:long}/desativar", async (long id, ServicoCatalogoServico s, CancellationToken ct) =>
        {
            await s.DefinirAtivoAsync(id, false, ct);
            return Results.NoContent();
        });
        sv.MapPost("/{id:long}/reativar", async (long id, ServicoCatalogoServico s, CancellationToken ct) =>
        {
            await s.DefinirAtivoAsync(id, true, ct);
            return Results.NoContent();
        });
    }

    public static void MapRecorrenciaEndpoints(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/recorrencias");
        g.MapGet("", (bool? incluirInativas, RecorrenciaServico s, CancellationToken ct) => s.ListarAsync(incluirInativas ?? true, ct));
        g.MapGet("/{id:long}", (long id, RecorrenciaServico s, CancellationToken ct) => s.ObterAsync(id, ct));
        g.MapPost("", async (SalvarRecorrenciaDto dto, RecorrenciaServico s, CancellationToken ct) =>
        {
            var r = await s.CriarAsync(dto, ct);
            return Results.Created($"/api/recorrencias/{r.Id}", r);
        });
        g.MapPut("/{id:long}", (long id, SalvarRecorrenciaDto dto, RecorrenciaServico s, CancellationToken ct) => s.AtualizarAsync(id, dto, ct));
        g.MapPost("/{id:long}/desativar", async (long id, RecorrenciaServico s, CancellationToken ct) =>
        {
            await s.DefinirAtivaAsync(id, false, ct);
            return Results.NoContent();
        });
        g.MapPost("/{id:long}/reativar", async (long id, RecorrenciaServico s, CancellationToken ct) =>
        {
            await s.DefinirAtivaAsync(id, true, ct);
            return Results.NoContent();
        });
    }
}
