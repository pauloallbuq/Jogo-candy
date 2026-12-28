'use strict';
const IA = 'https://archive.org';
const $ = s => document.querySelector(s);

// Em 2026 entraram em domínio público nos EUA os filmes de 1930; avança um por ano.
const ANO_LIVRE = new Date().getFullYear() - 96;
// No Archive qualquer um sobe filme comercial com licença falsa. Por isso só entram filmes
// antigos o bastante, ou marcados como domínio público no acervo catalogado até 2012.
const ANTIGO = `year:[1890 TO ${ANO_LIVRE}]`;
const ACERVO = 'licenseurl:*publicdomain* AND year:[1931 TO 1977] AND publicdate:[2001-01-01 TO 2012-12-31]';
const FORA = 'access-restricted-item:true OR title:"child bride" OR subject:(nudity OR nudist OR nudie OR sexploitation OR burlesque OR erotic) OR title:(nudist OR teaserama)';
const BASE = `mediatype:movies AND collection:(feature_films OR short_films OR animationandcartoons) AND (${ANTIGO} OR (${ACERVO})) AND NOT (${FORA})`;
const POPULAR = 'downloads desc';

// Lançamentos: filmes de licença aberta, conferidos um a um. Para incluir outro, basta uma linha.
const LANCAMENTOS = [
  ['wing_it', 'Wing It!', 2023],
  ['charge-blender-open-movie-1608p', 'Charge', 2022],
  ['sprite-fright', 'Sprite Fright', 2021],
  ['coffee-run', 'Coffee Run', 2020],
  ['springopenmovie', 'Spring', 2019],
  ['hero_20260106', 'Hero', 2018],
  ['sedermasochism', 'Seder-Masochism', 2018],
  ['CaminandesLlamigos', 'Caminandes: Llamigos', 2016],
  ['CosmosLaundromatFirstCycle', 'Cosmos Laundromat', 2015],
  ['Tears-of-Steel', 'Tears of Steel', 2012],
  ['Sintel', 'Sintel', 2010],
  ['Sita_Sings_the_Blues', 'Sita Sings the Blues', 2008],
  ['BigBuckBunny_124', 'Big Buck Bunny', 2008],
  ['ElephantsDream', 'Elephants Dream', 2006],
].map(([id, titulo, ano]) => ({ id, titulo, ano }));

const CLASSES = [
  { nome: 'Novos', q: `year:${ANO_LIVRE}`, extras: LANCAMENTOS },
  { nome: 'Ação e faroeste', q: 'subject:(action OR western OR adventure)' },
  { nome: 'Comédia', q: 'subject:(comedy OR comedia)' },
  { nome: 'Terror', q: 'subject:(horror OR terror)' },
  { nome: 'Ficção científica', q: 'subject:("sci-fi" OR "science fiction" OR scifi)' },
  { nome: 'Drama', q: 'subject:drama' },
  { nome: 'Romance', q: 'subject:romance' },
  { nome: 'Animação', q: 'subject:(animation OR cartoon OR anime)' },
  { nome: 'Brasil e Portugal', q: 'language:(por OR Portuguese OR português)' },
];

const primeiro = v => Array.isArray(v) ? v[0] : v;
const capa = id => `${IA}/services/img/${encodeURIComponent(id)}`;

async function json(url) {
  const r = await fetch(url, { signal: AbortSignal.timeout(20000) });
  if (!r.ok) throw new Error(`HTTP ${r.status}`);
  return r.json();
}

async function listar(filtro, linhas = 18, pagina = 1) {
  const p = new URLSearchParams({ q: `${BASE} AND (${filtro})`, rows: linhas, page: pagina, output: 'json' });
  for (const f of ['identifier', 'title', 'year']) p.append('fl[]', f);
  p.append('sort[]', POPULAR);
  const { response } = await json(`${IA}/advancedsearch.php?${p}`);
  return {
    total: response.numFound,
    filmes: response.docs.map(d => ({ id: d.identifier, titulo: String(primeiro(d.title) || d.identifier), ano: primeiro(d.year) || '' })),
  };
}

