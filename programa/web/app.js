// Clara Press — tela. Conversa com o programa por mensagens: pedir(tipo, dados) → Promise.
'use strict';
const $ = s => document.querySelector(s);
const $$ = s => Array.from(document.querySelectorAll(s));
let seq = 0;
const esperando = new Map();
let EST = null;          // estado (logado, papel…)
let LISTA = [];          // registros
let SECOES = [];
let ATUAL = null;        // registro aberto no editor
let sujo = false;

function pedir(tipo, dados = {}) {
  return new Promise((ok, erro) => {
    const id = ++seq;
    esperando.set(id, { ok, erro });
    // "pid" = número do pedido (não "id": vários pedidos levam o id do registro)
    window.chrome.webview.postMessage(Object.assign({}, dados, { tipo, pid: id }));
  });
}
window.chrome.webview.addEventListener('message', ev => {
  const m = ev.data;
  if (m.tipo === 'resp') {
    const p = esperando.get(m.pid); if (!p) return;
    esperando.delete(m.pid);
    m.ok ? p.ok(m.dados) : p.erro(new Error(m.erro));
  } else if (m.tipo === 'andamento') {
    $('#trabalhandoTxt').textContent = m.texto;
  } else if (m.tipo === 'iaMudou') {
    // (1.1.11) 🤖 a IA guardou um rascunho: atualiza a lista; o registro aberto (sem mudanças pendentes) é relido
    carregarLista().then(() => {
      if (ATUAL && ATUAL.id === m.id) { if (sujo) aviso('🤖 A IA mudou este registro. Salve com cuidado (ou reabra para ver a versão dela).', true); else abrir(m.id); }
      else aviso('🤖 A IA guardou um rascunho: ' + (LISTA.find(r => r.id === m.id)?.titulo || m.id));
    });
  } else if (m.tipo === 'varredura') {
    if (typeof mostrarUltimaAtualizacao === 'function' && EST && EST.logado) mostrarUltimaAtualizacao();
  } else if (m.tipo === 'iaMostrar') {
    if (sujo) aviso('🤖 A IA pediu para mostrar um registro, mas há mudanças não salvas aqui.', true); else abrir(m.id);
  }
});

function esc(s) { return String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c])); }
let avisoT;
function aviso(t, ruim) {
  const a = $('#aviso'); a.textContent = t; a.classList.toggle('ruim', !!ruim); a.hidden = false;
  clearTimeout(avisoT); avisoT = setTimeout(() => a.hidden = true, ruim ? 7000 : 3500);
}
async function trabalhar(texto, f) {
  $('#trabalhandoTxt').textContent = texto; $('#trabalhando').hidden = false;
  try { return await f(); } finally { $('#trabalhando').hidden = true; }
}
function podePublicar() { return EST?.logado && (EST.logado.papel === 'revisor' || EST.logado.papel === 'admin'); }
function admin() { return EST?.logado?.papel === 'admin'; }
function designer() { return EST?.logado?.papel === 'designer' || admin(); }   // (24/12/2026) 🏠 Estúdio do site
function papeis() {
  $$('[data-papel="revisor"]').forEach(b => b.hidden = !podePublicar());
  $$('[data-papel="admin"]').forEach(b => b.hidden = !admin());
  $$('[data-papel="designer"]').forEach(b => b.hidden = !designer());
}

// ------------------------------------------------------------ (30/12/2026) 🧭 tipo do site: paroquia | pessoal | projeto
// Nos tipos novos o Livro Tombo vira Diário/Histórico, as seções viram categorias e some o que é de paróquia.
// Os textos de paróquia ficam no HTML (data-tt / data-tt-ph); aqui só os dos tipos novos.
let TIPO = 'paroquia';
const TEXTOS_TIPO = {
  pessoal: {
    trilhoLivro: ['📔 Diário', 'Os posts do diário: texto, fotos e vídeos'], trilhoSecoes: ['🏷 Categorias', 'As categorias dos posts: nome, ordem, esconder, criar'],
    novo: '＋ Novo post', escolha: 'Escolha um post à esquerda ou crie um novo.', escolhaDica: 'Cada post é uma página do diário: um dia, uma viagem, uma ideia, um vídeo.',
    secao: 'Categoria', secoesTitulo: '🏷 Categorias do Diário', secoesDica: 'Cada post fica numa categoria, e cada categoria vira uma página do site.',
    nomeSite: 'Nome do site (o seu nome ou o nome do blog)', subtitulo: 'Frase de apresentação', sobre: 'Sobre mim', contato: 'Contato (e-mail ou rede)',
    logo1: 'Foto ou logo', logo1Dica: 'topo, capa e rodapé (sua foto ou a marca do site)', logo1Vazio: 'sem imagem',
    ph: { chamada: 'Diário', contato: 'voce@…', rodape: '', tituloPost: 'Ex.: Um fim de semana na serra', textoPost: 'Escreva o post. Para um vídeo, use ＋ Vídeo do YouTube abaixo.' },
  },
  projeto: {
    trilhoLivro: ['🕘 Histórico', 'Os posts do projeto: novidades, lançamentos e bastidores'], trilhoSecoes: ['🏷 Categorias', 'As categorias dos posts: nome, ordem, esconder, criar'],
    novo: '＋ Novo post', escolha: 'Escolha um post à esquerda ou crie um novo.', escolhaDica: 'Cada post é uma página do histórico: um lançamento, uma novidade, um marco do projeto.',
    secao: 'Categoria', secoesTitulo: '🏷 Categorias do Histórico', secoesDica: 'Cada post fica numa categoria, e cada categoria vira uma página do site.',
    nomeSite: 'Nome do projeto (título do site)', subtitulo: 'Slogan', sobre: 'Sobre o projeto', contato: 'E-mail de contato',
    logo1: 'Logo do projeto', logo1Dica: 'topo, capa e rodapé', logo1Vazio: 'sem logo',
    ph: { chamada: 'Histórico', contato: 'contato@…', rodape: '', tituloPost: 'Ex.: Versão 2.0 no ar', textoPost: 'Conte a novidade: o que é, para quem, como usar. Para um vídeo, use ＋ Vídeo do YouTube abaixo.' },
  },
};
function textosOriginais() {   // guarda os textos de paróquia do HTML (para voltar quando o site for de paróquia)
  $$('[data-tt]').forEach(e => { if (e.dataset.ttOrig == null) { e.dataset.ttOrig = e.textContent; e.dataset.ttTitle = e.title || ''; } });
  $$('[data-tt-ph]').forEach(e => { if (e.dataset.ttOrig == null) e.dataset.ttOrig = e.placeholder; });
}
async function aplicarTipo(tipo) {
  if (tipo == null) { try { tipo = (await pedir('site')).tipo; } catch { tipo = TIPO; } }
  TIPO = ['pessoal', 'projeto'].includes(tipo) ? tipo : 'paroquia';
  textosOriginais();
  const t = TEXTOS_TIPO[TIPO];
  $$('[data-tt]').forEach(e => {
    const v = t?.[e.dataset.tt];
    if (Array.isArray(v)) { e.textContent = v[0]; e.title = v[1]; }
    else if (typeof v === 'string') e.textContent = v;
    else { e.textContent = e.dataset.ttOrig; if (e.dataset.ttTitle) e.title = e.dataset.ttTitle; }
  });
  $$('[data-tt-ph]').forEach(e => { const v = t?.ph?.[e.dataset.ttPh]; e.placeholder = v != null ? v : e.dataset.ttOrig; });
  papeis();
  // (os que dependem do papel já voltaram com o papeis(); os outros mostram/escondem só pelo tipo)
  $$('[data-so-tipo="paroquia"]').forEach(e => { if (TIPO !== 'paroquia') e.hidden = true; else if (!e.dataset.papel) e.hidden = false; });
  $$('[data-so-tipo="novo"]').forEach(e => { e.hidden = TIPO === 'paroquia'; });
  document.body.dataset.tipo = TIPO;
  if (typeof ES !== 'undefined' && ES.cat && ES.cat.tipo && ES.cat.tipo !== TIPO) { ES.cat = null; ES.site = null; }   // (fase 2) o catálogo do Estúdio é do tipo
  // a tela aberta sumiu do trilho (ex.: 🏠 Página inicial num site Pessoal) → vai para o Diário/Histórico
  const aberta = typeof ES !== 'undefined' && $(`#trilho [data-vista="${ES.vista}"]`);
  if (aberta && aberta.hidden && typeof esVista === 'function') await esVista('livro');
}

