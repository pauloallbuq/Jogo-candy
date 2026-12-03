# Manual de utilização

Bem-vindo ao **Finanças no Controle**. Este manual mostra, aba por aba, como organizar seu dinheiro, suas contas e suas dívidas. Você não precisa saber nada de fórmulas: só preenche as **células amarelo-claro**, e o resto é calculado automaticamente.

## Em 5 minutos

1. Abra o arquivo `FINANCAS-NO-CONTROLE.xlsx` (ele começa vazio).
2. Na aba **Início**, informe o saldo em conta e o dia em que começou.
3. Lance suas entradas em **Receitas**.
4. Lance suas contas e gastos em **Despesas**.
5. Cadastre suas dívidas em **Dívidas**.
6. Abra o **Painel** e o **Diagnóstico**: tudo já estará calculado.

Quer ver antes como fica preenchido? Abra `demonstracao/FINANCAS-NO-CONTROLE-DEMO.xlsx`. A pessoa, os valores e os credores dessa demonstração são **fictícios**.

## Regras de ouro

- **Amarelo-claro = você preenche. Branco = automático.** As células com fórmulas são protegidas para não serem apagadas por engano.
- **Uma linha = um lançamento.** Em Receitas e Despesas, cada recebimento ou conta é uma linha, com a data dele.
- **Parcelas de dívidas ficam só na aba Dívidas.** Não lance as parcelas também em Despesas, senão elas serão contadas duas vezes.
- **Use as listas.** Categoria, status, recorrência e tipo têm listas suspensas: toque na célula e escolha.
- **Para apagar, use a tecla Delete** nas células amarelas. Não exclua linhas inteiras.

---

# 1. Início — configuração guiada

![Aba Início da demonstração](../imagens/telas/Início.png){85}

| Campo | O que colocar |
|---|---|
| Seu nome | Opcional. Aparece na saudação. |
| Saldo em conta no dia em que começou | Quanto você tinha (conta + dinheiro em mãos) no dia em que começou a usar. Pode ser 0. |
| Dia em que começou | A data de início do controle. Em branco, a planilha usa o dia 1º do mês atual. |
| Dias de antecedência dos alertas | Com quantos dias de antecedência uma conta aparece como "vence em breve". Padrão: 5. |

**Ajustes avançados (opcional):** a *data para cálculos* permite simular outro dia (deixe em branco para usar a data de hoje). As referências do diagnóstico (70%, 90%, 30% e 10%) são **referências práticas desta planilha**, não regras oficiais. Você pode ajustá-las.

Os botões da aba Início levam a cada módulo. Em todas as abas, os links **‹ Início** e **Painel ›**, no topo, levam de volta.

---

# 2. Painel

![Painel com dados fictícios](../imagens/telas/Painel.png){100}

O Painel mostra o **mês de referência**. Para ver outro mês, toque na célula amarela **Mês de referência** e escolha na lista. Para voltar a ver sempre o mês atual, escolha *Automático (mês atual)*. As abas Calendário, Relatórios, Dívidas e Diagnóstico acompanham a escolha.

| Indicador | Como é calculado |
|---|---|
| Saldo atual (hoje) | Saldo inicial + receitas já recebidas − despesas pagas − parcelas pagas, desde o dia em que começou. |
| Receitas do mês | Soma das receitas com data no mês. |
| Despesas do mês | Despesas lançadas no mês + parcelas de dívidas que vencem no mês. |
| Disponível até o fim do mês | Saldo atual + o que ainda vai entrar no mês atual − contas e parcelas pendentes, inclusive as atrasadas. |
| Dívidas em aberto | Soma de quanto falta pagar em todas as dívidas. |
| Já pago em dívidas | Parcelas pagas × valor da parcela. |
| Renda comprometida | (Despesas + parcelas do mês) ÷ receitas do mês. |
| Contas a vencer | Contas e parcelas pendentes que vencem nos próximos dias, mais o total em atraso. |

**Contas para ficar de olho** lista até 6 contas, da mais antiga para a mais nova: as atrasadas aparecem em vermelho e as que vencem logo, em âmbar.

**Gráficos:** receitas × despesas dos últimos 6 meses, gastos por categoria no mês, saldo de cada mês (12 meses) e evolução do pagamento das dívidas parceladas.

---

# 3. Diagnóstico financeiro

![Diagnóstico](../imagens/telas/Diagnóstico.png){72}

