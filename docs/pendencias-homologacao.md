# Pendências para a homologação (Produção Restrita da NFS-e Nacional)

Esta entrega valida o fluxo **simulado**. Antes da integração real, os itens abaixo precisam ser confirmados.
Nada aqui foi presumido como regra fiscal: os campos já existem no sistema, e a revisão com o contador
acontece fora da interface, usando esta lista.

## 1. Confirmar com o contador

| Item | Onde fica no sistema | Observação |
|---|---|---|
| Opção pelo Simples Nacional e regime de apuração | Emissor | As notas de exemplo indicam ME/EPP, com tributos federais e municipal pelo SN |
| Regime especial de tributação | Emissor | |
| Inscrição municipal do prestador | Emissor | As notas de exemplo não informam IM; confirmar se é exigida |
| Regra da **data de competência** da DPS | Emissor | Nas notas de exemplo, a competência da NFS-e é a **data da emissão** (dia 16), e a descrição cita o mês de referência anterior. A demonstração usa "Data da emissão" |
| Código de tributação nacional (cTribNac) e NBS por serviço | Recorrência | Exemplo: 11.02.01 e NBS 1.1802.30.00 (monitoramento) |
| Código de tributação municipal | Recorrência | Vazio nos exemplos |
| Tributação do ISSQN e município de incidência | Recorrência | Exemplo: operação tributável no município do prestador |
| **ISS retido** pelo tomador e alíquota | Recorrência | Varia por tomador. Com retenção, a nota mostra a alíquota aplicada; sem retenção, não. Confirmar quando a alíquota deve ser informada na DPS |
| **IBS/CBS** (Reforma Tributária): CST, cClassTrib, indicador da operação | Recorrência | Exemplos: CST 000, cClassTrib 000001, indicador 030101. Os valores são apurados pelo sistema nacional; o help-nfse não calcula tributos |
| Endereço do tomador: obrigatório? | Recorrência | Os exemplos trazem endereço completo dos tomadores |
| Uso de CPF e de CNPJ alfanumérico | Recorrência | A validação já aceita o CNPJ alfanumérico; confirmar o suporte no leiaute |
| Informações complementares padrão | Recorrência | Nos exemplos, só o texto da Lei 12.741/2012 (gerado pelo emissor nacional) |

## 2. Confirmar na documentação oficial (antes de escrever o provedor real)

> Pesquisa feita em 03/12/2026: ver [integracao-nfse-nacional.md](integracao-nfse-nacional.md) para o que já foi
> confirmado (endpoints, leiaute 1.02, Id, série, assinatura, DANFSe) e o que ainda falta.

Consultar a documentação **atual** do Portal da NFS-e Nacional (gov.br/nfse): manuais, leiautes (XSD),
notas técnicas e a documentação das APIs. Não usar endpoints de memória e não confundir a API de **emissão**
(Sefin Nacional) com a de **distribuição de documentos** (ADN).

- [ ] **Autenticação mútua (mTLS)** com o certificado A1 do CNPJ do prestador: requisitos de cadeia e de
      certificado ICP-Brasil.
- [ ] **Assinatura da DPS**: padrão XMLDSig, algoritmos, elemento assinado e canonicalização.
- [ ] **Leiaute da DPS** vigente, com o grupo IBS/CBS, e versão do schema. Validar o XML com o XSD antes do
      envio.
- [ ] **Formato do identificador da DPS** e regras de série/número:
  - as notas atuais saem pelo **emissor nacional** ("Ambiente Gerador 2") com **série 70000**;
  - confirmar qual faixa de série um aplicativo próprio deve usar, para não colidir com a numeração do
    portal;
  - confirmar se um número rejeitado pode ser reutilizado. O sistema reutiliza o mesmo número da nota em
    reenvios.
- [x] **Envio**: endpoint de Produção Restrita, compactação/codificação do XML, formato da resposta de
      sucesso e de rejeição, e códigos de erro (Swagger oficial, 09/12/2026).
- [x] **Duplicidade**: E0014 vira `JaProcessada`, que consulta antes de qualquer outra ação.
- [x] **Consulta para reconciliação**: `GET /dps/{42 números}` (404 = não emitida) e `GET /nfse/{chave}`.
- [x] **Classificação de falhas**: só falhas de conexão, 408 e 429 são "não processado"; 5xx e quedas são
      incertos (ver a tabela em [integracao-nfse-nacional.md](integracao-nfse-nacional.md)).
- [ ] **Data de competência**: limites (ex.: não pode ser futura). A regra "último dia do mês" pode gerar data
      futura se a emissão ocorrer antes do fim do mês.
- [x] **XML autorizado**: vem em `nfseXmlGZipB64` no envio e na consulta; fica em `notas.xml_autorizado`.
- [x] **DANFSe**: não há serviço oficial ativo (a API do ADN foi suspensa em 03/08/2026). O PDF é gerado
      localmente pelo leiaute DANFSe v2.0 da NT 008 v1.02, com QR Code
      (ver [integracao-nfse-nacional.md](integracao-nfse-nacional.md#danfse-nt-008-v102)).
- [ ] Limites de requisição e janelas de manutenção, para ajustar esperas e o tamanho do bloqueio.

## 3. Ajustes técnicos previstos

- [x] `ProvedorNfseNacional` (no `HelpNfse.Core`) implementando `IProvedorNfse`.
- [x] Carregamento do certificado: `Certificado__CaminhoArquivo` (arquivo montado) ou
      `Certificado__ConteudoBase64`, com a senha em `Certificado__Senha` ou `Certificado__CaminhoArquivoSenha`.
      Na VPS, combinar com a sessão de infraestrutura como entregar o arquivo como secret (o contrato só
      permite montagens em `/opt/brskt/apps/helpnfse/data/`) ou usar o `APP_ENV`. Nunca registrar a senha em
      log.
- [x] O worker usa a rede `egress` do `deploy/compose.yml`.
- [x] `Emissao__Provedor=NfseNacionalHomologacao` liberado; "Simulacao" continua o padrão.
- [x] Aviso permanente da interface conforme o ambiente ("HOMOLOGAÇÃO NFS-e NACIONAL — SEM VALIDADE JURÍDICA").
- [ ] Ajustar os tempos (`JanelaMinimaReenvio`, `EsperasConsulta`, `TimeoutProvedor`) conforme o
      comportamento real do serviço.
- [ ] Revisar a licença do QuestPDF para o porte do cliente (Community: receita bruta anual < US$ 1 milhão).

## 4. Regras de negócio

Decididas pelo usuário:

- [x] O mês navegado no app é o **mês de emissão** (quando a nota sai); o **mês do serviço** é um dado de cada
      nota, que pode ser outro. A exibição e o histórico são por mês de emissão.
- [x] **Reenvio manual** em caso de erro, por enquanto (`Emissao__ReenvioAutomatico=false`).

Em aberto:

- [ ] Outros campos variáveis por mês além de descrição e informações complementares (ex.: desconto,
      vencimento).
- [ ] Relação entre o mês do serviço e a data de competência da DPS (item da seção 1, com o contador).