// ------------------------------------------------------------ início
async function comecar() {
  EST = await pedir('estado');
  if ($('#splashVersao')) $('#splashVersao').textContent = 'Versão ' + EST.versao;
  if ($('#splashTexto') && EST.modoLocal) $('#splashTexto').textContent = 'Lendo as pastas de teste…';
  $$('.tela').forEach(t => t.hidden = true);
  desenharSites();
  if (!EST.configurado) {
    $('#telaConfig').hidden = false; $('#configVoltar').hidden = !EST.podeDesistir;
    if (EST.conviteInicial && !$('#fConvite').convite.value) { $('#fConvite').convite.value = EST.conviteInicial; $('#fConvite').codigo.focus(); }
    return;
  }
  if (!EST.logado) {
    $('#telaLogin').hidden = false;
    $('#loginPrimeiro').hidden = !EST.equipeVazia;
    $('#btnEntrar').textContent = EST.equipeVazia ? 'Criar administrador e entrar' : 'Entrar';
    $('#loginSub').textContent = EST.equipeVazia ? 'Primeiro acesso.' : 'Entre com o seu usuário da equipe.';
    $('#loginRepos').textContent = 'Ligado a: ' + EST.repos + ' · versão ' + EST.versao;
    const f = $('#fLogin'); f.usuario.value = EST.ultimoUsuario || ''; (EST.ultimoUsuario ? f.senha : f.usuario).focus();
    return;
  }
  $('#telaPrincipal').hidden = false;
  $('#quem').textContent = EST.logado.nome + ' · ' + { editor: 'redator', designer: 'designer', revisor: 'revisor', admin: 'administrador' }[EST.logado.papel];
  papeis();
  await aplicarTipo();   // (30/12/2026) 🧭 tipo do site
  if (!SECOES.length) await encherSecoes();
  if (EST.logado.trocarSenha) abrirSenha(true);
  await carregarLista();
  mostrarUltimaAtualizacao();     // (31/12/2026) 🕘
  if (typeof esDepoisDeEntrar === 'function') await esDepoisDeEntrar();   // (24/12/2026) 🏠 Estúdio do site (estudio.js)
}

// as seções deste site (📚 Seções muda; a escondida continua na lista para o registro que já está nela)
async function encherSecoes() {
  SECOES = await pedir('secoes');
  const sel = $('#selSecao'), v = sel.value;
  sel.innerHTML = SECOES.map(s => `<option value="${esc(s.id)}">${esc(s.nome)}${s.oculta ? ' (escondida)' : ''}</option>`).join('');
  if (v && SECOES.some(s => s.id === v)) sel.value = v;
}

// ------------------------------------------------------------ vários sites
function desenharSites() {
  const ops = (EST.sites || []).map(s => `<option value="${esc(s.id)}">${esc(s.nome)}</option>`).join('')
    + (EST.modoLocal ? '' : '<option value="__novo">＋ Outro site…</option>');
  $$('.selSite').forEach(sel => { sel.innerHTML = ops; sel.value = EST.siteAtual || ''; sel.disabled = EST.modoLocal; });
  $$('.seletor-site').forEach(l => l.hidden = EST.modoLocal || (EST.sites || []).length === 0);
}
$$('.selSite').forEach(sel => sel.addEventListener('change', async () => {
  const v = sel.value;
  if (v === EST.siteAtual) return;
  if (sujo && !confirm('Há mudanças não salvas neste registro. Trocar de site assim mesmo?')) { sel.value = EST.siteAtual; return; }
  try {
    if (v === '__novo') await pedir('novoSite'); else await pedir('trocarSite', { id: v });
    sujo = false; location.reload();
  } catch (e) { sel.value = EST.siteAtual; aviso(e.message, true); }
}));
$('#btnDesistir').addEventListener('click', async () => { await pedir('desistirNovo'); location.reload(); });
$('#btnAbrirArquivo').addEventListener('click', async () => {
  try { const tx = await pedir('abrirArquivoConvite'); if (tx) { $('#fConvite').convite.value = tx; $('#fConvite').codigo.focus(); } }
  catch (e) { $('#configErro').textContent = e.message; }
});