function el(tag, props = {}, ...filhos) {
  const e = Object.assign(document.createElement(tag), props);
  e.append(...filhos);
  return e;
}

function cartao(f) {
  const img = el('img', { src: capa(f.id), alt: '', loading: 'lazy' });
  img.onerror = () => img.replaceWith(el('div', { className: 'vazio' }));
  return el('button', { type: 'button', className: 'filme', onclick: () => tocar(f) }, img, el('b', { textContent: f.titulo }), el('span', { textContent: f.ano }));
}

/* ---------- Telas ---------- */
let tela = 0; // invalida respostas de telas que o usuário já deixou

function erro(alvo, repetir) {
  alvo.replaceChildren(el('div', { className: 'msg' }, el('p', { textContent: 'Não consegui carregar os filmes. Confira a conexão e tente de novo.' }), el('button', { type: 'button', textContent: 'Tentar de novo', onclick: repetir })));
}

function marcar(nome) {
  for (const b of $('#classes').children) b.setAttribute('aria-pressed', b.textContent === nome);
}

function inicio() {
  tela++;
  marcar('Início');
  $('#q').value = '';
  $('#carrossel').hidden = false;
  $('#conteudo').replaceChildren(...CLASSES.map(c => {
    const fila = el('div', { className: 'fila' }, ...(c.extras || []).map(cartao), el('p', { className: 'msg', textContent: 'Carregando…' }));
    const secao = el('section', {}, el('h2', { textContent: c.nome }), fila);
    const carregar = async () => {
      try {
        const filmes = [...(c.extras || []), ...(await listar(c.q)).filmes];
        if (filmes.length) fila.replaceChildren(...filmes.map(cartao)); else secao.remove();
      } catch { erro(fila, carregar); }
    };
    carregar();
    return secao;
  }));
}

function grade(titulo, filtro, extras = []) {
  const minha = ++tela;
  $('#carrossel').hidden = true;
  const caixa = el('div', { className: 'grade' }, ...extras.map(cartao)), rodape = el('div', {}, el('p', { className: 'msg', textContent: 'Carregando…' }));
  $('#conteudo').replaceChildren(el('h2', { textContent: titulo }), caixa, rodape);
  scrollTo(0, 0);
  let pagina = 1;
  const mais = async () => {
    rodape.replaceChildren(el('p', { className: 'msg', textContent: 'Carregando…' }));
    try {
      const { filmes, total } = await listar(filtro, 36, pagina);
      if (minha !== tela) return;
      caixa.append(...filmes.map(cartao));
      rodape.replaceChildren();
      if (!total && !extras.length) rodape.append(el('p', { className: 'msg', textContent: 'Nenhum filme livre com esse nome. Tente o título original.' }));
      else if (pagina++ * 36 < total) rodape.append(el('button', { type: 'button', className: 'mais', textContent: 'Mais filmes', onclick: mais }));
    } catch { if (minha === tela) erro(rodape, mais); }
  };
  mais();
}

function buscar(texto) {
  // Só letras e números: o resto tem significado especial na busca do Archive.
  const palavras = texto.toLowerCase().match(/[\p{L}\p{N}]+/gu);
  if (!palavras) return inicio();
  marcar('');
  grade(`Resultados para “${texto}”`, `title:(${palavras.map(p => `"${p}"`).join(' AND ')})`,
    LANCAMENTOS.filter(f => palavras.every(p => f.titulo.toLowerCase().includes(p))));
}

/* ---------- Carrossel ---------- */
const slides = $('#slides');
slides.append(...LANCAMENTOS.slice(0, 7).map(f => el('button', { type: 'button', className: 'slide', onclick: () => tocar(f) },
  el('img', { className: 'bg', src: capa(f.id), alt: '' }), el('img', { className: 'capa', src: capa(f.id), alt: '' }),
  el('span', { className: 'info' }, el('strong', { textContent: f.titulo }), el('span', { className: 'ano', textContent: `Lançamento · ${f.ano}` }), el('span', { className: 'ver', textContent: 'Assistir' })))));