Responda às 7 perguntas com valores mensais aproximados. **Se deixar uma resposta em branco, a planilha usa o que você já lançou no mês.** Assim, o diagnóstico funciona logo no primeiro dia e também depois, com dados reais.

O resultado mostra a renda total, o total de saídas, o saldo mensal estimado, a renda comprometida, o peso das parcelas, o total de dívidas (inclusive em "meses de renda") e quanto você guarda.

Os **indicadores de atenção** usam três sinais: ✔ (dentro da referência), ! (pede atenção) e ✖ (prioridade). As **sugestões práticas** mudam conforme os seus números. Por exemplo: negociar contas atrasadas, informar os juros das dívidas ou criar uma reserva de emergência.

O diagnóstico é uma orientação de organização. Não é avaliação de crédito nem aconselhamento financeiro profissional, e não classifica você de nenhuma forma.

---

# 4. Receitas

![Receitas](../imagens/telas/Receitas.png){95}

Preencha uma linha por recebimento: **Descrição, Valor, Data de recebimento, Categoria** (Salário, Renda extra, Freelance, Comissão, Outras entradas), **Recorrência** (Única ou Mensal) e **Observações**.

A coluna **Situação** mostra *✔ Recebido* (data até hoje), *A receber* (data futura) ou avisos como *⚠ Valor inválido* e *⚠ Informe a data*. Linhas com aviso não entram nas somas.

**Recebimentos mensais (salário):** marque Recorrência = Mensal e lance uma linha por mês. Dica: no começo do mês, copie as linhas mensais do mês anterior e troque a data.

# 5. Despesas

![Despesas](../imagens/telas/Despesas.png){95}

Preencha uma linha por conta ou compra: **Descrição, Valor, Data/vencimento, Categoria** (Moradia, Alimentação, Transporte, Saúde, Educação, Lazer, Assinaturas, Compras, Outros), **Status** (Pendente ou Pago), **Forma de pagamento** e **Recorrência**.

A **Situação** é automática: *✔ Pago*, *Pendente*, *! Vence hoje*, *! Vence em X dia(s)* (dentro do prazo de alerta) ou *✖ Atrasada* (pendente com data já passada).

Quando pagar uma conta, mude o Status para **Pago**. O saldo, o calendário e os alertas se atualizam na hora. Os filtros no cabeçalho ajudam a ver só as pendentes ou só uma categoria.

---

# 6. Organizador de Dívidas

![Dívidas](../imagens/telas/Dívidas.png){100}

Cadastre **cada dívida uma vez**:

| Campo | Dica |
|---|---|
| Credor e Tipo | Ex.: "Cartão Banco X" · Cartão de crédito. |
| Valor original | Quanto era a dívida no início. |
| Valor atual (saldo devedor) | Quanto falta hoje, conforme o app ou o extrato do banco. **Em branco**, a planilha estima: parcela × parcelas restantes. |
| Juros ao mês (%) | Taxa do contrato ou da fatura. A planilha **não inventa taxas**. Se não souber, deixe em branco. |
| Valor da parcela, Qtd. de parcelas | Para dívidas parceladas. |
| Parcelas pagas | **Aumente em 1 a cada pagamento.** |
| Vencimento da 1ª parcela | Gera o cronograma: as próximas parcelas vencem no mesmo dia dos meses seguintes. |
| Status | Ativa, Negociando ou Quitada. |

Os campos automáticos mostram o próximo vencimento, quanto falta pagar, quanto já foi pago, a barra de progresso e a situação (*✔ Quitada, ✖ Atrasada desde…, ! Vence em X dias, Em dia, Em negociação*).

Os indicadores do topo mostram o total das dívidas, quanto já foi pago, quanto falta, as parcelas do mês, as dívidas em atraso e o progresso geral.

**Dívida sem parcelas** (cheque especial, rotativo): preencha o valor atual, os juros e a data de vencimento. Deixe parcela e quantidade em branco.

---

# 7. Simulador de quitação

![Simulador](../imagens/telas/Simulador.png){85}

1. Confira se as dívidas estão completas (saldo, juros e parcela).
2. Informe o **valor extra por mês**, além das parcelas que você já paga. Pode ser zero.
3. Compare os métodos:
   - **Bola de neve:** quita primeiro a dívida de menor saldo. As vitórias rápidas ajudam na motivação.
   - **Avalanche:** quita primeiro a dívida de maior juros. Costuma resultar em menos juros no total.
   - **Só as parcelas:** referência sem estratégia, sem valor extra e sem redirecionar as sobras.

