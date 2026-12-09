using HelpNfse.Core.Dados;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Provedores.NfseNacional;
using HelpNfse.Core.Provedores.Simulacao;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HelpNfse.Core.Servicos;

/// <summary>
/// Limpeza dos dados de teste (simulação e homologação): apaga clientes, serviços, recorrências, meses, notas e o
/// histórico de envio. Mantém o emissor — inclusive o próximo número da DPS, que nunca volta atrás, para nenhuma
/// DPS ser reaproveitada —, os usuários e as chaves de sessão.
/// </summary>
public sealed class ManutencaoServico(AppDbContext db, ILogger<ManutencaoServico> log)
{
    public const string TextoConfirmacao = "APAGAR";

    /// <summary>Provedores cujos registros não têm validade fiscal e por isso podem ser apagados.</summary>
    private static readonly string[] ProvedoresSemValidadeFiscal = [ProvedorSimulado.NomeProvedor, ProvedorNfseNacional.NomeProvedor];

    public async Task<ResumoDadosDto> ResumoAsync(CancellationToken ct) => new(
        await db.Clientes.CountAsync(ct),
        await db.ServicosCatalogo.CountAsync(ct),
        await db.Recorrencias.CountAsync(ct),
        await db.Competencias.CountAsync(ct),
        await db.Notas.CountAsync(ct),
        await db.Tentativas.CountAsync(ct));

    public async Task<ResumoDadosDto> ApagarDadosAsync(ApagarDadosDto dto, string? usuario, CancellationToken ct)
    {
        if (!string.Equals(dto.Confirmacao?.Trim(), TextoConfirmacao, StringComparison.Ordinal))
            throw new ErroNegocio($"Para confirmar, digite {TextoConfirmacao}.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Segura a fila e as notas até o fim da transação: nenhum envio ou consulta começa durante a limpeza.
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE trabalhos_emissao, notas IN EXCLUSIVE MODE", ct);

        if (await db.Trabalhos.AnyAsync(t => t.Status == StatusTrabalho.Pendente || t.Status == StatusTrabalho.EmExecucao, ct))
            throw ErroNegocio.Conflito("Há emissões ou consultas na fila. Aguarde a fila terminar e tente de novo.");

        // Proteção para o futuro: registros de um ambiente com validade fiscal nunca são apagados por aqui.
        if (await db.Tentativas.AnyAsync(t => !ProvedoresSemValidadeFiscal.Contains(t.Provedor), ct))
            throw ErroNegocio.Conflito("Há envios a um ambiente com validade fiscal. Esses registros não podem ser apagados.");

        var apagados = await ResumoAsync(ct);

        // Ordem das chaves estrangeiras (todas Restrict): primeiro quem referencia, depois quem é referenciado.
        await db.Tentativas.ExecuteDeleteAsync(ct);
        await db.Trabalhos.ExecuteDeleteAsync(ct);
        await db.Lotes.ExecuteDeleteAsync(ct);
        await db.Notas.ExecuteDeleteAsync(ct);
        await db.Competencias.ExecuteDeleteAsync(ct);
        await db.Recorrencias.ExecuteDeleteAsync(ct);
        await db.Clientes.ExecuteDeleteAsync(ct);
        await db.ServicosCatalogo.ExecuteDeleteAsync(ct);
        await db.SimuladorRegistros.ExecuteDeleteAsync(ct);

        await tx.CommitAsync(ct);

        log.LogWarning("Dados de teste apagados por {Usuario}: {Clientes} clientes, {Servicos} serviços, {Recorrencias} recorrências, "
            + "{Meses} meses, {Notas} notas e {Envios} registros de envio. Emissor mantido.",
            usuario ?? "(desconhecido)", apagados.Clientes, apagados.Servicos, apagados.Recorrencias,
            apagados.Meses, apagados.Notas, apagados.Envios);

        return apagados;
    }
}
