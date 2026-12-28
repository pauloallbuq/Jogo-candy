# Pagamento da casa no Cloudflare

Suba `index.html` e `_worker.js` juntos.

1. **Banco:** no painel do Cloudflare, abra a área de D1 e crie um banco chamado `pagamento-casa`. As tabelas são criadas sozinhas.
2. **Site:** Workers & Pages > Create application > Get started > Drag and drop your files. Envie o zip e publique.
3. **Ligar o banco:** no projeto, Settings > Bindings > Add > D1 database. Nome da variável: `DB`. Escolha o banco `pagamento-casa`.
4. **Senha:** Settings > Variables and Secrets > Add, tipo Secret. Nome: `SENHA`. Valor: uma senha longa, só sua.
5. **Reenviar:** Create a new deployment, ambiente Production, e envie o mesmo zip. O banco e a senha só valem depois disso.

Trocar a senha (e reenviar o zip) desconecta todos os aparelhos.
