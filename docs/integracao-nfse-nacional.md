# Integração com a NFS-e Nacional (Produção Restrita)

Situação em 09/12/2026. Tudo abaixo vem da documentação oficial em
<https://www.gov.br/nfse/pt-br/biblioteca/documentacao-tecnica>. O que não foi encontrado em fonte oficial
está marcado como **a confirmar** e só será implementado depois de visto no Swagger oficial ou em teste real.

## Fontes

| Sigla | Documento |
|---|---|
| APIs | Página "APIs – Produção Restrita e Produção" (atualizada em 20/08/2026) |
| MC-API | Manual dos contribuintes – API do emissor público, v1.0 (17/03/2025) |
| Anexo I PR | `anexo_i-sefin_adn-dps_nfse-snnfse_prodrest-v1-02-20261208.xlsx` (leiaute, regras de negócio e recepção) |
| XSD PR | `esquemas-xsd-producao-restrita-20261208.zip` (copiado em `backend/src/HelpNfse.Core/Provedores/NfseNacional/Esquemas/`) |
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
- **Leiaute DPS 1.02** (XSD PR de 08/12/2026, que aceita só `versao="1.02"`; a DPS 1.01 passou a ser rejeitada com E1235). Namespace `http://www.sped.fazenda.gov.br/nfse`; `tpAmb` 2 é homologação.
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
- **DANFSe:** a API oficial do ADN foi **suspensa em 03/08/2026**. O PDF é gerado localmente pelo leiaute da NT 008 v1.02, com QR Code para a consulta pública e, em homologação, "NFS-e SEM VALIDADE JURÍDICA" (ver [DANFSe](#danfse-nt-008-v102)).

## Contrato da API (Swagger oficial da Produção Restrita)

Baixado com mTLS em 09/12/2026 de `https://sefin.producaorestrita.nfse.gov.br/SefinNacional/swagger/docs/v1`
(Swagger 2.0, "API NFS-e - Sefin Nacional"). Cópia em `docs/referencias/sefin-producao-restrita-swagger-v1.json`.

- **Base:** `https://sefin.producaorestrita.nfse.gov.br/SefinNacional` (`host` + `basePath`). O caminho
  `.../API/SefinNacional` também responde igual, mas o sistema usa o do Swagger.
- **`POST /nfse`** — corpo `{ "dpsXmlGZipB64": "<DPS assinada, GZip, Base64>" }`.
  - **201:** `tipoAmbiente`, `versaoAplicativo`, `dataHoraProcessamento`, `idDps`, `chaveAcesso`, `nfseXmlGZipB64` e
    `alertas[]` (`codigo`, `descricao`, `complemento`).
  - **400** (regra de negócio), **403** (certificado da transmissão inválido) e **500** (falha no processamento):
    `{ tipoAmbiente, versaoAplicativo, dataHoraProcessamento, idDPS, erros: [{ codigo, descricao, complemento }] }`.
- **`GET /dps/{id}`** — **200** `{ idDps, chaveAcesso, ... }`; **400** Id inválido; **404** NFS-e não gerada.
  Erros no formato `{ tipoAmbiente, versaoAplicativo, dataHoraProcessamento, erro: { codigo, descricao, complemento } }`.
- **`HEAD /dps/{id}`** — 200, 400 ou 404, sem corpo.
- **`GET /nfse/{chaveAcesso}`** — chave de 50 posições. **200** `{ chaveAcesso, nfseXmlGZipB64, ... }`;
  400, 401, 403 (consulta não permitida para o usuário) ou 404.
- **Eventos** (cancelamento etc., ainda não usados): `POST /nfse/{chave}/eventos` com
  `{ "pedidoRegistroEventoXmlGZipB64": "..." }` e `GET /nfse/{chave}/eventos/{tipoEvento}/{numSeqEvento}`.
- `/decisao-judicial/nfse` existe, mas não se aplica. `/DANFSe` e `/ParametrosMunicipais` respondem que foram movidos
  para o ADN (`/danfse` e `/parametrizacao`).
- O Swagger informa TLS 1.0 a 1.2 com autenticação mútua, JSON, XML 1.0 em UTF-8, certificado ICP-Brasil A1 ou A3
  com "Autenticação Cliente", XMLDSIG e GZip em Base64.

## Visto em teste real (09/12/2026)

Resultado do `tools/diagnostico-nfse.ps1` com o certificado A1 do usuário, em Produção Restrita, só com leituras:

- **mTLS funciona:** o certificado foi aceito (nenhum erro E1200 a E1209). Sem certificado, o servidor responde
  403 já na documentação.
- **Id na rota `/dps/{id}`: só os 42 números, sem o literal `DPS`.**
  - Com o prefixo, a resposta é **400 / E2400** ("Identificador mal formado. O ID da DPS deve conter 42 números"),
    mesmo com município válido.
  - Sem o prefixo, uma DPS inexistente responde **404 / E2404** ("Não foi gerada uma NFS-e com o identificador de
    DPS informado"). O `HEAD` dá os mesmos 400/404, sem corpo.
  - No XML, o atributo `Id` continua com o prefixo `DPS` (45 posições), como manda o XSD.
- **Formato de erro** igual ao do Swagger. Detalhe: na resposta 404 veio `tipoAmbiente: 0`.
- **ADN Contribuintes** (`https://adn.producaorestrita.nfse.gov.br/contribuintes/swagger/v1/swagger.json`, OpenAPI
  3.0.1): é a API de **distribuição**, não de emissão. Rotas: `GET /DFe/{NSU}`, `GET /DFe/PrimeiroNSU/{data}` e
  `GET /NFSe/{ChaveAcesso}/Eventos`. Não entra no envio nem na reconciliação.
- **Documentação do DANFSe no ADN:** 404, coerente com a suspensão da API.
- **Primeiro envio (09/12/2026): rejeição E1235** ("Falha no esquema XML do DF-e"), com a DPS em `versao="1.01"`.
  Em 08/12/2026 a Produção Restrita passou para o leiaute **1.02** (pacote XSD `20261208`, cujo `TVerNFSe` aceita
  só `1.02`). A validação local passava porque usava o pacote anterior. Corrigido com o pacote novo.
  - O que mais mudou do 1.01 para o 1.02, sem efeito na DPS que o sistema gera: `emitRepres` opcional na NFS-e,
    `trib` opcional em um grupo de valores do IBS/CBS, ordem de dois campos do desconto de condomínio e o formato
    da chave de acesso (no fim, série da DPS + 4 caracteres alfanuméricos aleatórios + DV, ainda com 50
    posições; o número da NFS-e continua nas posições 24 a 36).
  - **Quando a Sefin trocar de novo o leiaute,** o sintoma é o mesmo E1235. Confira a data do pacote XSD na página
    da Produção Restrita e atualize `Esquemas/` e `LeiauteDps.Versao`.
- **Segundo envio (09/12/2026): autorizado (HTTP 201)**, mas a resposta não foi gravada. A Sefin devolve o
  `dhProc` com fuso (`-03:00`), e o Npgsql só grava `timestamptz` em UTC. A falha deixava a tentativa aberta, e
  o worker repetia a **consulta** a cada 2 minutos, sem reenviar: a proteção contra envio duplicado funcionou.
  Corrigido: o horário da NFS-e é convertido para UTC no provedor e no processador.
  - Depois do deploy da correção, a consulta automática gravou a nota como **Emitida**, com número e XML, sem
    reenvio.
  - A DPS foi assinada com o **SHA-1** (padrão) e o `dhEmi` com a hora do servidor: os dois foram aceitos.
  - Emissor do Simples Nacional, competência 09/12/2026 e **sem o grupo IBS/CBS**: autorizada. Na Produção Restrita,
    a E0855 não barrou o Simples sem IBS/CBS, como diz a FAQ (obrigatório para o Simples só em 2027).
- **DANFSe:** o PDF gerado do XML autorizado foi conferido com a nota no portal nacional, sem diferenças.

## Implementado

- `GeradorXmlDps`: XML 1.02 a partir dos dados congelados da nota.
- `AssinadorDps`: assinatura com algoritmo configurável. O SHA-1 é o padrão documentado; o SHA-256 está pronto para teste.
- `ValidadorEsquemaDps`: validação contra o XSD oficial embutido.
- `CodificacaoDps`: GZip/Base64.
- `CarregadorCertificado`: lê o .pfx de arquivo montado ou de Base64 em secret; a senha vem de arquivo ou variável; nunca é registrada em log.
- **`ProvedorNfseNacional`** (`Emissao__Provedor=NfseNacionalHomologacao`): envio e consulta reais, **só na Produção
  Restrita**. A base e o `tpAmb = 2` são fixos no código; não existe configuração que aponte para a produção.
  - **Envio:** gera o XML, valida no XSD, assina e faz `POST /nfse` com o certificado do servidor (mTLS).
  - **Respostas do envio:**

    | Resposta | Resultado na fila |
    |---|---|
    | 201 | **Autorizada**; guarda a chave, o número (`nNFSe`) e o XML da NFS-e |
    | 400/403 com E0014 | **Duplicidade**: consulta antes de qualquer outra ação |
    | Outros 4xx | **Rejeitada**, com os códigos e descrições da Sefin |
    | 408 ou 429 | **Falha temporária**: nada foi emitido |
    | 5xx, queda no meio da resposta ou tempo esgotado | **Incerto**: consulta antes de qualquer reenvio |
    | Sem conexão (DNS, TCP, TLS) | **Falha temporária**: a requisição não chegou à Sefin |
    | Regra local, XSD ou certificado ausente | Recusada **sem enviar nada** |

  - **Reconciliação:** `GET /dps/{42 números}`.
    - 404 significa não emitida.
    - 200 traz a chave; em seguida, `GET /nfse/{chave}` busca o XML.
    - 400, 5xx e falhas de rede ficam como **consulta indisponível**, que nunca libera reenvio.
  - **Bloqueios antes do lote:** certificado não configurado, série fora de 1 a 49999 (E0010) e município do emissor
    ausente.
  - **Logs:** só registram o Id da DPS, códigos HTTP e códigos de erro. Nunca o XML, os dados do tomador, o
    certificado ou a senha.
- **Na interface:**
  - A faixa do topo muda para "HOMOLOGAÇÃO NFS-e NACIONAL — SEM VALIDADE JURÍDICA", em outra cor.
  - O cenário de simulação some.
  - As notas emitidas oferecem o PDF (DANFSe v2.0 da NT 008) e o XML da NFS-e, um a um ou num ZIP do mês.
- **Aba Documento da nota → "Validar no leiaute nacional":** gera o XML da DPS e mostra as regras e o resultado
  do XSD, sem assinar e sem enviar.
- **Testes:**
  - XML: o completo e o assinado passam no XSD oficial; a assinatura confere (SHA-1 e SHA-256) e é invalidada por
    qualquer alteração; as regras E0010, E0015, E0322, E0621 e E0712 são verificadas.
  - Provedor (`ProvedorNfseNacionalTests`), contra uma Sefin falsa no contrato do Swagger: o corpo enviado, a rota
    de 42 números e cada linha da tabela acima.

## DANFSe (NT 008 v1.02)

A API de DANFSe do ADN está suspensa (ver acima). O sistema gera o PDF localmente a partir do XML autorizado
guardado em `notas.xml_autorizado`, seguindo a NT 008 SE/CGNFS-e v1.02 e o modelo do Anexo I (DANFSe v2.0).

- **Código:**
  - `Documentos/Danfse/LeitorDanfse.cs` lê o XML e aplica as regras de cada campo.
  - `Documentos/Danfse/GeradorDanfse.cs` desenha a página com QuestPDF.
  - Recursos (logomarca, fontes, municípios) em `Documentos/Danfse/Recursos/`; ver o LEIAME da pasta.
- **Formato:**
  - Página única A4 retrato, margens de 0,2 cm, borda de 1 pt e divisórias de 0,5 pt.
  - Cinza 5% no cabeçalho, nos títulos de bloco e nos campos "Emitente da NFS-e" e "Valor Líquido da NFS-e + IBS/CBS".
  - Títulos de bloco em 7 pt negrito; rótulos em 6 pt (7 pt na identificação); conteúdo em 7 pt.
- **Cabeçalho:**
  - Logomarca oficial e "DANFSe v2.0 / Documento Auxiliar da NFS-e".
  - Com `tpAmb = 2`, "NFS-e SEM VALIDADE JURÍDICA" em vermelho.
  - À direita, município do emitente, ambiente gerador e tipo de ambiente.
- **QR Code:** `https://www.nfse.gov.br/ConsultaPublica/?tpc=1&chave=` + chave de acesso, com 1,8 cm (mínimo de 1,52 cm).
- **Regras aplicadas:**
  - Campo ausente no XML sai com "-" (nota 12).
  - Códigos saem com a descrição oficial do XSD; municípios, com o nome da tabela do IBGE.
  - Tomador, destinatário e intermediário ausentes viram a frase das notas 2 e 3.
  - Linhas da tributação municipal sem nenhum dado são suprimidas (nota 5).
  - A linha de PIS/COFINS próprios sai para competência até 2026 (nota 6).
  - Informações complementares na ordem oficial, separadas por " | ", mais a linha fixa de totais aproximados (nota 10).
- **Interpretações (rever se a SE/CGNFS-e publicar orientação):**
  - **Fontes:** Liberation Sans no lugar de Arial e Microsoft Sans Serif. Tem as mesmas métricas; as fontes da
    Microsoft não podem ser redistribuídas.
  - **Prestador:** com `tpEmit = 1`, a DPS não traz nome nem endereço do prestador (E0121/E0128). Esses campos vêm
    do grupo `emit` da própria NFS-e, que faz parte do XML.
  - **Nomes do leiaute 1.02:**
    - "Total Deduções/Reduções" usa `vCalcAjusteBCISSQN`, que substitui `vDR`, `vCalcDR` e `vCalcReeRepRes`.
    - "Exclusões e Reduções da BC" soma `vDescIncond + (vCalcAjusteBCIBSCBS ou vCalcAjusteBCLocImoveis) + vISSQN +
      vPIS + vCOFINS`, como na fórmula de `vBC` do XSD.
  - **Totais aproximados:**
    - Com `pTotTribSN` (percentual único do Simples), a linha fica "…: Simples Nacional: 6,00%".
    - Com `indTotTrib = 0`, fica "Federais: - ; Estaduais: - ; Municipais: -".
  - **Tamanhos de campo:** os do item 2.4.5 são sugestões. Textos livres são cortados com reticências nesses
    tamanhos; descrições oficiais saem inteiras, quebrando linha.
  - **ISSQN:** o bloco "Tributação Municipal" vira "OPERAÇÃO NÃO SUJEITA AO ISSQN" só quando a DPS não tem `tribMun`.
  - **Não impressos:** o canhoto (opcional) e as marcas d'água de cancelada/substituída. O sistema não cancela nem
    substitui notas.
- **Sem XML autorizado** (a consulta achou a nota, mas não trouxe o XML): não há DANFSe. O app avisa e orienta a
  consultar no Portal Nacional pela chave.
- **Downloads** (todos autenticados):
  - `GET /api/notas/{id}/pdf`: DANFSe, ou o PDF de simulação.
  - `GET /api/notas/{id}/xml`: XML autorizado.
  - `GET /api/competencias/{ano}/{mes}/emitidas.zip`: DANFSe e XML de todas as notas emitidas no mês de emissão.
    Notas sem XML ficam listadas em `LEIA-ME.txt`.
  - Nomes de arquivo como "NFS-e 132 - Tomador.pdf", sem acentos (alguns navegadores trocam nomes acentuados por
    "download").
- **Testes:**
  - `DanfseTests`: NFS-e fictícia validada contra o `NFSe_v1.02.xsd` oficial; campos, regras e página única com
    textos no tamanho máximo.
  - `DocumentosTests`: PDF individual, ZIP do mês e disponibilidade dos documentos.

## Como ligar a homologação no servidor

1. Na máquina do dono, rode `tools/configurar-homologacao.ps1 -Pfx <arquivo.pfx>`. O script:
   - confere a senha e a validade do certificado localmente;
   - grava no secret `APP_ENV` as chaves `Emissao__Provedor=NfseNacionalHomologacao`,
     `Certificado__ConteudoBase64` e `Certificado__SenhaBase64`.

   A senha vai em Base64 porque o arquivo de variáveis do Compose interpretaria `$`, `#` e aspas. O certificado e a
   senha não passam por chat nem pelo repositório. As chaves que já estão na VPS (`Admin__*`, `Demo__*`) continuam lá,
   porque o `env-set` mescla.
2. Aplique com `gh workflow run ops.yml -f command=env-sync`, que grava as variáveis e recria os serviços.
3. Em **Emissor**, configure o CNPJ do certificado e o município (código IBGE). A série deve estar entre 1 e 49999.
4. Emita **uma** nota de teste com valor baixo e acompanhe a aba *Tentativas*.

Para voltar à simulação: `tools/configurar-homologacao.ps1 -VoltarParaSimulacao` e `env-sync`. O certificado continua
na VPS até um `env-unset` de cada chave `Certificado__*`.

## Ainda a confirmar

Confirmados no envio de 09/12/2026: o algoritmo de assinatura (SHA-1) e o `dhEmi` com a hora do servidor.

1. **Com o contador, no setup do cliente final** (ver [pendencias-homologacao.md](pendencias-homologacao.md)):
   - IBS/CBS para o Simples Nacional: aceito sem o grupo em homologação (09/12/2026). Confirmar se vale também na
     produção e se a empresa do cliente final quer enviar.
   - Totais de tributos: valor do `pTotTribSN`.
2. **Se a Produção Restrita usa os cadastros reais** de CNPJ, CNC e Simples.
3. **Se a E0014 vem em 400** e se a resposta de duplicidade traz a chave. O sistema não depende disso: consulta por
   `GET /dps/{id}`.
