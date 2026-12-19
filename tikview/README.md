# Tikview

Plataforma web de descoberta e divulgação de criadores de conteúdo.

## Stack

| Camada | Tecnologia |
| --- | --- |
| Web | React 19 + TypeScript + Vite + Tailwind CSS v4 + TanStack Query + React Router |
| API | Node.js + Express 5 + Zod |
| Banco | PostgreSQL + Drizzle ORM (migrações versionadas em `apps/api/drizzle`) |
| Auth | Supabase Auth (frontend faz login; API valida o JWT via JWKS ou segredo HS256) |
| Pagamentos | Asaas (cobrança + confirmação por webhook) — etapa 3 |

## Estrutura

```
tikview/
├─ packages/shared/      # regras de negócio, tipos e schemas Zod usados por API e Web
├─ apps/api/             # API REST (/api/v1)
│  ├─ src/config         # validação de variáveis de ambiente
│  ├─ src/db/schema      # tabelas Drizzle (users, ledger, vídeos, missões, pagamentos, ...)
│  ├─ src/middleware     # auth (Supabase JWT), papéis, tratamento de erros
│  ├─ src/modules/*      # um módulo por domínio: routes + service
│  ├─ drizzle/           # migrações SQL geradas
│  └─ test/              # testes de integração (Postgres real)
└─ apps/web/             # SPA
   └─ src/{auth,components,pages,lib}
```

### Regras de pontos (ledger)

Toda movimentação passa por `applyLedgerEntry` (`apps/api/src/modules/wallet/ledger.service.ts`):

- grava a transação e o saldo na mesma transação SQL;
- trava a linha do usuário (`SELECT … FOR UPDATE`), impedindo corridas;
- `idempotency_key` único: reenvios (webhook repetido, duplo clique) não duplicam créditos;
- saldo nunca negativo (checado no código e por `CHECK` no banco);
- `reconcileBalance` compara o saldo em cache com a soma do histórico (exibido no admin).

O cliente nunca envia saldo: campos como `pointsBalance`/`role` são ignorados pela validação.

## Como rodar

Pré-requisitos: Node 20+, PostgreSQL 14+, um projeto Supabase.

```bash
cd tikview
npm install
npm run build -w @tikview/shared

# API
cp apps/api/.env.example apps/api/.env   # preencha DATABASE_URL, SUPABASE_URL (ou SUPABASE_JWT_SECRET), ADMIN_EMAILS
npm run db:migrate
npm run dev:api                           # http://localhost:3333/api/v1/health

# Web
cp apps/web/.env.example apps/web/.env   # VITE_SUPABASE_URL e VITE_SUPABASE_ANON_KEY
npm run dev:web                           # http://localhost:5173
```

No Supabase, adicione `http://localhost:5173/onboarding` e `http://localhost:5173/redefinir-senha`
em *Authentication → URL Configuration → Redirect URLs*.

O primeiro admin é definido por `ADMIN_EMAILS`: o e-mail listado vira admin no primeiro login.

## Testes

```bash
# requer um banco de testes vazio (padrão: postgres://tikview:tikview@localhost:5432/tikview_test)
npm test -w @tikview/api
```

## API (v1)

| Método | Rota | Descrição |
| --- | --- | --- |
| GET | `/health` | Status da API e do banco |
| GET/PATCH | `/me` | Perfil do usuário autenticado |
| GET | `/usernames/:u/availability` | Disponibilidade de username |
| GET | `/profiles/:username` | Perfil público |
| GET | `/dashboard` | Saldo, totais, últimas transações e atividades |
| GET | `/wallet` | Resumo da carteira |
| GET | `/wallet/transactions` | Histórico paginado (cursor) com filtro por tipo |
| GET | `/admin/users` | Lista/busca usuários (admin) |
| GET/PATCH | `/admin/users/:id` | Detalhe + reconciliação do ledger / status e papel |
| POST | `/admin/users/:id/points` | Ajuste manual de pontos com motivo e auditoria |
| GET | `/admin/audit-logs` | Trilha de auditoria |

## Roadmap por etapas

1. ✅ Estrutura, banco, autenticação, perfil, dashboard, carteira/ledger, admin de usuários
2. Vídeos (cadastro de links do TikTok via oEmbed) + feed de descoberta + missões gratuitas
3. Loja (pacote 500 pontos / R$ 8,00) com Asaas + webhook idempotente
4. Campanhas de descoberta com pontos
5. Ranking e conquistas
6. Publicidade + painel admin completo (missões, anúncios, pagamentos, métricas)
