# Roteiro de testes manuais (simulação)

Pré-requisito: aplicação no ar com dados de demonstração (`docker compose up --build`, ver README).

## 1. Rotina mensal completa

1. Entre com o administrador. Note a faixa vermelha permanente: **SIMULAÇÃO — SEM VALIDADE FISCAL**.
2. **Histórico:** volte um mês (‹). O mês anterior está todo emitido. Clique no nome do Condomínio
   Horizonte para abrir a nota → aba *Tentativas*: envio com resultado incerto seguido de consulta que confirmou a emissão.
3. Volte ao mês atual (mês de **emissão**): ele ainda não foi aberto. Clique em **Abrir mês**. As linhas nascem
   *Pendente* e **sem valor**; a coluna "Mês anterior" mostra o valor do mês anterior. Sob a descrição
   aparece o **mês do serviço** (outubro na maioria; a Escola usa o mesmo mês da emissão).
4. Clique em **Abrir** de novo, ou recarregue: nenhuma linha é duplicada.
5. Marque todas as linhas (a barra de ações aparece no rodapé) → **Copiar valor anterior**. Só as linhas sem valor recebem cópia (explícita).
6. **Marcar como prontas:** as linhas com campo variável não revisado (Mercado, Condomínio e Instituto) são
   recusadas, com o motivo por linha.
7. Edite um valor diretamente na tabela de uma linha *Pronta*: ela volta para *Pendente*.
8. Abra o Mercado (clique no nome), revise a descrição e salve. Troque o "Mês do serviço" de uma
   linha e veja a descrição ser recalculada. Faça o mesmo com o Condomínio (informações
   complementares) e com o Instituto (descrição).
9. Ignore uma linha neste mês (menu ⋯ da linha → Ignorar neste mês). Restaure-a e ignore de novo, se quiser.
10. Adicione uma **nota avulsa**.
11. Marque tudo como pronto e clique em **Emitir prontas**. Confira a quantidade e o total na
    confirmação.
12. Acompanhe: as linhas passam por *Processando* e terminam em *Emitida*. A tela se atualiza sozinha. Feche o
    navegador durante o processamento e volte depois: o worker continua.
13. Linha emitida → menu ⋯ → **Baixar PDF (simulação)**. O PDF traz a marca d'água e os dados congelados.
    Com a homologação ligada, o menu oferece **Baixar PDF (DANFSe)** e **Baixar XML da NFS-e**. No topo do mês,
    **Baixar emitidas (ZIP)** traz o PDF e o XML de todas as notas emitidas no mês.
14. Tente editar uma nota emitida: não é possível.
15. Em **Clientes**, altere o nome de um tomador já emitido. Volte à competência: a linha emitida mantém
    os dados antigos.
16. Desative uma recorrência. Ela não aparece em novas competências, e o histórico continua visível na
    página da recorrência.

## 2. Cenários de simulação

Antes de marcar como pronta, abra a linha → *Cenário de simulação*:

| Cenário | Resultado esperado |
|---|---|
| Rejeição fiscal | **Erro** com `SIM-E001`. Troque para *Sucesso* (a linha volta para pendente), marque como pronta e emita: aba *Tentativas* com Rejeitada → Autorizada |
| Falha temporária (1x) | **Erro** sem nota emitida. Menu ⋯ → "Preparar reenvio" → "Emitir prontas": autorizada |
| Falha temporária persistente | **Erro** a cada envio |
| Timeout — nota emitida | *Resultado a confirmar* → consulta "Encontrada" → *Emitida* (um único envio) |
| Timeout — nota não emitida | *Resultado a confirmar* → consulta "Não encontrada" (após a janela) → **Erro**. O reenvio manual usa o mesmo número de DPS → *Emitida* |
| Timeout + consulta indisponível | consultas indisponíveis, nenhum reenvio; depois *Emitida* |
| Interromper o worker | localmente, o worker é encerrado e reiniciado pelo Docker (veja com `docker compose ps`). Após o reinício, consulta "Encontrada" → *Emitida*, sem reenvio. Em *Tentativas*: Interrompida → Encontrada |

## 3. Proteções

- **Duplo clique:** na confirmação, clique várias vezes em "Emitir N notas": um único lote é criado.
- **Lista desatualizada:** abra a confirmação, altere uma nota pronta em outra aba e confirme: a emissão é
  recusada e a prévia é recarregada.
- **Sem sessão:** em uma janela anônima, acesse `/api/notas/1/pdf`: resposta 401.
- **Apagar dados de teste:** em **Emissor → Apagar dados…**, o botão só habilita com `APAGAR` digitado
  exatamente assim. Depois da limpeza, o emissor e o "Próximo número" da DPS continuam iguais, e as telas de
  clientes, serviços, recorrências e notas ficam vazias. Com notas em *Processando*, a limpeza é recusada.
- **Worker parado:** `docker compose stop worker` → o indicador no rodapé da barra lateral mostra "Processamento sem sinal". As notas
  ficam em *Processando* e são processadas quando o worker volta (`docker compose start worker`).

## 4. Cadastros e variáveis do texto

1. Em **Serviços → Novo serviço**, clique em **Inserir variável** acima da descrição e escolha "Mês do serviço".
   O marcador `{mes_referencia}` entra na posição do cursor, e a prévia abaixo do campo mostra como o texto
   sai na nota.
2. Marque **Em MAIÚSCULAS** no menu e insira de novo: o marcador fica em maiúsculas (`{MES_REFERENCIA}`) e a
   prévia mostra "OUTUBRO", por exemplo.
3. Salve o serviço, crie uma recorrência com ele e abra o mês: a descrição da linha já vem com o mês do serviço
   preenchido. Troque o "Mês do serviço" na nota e veja o texto mudar.

### Campos formatados e obrigatórios

4. Em **Clientes → Novo cliente**, cole `CNPJ: 11.222.333/0001-81` no CPF ou CNPJ: o campo fica com
   `11.222.333/0001-81`. Digite um CPF só com números e ele é formatado enquanto você digita. Um documento com
   dígito errado mostra "Informe um CPF ou CNPJ válido." ao sair do campo.
5. Cole `+55 11 98765-4321` no telefone: fica `(11) 98765-4321`. No endereço, o CEP é formatado e, ao digitar o
   código IBGE, aparece o nome do município, e município e UF vazios são preenchidos.
6. Em **Serviços → Novo serviço**, clique em **Salvar** sem preencher: aparecem as mensagens no nome, na descrição,
   no código de tributação nacional, no município da prestação e na tributação do ISSQN. "Não informado" não é
   mais aceito.
7. Abra **IBS e CBS**, preencha só o CST e salve: a seção abre com "Para enviar IBS/CBS, preencha o CST, a
   classificação e o código NBS, ou deixe tudo em branco." Apague o CST e salve: o serviço é aceito sem IBS/CBS.
8. Marque **Retém o ISS** em um cliente cuja recorrência usa um serviço sem alíquota e tente marcar a linha como
   pronta: "Este cliente retém o ISS: informe a alíquota do ISS (E0621)."
