# Integração com a NFS-e Nacional (Produção Restrita)

Situação em 09/12/2026. Tudo abaixo vem da documentação oficial em
<https://www.gov.br/nfse/pt-br/biblioteca/documentacao-tecnica>. O que não foi encontrado em fonte oficial
está marcado como **a confirmar** e só será implementado depois de visto no Swagger oficial ou em teste real.

## Fontes

| Sigla | Documento |
|---|---|
| APIs | Página "APIs – Produção Restrita e Produção" (atualizada em 20/08/2026) |
| MC-API | Manual dos contribuintes – API do emissor público, v1.0 (17/03/2025) |
| Anexo I PR | `anexo_i-sefin_adn-dps_nfse-snnfse_prodrest-v1-01-20261124.xlsx` (leiaute, regras de negócio e recepção) |
| XSD PR | `esquemas-xsd-producao-restrita-20261124.zip` (copiado em `backend/src/HelpNfse.Core/Provedores/NfseNacional/Esquemas/`) |
| NT 008 | DANFSe, v1.02 (14/07/2026) |
| NT 009 | Reforma Tributária, v1.02 (23/10/2026) |
| MI (arquivado) | Manual Integrado v1.00.02, única fonte para assinatura, GZip/Base64 e TLS |
| FAQ | Perguntas frequentes (26/11/2026) |

## Confirmado

- **Endpoints da Sefin Nacional (emissão).** Fonte: MC-API.
  - `POST /nfse`: geração síncrona; devolve o XML da NFS-e ou a rejeição.
  - `GET /nfse/{chaveAcesso}`: consulta da NFS-e.
  - `GET /dps/{id}`: chave de acesso a partir do Id da DPS, para o prestador, tomador ou intermediário.
  - `HEAD /dps/{id}`: diz se uma NFS-e foi gerada.
- **Reconciliação** de resultados incertos: `GET /dps/{id}`.
- **Duplicidade:** **E0014**, "série + número + município + CNPJ já existe em NFS-e gerada". O sistema reutiliza o mesmo número da DPS em reenvios (Anexo I PR).
- **mTLS** com certificado ICP-Brasil, com extensão de "Autenticação Cliente" e o CNPJ no OtherName. Erros E1200 a E1209.
- **Transporte:** JSON com o XML da DPS compactado em **GZip e codificado em Base64**, em UTF-8 e sem prefixo de namespace (E1225 a E1229; MI 6.1.1).
- **Leiaute DPS 1.01** (XSD PR). Namespace `http://www.sped.fazenda.gov.br/nfse`; `tpAmb` 2 é homologação.
- **Id da DPS:** `DPS` + município emissor (7) + tipo de inscrição (1 = CPF, 2 = CNPJ) + inscrição (14) + série (5) + número (15).
- **Série:** **1 a 49999** para aplicativo próprio/API. O Emissor Web usa 70000 a 79999 (E0010). As notas atuais do cliente são da série 70000, do Emissor Web.
- **Regras aplicadas pelo sistema antes do envio:**
  - E0010: série fora da faixa;
  - E0015: competência futura;
  - E0121 e E0128: com tpEmit = 1, o nome e o endereço do prestador não são enviados;
  - E0166 e E0175: regime do Simples;
  - E0233: nome do tomador;
  - E0322: NBS obrigatória quando há IBS/CBS;
  - E0595 e E0621: alíquota;
  - E0712: `indTotTrib` é proibido para ME/EPP.
- **Assinatura:** XMLDSig *enveloped* sobre `infDPS` (Reference `#Id`), transforms enveloped + C14N, `KeyInfo` só com `X509Certificate`. Fonte: MI 6.1.4.
- **DANFSe:** a API oficial do ADN foi **suspensa em 03/08/2026**. O PDF deve ser gerado localmente pelo leiaute da NT 008 v1.02, com QR Code para a consulta pública e, em homologação, "NFS-e SEM VALIDADE JURÍDICA".

## Visto em teste real (09/12/2026)

Resultado do `tools/diagnostico-nfse.ps1` com o certificado A1 do usuário, em Produção Restrita, só com leituras:

