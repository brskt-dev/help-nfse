using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using HelpNfse.Core.Configuracao;
using HelpNfse.Core.Servicos;

namespace HelpNfse.Core.Provedores.NfseNacional;

/// <summary>Resumo público do certificado (nunca inclui chave ou senha).</summary>
public sealed record InfoCertificado(string Titular, string? Cnpj, DateTimeOffset ValidoDe, DateTimeOffset ValidoAte, string Impressao);

/// <summary>
/// Carrega o certificado A1 (.pfx) a partir de secrets do servidor: arquivo montado ou conteúdo Base64, com a senha em
/// arquivo ou variável. Nada disso é registrado em log nem exposto pela API.
/// </summary>
public static partial class CarregadorCertificado
{
    [GeneratedRegex(@":(\d{14})(?:\D|$)")] private static partial Regex CnpjNoAssunto();

    public static X509Certificate2 Carregar(OpcoesCertificado op, TimeProvider relogio)
    {
        if (!op.Configurado)
            throw new ErroNegocio("Certificado A1 não configurado no servidor (Certificado__CaminhoArquivo ou Certificado__ConteudoBase64).");
        var senha = !string.IsNullOrEmpty(op.CaminhoArquivoSenha) ? File.ReadAllText(op.CaminhoArquivoSenha).TrimEnd('\r', '\n') : op.Senha;
        byte[] pfx;
        try
        {
            pfx = !string.IsNullOrWhiteSpace(op.CaminhoArquivo)
                ? File.ReadAllBytes(op.CaminhoArquivo)
                : Convert.FromBase64String(op.ConteudoBase64!.Trim());
        }
        catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException)
        {
            throw new ErroNegocio("Não foi possível ler o certificado configurado no servidor.");
        }

        X509Certificate2 cert;
        try
        {
            cert = X509CertificateLoader.LoadPkcs12(pfx, senha, X509KeyStorageFlags.EphemeralKeySet);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            throw new ErroNegocio("Certificado ou senha inválidos.");
        }
        finally
        {
            Array.Clear(pfx);
        }
        if (!cert.HasPrivateKey) throw new ErroNegocio("O certificado não contém a chave privada.");
        var agora = relogio.GetUtcNow();
        if (cert.NotAfter.ToUniversalTime() < agora.UtcDateTime) throw new ErroNegocio($"O certificado venceu em {cert.NotAfter:dd/MM/yyyy}.");
        return cert;
    }

    public static InfoCertificado Resumir(X509Certificate2 cert)
    {
        var cnpj = CnpjNoAssunto().Match(cert.Subject) is { Success: true } m ? m.Groups[1].Value : null;
        return new InfoCertificado(cert.GetNameInfo(X509NameType.SimpleName, false), cnpj,
            new DateTimeOffset(cert.NotBefore.ToUniversalTime()), new DateTimeOffset(cert.NotAfter.ToUniversalTime()), cert.Thumbprint);
    }
}
