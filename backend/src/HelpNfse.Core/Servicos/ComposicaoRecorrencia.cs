using HelpNfse.Core.Dominio;

namespace HelpNfse.Core.Servicos;

/// <summary>Monta os dados efetivos de uma recorrência a partir do cliente, do serviço e das personalizações.</summary>
public static class ComposicaoRecorrencia
{
    public static void Aplicar(Recorrencia r, Cliente cliente, ServicoCatalogo servico)
    {
        r.ClienteId = cliente.Id;
        r.ServicoCatalogoId = servico.Id;
        r.Tomador = cliente.ParaTomador();
        r.Servico = servico.ParaDadosServico(
            cliente.IssRetido,
            string.IsNullOrWhiteSpace(r.DescricaoPersonalizada) ? null : r.DescricaoPersonalizada,
            string.IsNullOrWhiteSpace(r.InformacoesComplementaresPersonalizadas) ? null : r.InformacoesComplementaresPersonalizadas);
    }
}