- **mTLS funciona:** o certificado foi aceito (nenhum erro E1200 a E1209). Sem certificado, o servidor responde
  403 já na documentação.
- **As duas bases respondem** igual: `https://sefin.producaorestrita.nfse.gov.br/SefinNacional` (usada pela própria
  página de documentação) e `.../API/SefinNacional`.
- **Especificação da Sefin:** a página oficial de documentação carrega o OpenAPI de
  `https://sefin.producaorestrita.nfse.gov.br/SefinNacional/swagger/docs/v1` (exige mTLS). A primeira versão do
  script não reconheceu esse endereço; a segunda o baixa direto.
- **Formato de erro** (HTTP 400, `application/json`):
  ```json
  { "tipoAmbiente": 2, "dataHoraProcessamento": "2026-12-09T09:47:29-03:00",
    "erro": { "codigo": "E2400", "descricao": "Identificador mal formado. O ID da DPS deve conter 42 números." } }
  ```
- **E2400** em `GET /dps/{id}` com município `0000000` no Id (`DPS` + 42 dígitos). Falta saber se a recusa vem
  do município inexistente ou se a rota espera o Id sem o prefixo `DPS`; a segunda versão do script testa as
  duas formas com um município válido, em GET e HEAD.
- **ADN Contribuintes** (`https://adn.producaorestrita.nfse.gov.br/contribuintes/swagger/v1/swagger.json`, OpenAPI
  3.0.1): é a API de **distribuição**, não de emissão. Rotas: `GET /DFe/{NSU}`, `GET /DFe/PrimeiroNSU/{data}` e
  `GET /NFSe/{ChaveAcesso}/Eventos`. Não entra no envio nem na reconciliação.
- **Documentação do DANFSe no ADN:** 404, coerente com a suspensão da API.

## Implementado (sem envio)

- `GeradorXmlDps`: XML 1.01 a partir dos dados congelados da nota.
- `AssinadorDps`: assinatura com algoritmo configurável. O SHA-1 é o padrão documentado; o SHA-256 está pronto para teste.
- `ValidadorEsquemaDps`: validação contra o XSD oficial embutido.
- `CodificacaoDps`: GZip/Base64.
- `CarregadorCertificado`: lê o .pfx de arquivo montado ou de Base64 em secret; a senha vem de arquivo ou variável; nunca é registrada em log.
- **Na interface**, aba Documento da nota → "Validar no leiaute nacional": gera o XML da DPS e mostra as regras e o resultado do XSD, sem assinar e sem enviar.
- **Testes:** o XML completo e o assinado passam no XSD oficial, a assinatura confere (SHA-1 e SHA-256) e é invalidada por qualquer alteração, e as regras E0010, E0015, E0322, E0621 e E0712 são verificadas.

## A confirmar antes de ligar o envio

1. **Contrato JSON do `POST /nfse`:** nome do campo com a DPS, campos da resposta (chave, XML da NFS-e, alertas), estrutura de erros e códigos HTTP. Esses dados estão no Swagger da Sefin, que exige mTLS. O script `tools/diagnostico-nfse.ps1` baixa o Swagger com o certificado, na máquina do usuário.
2. **Base das chamadas:** as duas respondem (ver acima); a definitiva sai do campo de servidores do Swagger.
3. **Respostas de `GET /dps/{id}` e `HEAD /dps/{id}`:** formato do Id na rota (com ou sem `DPS`), resposta
   quando a DPS existe ou não, e se a E0014 devolve a chave. O formato de erro já foi visto.
4. **Algoritmo de assinatura aceito no 1.01:** SHA-1, que é o documentado, ou SHA-256.
5. **IBS/CBS para Simples Nacional em competências a partir de 01/10/2026.** A FAQ diz que é obrigatório só a partir de 2027; a E0855 não faz exceção.
6. **Totais de tributos:** valor do `pTotTribSN`, a confirmar com o contador.
7. **Tolerância de relógio do `dhEmi`** e versão mínima de TLS.
8. **Se a Produção Restrita usa os cadastros reais** de CNPJ, CNC e Simples.
