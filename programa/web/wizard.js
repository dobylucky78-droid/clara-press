// Clara Press — wizard "Montar o site" (23/12/2026): modelo → áreas → conteúdo → página inicial → aparência e prévia.
// Usa os ajudantes de app.js ($, $$, pedir, trabalhar, esc, aviso). Só salva no fim; a prévia não salva nada.
'use strict';
const WZ = { passo: 1, site: null, cat: null, areas: [], blocos: [], qr: '', img: { padroeiro: '', jubileu: '' } };
const WZ_TEXTOS = ['paroquia', 'titulo', 'subtitulo', 'apresentacao', 'horarios', 'secretaria', 'sacramentos', 'dizimoTexto', 'pix', 'pixNome', 'endereco', 'contato', 'tema', 'fonteTitulos', 'nomePadroeiro', 'jubileuTitulo', 'jubileuSubtitulo', 'jubileuData', 'jubileuTexto', 'jubileuPalavras', 'historiaParoquia', 'textoCongregacao', 'nossosPadres', 'socialTexto', 'socialAtendimento'];
// (23/12, noite) imagens do padroeiro e do selo do jubileu (guardadas como os logos)
const WZ_IMG = { padroeiro: ['imagemPadroeiro', '#wzPadroeiroImg', '#wzPadroeiroVazio'], jubileu: ['jubileuLogo', '#wzJubileuImg', '#wzJubileuVazio'] };
async function wzMostrarImg(k) {
  const [, img, vazio] = WZ_IMG[k], n = WZ.img[k];
  const url = n ? await pedir('urlLogo', { nome: n }) : null;
  $(img).hidden = !url; $(vazio).hidden = !!url; if (url) $(img).src = url;
}

function wzLayout() { const r = $('#fWizard').querySelector('input[name=layout]:checked'); return r ? r.value : 'portal'; }
// (23/12, noite) 📰 portal: as opções dele no lugar da lista de blocos
function wzMostrarLayout() { const p = wzLayout() === 'portal'; $('#wzPortalOpcoes').hidden = !p; $('#wzBlocosCaixa').hidden = p; }
function wzModelo() { const r = $('#fWizard').querySelector('input[name=modelo]:checked'); return r ? r.value : 'paroquia'; }
// (30/12/2026) 🧭 tipo do site: nos tipos novos não há áreas de paróquia (fase 1: o site é o Diário/Histórico)
function wzTipo() { const r = $('#fWizard').querySelector('input[name=tipo]:checked'); return r ? r.value : 'paroquia'; }
function wzSoLivro() { return wzModelo() === 'livro' || wzTipo() !== 'paroquia'; }
function wzMostrarTipo() {
  const t = wzTipo(), par = t === 'paroquia';
  $('#wzModelosParoquia').hidden = !par; $('#wzTipoDica').hidden = par; $('#wzLiturgico').hidden = !par;
  $('#wzTipoLivro').textContent = t === 'projeto' ? 'Histórico' : 'Diário';
  $('#wzNomeRotulo').textContent = par ? 'Nome da paróquia' : t === 'pessoal' ? 'Seu nome (ou o nome do site)' : 'Nome do projeto';
}

// lista com marcar + subir/descer; itens: {id, nome, desc, pronto, fonte, ligado}
function wzDesenharLista(el, itens) {
  el.innerHTML = itens.map((x, i) => `<li class="${x.pronto ? '' : 'futuro'}" data-i="${i}">
    <label class="check"><input type="checkbox" ${x.ligado ? 'checked' : ''} ${x.pronto ? '' : 'disabled'}> <b>${esc(x.nome)}</b></label>
    <span class="dica">${esc(x.desc)}${x.pronto ? '' : ` — <i>chega numa próxima etapa${x.fonte ? ' (vem do programa ' + esc(x.fonte) + ')' : ''}</i>`}</span>
    <span class="wz-ordem">${x.pronto ? `<button type="button" data-m="-1" title="Subir" ${i === 0 ? 'disabled' : ''}>↑</button><button type="button" data-m="1" title="Descer" ${i >= itens.filter(y => y.pronto).length - 1 ? 'disabled' : ''}>↓</button>` : ''}</span>
  </li>`).join('');
  el.querySelectorAll('li').forEach(li => {
    const i = +li.dataset.i;
    li.querySelector('input').addEventListener('change', ev => { itens[i].ligado = ev.target.checked; if (el.id === 'wzAreas') wzMostrarConteudo(); });
    li.querySelectorAll('[data-m]').forEach(b => b.addEventListener('click', () => {
      const j = i + +b.dataset.m; if (j < 0 || j >= itens.length || !itens[j].pronto) return;
      [itens[i], itens[j]] = [itens[j], itens[i]]; wzDesenharLista(el, itens);
    }));
  });
}