$('#fConvite').addEventListener('submit', async ev => {
  ev.preventDefault(); const f = ev.target; $('#configErro').textContent = '';
  try { await trabalhar('Conferindo o convite…', () => pedir('abrirConvite', { convite: f.convite.value, codigo: f.codigo.value })); f.reset(); location.reload(); }
  catch (e) { $('#configErro').textContent = e.message; }
});
$('#fAdmin').addEventListener('submit', async ev => {
  ev.preventDefault(); const f = ev.target; $('#configErro').textContent = '';
  try {
    await trabalhar('Conferindo os repositórios no GitHub…', () => pedir('configurarAdmin', { tipo: f.tipo.value, nome: f.nome.value, dono: f.dono.value, redacao: f.redacao.value, site: f.site.value, token: f.token.value }));
    f.token.value = ''; location.reload();
  } catch (e) { $('#configErro').textContent = e.message; }
});
$('#fLogin').addEventListener('submit', async ev => {
  ev.preventDefault(); const f = ev.target; $('#loginErro').textContent = '';
  try {
    if (EST.equipeVazia) await trabalhar('Criando a equipe…', () => pedir('criarAdmin', { usuario: f.usuario.value, nome: f.nome.value, senha: f.senha.value }));
    else await trabalhar('Entrando…', () => pedir('entrar', { usuario: f.usuario.value, senha: f.senha.value }));
    f.senha.value = ''; comecar();
  } catch (e) { $('#loginErro').textContent = e.message; }
});
$('#btnSair').addEventListener('click', async () => {
  if (sujo && !confirm('Há mudanças não salvas neste registro. Sair assim mesmo?')) return;
  await pedir('sair'); ATUAL = null; sujo = false; fecharEditor(); comecar();
});

// ------------------------------------------------------------ lista
async function carregarLista(manterId) {
  try { LISTA = await pedir('lista'); } catch (e) { aviso(e.message, true); LISTA = []; }
  desenharLista(manterId ?? ATUAL?.id);
}
function desenharLista(selId) {
  const q = $('#busca').value.trim().toLowerCase();
  const l = LISTA.filter(r => !q || (r.titulo + ' ' + r.data + ' ' + r.autor).toLowerCase().includes(q));
  const grupos = [
    ['Para revisar', l.filter(r => r.estado === 'revisao')],
    ['Rascunhos', l.filter(r => r.estado === 'rascunho')],
    ['No site', l.filter(r => r.estado === 'publicada')],
  ];
  $('#lista').innerHTML = grupos.filter(g => g[1].length).map(([nome, itens]) => `<div class="grupo"><h4>${nome} (${itens.length})</h4>` +
    itens.map(r => `<button class="item${r.id === selId ? ' sel' : ''}" data-id="${esc(r.id)}">
      <span class="t">${esc(r.titulo)}${selo(r)}</span>
      <span class="d">${esc(r.dataTexto)} · ${esc(r.secaoNome)}${r.autor ? ' · ' + esc(r.autor) : ''}</span></button>`).join('') + '</div>').join('')
    || '<p class="dica">Nenhum registro ainda. Comece pelo ＋ Novo registro.</p>';
  $$('#lista .item').forEach(b => b.addEventListener('click', () => abrir(b.dataset.id)));
}
function selo(r) {
  if (r.estado === 'revisao') return `<span class="selo rev">${r.publicada ? 'alteração p/ revisar' : 'p/ revisar'}</span>`;
  if (r.estado === 'rascunho') return `<span class="selo ${r.publicada ? 'alt' : 'ras'}">${r.publicada ? 'alteração' : 'rascunho'}</span>`;
  return '<span class="selo pub">no site</span>';
}
$('#busca').addEventListener('input', () => desenharLista(ATUAL?.id));

// ------------------------------------------------------------ editor
function fecharEditor() { $('#fEntrada').hidden = true; $('#editorVazio').hidden = false; }
async function abrir(id) {
  if (sujo && !confirm('Há mudanças não salvas neste registro. Trocar assim mesmo?')) return;
  try { const e = await trabalhar('Abrindo…', () => pedir('abrir', { id })); mostrar(e); desenharLista(id); }
  catch (e) { aviso(e.message, true); }
}
$('#btnNova').addEventListener('click', () => {
  if (sujo && !confirm('Há mudanças não salvas neste registro. Começar outro assim mesmo?')) return;
  mostrar({ id: '', titulo: '', data: '', dataAproximada: false, secao: 'acontecimentos', texto: '', fotos: [], fontes: '', aConfirmar: false, estado: 'novo' });
  desenharLista(null); $('#fEntrada').titulo.focus();
});
function mostrar(e) {
  ATUAL = e; sujo = false;
  const f = $('#fEntrada');
  f.titulo.value = e.titulo; f.data.value = e.data; f.dataAproximada.checked = e.dataAproximada; f.secao.value = e.secao || 'acontecimentos';
  f.texto.value = e.texto; f.fontes.value = e.fontes; f.aConfirmar.checked = e.aConfirmar;
  const info = LISTA.find(r => r.id === e.id);
  const pub = !!info?.publicada;
  const est = e.estado === 'novo' ? 'Novo registro (ainda não salvo)'
    : e.estado === 'publicada' ? 'No site' + (e.revisor ? ` · aprovado por ${e.revisor}` : '') + (e.publicada ? ` em ${e.publicada}` : '')
    : (e.estado === 'revisao' ? 'Aguardando revisão' : 'Rascunho') + (pub ? ' de uma alteração (a versão no site continua a antiga até aprovar)' : '');
  $('#situacao').textContent = est + (e.autor ? ` · escrito por ${e.autor}` : '') + (e.atualizada ? ` · salvo em ${e.atualizada}` : '');
  $('#obs').hidden = !e.observacao; $('#obs').textContent = e.observacao ? '↩ Recado do revisor: ' + e.observacao : '';
  desenharMidias();
  $('#editorVazio').hidden = true; f.hidden = false;
  botoes();
}
function botoes() {
  const e = ATUAL, rascunho = e.estado === 'rascunho' || e.estado === 'revisao';
  const pub = !!LISTA.find(r => r.id === e.id)?.publicada;
  $('#btnExcluir').hidden = !rascunho;
  $('#btnDespublicar').hidden = !(podePublicar() && pub);
  $('#btnDevolver').hidden = !(podePublicar() && e.estado === 'revisao');
  $('#btnPublicar').hidden = !podePublicar();
  $('#btnRevisao').hidden = e.estado === 'revisao' || podePublicar();
  $('#btnSalvar').textContent = e.estado === 'publicada' ? 'Salvar como alteração (rascunho)' : 'Salvar rascunho';
}
$('#fEntrada').addEventListener('input', () => sujo = true);

