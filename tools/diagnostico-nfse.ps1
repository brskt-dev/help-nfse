<#
.SYNOPSIS
  Baixa a documentação oficial (Swagger/OpenAPI) da Sefin Nacional em PRODUÇÃO RESTRITA usando o certificado
  A1 (mTLS) e faz consultas inofensivas para registrar o formato das respostas.

.DESCRIPTION
  - Roda na SUA máquina; o certificado e a senha nunca saem dela e não são gravados.
  - A senha é pedida de forma mascarada.
  - Só faz leituras: a especificação da API e consultas GET/HEAD de uma DPS que não existe.
  - Gera a pasta nfse-diagnostico-<data> e um .zip com o resultado (sem segredos) para enviar ao help-nfse.

.PARAMETER Pfx
  Caminho do arquivo .pfx/.p12 do certificado A1. Dica: arraste o arquivo para a janela do PowerShell.

.PARAMETER Municipio
  Código IBGE (7 dígitos) do município do emissor, usado só para montar o Id da DPS de teste.
  Opcional; o padrão é 3550308 (São Paulo).

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\diagnostico-nfse.ps1 -Pfx "C:\certificados\meu-a1.pfx"
#>
param(
    [Parameter(Mandatory = $true)][string]$Pfx,
    [ValidatePattern('^\d{7}$')][string]$Municipio = '3550308'
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

if (-not (Test-Path -LiteralPath $Pfx -PathType Leaf)) {
    Write-Host "Arquivo do certificado não encontrado: $Pfx" -ForegroundColor Red
    Write-Host 'Informe o caminho real do .pfx (dica: arraste o arquivo para esta janela).'
    exit 1
}

$senha = Read-Host -AsSecureString 'Senha do certificado (não será exibida nem gravada)'
$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(
    (Resolve-Path -LiteralPath $Pfx).Path, $senha,
    [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::UserKeySet)
Remove-Variable senha

$saida = Join-Path (Get-Location) ("nfse-diagnostico-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $saida | Out-Null
$log = Join-Path $saida 'resumo.txt'
function Registrar([string]$texto) { Write-Host $texto; Add-Content -Path $log -Value $texto -Encoding UTF8 }

# Somente dados públicos do certificado.
Registrar "Validade: $($cert.NotBefore) a $($cert.NotAfter)  | Chave privada: $($cert.HasPrivateKey)"
$cnpj = if ($cert.Subject -match ':(\d{14})') { $Matches[1] } else { $null }
Registrar "CNPJ no certificado: $cnpj"

function Baixar([string]$url, [string]$arquivo) {
    try {
        $r = Invoke-WebRequest -Uri $url -Certificate $cert -UseBasicParsing -TimeoutSec 60
        [IO.File]::WriteAllBytes((Join-Path $saida $arquivo), $r.RawContentStream.ToArray())
        Registrar ("OK   {0} -> {1} ({2} bytes, {3})" -f $url, $arquivo, $r.RawContentLength, $r.Headers['Content-Type'])
        return $r
    } catch {
        $status = $null
        if ($_.Exception.Response) { $status = [int]$_.Exception.Response.StatusCode }
        Registrar ("FALHA {0} -> HTTP {1}: {2}" -f $url, $status, $_.Exception.Message)
        return $null
    }
}

# Registra status, tipo de conteúdo e corpo de uma chamada (sucesso ou erro).
function Consultar([string]$metodo, [string]$url) {
    try {
        $r = Invoke-WebRequest -Method $metodo -Uri $url -Certificate $cert -UseBasicParsing -TimeoutSec 60
        Registrar "$metodo $url -> HTTP $($r.StatusCode) ($($r.Headers['Content-Type']))"
        if ($r.Content) { Registrar $r.Content }
    } catch {
        $resp = $_.Exception.Response
        if ($resp) {
            # PowerShell 7 traz o corpo em ErrorDetails; o 5.1 também, e como alternativa no stream da resposta.
            $corpo = $_.ErrorDetails.Message
            if (-not $corpo -and ($resp | Get-Member -Name GetResponseStream)) {
                $corpo = (New-Object IO.StreamReader($resp.GetResponseStream())).ReadToEnd()
            }
            Registrar "$metodo $url -> HTTP $([int]$resp.StatusCode) ($($resp.ContentType))"
            if ($corpo) { Registrar $corpo }
        } else { Registrar "$metodo $url -> $($_.Exception.Message)" }
    }
}

Registrar ''
Registrar '== Especificação da Sefin Nacional (Produção Restrita) =='
# Endereço lido da página oficial de documentação (initTry({ openApi: ... })).
$candidatos = @(
    'https://sefin.producaorestrita.nfse.gov.br/SefinNacional/swagger/docs/v1',
    'https://sefin.producaorestrita.nfse.gov.br/API/SefinNacional/swagger/docs/v1'
)
$pagina = Baixar 'https://sefin.producaorestrita.nfse.gov.br/API/SefinNacional/docs/index' 'sefin-pagina.html'
if ($pagina) {
    foreach ($m in [regex]::Matches($pagina.Content, "openApi\s*:\s*[""']([^""']+)[""']")) {
        $candidatos = @($m.Groups[1].Value) + $candidatos
    }
}
$i = 0
foreach ($url in ($candidatos | Select-Object -Unique)) {
    $i++
    if (Baixar $url "sefin-especificacao-$i.json") { Registrar "Especificação encontrada: $url"; break }
}

Registrar ''
Registrar '== Consultas de uma DPS inexistente (somente leitura) =='
if ($cnpj) {
    # Id = "DPS" + município (7) + tipo de inscrição (2 = CNPJ) + CNPJ (14) + série (5) + número (15).
    # Testa com e sem o prefixo "DPS" para descobrir qual formato a rota espera.
    $numeros = $Municipio + '2' + $cnpj + '00001' + '000000000000001'
    foreach ($base in @('https://sefin.producaorestrita.nfse.gov.br/SefinNacional', 'https://sefin.producaorestrita.nfse.gov.br/API/SefinNacional')) {
        foreach ($id in @("DPS$numeros", $numeros)) {
            Consultar 'GET' "$base/dps/$id"
            Consultar 'HEAD' "$base/dps/$id"
        }
    }
} else {
    Registrar 'CNPJ não encontrado no assunto do certificado; consultas puladas.'
}

$cert.Dispose()
$zip = "$saida.zip"
Compress-Archive -Path (Join-Path $saida '*') -DestinationPath $zip -Force
Registrar ''
Registrar "Pronto. Envie o arquivo: $zip"
