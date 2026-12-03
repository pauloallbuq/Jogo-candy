# Guia de instalação e primeiro acesso

O Finanças no Controle é **um único arquivo .xlsx**. Ele funciona no Microsoft Excel (computador, navegador e celular) e no Google Sheets. Não usa macros, então não aparece aviso de "habilitar conteúdo".

## Quais arquivos usar

| Arquivo | Para quê |
|---|---|
| `FINANCAS-NO-CONTROLE.xlsx` | **Seu arquivo de uso.** Começa vazio, pronto para os seus dados. |
| `demonstracao/FINANCAS-NO-CONTROLE-DEMO.xlsx` | Exemplo preenchido com dados fictícios, só para conhecer. Ele usa a data fixa de 15/12/2026 para que os alertas façam sentido. |
| `demonstracao/dados-ficticios-*.csv` | Os mesmos dados fictícios em CSV. |

**Antes de começar:** guarde uma cópia do arquivo original vazio. Para começar do zero no futuro, é só fazer uma nova cópia dele.

## Opção A — Microsoft Excel no computador (recomendado)

1. Copie `FINANCAS-NO-CONTROLE.xlsx` para uma pasta sua (Documentos, OneDrive…).
2. Dê dois cliques para abrir. Se aparecer **Modo de Exibição Protegido**, clique em **Habilitar Edição**.
3. A aba **Início** abre primeiro. Siga os 3 passos da tela.
4. Salve normalmente (Ctrl+S).

Versões testadas no projeto: o arquivo usa somente funções disponíveis desde o Excel 2010. Veja a seção "O que foi testado".

## Opção B — Excel no celular (Android e iPhone)

1. Instale o app **Microsoft Excel** (gratuito para editar em celulares; exige login com uma conta Microsoft).
2. Envie o arquivo para o celular: OneDrive (recomendado), e-mail, WhatsApp ou Arquivos.
3. Abra o arquivo no app Excel. Se ele abrir como "somente leitura", toque em **Editar** ou **Salvar uma cópia**.
4. Use a aba **Celular** para consultar e as abas **Receitas/Despesas** para lançar.

**Dicas no celular:** toque duas vezes numa célula amarela para digitar. Nas listas suspensas, toque na célula e depois na seta. Para trocar de aba, use as abas na parte de baixo da tela ou os botões da aba Celular. Use "Ajustar à tela" ou o gesto de pinça para dar zoom.

## Opção C — Google Sheets (computador e celular)

1. Acesse **drive.google.com** › **Novo** › **Upload de arquivo** › escolha `FINANCAS-NO-CONTROLE.xlsx`.
2. Clique no arquivo › **Abrir com Planilhas Google**.
3. **Importante:** vá em **Arquivo › Salvar como Planilhas Google**. Isso cria uma versão nativa, mais rápida e totalmente editável.
4. **Importante:** em **Arquivo › Configurações**, defina **Localidade = Brasil** e o seu fuso horário. Sem isso, datas (dd/mm/aaaa) e vírgulas decimais podem ser interpretadas de outro jeito.
5. No celular, instale o app **Planilhas Google** e abra a versão convertida.

### Diferenças no Google Sheets

| Recurso | Comportamento no Google Sheets | O que fazer |
|---|---|---|
| Fórmulas, listas suspensas, formatação condicional | Funcionam (o projeto usa só funções compatíveis). | — |
| Proteção das fórmulas | **Não é importada.** As fórmulas ficam editáveis. | Opcional: Dados › Proteger páginas e intervalos, liberando as células amarelas. Ou apenas não apague as células brancas. |
| Botões de navegação (links entre abas) | Links internos do Excel podem não navegar após a importação. | Use as abas da parte de baixo (no celular: menu ☰ de abas). |
| Mensagens de ajuda ao clicar nas células | Podem não aparecer. | As instruções também estão no topo de cada aba. |
| Gráficos | São importados e podem mudar levemente de estilo. | Para ajustar: clique duas vezes no gráfico. |
| Abas auxiliares ocultas (Listas, Motor, MotorSim) | Continuam ocultas. **Não as exclua.** | — |
| Exportar | Arquivo › Fazer download › PDF ou Excel. | — |

## Diferenças e limitações no celular (resumo honesto)

- Planilhas não "reorganizam" o layout sozinhas como um site. Por isso o produto tem uma **aba Celular**, de coluna única, e tabelas com as colunas essenciais à esquerda e o cabeçalho fixo.
- **Excel app:** é a melhor experiência no celular (gráficos, listas, proteção e links funcionam).
- **Planilhas Google app:** listas suspensas e fórmulas funcionam. Os links entre abas podem não funcionar (use o seletor de abas) e editar gráficos é limitado.
- Tabelas largas (Dívidas, Relatórios) exigem rolagem lateral no celular. Para essas, prefira o computador, ou gire o celular na horizontal.

## Primeiro acesso — passo a passo

1. **Início:** informe o saldo em conta, o dia em que começou e os dias de antecedência dos alertas.
2. **Receitas:** lance o salário e as outras entradas do mês (uma linha cada).
3. **Despesas:** lance as contas fixas do mês e os gastos que você lembrar.
4. **Dívidas:** cadastre cada dívida (credor, valores, juros, parcela, quantidade, parcelas pagas e 1º vencimento).
5. **Painel:** confira seus números. **Diagnóstico:** veja indicadores e sugestões.
6. **Simulador:** informe quanto a mais consegue destinar às dívidas e compare os métodos.
7. **Metas:** crie a reserva de emergência.
8. Siga o **Desafio 30 Dias**.

## O que foi testado

As fórmulas foram recalculadas e conferidas no LibreOffice Calc, com 1.456 verificações automáticas em 9 cenários (veja o Relatório de testes). Também foi feita uma varredura de compatibilidade das funções usadas. **O ambiente de desenvolvimento não tinha Microsoft Excel nem Google Sheets.** As funções escolhidas são nativas e documentadas nas duas plataformas, mas recomendamos abrir o arquivo uma vez em cada plataforma antes de vender, usando o roteiro rápido do Relatório de testes.

## Problemas comuns

| Problema | Solução |
|---|---|
| "Não consigo digitar nessa célula" | Ela é automática (branca). Preencha só as células amarelas. |
| "Apareceu ⚠ Valor inválido" | Digite um número maior que zero, sem letras. Ex.: 89,90. |
| "Apareceu ⚠ Informe a data" | Digite a data no formato dd/mm/aaaa. |
| Datas aparecem como números (ex.: 46371) | Formate a célula como Data, ou confira a Localidade (Google Sheets). |
| Os valores não atualizaram | No Excel: Fórmulas › Calcular Agora (F9). No Google Sheets, a atualização é automática. |
| Quero mudar algo protegido | Excel › Revisão › Desproteger Planilha (não há senha). |
