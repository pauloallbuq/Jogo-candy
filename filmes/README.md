# Sessão Livre

App web de filmes sem anúncios: carrossel de lançamentos, classes, busca e player próprio.

Rodar: `python3 -m http.server 8000 -d filmes` e abrir `http://localhost:8000`.
É tudo estático, então a pasta pode ir direto para qualquer hospedagem de site.

Os filmes vêm do Internet Archive: domínio público e licença aberta. Os lançamentos ficam
na lista `LANCAMENTOS`, em `app.js` (identificador no Archive, título, ano).
Para usar outro catálogo, com direitos de exibição, troque `listar()` e `tocar()`.
