using HelpNfse.Core.Configuracao;
using HelpNfse.Core.Dados;
using HelpNfse.Core.Emissao;
using HelpNfse.Core.Provedores;
using HelpNfse.Core.Provedores.NfseNacional;
using HelpNfse.Core.Provedores.Simulacao;
using HelpNfse.Core.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HelpNfse.Core;

public static class ConfiguracaoServicos
{
    public const string ConnectionStringApp = "Default";
    public const string ConnectionStringMigracoes = "Migrations";

    public static string ObterConnectionString(IConfiguration config, string nome = ConnectionStringApp) =>
        config.GetConnectionString(nome) is { Length: > 0 } cs
            ? cs
            : throw new InvalidOperationException(
                $"Connection string '{nome}' não configurada (variável ConnectionStrings__{nome}).");

    public static void ConfigurarBanco(DbContextOptionsBuilder o, string connectionString) =>
        o.UseNpgsql(connectionString, npg => npg.MigrationsHistoryTable("__ef_migrations_history"))
         .UseSnakeCaseNamingConvention();

    /// <summary>Serviços compartilhados entre API e worker.</summary>
    public static IServiceCollection AddHelpNfseCore(this IServiceCollection services, IConfiguration config)
    {
        var cs = ObterConnectionString(config);
        services.AddDbContextFactory<AppDbContext>(o => ConfigurarBanco(o, cs));

        services.Configure<OpcoesEmissao>(config.GetSection(OpcoesEmissao.Secao));
        services.Configure<OpcoesSimulacao>(config.GetSection(OpcoesSimulacao.Secao));
        services.Configure<OpcoesCertificado>(config.GetSection(OpcoesCertificado.Secao));
        services.Configure<OpcoesNfseNacional>(config.GetSection(OpcoesNfseNacional.Secao));
        services.Configure<OpcoesDemo>(config.GetSection(OpcoesDemo.Secao));
        services.TryAddSingleton(TimeProvider.System);

        // Emissão em produção não existe nesta versão: só a simulação e a Produção Restrita (homologação).
        var provedor = config.GetSection(OpcoesEmissao.Secao)["Provedor"] ?? ProvedorSimulado.NomeProvedor;
        services.TryAddSingleton<IInterruptorProcesso, InterruptorPorExcecao>();
        if (string.Equals(provedor, ProvedorSimulado.NomeProvedor, StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IProvedorNfse, ProvedorSimulado>();
        else if (string.Equals(provedor, ProvedorNfseNacional.NomeProvedor, StringComparison.OrdinalIgnoreCase))
            services.AddSingleton<IProvedorNfse, ProvedorNfseNacional>();
        else
            throw new InvalidOperationException(
                $"Provedor '{provedor}' não está disponível nesta versão. Use '{ProvedorSimulado.NomeProvedor}' ou "
                + $"'{ProvedorNfseNacional.NomeProvedor}' (Produção Restrita, sem validade jurídica).");

        services.AddScoped<EmissorServico>();
        services.AddScoped<ClienteServico>();
        services.AddScoped<ServicoCatalogoServico>();
        services.AddScoped<RecorrenciaServico>();
        services.AddScoped<CompetenciaServico>();
        services.AddScoped<NotaServico>();
        services.AddScoped<EmissaoServico>();
        services.AddScoped<ManutencaoServico>();
        services.AddScoped<Documentos.DocumentosServico>();
        services.AddScoped<Provedores.NfseNacional.PreviaDpsNacional>();
        services.AddSingleton<ProcessadorEmissao>();
        return services;
    }
}