function coletar() {
  const f = $('#fEntrada');
  return Object.assign({}, ATUAL, {
    titulo: f.titulo.value, data: f.data.value.trim(), dataAproximada: f.dataAproximada.checked, secao: f.secao.value,
    texto: f.texto.value, fontes: f.fontes.value, aConfirmar: f.aConfirmar.checked,
    fotos: ATUAL.fotos.map((m, i) => Object.assign({}, m, {
      legenda: $(`#midias [data-i="${i}"] [name=legenda]`)?.value ?? m.legenda,
      credito: $(`#midias [data-i="${i}"] [name=credito]`)?.value ?? m.credito,
    })),
    estado: ATUAL.estado === 'novo' ? 'rascunho' : ATUAL.estado,
  });
}
async function salvar(revisao) {
  try {
    const e = await trabalhar(revisao ? 'Enviando para revisão…' : 'Salvando…', () => pedir('salvar', { entrada: coletar(), revisao }));
    await carregarLista(e.id);
    mostrar(e);
    aviso(revisao ? 'Enviado para revisão.' : 'Rascunho salvo.');
    return e;
  } catch (er) { aviso(er.message, true); return null; }
}
$('#btnSalvar').addEventListener('click', () => salvar(false));
$('#btnRevisao').addEventListener('click', () => salvar(true));
$('#btnPublicar').addEventListener('click', async () => {
  if (!confirm('Aprovar este registro e publicá-lo no site?')) return;
  const e = await salvar(true); if (!e) return;
  try {
    await trabalhar('Publicando…', () => pedir('publicar', { id: e.id }));
    await carregarLista(e.id); await abrir(e.id); aviso('Publicado! Em cerca de 1 minuto aparece no site.');
  } catch (er) { aviso(er.message, true); }
});
$('#btnDevolver').addEventListener('click', async () => {
  const obs = await pedirTexto('Devolver para ajustes', 'Escreva o recado para quem escreveu (o que precisa mudar). Não vai para o site.');
  if (obs == null) return;
  try { await trabalhar('Devolvendo…', () => pedir('devolver', { id: ATUAL.id, obs })); await carregarLista(); await abrir(ATUAL.id); aviso('Devolvido com o recado.'); }
  catch (er) { aviso(er.message, true); }
});
$('#btnDespublicar').addEventListener('click', async () => {
  if (!confirm('Tirar este registro do site? Ele volta a ser rascunho (nada é perdido).')) return;
  try { await trabalhar('Tirando do site…', () => pedir('despublicar', { id: ATUAL.id })); await carregarLista(); await abrir(ATUAL.id); aviso('Tirado do site.'); }
  catch (er) { aviso(er.message, true); }
});
$('#btnExcluir').addEventListener('click', async () => {
  const pub = !!LISTA.find(r => r.id === ATUAL.id)?.publicada;
  if (!confirm(pub ? 'Apagar esta alteração? A versão que está no site continua.' : 'Apagar este rascunho? (fica no histórico do repositório, mas some da lista)')) return;
  try {
    await trabalhar('Apagando…', () => pedir('excluir', { id: ATUAL.id }));
    sujo = false; await carregarLista();
    if (pub) await abrir(ATUAL.id); else { ATUAL = null; fecharEditor(); }
    aviso('Apagado.');
  } catch (er) { aviso(er.message, true); }
});

// ferramentas do texto
$$('.ferramentas [data-f]').forEach(b => b.addEventListener('click', async () => {
  const t = $('#fEntrada').texto, a = t.selectionStart, z = t.selectionEnd, sel = t.value.slice(a, z);
  let novo;
  switch (b.dataset.f) {
    case 'negrito': novo = `**${sel || 'texto'}**`; break;
    case 'italico': novo = `*${sel || 'texto'}*`; break;
    case 'subtitulo': novo = `\n\n## ${sel || 'Subtítulo'}\n\n`; break;
    case 'citacao': novo = '\n\n' + (sel || 'trecho do documento ou depoimento').split('\n').map(l => '> ' + l).join('\n') + '\n\n'; break;
    case 'link': {
      const url = await pedirTexto('Link', 'Endereço (começando com https://)'); if (!url) return;
      novo = `[${sel || 'texto do link'}](${url.trim()})`; break;
    }
  }
  t.setRangeText(novo, a, z, 'end'); t.focus(); sujo = true;
}));

