using System.Text.Json;
using HelpNfse.Core.Dados;
using HelpNfse.Core.Dominio;
using HelpNfse.Core.Emissao;
using HelpNfse.Core.Servicos;
using Microsoft.EntityFrameworkCore;

namespace HelpNfse.Core.Provedores.NfseNacional;

public sealed record PreviaDpsDto(
    string IdentificadorDps, bool NumeroProvisorio, List<string> ErrosRegras, List<string> ErrosEsquema, string? Xml, string Observacao);

/// <summary>
/// Gera o XML da DPS no leiaute nacional para conferência (sem assinatura e sem envio). Usa os dados congelados
/// da nota, quando já confirmada, ou os dados atuais com um número de DPS provisório (não reservado).
/// </summary>
public sealed class PreviaDpsNacional(AppDbContext db, TimeProvider relogio)
{
    public async Task<PreviaDpsDto> GerarAsync(long notaId, CancellationToken ct)
    {
        var n = await db.Notas.AsNoTracking().Include(x => x.Competencia).SingleOrDefaultAsync(x => x.Id == notaId, ct)
                ?? throw ErroNegocio.NaoEncontrado("Nota");
        var agora = relogio.GetUtcNow();
        DadosDps dps;
        var provisorio = false;
        if (n.DpsJson is not null)
        {
            dps = JsonSerializer.Deserialize<DadosDps>(n.DpsJson, JsonOpcoes.Padrao)!;
            // Notas confirmadas na simulação guardam o identificador do simulador; a prévia usa sempre o formato oficial.
            if (!dps.IdentificadorDps.StartsWith("DPS", StringComparison.Ordinal))
                dps = dps with
                {
                    IdentificadorDps = LeiauteDps.Identificador(dps.Prestador.Endereco.CodigoMunicipio ?? "0000000",
                        dps.Prestador.Cnpj, dps.Serie, dps.Numero),
                };
        }
        else
        {
            var emissor = await db.Emissores.AsNoTracking().SingleOrDefaultAsync(ct)
                          ?? throw new ErroNegocio("Configure o emissor antes de gerar a DPS.");
            if (n.Valor is null) throw new ErroNegocio("Informe o valor da nota antes de gerar a DPS.");
            provisorio = true;
            var serie = n.SerieDps ?? emissor.SerieDps;
            var numero = n.NumeroDps ?? emissor.ProximoNumeroDps;
            var prestador = ConstrutorDps.Prestador(emissor);
            DateOnly competencia;
            try { competencia = ConstrutorDps.CalcularDataCompetencia(emissor.RegraDataCompetencia, n.Competencia!.Ano, n.Competencia.Mes, agora); }
            catch (ErroNegocio) { competencia = DateOnly.FromDateTime(Formatos.ParaBrasilia(agora).DateTime); }
            dps = new DadosDps
            {
                IdentificadorDps = LeiauteDps.Identificador(emissor.Endereco.CodigoMunicipio ?? "0000000", emissor.Cnpj, serie, numero),
                Serie = serie,
                Numero = numero,
                DataCompetencia = competencia,
                CompetenciaAno = n.Competencia!.Ano,
                CompetenciaMes = n.Competencia.Mes,
                MesReferenciaServico = n.MesReferencia,
                ConfirmadaEm = agora,
                Prestador = prestador,
                Tomador = n.Tomador,
                Servico = n.Servico,
                Valor = n.Valor.Value,
                Provedor = "Previa",
                Simulacao = true,
            };
        }

        var parametros = new ParametrosGeracaoDps("2", "help-nfse-previa", agora);
        var regras = GeradorXmlDps.Verificar(dps, parametros);
        string? xml = null;
        var esquema = new List<string>();
        try
        {
            var doc = GeradorXmlDps.Gerar(dps, parametros);
            esquema = ValidadorEsquemaDps.Validar(doc);
            xml = doc.OuterXml;
        }
        catch (ErroNegocio e) when (regras.Count == 0)
        {
            regras.Add(e.Message);
            regras.AddRange(e.Detalhes);
        }
        catch (ErroNegocio)
        {
            // Os motivos já estão em "regras".
        }

        return new PreviaDpsDto(dps.IdentificadorDps, provisorio, regras, esquema, xml,
            "Prévia para conferência: XML sem assinatura, ambiente de homologação (tpAmb=2), nada foi enviado. "
            + (provisorio ? "Número da DPS provisório: o definitivo é atribuído na confirmação da emissão." : "Dados congelados na confirmação da emissão."));
    }
}
