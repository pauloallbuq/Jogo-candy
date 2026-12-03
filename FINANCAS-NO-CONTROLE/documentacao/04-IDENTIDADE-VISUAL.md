# Identidade visual

Esta é a direção visual do Finanças no Controle: **clareza, confiança e calma**. O visual é inspirado em fintechs e SaaS financeiros, com fundo claro, verde-escuro como cor principal, cards brancos e uma informação importante por vez.

## Paleta

| Uso | Cor | Hex |
|---|---|---|
| Principal (títulos, cabeçalhos, botões) | Verde-escuro | `#0F3D2E` |
| Positivo, receitas, progresso | Verde | `#14724A` |
| Fundo positivo | Verde-claro | `#E7F5EC` |
| Alertas e dívidas (texto) | Vermelho discreto | `#B42318` |
| Fundo de alerta | Vermelho-claro | `#FDECEA` |
| Atenção (texto) | Âmbar | `#8A5A00` |
| Fundo de atenção | Âmbar-claro | `#FFF4E0` |
| Despesas em gráficos | Coral | `#E8875F` |
| 3ª série em gráficos | Azul | `#2F6BA8` |
| Campos para preencher | Amarelo-claro | `#FFF8DC` (borda `#E3C766`) |
| Fundo das abas | Cinza muito suave | `#F4F6F5` |
| Cards | Branco | `#FFFFFF` (borda `#DDE3E0`) |
| Texto principal / secundário | Grafite / cinza-verde | `#1F2A24` / `#6B7A72` |

**Acessibilidade dos gráficos:** as cores de séries (verde `#14724A`, coral `#E8875F` e azul `#2F6BA8`) foram validadas com o script de paleta da skill de visualização de dados. Elas passaram nos testes de separação para daltonismo (protanopia, deuteranopia, tritanopia) e de separação em visão normal. O coral tem contraste menor que 3:1 sobre o branco, por isso **todo gráfico tem legenda e tabela de dados correspondente**. Verde e vermelho nunca são usados lado a lado como única forma de distinguir informações: os status sempre têm símbolo e texto (✔ ! ✖ ⚠).

## Tipografia

- **Planilha:** Arial, disponível no Excel (Windows/Mac/celular) e no Google Sheets, sem troca de fonte. Títulos com 20–26 pt, em negrito e verde-escuro. Valores de cards com 15–22 pt, em negrito. Rótulos com 8–9 pt, em caixa alta e cinza.
- **Imagens de apresentação:** Inter (moderna e legível). Alternativa: Arial ou Helvetica.
- **PDFs:** DejaVu Sans (suporta todos os símbolos usados).

## Componentes

| Componente | Regra |
|---|---|
| Card de indicador | Fundo branco, borda fina `#DDE3E0`. Rótulo em caixa alta, valor grande, linha explicativa curta. |
| Cabeçalho de tabela | Fundo verde-escuro, texto branco em negrito, centralizado, quebra de linha. |
| Linhas de tabela | Fundo branco e só uma linha divisória inferior (sem grade). |
| Campo de entrada | Amarelo-claro com borda dourada. É o único lugar editável. |
| Botões | Verde (ação principal: lançar) ou verde-claro com texto verde-escuro (navegação). |
| Status | ✔ verde · ! âmbar · ✖ vermelho · ⚠ dado faltando. Sempre com texto ao lado. |
| Progresso | Barra de texto ■■■■□□□□□□ com percentual. Funciona no Excel e no Google Sheets. |
| Gráficos | Sem bordas, grade horizontal clara, legenda embaixo, rótulos de eixo na base. |

## Limitações de uma planilha (e como foram tratadas)

- **Cantos arredondados** não existem em células. Usamos cards brancos sobre fundo cinza, com espaçamento consistente, que dão o mesmo efeito de "cartão". As imagens de apresentação usam cantos arredondados de verdade.
- **Ícones:** usamos símbolos Unicode simples (▲ ▼ ● ✔ ✖ ■), que funcionam sem imagens e em qualquer plataforma.

## Tom de voz

Direto, gentil e sem julgamentos. Exemplos: "Pede atenção", "Prioridade: reorganizar as saídas", "pontos para cuidar com carinho". Nunca usamos rótulos como "endividado", "irresponsável" ou "nota baixa". Não prometemos resultados: o produto **ajuda a organizar e a planejar**.

## Imagens de apresentação

Os arquivos estão em `imagens/apresentacao/`: capa, módulos, dívidas, celular, calendário/diagnóstico (todos em 2160×2160, formato quadrado para redes sociais) e banner (3200×1800, 16:9). Todas as telas usam a demonstração com dados fictícios, identificada na própria imagem. As capturas de cada aba estão em `imagens/telas/`.