// ------------------------------------------------------------ mídias
function urlMidia(m) {
  const pasta = ATUAL.id || '_nova';
  return `https://fotos.local/${encodeURIComponent(pasta)}/${encodeURIComponent(m.arquivo)}`;
}
function idYoutube(u) { const r = /(?:youtube\.com\/(?:watch\?(?:.*&)?v=|shorts\/|embed\/|live\/)|youtu\.be\/)([A-Za-z0-9_-]{11})/.exec(u || ''); return r ? r[1] : null; }
function desenharMidias() {
  const nomes = { foto: 'foto', gif: 'GIF', video: 'vídeo', youtube: 'YouTube' };
  $('#midias').innerHTML = ATUAL.fotos.map((m, i) => {
    let ver;
    if (m.tipo === 'youtube') ver = `<img src="https://i.ytimg.com/vi/${idYoutube(m.url)}/hqdefault.jpg" alt="">`;
    else if (m.tipo === 'video') ver = `<video src="${urlMidia(m)}" muted loop onmouseenter="this.play()" onmouseleave="this.pause()"></video>`;
    else ver = `<img src="${urlMidia(m)}" alt="">`;
    return `<div class="midia" data-i="${i}">
      <div class="ver">${ver}<span class="tipo">${nomes[m.tipo] || m.tipo}</span>${i === 0 ? '<span class="capa">capa</span>' : ''}</div>
      <div class="campos">
        <input name="legenda" placeholder="Legenda (o que/quem aparece, onde, quando)" value="${esc(m.legenda)}">
        <input name="credito" placeholder="Autor / acervo" value="${esc(m.credito)}">
        <div class="mbot"><button type="button" data-a="esq" ${i === 0 ? 'disabled' : ''}>◀</button><button type="button" data-a="dir" ${i === ATUAL.fotos.length - 1 ? 'disabled' : ''}>▶</button><button type="button" data-a="tirar">Tirar</button></div>
      </div></div>`;
  }).join('');
  $$('#midias .midia').forEach(d => {
    const i = +d.dataset.i;
    d.querySelectorAll('input').forEach(inp => inp.addEventListener('input', () => { ATUAL.fotos[i][inp.name] = inp.value; }));
    d.querySelectorAll('[data-a]').forEach(b => b.addEventListener('click', () => {
      const f = ATUAL.fotos;
      if (b.dataset.a === 'tirar') f.splice(i, 1);
      else { const j = b.dataset.a === 'esq' ? i - 1 : i + 1; [f[i], f[j]] = [f[j], f[i]]; }
      sujo = true; desenharMidias();
    }));
  });
}
$('#btnMidia').addEventListener('click', async () => {
  try {
    const r = await pedir('addMidia', { id: ATUAL.id || '' });
    if (r.midias?.length) { ATUAL.fotos.push(...r.midias.map(m => Object.assign({ legenda: '', credito: '', url: '' }, m))); sujo = true; desenharMidias(); }
    if (r.erros?.length) aviso(r.erros.join(' · '), true);
  } catch (e) { aviso(e.message, true); }
});
$('#btnYoutube').addEventListener('click', async () => {
  const url = await pedirTexto('Vídeo do YouTube', 'Cole o endereço do vídeo (youtube.com/watch?v=… ou youtu.be/…)'); if (!url) return;
  try { const m = await pedir('youtube', { url }); ATUAL.fotos.push(Object.assign({ legenda: '', credito: '' }, m)); sujo = true; desenharMidias(); }
  catch (e) { aviso(e.message, true); }
});

// ------------------------------------------------------------ prévia
async function previa(entrada) {
  try {
    const url = await trabalhar('Montando a prévia…', () => pedir('previa', entrada ? { entrada } : {}));
    $('#framePrevia').src = url + '?t=' + Date.now(); $('#dPrevia').showModal();
  } catch (e) { aviso(e.message, true); }
}
$('#btnPrevia').addEventListener('click', () => previa(coletar()));
$('#btnVerPrevia').addEventListener('click', () => previa(null));
$('#fecharPrevia').addEventListener('click', () => $('#dPrevia').close());
$('#btnPublicarTudo').addEventListener('click', async () => {
  if (!confirm('Gerar o site de novo e mandar? (só os registros aprovados entram)')) return;
  try { await trabalhar('Atualizando o site…', () => pedir('publicarSite')); aviso('Site atualizado.'); } catch (e) { aviso(e.message, true); }
  mostrarUltimaAtualizacao(true);
});

// ------------------------------------------------------------ (31/12/2026) 🕘 registro de atualizações do site
let HIST = [];
const quandoCurto = d => { const x = new Date(d); return `${String(x.getDate()).padStart(2, '0')}/${String(x.getMonth() + 1).padStart(2, '0')} às ${String(x.getHours()).padStart(2, '0')}h${String(x.getMinutes()).padStart(2, '0')}`; };
async function mostrarUltimaAtualizacao(forcar) {
  try {
    HIST = await pedir('atualizacoes', { forcar: !!forcar }) || [];
    const u = HIST[0], b = $('#btnHistorico');
    $('#ultimaAtualizacao').textContent = u ? quandoCurto(u.quando) : 'nenhuma ainda';
    b.classList.toggle('ruim', !!(u && !u.ok));
    b.title = u ? `Última atualização do site: ${quandoCurto(u.quando)} — ${u.oQue}${u.ok ? '' : ' (DEU ERRO: ' + u.erro + ')'}. Clique para ver o registro.` : 'Registro de atualizações do site';
  } catch { /* sem login ou sem a redação: fica como está */ }
}
function desenharHistorico() {
  const dia = $('#histDia').value, tipo = $('#histTipo').value;
  const l = HIST.filter(h => (!dia || String(h.quando).startsWith(dia))
    && (!tipo || (tipo === 'erro' ? !h.ok : tipo === 'auto' ? h.quem === 'automático' : h.quem !== 'automático')));
  $('#histLista').innerHTML = l.length ? l.map(h => `<div class="hist ${h.ok ? '' : 'ruim'}"><b>${esc(quandoCurto(h.quando))}</b> <span>${esc(h.oQue)}</span>
    <small class="dica">${esc(h.quem || '—')}${h.ok ? '' : ' · erro: ' + esc(h.erro)}</small></div>`).join('') : '<p class="dica">Nada neste filtro.</p>';
}
$('#btnHistorico').addEventListener('click', async () => { await mostrarUltimaAtualizacao(true); $('#histDia').value = ''; $('#histTipo').value = ''; desenharHistorico(); $('#dHistorico').showModal(); });
$('#histDia').addEventListener('change', desenharHistorico);
$('#histTipo').addEventListener('change', desenharHistorico);