function passar(d) {
  const n = slides.children.length;
  if (!n) return;
  const atual = Math.round(slides.scrollLeft / slides.clientWidth);
  slides.scrollTo({ left: ((atual + d + n) % n) * slides.clientWidth, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
}
$('.ant').onclick = () => passar(-1);
$('.prox').onclick = () => passar(1);
setInterval(() => {
  const c = $('#carrossel');
  if (document.hidden || c.hidden || $('#player').open || c.matches(':hover, :focus-within') || matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  passar(1);
}, 6000);

/* ---------- Player ---------- */
const player = $('#player'), video = $('#video'), aviso = $('#aviso');
let sessao = 0;

const segundos = v => String(v || 0).split(':').reduce((t, n) => t * 60 + (parseFloat(n) || 0), 0);

function fontes(arquivos) {
  const nota = f => (/h\.?264/i.test(f.format) ? 2 : 0) + (+f.height >= 480 && +f.height <= 1080 ? 1 : 0)
    - (f.size / (segundos(f.length) || 1) > 500000 ? 2 : 0); // acima de ~4 Mbps trava no celular
  const v = arquivos.filter(f => /\.(mp4|m4v|webm)$/i.test(f.name) && f.private !== 'true');
  const maior = Math.max(0, ...v.map(f => segundos(f.length)));
  // Fica só com o filme inteiro, sem trailers e extras do mesmo item.
  return v.filter(f => segundos(f.length) >= maior * 0.9).sort((a, b) => nota(b) - nota(a) || b.size - a.size);
}

async function tocar(f) {
  const minha = ++sessao;
  $('#titulo').textContent = f.titulo;
  aviso.textContent = 'Abrindo o filme…';
  player.showModal();
  history.pushState({ player: true }, '');
  try {
    const m = await json(`${IA}/metadata/${encodeURIComponent(f.id)}`);
    if (minha !== sessao) return;
    const lista = fontes(m.files || []);
    const proxima = () => {
      const a = lista.shift();
      if (!a) { aviso.textContent = 'Este filme não está disponível para tocar. Escolha outro.'; return; }
      video.src = `${IA}/download/${encodeURIComponent(f.id)}/${a.name.split('/').map(encodeURIComponent).join('/')}`;
      video.play().catch(() => {}); // se o navegador barrar o autoplay, os controles continuam na tela
    };
    video.onerror = () => { if (minha === sessao) proxima(); };
    video.onloadedmetadata = () => {
      if (!video.videoWidth) return proxima(); // formato antigo: só saiu o som
      aviso.textContent = '';
    };
    proxima();
  } catch {
    if (minha === sessao) aviso.textContent = 'Não consegui abrir o filme. Feche e tente de novo.';
  }
}

// Fechar pelo botão, pelo Esc ou pelo "voltar" do celular dá no mesmo.
$('#fechar').onclick = () => player.close();
player.onclose = () => {
  sessao++;
  video.onerror = video.onloadedmetadata = null;
  video.pause();
  video.removeAttribute('src');
  video.load();
  if (history.state?.player) history.back();
};
addEventListener('popstate', () => { if (player.open) player.close(); });

/* ---------- Início ---------- */
let espera;
$('#classes').append(...[{ nome: 'Início' }, ...CLASSES].map(c => el('button', {
  type: 'button', textContent: c.nome,
  onclick: () => { clearTimeout(espera); if (!c.q) return inicio(); $('#q').value = ''; marcar(c.nome); grade(c.nome, c.q, c.extras); },
})));
$('#q').oninput = e => { clearTimeout(espera); espera = setTimeout(() => buscar(e.target.value.trim()), 450); };
$('#busca').onsubmit = e => { e.preventDefault(); clearTimeout(espera); buscar($('#q').value.trim()); $('#q').blur(); };
if (history.state?.player) history.replaceState(null, '');
inicio();