// monta a lista: primeiro as escolhidas (na ordem salva), depois as outras prontas, por fim as que ainda não chegaram
function wzItens(catalogo, escolhidos, prontoKey) {
  const pronto = x => !!x[prontoKey];
  const lig = escolhidos.map(id => catalogo.find(c => c.id === id && pronto(c))).filter(Boolean);
  const resto = catalogo.filter(c => pronto(c) && !escolhidos.includes(c.id));
  return [...lig.map(c => ({ ...c, pronto: true, ligado: true })), ...resto.map(c => ({ ...c, pronto: true, ligado: false })),
    ...catalogo.filter(c => !pronto(c)).map(c => ({ ...c, pronto: false, ligado: false }))];
}

function wzMostrarConteudo() {
  const lig = new Set(WZ.areas.filter(a => a.ligado).map(a => a.id));
  // (24/12) o conteúdo vale para todos os perfis: as áreas ligadas nos perfis fora do ar também pedem o texto
  for (const p of WZ.site?.perfis || []) for (const a of p.estrutura?.areas || []) lig.add(a);
  if (lig.has('missas')) lig.add('horarios');
  $$('#fWizard [data-area]').forEach(d => {
    const a = d.dataset.area;
    // horários e endereço também aparecem no início, mesmo sem a área no menu
    d.hidden = !(a === 'inicio' || lig.has(a) || (a === 'horarios' && WZ.blocos.some(b => b.id === 'horarios' && b.ligado))
      || (a === 'contato' && WZ.blocos.some(b => b.id === 'visita' && b.ligado)) || (a === 'dizimo' && WZ.blocos.some(b => b.id === 'dizimo' && b.ligado)));
  });
}

async function wzMostrarQr() {
  const url = WZ.qr ? await pedir('urlLogo', { nome: WZ.qr }) : null;
  $('#wzQrImg').hidden = !url; $('#wzQrVazio').hidden = !!url; if (url) $('#wzQrImg').src = url;
}

function wzIr(p) {
  const livro = wzSoLivro();
  if (livro && p > 1 && p < 5) p = WZ.passo < p ? 5 : 1;   // "só o Livro Tombo" (e os tipos novos) pula áreas, conteúdo e início
  WZ.passo = p;
  $$('#fWizard .wz-passo').forEach(s => s.hidden = +s.dataset.p !== p);
  $$('#wzPassos li').forEach(li => { const n = +li.dataset.p; li.classList.toggle('atual', n === p); li.classList.toggle('feito', n < p); li.classList.toggle('pulado', livro && n > 1 && n < 5); });
  $('#wzVoltar').hidden = p === 1; $('#wzAvancar').hidden = p === 5; $('#wzSalvar').hidden = p !== 5;
  if (p === 3) wzMostrarConteudo();
  if (p === 4) wzMostrarLayout();
  $('#wzErro').textContent = '';
}

function wzColetar() {
  const f = $('#fWizard'), s = Object.assign({}, WZ.site);
  for (const k of WZ_TEXTOS) s[k] = f[k].value;
  s.modelo = wzModelo();
  s.tipo = wzTipo(); if (s.tipo !== 'paroquia') s.modelo = 'livro';
  if (s.modelo === 'livro' && s.titulo === 'Bem-vindo!' && WZ.site.titulo !== 'Bem-vindo!') s.titulo = WZ.site.titulo;   // a sugestão era só para o site da paróquia
  s.areas = WZ.areas.filter(a => a.ligado).map(a => a.id);
  s.inicio = WZ.blocos.filter(b => b.ligado).map(b => b.id);
  s.pixQr = WZ.qr;
  for (const k in WZ_IMG) s[WZ_IMG[k][0]] = WZ.img[k];
  s.publicarSozinho = f.publicarSozinho.checked;
  s.layout = wzLayout() === 'blocos' ? 'blocos' : 'portal';
  s.noticias = $$('#wzNoticias input[data-fonte]').filter(x => x.checked).map(x => x.dataset.fonte);
  s.livroDestaque = f.livroDestaque.checked;
  s.fundoLiturgico = f.fundoLiturgico.checked;
  s.corDestaque = $('#wzCorDoTema').checked ? '' : $('#wzCor').value;
  s.historiaComunidades = Object.assign({}, WZ.site.historiaComunidades || {});
  $$('#wzHistComunidades textarea[data-local]').forEach(t => { if (t.value.trim()) s.historiaComunidades[t.dataset.local] = t.value; else delete s.historiaComunidades[t.dataset.local]; });
  return s;
}