// ------------------------------------------------------------ janelas: texto, senha, site, equipe
$$('dialog .fechar').forEach(b => b.addEventListener('click', () => b.closest('dialog').close()));
function pedirTexto(titulo, dica) {
  return new Promise(res => {
    const d = $('#dTexto'); $('#textoTitulo').textContent = titulo; $('#textoDica').textContent = dica; $('#textoValor').value = '';
    let ok = false;
    $('#textoOk').onclick = () => { ok = true; d.close(); };
    d.onclose = () => res(ok ? $('#textoValor').value : null);
    d.showModal(); $('#textoValor').focus();
  });
}
function abrirSenha(obrigatorio) {
  const d = $('#dSenha'); $('#fSenha').reset(); $('#senhaErro').textContent = '';
  $('#senhaAtual').hidden = obrigatorio; $('#senhaCancelar').hidden = obrigatorio;
  $('#senhaAviso').textContent = obrigatorio ? 'Primeiro acesso: escolha uma senha só sua.' : '';
  d.oncancel = ev => { if (obrigatorio) ev.preventDefault(); };
  d.showModal();
}
$('#btnSenha').addEventListener('click', () => abrirSenha(false));
$('#fSenha').addEventListener('submit', async ev => {
  ev.preventDefault(); const f = ev.target;
  if (f.nova.value !== f.nova2.value) { $('#senhaErro').textContent = 'as duas senhas novas não são iguais'; return; }
  try { await pedir('trocarSenha', { atual: f.atual.value, nova: f.nova.value }); $('#dSenha').close(); EST = await pedir('estado'); aviso('Senha trocada.'); }
  catch (e) { $('#senhaErro').textContent = e.message; }
});

const CAMPOS_SITE = ['titulo', 'paroquia', 'subtitulo', 'apresentacao', 'horarios', 'endereco', 'dominio', 'contato', 'tema', 'fonteTitulos', 'logo2Texto', 'congregacao', 'rodape', 'appIcone', 'appIconeAte', 'sobre', 'vitrineMidias'];
// (30/12/2026, fase 3) 📱 código da vitrine do Clara Mídias: o código puro ou um link do Drive com ele
function codigoVitrine(t) {
  t = (t || '').trim(); const m = t.match(/(?:[?&]id=|\/d\/)([A-Za-z0-9_-]{20,80})/);
  return m ? m[1] : /^[A-Za-z0-9_-]{20,80}$/.test(t) ? t : null;
}
const LOGOS = { 1: '', 2: '' };
let SITE_CARREGADO = null;
async function mostrarLogo(n) {
  const img = $('#logo' + n + 'Img'), vazio = $('#logo' + n + 'Vazio');
  const url = LOGOS[n] ? await pedir('urlLogo', { nome: LOGOS[n] }) : null;
  img.hidden = !url; vazio.hidden = !!url; if (url) img.src = url;
}
$$('#fSite .aba').forEach(b => b.addEventListener('click', () => {
  $$('#fSite .aba').forEach(x => x.classList.toggle('sel', x === b));
  $$('#fSite .painel-aba').forEach(p => p.hidden = p.dataset.aba !== b.dataset.aba);
}));
$('#corDoTema').addEventListener('change', () => { $('#corDestaque').disabled = $('#corDoTema').checked; });
$$('.trocarLogo').forEach(b => b.addEventListener('click', async () => {
  try { const n = await trabalhar('Enviando o logo…', () => pedir('escolherLogo')); if (n) { LOGOS[b.dataset.logo] = n; await mostrarLogo(b.dataset.logo); } }
  catch (e) { $('#siteErro').textContent = e.message; }
}));
$$('.tirarLogo').forEach(b => b.addEventListener('click', () => { LOGOS[b.dataset.logo] = ''; mostrarLogo(b.dataset.logo); }));
$('#btnSite').addEventListener('click', async () => {
  try {
    const s = await pedir('site'); const f = $('#fSite'); SITE_CARREGADO = s;
    if (!$('#selTema').options.length) $('#selTema').innerHTML = (await pedir('temas')).map(x => `<option value="${x.id}">${esc(x.nome)}</option>`).join('');
    for (const k of CAMPOS_SITE) f[k].value = s[k] || '';
    f.rodapeAtualizado.checked = s.rodapeAtualizado !== false;     // (31/12/2026) 🕘 ligado por padrão
    if (!f.tema.value) f.tema.value = 'livro';
    if (!f.fonteTitulos.value) f.fonteTitulos.value = 'classica';
    $('#corDoTema').checked = !s.corDestaque; $('#corDestaque').value = s.corDestaque || '#8b1e1e'; $('#corDestaque').disabled = !s.corDestaque;
    LOGOS[1] = s.logo || ''; LOGOS[2] = s.logo2 || ''; await mostrarLogo(1); await mostrarLogo(2);
    $$('#fSite .aba')[0].click();
    $('#siteErro').textContent = ''; $('#dSite').showModal();
  } catch (e) { aviso(e.message, true); }
});
$('#fSite').addEventListener('submit', async ev => {
  // parte do que foi carregado, para não perder o que o wizard guarda (áreas, blocos, PIX…)
  ev.preventDefault(); const f = ev.target; const site = Object.assign({}, SITE_CARREGADO || {});
  for (const k of CAMPOS_SITE) site[k] = f[k].value;
  site.rodapeAtualizado = f.rodapeAtualizado.checked;
  site.corDestaque = $('#corDoTema').checked ? '' : $('#corDestaque').value;
  site.logo = LOGOS[1]; site.logo2 = LOGOS[2];
  // (fase 3) a vitrine do Clara Mídias: confere o código e, se mudou, já lê as redes
  const vit = site.vitrineMidias.trim() === '' ? '' : codigoVitrine(site.vitrineMidias);
  if (vit === null) { $('#siteErro').textContent = 'O código da vitrine do Clara Mídias não está certo. Copie de novo no Clara Mídias (🔌 Conexões › 📱 Nas redes do site).'; return; }
  site.vitrineMidias = vit; const vitMudou = TIPO !== 'paroquia' && vit !== '' && vit !== ((SITE_CARREGADO || {}).vitrineMidias || '');
  try {
    await pedir('salvarSite', { site }); $('#dSite').close();
    if (!vitMudou) { aviso('Dados do site salvos. Use ⟳ Atualizar o site para mandar.'); return; }
    const info = await trabalhar('Lendo as redes da vitrine do Clara Mídias…', () => pedir('varrerAgora'));
    const r = info && info.redes || {};
    aviso(r.erro ? '📱 Nas redes: ' + r.erro : 'Dados do site salvos. 📱 Nas redes: ' + (r.resultado || 'lido') + '. Use ⟳ Atualizar o site para mandar.', !!r.erro);
  }
  catch (e) { $('#siteErro').textContent = e.message; }
});

