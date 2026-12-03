<#
.SYNOPSIS
  Baixa a documentação oficial (Swagger/OpenAPI) das APIs da NFS-e Nacional em PRODUÇÃO RESTRITA usando o
  certificado A1 (mTLS) e faz uma consulta inofensiva para registrar o formato de erro da Sefin.

.DESCRIPTION
  - Roda na SUA máquina; o certificado e a senha nunca saem dela e não são gravados.
  - A senha é pedida de forma mascarada.
  - Só faz leituras: páginas de documentação e um GET /dps/{id} de uma DPS que não existe.
  - Gera a pasta nfse-diagnostico-<data> e um .zip com o resultado (sem segredos) para enviar ao help-nfse.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File .\diagnostico-nfse.ps1 -Pfx C:\certificados\meu-a1.pfx
#>
param(
    [Parameter(Mandatory = $true)][string]$Pfx
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$senha = Read-Host -AsSecureString 'Senha do certificado (não será exibida nem gravada)'
$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(
    (Resolve-Path $Pfx).Path, $senha,
    [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::UserKeySet)
Remove-Variable senha

$saida = Join-Path (Get-Location) ("nfse-diagnostico-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $saida | Out-Null
$log = Join-Path $saida 'resumo.txt'
function Registrar([string]$texto) { Write-Host $texto; Add-Content -Path $log -Value $texto -Encoding UTF8 }

# Somente dados públicos do certificado.
Registrar "Certificado: $($cert.Subject)"
Registrar "Emissor: $($cert.Issuer)"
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

# Procura, numa página de documentação, o endereço do arquivo de especificação (ReDoc/Swagger UI).
function BaixarEspecificacao([string]$paginaUrl, [string]$prefixo) {
    $pagina = Baixar $paginaUrl "$prefixo-pagina.html"
    $candidatos = @()
    if ($pagina) {
        $html = $pagina.Content
        foreach ($padrao in @("spec-url=[""']([^""']+)[""']", "Redoc\.init\(\s*[""']([^""']+)[""']", "url\s*:\s*[""']([^""']+\.json)[""']", "[""']([^""']*swagger[^""']*\.json)[""']")) {
            foreach ($m in [regex]::Matches($html, $padrao)) { $candidatos += $m.Groups[1].Value }
        }
    }
    $base = $paginaUrl.Substring(0, $paginaUrl.LastIndexOf('/') + 1)
    $candidatos += @('swagger.json', 'v1/swagger.json', '../swagger/v1/swagger.json', 'swagger/v1/swagger.json')
    $i = 0
    foreach ($c in ($candidatos | Select-Object -Unique)) {
        $url = if ($c -match '^https?://') { $c } else { [Uri]::new([Uri]$base, $c).AbsoluteUri }
        $i++
        if (Baixar $url "$prefixo-especificacao-$i.json") { Registrar "Especificação encontrada para ${prefixo}: $url"; return }
    }
    Registrar "Especificação não encontrada para $prefixo (veja $prefixo-pagina.html)."
}

Registrar ''
Registrar '== Documentação (Produção Restrita) =='
BaixarEspecificacao 'https://sefin.producaorestrita.nfse.gov.br/API/SefinNacional/docs/index' 'sefin'
BaixarEspecificacao 'https://adn.producaorestrita.nfse.gov.br/contribuintes/docs/index.html' 'adn-contribuintes'
BaixarEspecificacao 'https://adn.producaorestrita.nfse.gov.br/danfse/docs/index.html' 'adn-danfse'

Registrar ''
Registrar '== Consulta de uma DPS inexistente (somente leitura) =='
if ($cnpj) {
    # Id = "DPS" + município (7) + tipo de inscrição (2 = CNPJ) + CNPJ (14) + série (5) + número (15).
    # Município fictício 0000000: só queremos ver o formato da resposta de erro.
    $id = 'DPS' + '0000000' + '2' + $cnpj + '00001' + '000000000000001'
    foreach ($base in @('https://sefin.producaorestrita.nfse.gov.br/API/SefinNacional', 'https://sefin.producaorestrita.nfse.gov.br/SefinNacional')) {
        $url = "$base/dps/$id"
        try {
            $r = Invoke-WebRequest -Uri $url -Certificate $cert -UseBasicParsing -TimeoutSec 60
            Registrar "GET $url -> HTTP $($r.StatusCode)"; Registrar $r.Content
        } catch {
            $resp = $_.Exception.Response
            if ($resp) {
                # PowerShell 7 traz o corpo em ErrorDetails; o 5.1 também, e como alternativa no stream da resposta.
                $corpo = $_.ErrorDetails.Message
                if (-not $corpo -and ($resp | Get-Member -Name GetResponseStream)) {
                    $corpo = (New-Object IO.StreamReader($resp.GetResponseStream())).ReadToEnd()
                }
                Registrar "GET $url -> HTTP $([int]$resp.StatusCode)"
                Registrar $corpo
            } else { Registrar "GET $url -> $($_.Exception.Message)" }
        }
    }
} else {
    Registrar 'CNPJ não encontrado no assunto do certificado; consulta pulada.'
}

$cert.Dispose()
$zip = "$saida.zip"
Compress-Archive -Path (Join-Path $saida '*') -DestinationPath $zip -Force
Registrar ''
Registrar "Pronto. Envie o arquivo: $zip"