$('#btnWizard').addEventListener('click', async () => {
  try {
    const [s, cat] = await Promise.all([pedir('site'), WZ.cat ? Promise.resolve(WZ.cat) : pedir('catalogo')]);
    WZ.site = s; WZ.cat = cat;
    if (!$('#wzTema').options.length) $('#wzTema').innerHTML = (await pedir('temas')).map(x => `<option value="${x.id}">${esc(x.nome)}</option>`).join('');
    const f = $('#fWizard');
    for (const k of WZ_TEXTOS) f[k].value = s[k] || '';
    if (!f.tema.value) f.tema.value = 'livro';
    if (!f.fonteTitulos.value) f.fonteTitulos.value = 'classica';
    // quem nunca passou pelo wizard (modelo vazio) começa com o site da paróquia sugerido
    f.querySelector(`input[name=modelo][value=${s.modelo === 'livro' ? 'livro' : 'paroquia'}]`).checked = true;
    f.querySelector(`input[name=tipo][value=${['pessoal', 'projeto'].includes(s.tipo) ? s.tipo : 'paroquia'}]`).checked = true;
    wzMostrarTipo();
    WZ.areas = wzItens(cat.areas, s.areas && s.areas.length ? s.areas : cat.areasPadrao, 'pronta');
    WZ.blocos = wzItens(cat.blocos, s.inicio && s.inicio.length ? s.inicio : cat.blocosPadrao, 'pronto');
    wzSugerirChamada();
    wzDesenharLista($('#wzAreas'), WZ.areas); wzDesenharLista($('#wzBlocos'), WZ.blocos);
    WZ.qr = s.pixQr || ''; await wzMostrarQr();
    for (const k in WZ_IMG) { WZ.img[k] = s[WZ_IMG[k][0]] || ''; await wzMostrarImg(k); }
    f.publicarSozinho.checked = s.publicarSozinho !== false;
    f.querySelector(`input[name=layout][value=${s.layout === 'blocos' ? 'blocos' : 'portal'}]`).checked = true;
    const fontes = Array.isArray(s.noticias) ? s.noticias : (cat.noticiasPadrao || []);
    $('#wzNoticias').innerHTML = (cat.noticias || []).map(n => `<label class="check"><input type="checkbox" data-fonte="${esc(n.id)}" ${fontes.includes(n.id) ? 'checked' : ''}> ${esc(n.nome)}</label>`).join('');
    f.livroDestaque.checked = !!s.livroDestaque;
    f.fundoLiturgico.checked = s.fundoLiturgico !== false;
    wzMostrarVarredura(await pedir('varredura'));
    $('#wzCorDoTema').checked = !s.corDestaque; $('#wzCor').value = s.corDestaque || '#8b1e1e'; $('#wzCor').disabled = !s.corDestaque;
    wzHistComunidades(s);
    wzIr(1); $('#dWizard').showModal();
  } catch (e) { aviso(e.message, true); }
});
// (24/12) a história de cada comunidade (a lista vem da agenda do MiguelAngelus)
async function wzHistComunidades(s) {
  const el = $('#wzHistComunidades');
  try {
    const locais = await pedir('comunidadesLocais'), h = s.historiaComunidades || {};
    el.innerHTML = locais.length ? locais.map(l => `<label>${esc(l.nome)} <span class="dica">(${esc(l.tipo === 'Outro' ? 'Comunidade' : l.tipo)})</span><textarea rows="3" data-local="${esc(l.id)}">${esc(h[l.id] || '')}</textarea></label>`).join('')
      : '<p class="dica">A agenda do MiguelAngelus ainda não chegou (as comunidades vêm de lá).</p>';
  } catch (e) { el.innerHTML = `<p class="dica erro">${esc(e.message)}</p>`; }
}
// a chamada "Livro Tombo digital" não serve para o site da paróquia: sugere "Bem-vindo!" (e devolve a antiga se voltar)
function wzSugerirChamada() {
  const f = $('#fWizard'), antiga = WZ.site.titulo || '';
  // (30/12/2026) tipos novos: a chamada de paróquia vira o nome do livro do tipo
  if (wzTipo() !== 'paroquia') { if (['', 'Bem-vindo!', 'Livro Tombo digital', 'Diário', 'Histórico'].includes(f.titulo.value.trim())) f.titulo.value = wzTipo() === 'projeto' ? 'Histórico' : 'Diário'; return; }
  if (['Diário', 'Histórico'].includes(f.titulo.value.trim())) f.titulo.value = '';
  if (wzModelo() === 'paroquia' && (f.titulo.value.trim() === '' || f.titulo.value === 'Livro Tombo digital')) f.titulo.value = 'Bem-vindo!';
  else if (wzModelo() === 'livro' && f.titulo.value === 'Bem-vindo!' && antiga !== 'Bem-vindo!') f.titulo.value = antiga || 'Livro Tombo digital';
}
$('#fWizard').addEventListener('change', ev => { if (ev.target.name === 'tipo') { wzMostrarTipo(); wzSugerirChamada(); wzIr(WZ.passo); } if (ev.target.name === 'modelo') { wzSugerirChamada(); wzIr(WZ.passo); } if (ev.target.name === 'layout') wzMostrarLayout(); });
$('#wzCorDoTema').addEventListener('change', () => { $('#wzCor').disabled = $('#wzCorDoTema').checked; });
$('#wzAvancar').addEventListener('click', () => {
  if (WZ.passo === 1 && !$('#fWizard').paroquia.value.trim()) { $('#wzErro').textContent = wzTipo() === 'paroquia' ? 'Escreva o nome da paróquia.' : 'Escreva o nome do site.'; return; }
  wzIr(WZ.passo + 1);
});
$('#wzVoltar').addEventListener('click', () => wzIr(WZ.passo - 1));
$$('#wzPassos li').forEach(li => li.addEventListener('click', () => wzIr(+li.dataset.p)));
$('#wzQrTrocar').addEventListener('click', async () => {
  try { const n = await trabalhar('Enviando a imagem…', () => pedir('escolherLogo')); if (n) { WZ.qr = n; await wzMostrarQr(); } }
  catch (e) { $('#wzErro').textContent = e.message; }
});
$('#wzQrTirar').addEventListener('click', () => { WZ.qr = ''; wzMostrarQr(); });
$$('#fWizard [data-escolher]').forEach(b => b.addEventListener('click', async () => {
  try { const n = await trabalhar('Enviando a imagem…', () => pedir('escolherLogo')); if (n) { WZ.img[b.dataset.escolher] = n; await wzMostrarImg(b.dataset.escolher); } }
  catch (e) { $('#wzErro').textContent = e.message; }
}));
$$('#fWizard [data-tirar]').forEach(b => b.addEventListener('click', () => { WZ.img[b.dataset.tirar] = ''; wzMostrarImg(b.dataset.tirar); }));
$('#wzPrevia').addEventListener('click', async () => {
  try {
    const url = await trabalhar('Montando a prévia…', () => pedir('previaSite', { site: wzColetar() }));
    $('#framePrevia').src = url + '?t=' + Date.now(); $('#dPrevia').showModal();
  } catch (e) { $('#wzErro').textContent = e.message; }
});
$('#fWizard').addEventListener('submit', async ev => {
  ev.preventDefault();
  try {
    await trabalhar('Salvando…', () => pedir('salvarSite', { site: wzColetar() }));
    $('#dWizard').close(); if (typeof aplicarTipo === 'function') { await aplicarTipo(); await encherSecoes(); } aviso('Site montado e salvo. Use 👁 Ver o site para conferir e ⟳ Atualizar o site para mandar.');
  } catch (e) { $('#wzErro').textContent = e.message; }
});