const NOMES_PAPEL = { editor: 'Redator', designer: 'Designer', revisor: 'Revisor', admin: 'Administrador' };
async function desenharEquipe() {
  const l = await pedir('equipe');
  $('#tEquipe').innerHTML = l.map(p => `<tr class="${p.ativo ? '' : 'inativo'}"><td>${esc(p.nome)}</td><td>${esc(p.usuario)}</td><td>${NOMES_PAPEL[p.papel] || p.papel}${p.ativo ? '' : ' (desativado)'}${p.trocarSenha ? ' · senha provisória' : ''}</td><td><button type="button" data-u="${esc(p.usuario)}">Editar</button></td></tr>`).join('');
  $$('#tEquipe [data-u]').forEach(b => b.addEventListener('click', () => {
    const p = l.find(x => x.usuario === b.dataset.u); const f = $('#fPessoa');
    f.nome.value = p.nome; f.usuario.value = p.usuario; f.usuario.readOnly = true; f.papel.value = p.papel; f.ativo.checked = p.ativo; f.senha.value = '';
    f.senha.placeholder = 'deixe vazio para manter'; $('#pessoaTitulo').textContent = 'Editar ' + p.nome;
  }));
}
function limparPessoa() { const f = $('#fPessoa'); f.reset(); f.usuario.readOnly = false; f.senha.placeholder = ''; $('#pessoaTitulo').textContent = 'Nova pessoa'; }
$('#btnEquipe').addEventListener('click', async () => {
  $('#equipeErro').textContent = ''; limparPessoa(); $('#saidaConvite').hidden = true; $('#tokenConvite').value = '';
  $('#blocoConvite').hidden = EST.modoLocal; $('#blocoNuvem').hidden = EST.modoLocal;
  if (!EST.modoLocal) desenharNuvem().catch(e => $('#equipeErro').textContent = e.message);
  try { await desenharEquipe(); $('#dEquipe').showModal(); } catch (e) { aviso(e.message, true); }
});
$('#pessoaLimpar').addEventListener('click', limparPessoa);
$('#fPessoa').addEventListener('submit', async ev => {
  ev.preventDefault(); const f = ev.target; $('#equipeErro').textContent = '';
  try {
    await trabalhar('Salvando…', () => pedir('salvarPessoa', { usuario: f.usuario.value, nome: f.nome.value, papel: f.papel.value, senha: f.senha.value, ativo: f.ativo.checked }));
    limparPessoa(); await desenharEquipe(); aviso('Equipe atualizada.');
  } catch (e) { $('#equipeErro').textContent = e.message; }
});
$('#btnGerarConvite').addEventListener('click', async () => {
  $('#equipeErro').textContent = '';
  try {
    const r = await trabalhar('Conferindo a chave…', () => pedir('convite', { token: $('#tokenConvite').value, mesmaChave: $('#mesmaChave').checked }));
    $('#tokenConvite').value = ''; $('#txtConvite').value = r.convite; $('#txtConvite').dataset.nome = r.nome || ''; $('#txtCodigo').textContent = r.codigo; $('#saidaConvite').hidden = false;
  } catch (e) { $('#equipeErro').textContent = e.message; }
});
// ------------------------------------------------------------ nuvem (Drive da paróquia)
async function desenharNuvem() {
  const n = await pedir('nuvem');
  $('#nuvemOnde').textContent = n.noDrive ? `— no Google Drive (${n.conta})` : `— hoje no GitHub (${n.github})`;
  $('#nuvemPassos').hidden = n.noDrive; $('#nuvemPronto').hidden = !n.noDrive;
  $('#nuvemEntrar').disabled = !n.temCliente; $('#nuvemMudar').disabled = !n.conectada;
  $('#nuvemConta').textContent = n.conectada ? '✔ conta Google ligada — pode mudar a redação' : n.temCliente ? '✔ JSON carregado — agora entre com a conta Google' : '';
}
$('#nuvemJson').addEventListener('click', async () => { $('#equipeErro').textContent = '';
  try { if (await pedir('nuvemCliente')) await desenharNuvem(); } catch (e) { $('#equipeErro').textContent = e.message; }
});
$('#nuvemEntrar').addEventListener('click', async () => { $('#equipeErro').textContent = '';
  try { const em = await trabalhar('Entre com a conta Google no navegador que abriu…', () => pedir('nuvemConectar')); await desenharNuvem(); $('#nuvemConta').textContent = '✔ ligado como ' + em + ' — pode mudar a redação'; }
  catch (e) { $('#equipeErro').textContent = e.message; }
});
$('#nuvemReligar').addEventListener('click', async () => { $('#equipeErro').textContent = '';
  try { const em = await trabalhar('Entre com a conta Google no navegador que abriu…', () => pedir('nuvemConectar')); aviso('Conta Google reconectada: ' + em); }
  catch (e) { $('#equipeErro').textContent = e.message; }
});
$('#nuvemMudar').addEventListener('click', async () => { $('#equipeErro').textContent = '';
  try {
    const em = await trabalhar('Copiando a redação para o Drive…', () => pedir('nuvemMudar'));
    if (em) { await desenharNuvem(); EST = await pedir('estado'); aviso('Pronto: a redação está no Google Drive (' + em + '). Gere arquivos do site novos para a equipe.'); }
  } catch (e) { $('#equipeErro').textContent = e.message; }
});
$('#mesmaChave').addEventListener('change', () => { $('#rotTokenConvite').hidden = $('#mesmaChave').checked; });
$('#salvarConvite').addEventListener('click', async () => {
  try { const c = await pedir('salvarConvite', { convite: $('#txtConvite').value, nome: $('#txtConvite').dataset.nome || 'site' }); if (c) aviso('Arquivo salvo: ' + c + ' — mande o código por outro caminho.'); }
  catch (e) { $('#equipeErro').textContent = e.message; }
});
$('#copiarConvite').addEventListener('click', () => pedir('copiar', { texto: $('#txtConvite').value }).then(() => aviso('Convite copiado.')));
$('#copiarCodigo').addEventListener('click', () => pedir('copiar', { texto: $('#txtCodigo').textContent }).then(() => aviso('Código copiado.')));

