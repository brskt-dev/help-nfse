using HelpNfse.Core.Dados;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Validacao;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HelpNfse.Core.Servicos;

// ---------- DTOs ----------
public sealed record ClienteResumoDto(
    long Id, string Nome, string Documento, string? Email, bool IssRetido, bool Ativo, int Recorrencias);

public sealed record ClienteDto(
    long Id, DadosTomador Dados, bool IssRetido, bool Ativo, string? Observacoes, DateTimeOffset AtualizadoEm, uint Versao,
    List<RecorrenciaResumoDto> Recorrencias);

public sealed record SalvarClienteDto(DadosTomador Dados, bool IssRetido, string? Observacoes, uint? Versao);

public sealed record ServicoResumoDto(
    long Id, string Nome, string Descricao, string? CodigoTributacaoNacional, string? CodigoNbs, bool Ativo, int Recorrencias);

/// <summary>Serviço com os parâmetros fiscais em <see cref="DadosServico"/> (o campo IssRetido não se aplica: vem do cliente).</summary>
public sealed record ServicoDto(
    long Id, string Nome, DadosServico Dados, bool Ativo, DateTimeOffset AtualizadoEm, uint Versao, int Recorrencias);

public sealed record SalvarServicoDto(string Nome, DadosServico Dados, uint? Versao);