Para cada método, a planilha mostra os meses até quitar tudo, a previsão de quitação, os juros estimados, o total pago, a ordem sugerida e o mês previsto de quitação de cada dívida. A tabela e o gráfico de saldo devedor mostram a evolução ao longo de 10 anos.

**Premissas (leia antes de decidir):** juros compostos mensais à taxa informada, sem multas, IOF ou mudança de taxa. A parcela atual de cada dívida é paga todo mês, e o valor de uma dívida quitada passa para a próxima da fila. Dívidas sem juros informados são tratadas como 0% (com aviso). O limite é de 15 dívidas e 180 meses. **É uma estimativa para comparar estratégias, não uma promessa de resultado.**

---

# 8. Calendário financeiro

![Calendário](../imagens/telas/Calendário.png){85}

Cada dia do mês de referência mostra **▲ recebimentos**, **▼ contas** e **● parcelas de dívidas**. A cor de fundo indica: vermelho para atraso, âmbar para algo a pagar, verde para recebimento, e branco quando está tudo pago. O dia de hoje fica em destaque.

Abaixo do calendário, a **Agenda do mês** lista só os dias com movimento, com totais e situação. Contas fixas (recorrência mensal) aparecem marcadas como *(fixa)*.

# 9. Metas financeiras

![Metas](../imagens/telas/Metas.png){95}

Crie objetivos com **nome, tipo** (Reserva de emergência, Comprar algo, Quitar uma dívida, Fazer uma viagem, Economizar um valor), **valor desejado**, **quanto já tinha guardado** e **data-alvo**. Cada valor que você guardar vai na tabela **Aportes**, logo abaixo: data, meta (da lista) e valor. Para retiradas, use valor negativo.

A planilha calcula o acumulado, o % concluído, quanto falta, os meses até a data, quanto guardar por mês e a barra de progresso.

---

# 10. Desafio 30 Dias

![Desafio 30 Dias](../imagens/telas/Desafio_30_Dias.png){85}

São quatro semanas guiadas: diagnóstico, organização das despesas, plano para as dívidas, e acompanhamento e metas. Marque **✔ Feito** em cada tarefa. Algumas são **reconhecidas automaticamente** (por exemplo, "Cadastre suas fontes de renda" fica concluída quando há receitas lançadas). A barra de progresso soma as duas coisas.

# 11. Relatórios, impressão e exportação

![Relatórios](../imagens/telas/Relatórios.png){100}

- **Resumo do mês** com comparação com o mês anterior (diferença em R$ e em %).
- **Últimos 12 meses:** receitas, despesas, parcelas, saldo, evolução das dívidas e das metas.
- **Despesas e receitas por categoria**, mês a mês.
- **Metas:** situação atual de cada uma.

**Imprimir ou salvar em PDF:** abra a aba Relatórios › Arquivo › Imprimir › escolha a impressora ou *Salvar como PDF*. A página já vem em paisagem, ajustada à largura. No Google Sheets: Arquivo › Fazer download › PDF, ou Arquivo › Imprimir.

# 12. Versão para celular

![Aba Celular](../imagens/telas/Celular.png){38}

A aba **Celular** foi feita para telas estreitas. Ela tem uma única coluna, cards empilhados, números grandes, a lista de contas para ficar de olho e botões grandes para ir a Receitas, Despesas, Dívidas e Metas. Para lançar dados no celular, use as abas Receitas e Despesas: as colunas mais importantes ficam à esquerda e o cabeçalho fica fixo. Veja o *Guia de instalação* para as diferenças entre os aplicativos.

---

# Rotina recomendada

| Quando | O que fazer (tempo aproximado) |
|---|---|
| Ao receber | Lançar a receita e, se puder, um aporte na meta de reserva (2 min). |
| A cada gasto ou a cada 2–3 dias | Lançar as despesas (3 min). |
| Ao pagar uma conta ou parcela | Marcar Pago, ou somar 1 em "Parcelas pagas" (1 min). |
| Uma vez por semana | Olhar o Painel e o Calendário (5 min). |
| No início do mês | Copiar as contas fixas, revisar o Diagnóstico e o Simulador (15 min). |

# Avisos importantes

- A ferramenta **organiza informações e faz estimativas** com base no que você preenche. Ela não paga, não quita nem renegocia dívidas automaticamente.
- Os resultados do simulador e do diagnóstico dependem da exatidão dos dados informados (saldos, juros e parcelas).
- A planilha não envia seus dados para lugar nenhum: tudo fica no seu arquivo.
- Ela não substitui orientação financeira profissional.