window.addEventListener('beforeunload', ev => { if (sujo) { ev.preventDefault(); ev.returnValue = ''; } });
// tela de abertura: fica pelo menos 5 s (era 2,5 s; pedido de 22/12) e sai quando a primeira sincronização termina
const splashDesde = Date.now();
const tirarSplash = () => setTimeout(() => { const s = $('#splash'); if (!s || s.classList.contains('saindo')) return; s.classList.add('saindo'); setTimeout(() => s.remove(), 400); }, Math.max(0, 5000 - (Date.now() - splashDesde)));
setTimeout(tirarSplash, 30000);   // garantia
comecar().catch(e => aviso(e.message, true)).finally(() => { if ($('#splashVersao') && EST) $('#splashVersao').textContent = 'Versão ' + EST.versao; tirarSplash(); setTimeout(procurarVersaoNova, 4000); });

// ------------------------------------------------------------ versão nova (GitHub)
let ATUALIZACAO = null;
async function procurarVersaoNova() {
  try {
    const a = await pedir('atualizacao');
    if (!a || !a.nova || !a.url) return;
    ATUALIZACAO = a;
    $('#faixaAtualizarTexto').textContent = `Saiu a Clara Press ${a.nova} (você está na ${a.atual}).`;
    $('#faixaAtualizar').hidden = false;
  } catch (e) { /* sem internet: tenta na próxima vez que abrir */ }
}
// (13/12/2026) Sobre: clique no ícone ou no nome (padrão da série)
function abrirSobre() { $('#sobreVersao').textContent = 'versão ' + (EST?.versao || ''); const d = $('#dlgSobre'); if (!d.open) d.showModal(); }
$('.marca-sobre').addEventListener('click', abrirSobre);
$('.marca-sobre').addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); abrirSobre(); } });
document.querySelectorAll('#dlgSobre [data-link]').forEach(b => b.addEventListener('click', () => pedir('link', { url: b.dataset.link }).catch(() => { })));
$('#dlgSobre').addEventListener('click', e => { if (e.target === e.currentTarget) e.currentTarget.close(); });   // clique fora fecha
// (13/12/2026) ⬆ Buscar atualização: procura na hora (além da procura sozinha ao abrir) e diz o resultado
$('#btnBuscarVersao').addEventListener('click', async () => {
  try {
    const a = await trabalhar('Procurando versão nova…', () => pedir('atualizacao'));
    if (a && a.nova && a.url) {
      ATUALIZACAO = a;
      $('#faixaAtualizarTexto').textContent = `Saiu a Clara Press ${a.nova} (você está na ${a.atual}).`;
      $('#faixaAtualizar').hidden = false;
    } else if (a && a.erro) aviso(a.erro, true);
    else if (a && a.ligada === false) aviso(`Esta cópia (${a.atual}) não é a instalada assinada: a atualização automática fica desligada.`);
    else aviso(`Você já está na versão mais nova (${a?.atual || EST.versao}).`);
  } catch (e) { aviso('Não deu para procurar agora (sem internet?): ' + e.message, true); }
});
$('#btnAtualizarDepois').addEventListener('click', () => { $('#faixaAtualizar').hidden = true; });
// (1.1.11) 🤖 IA: ler registros e escrever rascunhos (publicar fica com a pessoa)
function desenharIA(ligado) {
  $('#iaLigado').checked = !!ligado; $('#btnIA').classList.toggle('pri', !!ligado);
  $('#iaSituacao').textContent = ligado ? '🟢 Ligado: a IA já pode ler os registros e escrever rascunhos enquanto a Press estiver aberta.' : '⚪ Desligado: nenhuma IA consegue falar com a Press.';
}
pedir('iaEstado').then(r => desenharIA(r.ligado)).catch(() => { });
$('#btnIA').addEventListener('click', async () => { try { desenharIA((await pedir('iaEstado')).ligado); } catch { } $('#dIA').showModal(); });
$('#iaLigado').addEventListener('change', async e => {
  try { desenharIA((await pedir('iaLigar', { ligado: e.target.checked })).ligado); }
  catch (er) { aviso('Não deu para mudar o 🤖 IA: ' + er.message, true); desenharIA(!e.target.checked); }
});
$('#btnIAExtensao').addEventListener('click', async () => {
  try { const arq = await pedir('iaExtensao'); aviso('🧩 Extensão gerada: ' + arq); } catch (e) { aviso('Não deu para gerar a extensão: ' + e.message, true); }
});
$('#btnAtualizar').addEventListener('click', async () => {
  if (!ATUALIZACAO) return;
  try { await trabalhar('Baixando a versão nova…', () => pedir('atualizar', { url: ATUALIZACAO.url })); }
  catch (e) { aviso('Não deu para atualizar: ' + e.message, true); }
});