// ---------- Clientes ----------
public sealed class ClienteServico(AppDbContext db, TimeProvider relogio)
{
    public async Task<List<ClienteResumoDto>> ListarAsync(bool incluirInativos, CancellationToken ct)
    {
        var q = db.Clientes.AsNoTracking();
        if (!incluirInativos) q = q.Where(c => c.Ativo);
        var contagem = await db.Recorrencias.AsNoTracking().Where(r => r.Ativa && r.ClienteId != null)
            .GroupBy(r => r.ClienteId!.Value).Select(g => new { g.Key, Qtd = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Qtd, ct);
        var lista = await q.OrderBy(c => c.Nome).ToListAsync(ct);
        return lista.Select(c => new ClienteResumoDto(c.Id, c.Nome, c.Documento, c.Email, c.IssRetido, c.Ativo,
            contagem.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<ClienteDto> ObterAsync(long id, CancellationToken ct)
    {
        var c = await db.Clientes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw ErroNegocio.NaoEncontrado("Cliente");
        var recs = await db.Recorrencias.AsNoTracking().Include(r => r.ServicoCatalogo).Where(r => r.ClienteId == id)
            .OrderByDescending(r => r.Ativa).ThenBy(r => r.Identificacao).ToListAsync(ct);
        return new ClienteDto(c.Id, c.ParaTomador(), c.IssRetido, c.Ativo, c.Observacoes, c.AtualizadoEm, c.Versao,
            recs.Select(RecorrenciaServico.ParaResumo).ToList());
    }

    public async Task<ClienteDto> CriarAsync(SalvarClienteDto dto, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var c = new Cliente { CriadoEm = agora };
        Aplicar(c, dto, agora);
        db.Clientes.Add(c);
        await SalvarAsync(ct);
        return await ObterAsync(c.Id, ct);
    }

    public async Task<ClienteDto> AtualizarAsync(long id, SalvarClienteDto dto, CancellationToken ct)
    {
        var c = await db.Clientes.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw ErroNegocio.NaoEncontrado("Cliente");
        if (dto.Versao is { } v) db.Entry(c).Property(x => x.Versao).OriginalValue = v;
        Aplicar(c, dto, relogio.GetUtcNow());
        // Recorrências passam a usar os dados novos; meses já abertos e notas emitidas não mudam.
        var recs = await db.Recorrencias.Include(r => r.ServicoCatalogo).Where(r => r.ClienteId == id).ToListAsync(ct);
        foreach (var r in recs.Where(r => r.ServicoCatalogo is not null))
        {
            ComposicaoRecorrencia.Aplicar(r, c, r.ServicoCatalogo!);
            r.AtualizadaEm = c.AtualizadoEm;
        }
        await SalvarAsync(ct);
        return await ObterAsync(id, ct);
    }

    public async Task DefinirAtivoAsync(long id, bool ativo, CancellationToken ct)
    {
        var c = await db.Clientes.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw ErroNegocio.NaoEncontrado("Cliente");
        c.Ativo = ativo;
        c.AtualizadoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private static void Aplicar(Cliente c, SalvarClienteDto dto, DateTimeOffset agora)
    {
        var t = Validadores.NormalizarTomador(dto.Dados ?? new());
        c.Documento = t.Documento;
        c.Nome = t.Nome;
        c.Email = t.Email;
        c.Telefone = t.Telefone;
        c.InscricaoMunicipal = t.InscricaoMunicipal;
        c.Endereco = t.Endereco;
        c.IssRetido = dto.IssRetido;
        c.Observacoes = Formatos.Limpar(dto.Observacoes);
        c.AtualizadoEm = agora;
        var erros = new List<string>();
        Validadores.ValidarTomador(t, erros);
        if (erros.Count > 0) throw new ErroNegocio("Verifique os dados do cliente.", 400, erros);
    }

    private async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ErroNegocio.Conflito("O cliente foi alterado em outra tela. Recarregue e tente novamente.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ErroNegocio("Já existe um cliente com este CPF/CNPJ.");
        }
    }
}

// ---------- Serviços ----------
public sealed class ServicoCatalogoServico(AppDbContext db, TimeProvider relogio)
{
    public async Task<List<ServicoResumoDto>> ListarAsync(bool incluirInativos, CancellationToken ct)
    {
        var q = db.ServicosCatalogo.AsNoTracking();
        if (!incluirInativos) q = q.Where(s => s.Ativo);
        var contagem = await ContagemAsync(ct);
        var lista = await q.OrderBy(s => s.Nome).ToListAsync(ct);
        return lista.Select(s => new ServicoResumoDto(s.Id, s.Nome, s.Descricao, s.CodigoTributacaoNacional, s.CodigoNbs, s.Ativo,
            contagem.GetValueOrDefault(s.Id))).ToList();
    }

    public async Task<ServicoDto> ObterAsync(long id, CancellationToken ct)
    {
        var s = await db.ServicosCatalogo.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw ErroNegocio.NaoEncontrado("Serviço");
        var contagem = await ContagemAsync(ct);
        return new ServicoDto(s.Id, s.Nome, s.ParaDadosServico(false), s.Ativo, s.AtualizadoEm, s.Versao, contagem.GetValueOrDefault(s.Id));
    }

    public async Task<ServicoDto> CriarAsync(SalvarServicoDto dto, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var s = new ServicoCatalogo { CriadoEm = agora };
        Aplicar(s, dto, agora);
        db.ServicosCatalogo.Add(s);
        await SalvarAsync(ct);
        return await ObterAsync(s.Id, ct);
    }

    public async Task<ServicoDto> AtualizarAsync(long id, SalvarServicoDto dto, CancellationToken ct)
    {
        var s = await db.ServicosCatalogo.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw ErroNegocio.NaoEncontrado("Serviço");
        if (dto.Versao is { } v) db.Entry(s).Property(x => x.Versao).OriginalValue = v;
        Aplicar(s, dto, relogio.GetUtcNow());
        var recs = await db.Recorrencias.Include(r => r.Cliente).Where(r => r.ServicoCatalogoId == id).ToListAsync(ct);
        foreach (var r in recs.Where(r => r.Cliente is not null))
        {
            ComposicaoRecorrencia.Aplicar(r, r.Cliente!, s);
            r.AtualizadaEm = s.AtualizadoEm;
        }
        await SalvarAsync(ct);
        return await ObterAsync(id, ct);
    }

    public async Task DefinirAtivoAsync(long id, bool ativo, CancellationToken ct)
    {
        var s = await db.ServicosCatalogo.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw ErroNegocio.NaoEncontrado("Serviço");
        s.Ativo = ativo;
        s.AtualizadoEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private Task<Dictionary<long, int>> ContagemAsync(CancellationToken ct) =>
        db.Recorrencias.AsNoTracking().Where(r => r.Ativa && r.ServicoCatalogoId != null)
            .GroupBy(r => r.ServicoCatalogoId!.Value).Select(g => new { g.Key, Qtd = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Qtd, ct);

    private static void Aplicar(ServicoCatalogo s, SalvarServicoDto dto, DateTimeOffset agora)
    {
        var d = Validadores.NormalizarServico(dto.Dados ?? new());
        s.Nome = (dto.Nome ?? "").Trim();
        s.Descricao = d.Descricao;
        s.CodigoTributacaoNacional = d.CodigoTributacaoNacional;
        s.CodigoTributacaoMunicipal = d.CodigoTributacaoMunicipal;
        s.CodigoNbs = d.CodigoNbs;
        s.CodigoMunicipioPrestacao = d.CodigoMunicipioPrestacao;
        s.TributacaoIssqn = d.TributacaoIssqn;
        s.AliquotaIss = d.AliquotaIss;
        s.CstIbsCbs = d.CstIbsCbs;
        s.ClassificacaoTributariaIbsCbs = d.ClassificacaoTributariaIbsCbs;
        s.IndicadorOperacaoIbsCbs = d.IndicadorOperacaoIbsCbs;
        s.InformacoesComplementares = d.InformacoesComplementares;
        s.AtualizadoEm = agora;
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(s.Nome)) erros.Add("Informe o nome do serviço.");
        Validadores.ValidarServico(d, erros, exigirCodigos: false);
        if (erros.Count > 0) throw new ErroNegocio("Verifique os dados do serviço.", 400, erros);
    }

    private async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ErroNegocio.Conflito("O serviço foi alterado em outra tela. Recarregue e tente novamente.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ErroNegocio("Já existe um serviço com este nome.");
        }
    }
}