// ---------------------------------------------------------------- varredura (redes do Clara Mídias)
function wzHora(d) { return d ? new Date(d).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' }) : ''; }
function wzMostrarVarredura(i) {
  if (!i) return;
  for (const [id, r, nada] of [['#wzRedesEstado', i.redes || {}, 'ainda não lida'], ['#wzAgendaEstado', i.agenda || {}, 'ainda não lida'], ['#wzAoVivoEstado', i.aovivo || {}, 'ainda não lida'], ['#wzInfantilEstado', i.infantil || {}, 'ainda não lida'], ['#wzTirinhasEstado', i.tirinhas || {}, 'ainda não lida'], ['#wzPastoraisEstado', i.pastorais || {}, 'ainda não lida'], ['#wzCampanhasEstado', i.campanhas || {}, 'ainda não lida'], ['#wzNoticiasEstado', i.noticias || {}, 'ainda não lida']]) {
    const el = $(id); if (!el) continue;
    el.textContent = r.erro ? '⚠ ' + r.erro : r.lida ? `${r.resultado || 'lida'} — ${wzHora(r.lida)}` : nada + ' (a primeira leitura é 1 minuto depois de entrar)';
    el.classList.toggle('erro', !!r.erro);
  }
}let WZ_PUBLICOU = null;
window.chrome?.webview?.addEventListener('message', ev => {
  const m = ev.data; if (!m || m.tipo !== 'varredura') return;
  wzMostrarVarredura(m.info);
  const p = m.info?.publicou;
  if (p && p !== WZ_PUBLICOU) { aviso('🔄 Chegou novidade dos outros programas: o site foi atualizado sozinho.'); WZ_PUBLICOU = p; }
});
$('#wzRedesLer').addEventListener('click', async () => {
  try { wzMostrarVarredura(await trabalhar('Lendo as redes, a agenda e o ao vivo…', () => pedir('varrerAgora'))); }
  catch (e) { $('#wzErro').textContent = e.message; }
});