# Pendências: homologação e ida para a produção

Situação em 09/12/2026. O fluxo completo foi validado na **Produção Restrita** (homologação) da NFS-e Nacional,
com o CNPJ e o certificado A1 do dono:

- envio autorizado, com assinatura, leiaute 1.02 e mTLS aceitos;
- resposta perdida reconciliada por consulta, sem reenvio;
- DANFSe gerado do XML real e conferido com o portal nacional.

Detalhes técnicos em [integracao-nfse-nacional.md](integracao-nfse-nacional.md). **Ainda não existe caminho para a
produção**: a base da homologação e o `tpAmb = 2` são fixos no código.

## Próximos passos

### 1. Homologação com o certificado A1 do cliente final

Quando o cliente tiver o certificado:

1. Na máquina do dono, rode `tools/configurar-homologacao.ps1 -Pfx <certificado-do-cliente.pfx>` e aplique com
   `gh workflow run ops.yml -f command=env-sync`. O certificado e a senha não passam por chat nem pelo repositório.
2. Em **Emissor → Apagar dados de teste**, apague as notas emitidas com o CNPJ do dono.
3. Em **Emissor**, troque para os dados do cliente: CNPJ, inscrição municipal, município, regime e demais itens da
   seção [Confirmar com o contador](#confirmar-com-o-contador-no-setup-do-cliente-final), preenchidos com o
   contador. A série deve ficar entre 1 e 49999.
4. Cadastre alguns clientes, serviços e recorrências reais e emita poucas notas de valor baixo.
5. Confira cada DANFSe com a nota no portal nacional.

### 2. Ida para a produção (desenvolvimento, depois do passo 1)

- [ ] Provedor de produção, com a base e o `tpAmb = 1` conferidos na página oficial "APIs – Produção Restrita e
      Produção" no momento da mudança. Não usar endereço de memória.
- [ ] Ligar a produção por configuração explícita no servidor, mantendo a simulação como padrão.
- [ ] Faixa do topo e DANFSe sem o aviso de homologação. O DANFSe já troca o aviso pelo `tpAmb` do XML.
- [ ] Decidir o que passa da homologação para a produção. Hoje o **Apagar dados de teste** apaga também clientes,
      serviços e recorrências; uma opção é apagar só meses e notas.
- [ ] Primeira emissão real acompanhada: uma nota, conferida no portal, antes do lote do mês.

## Confirmar com o contador (no setup do cliente final)

Os campos já existem no sistema. Os valores são definidos com o contador ao configurar o cliente final, fora da
interface.

| Item | Onde fica no sistema | Observação |
|---|---|---|
| Opção pelo Simples Nacional e regime de apuração | Emissor | As notas de exemplo indicam ME/EPP, com tributos federais e municipal pelo SN |
| Regime especial de tributação | Emissor | |
| Inscrição municipal do prestador | Emissor | As notas de exemplo não informam IM; confirmar se é exigida |
| Regra da **data de competência** da DPS | Emissor | Nas notas de exemplo, a competência da NFS-e é a **data da emissão** (dia 16), e a descrição cita o mês de referência anterior. A demonstração usa "Data da emissão". Competência futura já é recusada antes do envio (E0015) |
| Percentual aproximado de tributos do Simples (`pTotTribSN`) | Emissor | Sai na linha de totais do DANFSe |
| Código de tributação nacional (cTribNac) e NBS por serviço | Serviço | Exemplo: 11.02.01 e NBS 1.1802.30.00 (monitoramento) |
| Código de tributação municipal | Serviço | Vazio nos exemplos |
| Tributação do ISSQN e município de incidência | Serviço | Exemplo: operação tributável no município do prestador |
| **ISS retido** pelo tomador e alíquota | Cliente (retenção) e Serviço (alíquota) | Varia por tomador. Com retenção, a nota mostra a alíquota aplicada; sem retenção, não |
| **IBS/CBS** (Reforma Tributária): CST, cClassTrib, indicador da operação | Serviço | Exemplos: CST 000, cClassTrib 000001, indicador 030101. Os valores são apurados pelo sistema nacional; o help-nfse não calcula tributos. No Simples, o grupo é opcional até 2026 (FAQ); em homologação, uma nota do Simples sem IBS/CBS foi autorizada. Na tela, a seção é opcional e recolhida |
| Endereço do tomador: obrigatório? | Cliente | Os exemplos trazem endereço completo dos tomadores |
| Uso de CPF e de CNPJ alfanumérico | Cliente | A validação já aceita o CNPJ alfanumérico |
| Informações complementares padrão | Serviço | Nos exemplos, só o texto da Lei 12.741/2012 (gerado pelo emissor nacional) |

## Documentação oficial

Consultar a documentação **atual** do Portal da NFS-e Nacional (gov.br/nfse): manuais, leiautes (XSD), notas técnicas
e a documentação das APIs. Não usar endpoints de memória e não confundir a API de **emissão** (Sefin Nacional) com a de
**distribuição de documentos** (ADN).

- [x] **Autenticação mútua (mTLS)** com o certificado A1 ICP-Brasil do CNPJ do prestador: aceito em teste real.
- [x] **Assinatura da DPS:** XMLDSig *enveloped* sobre `infDPS`. O padrão SHA-1 foi aceito no envio autorizado;
      o SHA-256 está pronto (`NfseNacional__AlgoritmoAssinatura`), mas não foi testado.
- [x] **Leiaute da DPS 1.02**, com o grupo IBS/CBS, validado no XSD oficial antes do envio. Quando a Sefin trocar o
      leiaute, o sintoma é a rejeição E1235 (ver [integracao-nfse-nacional.md](integracao-nfse-nacional.md)).
- [x] **Identificador e numeração da DPS:**
  - série **1 a 49999** para aplicativo próprio; o Emissor Web usa 70000 a 79999 (E0010);
  - a duplicidade (E0014) só vale para número que já gerou NFS-e, então o reenvio usa o mesmo número.
- [x] **Envio:** endpoint, compactação/codificação do XML, respostas de sucesso e de rejeição e códigos de erro
      (Swagger oficial, 09/12/2026).
- [x] **Duplicidade:** E0014 vira `JaProcessada`, que consulta antes de qualquer outra ação.
- [x] **Consulta para reconciliação:** `GET /dps/{42 números}` (404 = não emitida) e `GET /nfse/{chave}`.
- [x] **Classificação de falhas:** só falhas de conexão, 408 e 429 são "não processado"; 5xx e quedas são incertos.
- [x] **Data de competência:** competência futura é recusada antes do envio (E0015).
- [x] **XML autorizado:** vem em `nfseXmlGZipB64` no envio e na consulta; fica em `notas.xml_autorizado`.
- [x] **DANFSe:** não há serviço oficial ativo (a API do ADN foi suspensa em 03/08/2026). O PDF é gerado localmente
      pelo leiaute DANFSe v2.0 da NT 008 v1.02
      (ver [integracao-nfse-nacional.md](integracao-nfse-nacional.md#danfse-nt-008-v102)).
- [ ] Limites de requisição e janelas de manutenção. Só dá para medir com uso real, depois da produção.

## Ajustes técnicos

- [x] `ProvedorNfseNacional` implementando `IProvedorNfse`, com o worker na rede `egress`.
- [x] Certificado por secret do servidor (`Certificado__ConteudoBase64` ou arquivo montado), com a senha fora de logs.
- [x] Aviso permanente na interface conforme o ambiente.
- [x] Licença do QuestPDF: a Community basta (receita do cliente muito abaixo de US$ 1 milhão por ano).
- [ ] Ajustar os tempos (`JanelaMinimaReenvio`, `EsperasConsulta`, `TimeoutProvedor`) e os limites de requisição
      conforme o comportamento real do serviço. Possível demanda depois da produção.

## Regras de negócio decididas

- [x] O mês navegado no app é o **mês de emissão** (quando a nota sai); o **mês do serviço** é um dado de cada nota,
      que pode ser outro. A exibição e o histórico são por mês de emissão.
- [x] **Reenvio manual** em caso de erro (`Emissao__ReenvioAutomatico=false`).
- [x] Campos variáveis por mês: **valor**, **descrição** e **informações complementares**. Não há outros.
- [x] **Cancelamento e substituição não entram no app.** Quando necessário, são feitos manualmente no portal da NFS-e
      Nacional.
- [ ] Relação entre o mês do serviço e a data de competência da DPS: definir com o contador no setup do cliente
      final.
