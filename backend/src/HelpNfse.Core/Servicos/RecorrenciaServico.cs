using HelpNfse.Core.Dados;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Validacao;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HelpNfse.Core.Servicos;

public sealed class RecorrenciaServico(AppDbContext db, TimeProvider relogio)
{
    public async Task<List<RecorrenciaResumoDto>> ListarAsync(bool incluirInativas, CancellationToken ct)
    {
        var q = db.Recorrencias.AsNoTracking().Include(r => r.ServicoCatalogo).AsQueryable();
        if (!incluirInativas) q = q.Where(r => r.Ativa);
        var lista = await q.OrderByDescending(r => r.Ativa).ThenBy(r => r.Identificacao).ToListAsync(ct);
        return lista.Select(ParaResumo).ToList();
    }

    internal static RecorrenciaResumoDto ParaResumo(Recorrencia r) => new(
        r.Id, r.Identificacao, r.Ativa, r.ClienteId, r.Tomador.Nome, r.Tomador.Documento, r.ServicoCatalogoId,
        r.ServicoCatalogo?.Nome, r.Servico.Descricao, r.CamposVariaveis, r.ReferenciaServico, r.AtualizadaEm);

    public async Task<RecorrenciaDto> ObterAsync(long id, CancellationToken ct)
    {
        var r = await db.Recorrencias.AsNoTracking().Include(x => x.Cliente).Include(x => x.ServicoCatalogo)
                    .SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw ErroNegocio.NaoEncontrado("Recorrência");
        var historico = await db.Notas.AsNoTracking()
            .Where(n => n.RecorrenciaId == id)
            .OrderByDescending(n => n.Competencia!.Ano).ThenByDescending(n => n.Competencia!.Mes)
            .Select(n => new HistoricoRecorrenciaDto(n.Id, n.Competencia!.Ano, n.Competencia.Mes, n.MesReferencia, n.Valor, n.Situacao,
                n.NumeroNfse, n.EmitidaEm))
            .ToListAsync(ct);
        return new RecorrenciaDto(r.Id, r.Identificacao, r.Ativa, r.ClienteId, r.Cliente?.Nome, r.ServicoCatalogoId,
            r.ServicoCatalogo?.Nome, r.DescricaoPersonalizada, r.InformacoesComplementaresPersonalizadas, r.Tomador, r.Servico,
            r.CamposVariaveis, r.ReferenciaServico, r.Observacoes, r.CriadaEm, r.AtualizadaEm, r.DesativadaEm, r.Versao, historico);
    }

    public async Task<RecorrenciaDto> CriarAsync(SalvarRecorrenciaDto dto, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var r = new Recorrencia { Ativa = true, CriadaEm = agora };
        await AplicarAsync(r, dto, agora, ct);
        db.Recorrencias.Add(r);
        await SalvarAsync(ct);
        return await ObterAsync(r.Id, ct);
    }

    public async Task<RecorrenciaDto> AtualizarAsync(long id, SalvarRecorrenciaDto dto, CancellationToken ct)
    {
        var r = await db.Recorrencias.SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw ErroNegocio.NaoEncontrado("Recorrência");
        if (dto.Versao is { } v) db.Entry(r).Property(x => x.Versao).OriginalValue = v;
        await AplicarAsync(r, dto, relogio.GetUtcNow(), ct);
        await SalvarAsync(ct);
        return await ObterAsync(r.Id, ct);
    }

    /// <summary>Desativa sem apagar: linhas e notas já geradas continuam no histórico.</summary>
    public async Task DefinirAtivaAsync(long id, bool ativa, CancellationToken ct)
    {
        var r = await db.Recorrencias.SingleOrDefaultAsync(x => x.Id == id, ct)
                ?? throw ErroNegocio.NaoEncontrado("Recorrência");
        var agora = relogio.GetUtcNow();
        r.Ativa = ativa;
        r.DesativadaEm = ativa ? null : agora;
        r.AtualizadaEm = agora;
        await db.SaveChangesAsync(ct);
    }

    private async Task AplicarAsync(Recorrencia r, SalvarRecorrenciaDto dto, DateTimeOffset agora, CancellationToken ct)
    {
        var cliente = await db.Clientes.SingleOrDefaultAsync(c => c.Id == dto.ClienteId, ct);
        var servico = await db.ServicosCatalogo.SingleOrDefaultAsync(s => s.Id == dto.ServicoCatalogoId, ct);
        var erros = new List<string>();
        if (cliente is null) erros.Add("Selecione o cliente.");
        else if (!cliente.Ativo && cliente.Id != r.ClienteId) erros.Add("O cliente selecionado está inativo.");
        if (servico is null) erros.Add("Selecione o serviço.");
        else if (!servico.Ativo && servico.Id != r.ServicoCatalogoId) erros.Add("O serviço selecionado está inativo.");
        if (erros.Count > 0) throw new ErroNegocio("Verifique os dados da recorrência.", 400, erros);

        r.Identificacao = string.IsNullOrWhiteSpace(dto.Identificacao) ? $"{cliente!.Nome} — {servico!.Nome}" : dto.Identificacao.Trim();
        if (r.Identificacao.Length > 120) r.Identificacao = r.Identificacao[..120];
        r.DescricaoPersonalizada = Formatos.Limpar(dto.DescricaoPersonalizada);
        r.InformacoesComplementaresPersonalizadas = Formatos.Limpar(dto.InformacoesComplementaresPersonalizadas);
        r.CamposVariaveis = dto.CamposVariaveis;
        r.ReferenciaServico = dto.ReferenciaServico;
        r.Observacoes = Formatos.Limpar(dto.Observacoes);
        r.AtualizadaEm = agora;
        ComposicaoRecorrencia.Aplicar(r, cliente!, servico!);

        erros = Validadores.ValidarRecorrencia(r);
        if (erros.Count > 0) throw new ErroNegocio("Verifique os dados da recorrência.", 400, erros);
    }

    private async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ErroNegocio.Conflito("A recorrência foi alterada em outra tela. Recarregue e tente novamente.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ErroNegocio("Já existe uma recorrência com esta identificação.");
        }
    }
}
