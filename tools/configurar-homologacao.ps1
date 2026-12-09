<#
.SYNOPSIS
  Liga (ou desliga) a homologação da NFS-e Nacional no servidor, gravando o secret APP_ENV do repositório.

.DESCRIPTION
  - Roda na SUA máquina, com o GitHub CLI (gh) autenticado. O certificado e a senha não aparecem na tela,
    não são gravados em disco e não passam por chat nem pelo repositório.
  - Confere localmente a senha e a validade do certificado antes de gravar.
  - Grava no APP_ENV: Emissao__Provedor=NfseNacionalHomologacao, Certificado__ConteudoBase64 e
    Certificado__SenhaBase64 (a senha vai em Base64 porque o arquivo de variáveis do Compose interpretaria $, # e aspas).
  - As chaves que já estão na VPS (Admin__*, Demo__*) continuam lá: o env-set do servidor mescla.
  - Depois, aplique com:  gh workflow run ops.yml -f command=env-sync --repo brskt-dev/help-nfse

.PARAMETER Pfx
  Caminho do certificado A1 (.pfx/.p12). Dica: arraste o arquivo para a janela do PowerShell.

.PARAMETER VoltarParaSimulacao
  Em vez de ligar a homologação, grava Emissao__Provedor=Simulacao.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\configurar-homologacao.ps1 -Pfx "C:\certificados\meu-a1.pfx"
#>
param(
    [string]$Pfx,
    [switch]$VoltarParaSimulacao,
    [string]$Repositorio = 'brskt-dev/help-nfse'
)

$ErrorActionPreference = 'Stop'

if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    Write-Host 'GitHub CLI (gh) não encontrado. Instale em https://cli.github.com e rode "gh auth login".' -ForegroundColor Red
    exit 1
}

if ($VoltarParaSimulacao) {
    $conteudo = 'Emissao__Provedor=Simulacao'
} else {
    if (-not $Pfx -or -not (Test-Path -LiteralPath $Pfx -PathType Leaf)) {
        Write-Host "Informe o arquivo do certificado com -Pfx (não encontrado: '$Pfx')." -ForegroundColor Red
        exit 1
    }
    $caminho = (Resolve-Path -LiteralPath $Pfx).Path
    $senhaSegura = Read-Host -AsSecureString 'Senha do certificado (não será exibida)'
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($senhaSegura)
    try {
        $senha = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    } finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }

    # Confere senha, chave privada e validade antes de enviar qualquer coisa.
    try {
        $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(
            $caminho, $senhaSegura, [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::EphemeralKeySet)
    } catch {
        Write-Host 'Não foi possível abrir o certificado: confira a senha.' -ForegroundColor Red
        exit 1
    }
    if (-not $cert.HasPrivateKey) { Write-Host 'O certificado não tem chave privada.' -ForegroundColor Red; exit 1 }
    if ($cert.NotAfter -lt (Get-Date)) { Write-Host "O certificado venceu em $($cert.NotAfter)." -ForegroundColor Red; exit 1 }
    Write-Host "Certificado OK: válido até $($cert.NotAfter.ToString('dd/MM/yyyy'))."
    $cert.Dispose()

    $pfxBase64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($caminho))
    $senhaBase64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($senha))
    Remove-Variable senha
    $conteudo = "Emissao__Provedor=NfseNacionalHomologacao`nCertificado__ConteudoBase64=$pfxBase64`nCertificado__SenhaBase64=$senhaBase64"
    Remove-Variable pfxBase64, senhaBase64
}

# Envia pelo stdin (nunca pela linha de comando, que fica visível na lista de processos).
$OutputEncoding = New-Object System.Text.UTF8Encoding $false
$conteudo | gh secret set APP_ENV --repo $Repositorio
if ($LASTEXITCODE -ne 0) { Write-Host 'Falha ao gravar o secret APP_ENV.' -ForegroundColor Red; exit 1 }
Remove-Variable conteudo

Write-Host ''
Write-Host 'APP_ENV gravado. Para aplicar no servidor (grava as variáveis e recria os serviços):' -ForegroundColor Green
Write-Host "  gh workflow run ops.yml -f command=env-sync --repo $Repositorio"
