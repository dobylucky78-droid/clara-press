// Clara Press — 🏠 Estúdio do site (24/12/2026): a lateral fixa, a página inicial, as páginas, o menu e a aparência, com a prévia ao vivo ao lado.
// F1: lugar e ordem dos blocos. F2: linhas com moldes de colunas, paleta, ajustes de cada bloco e clique na prévia.
// F3: 🎨 aparência (tokens, temas e CSS avançado), blocos novos (texto, banner, botão, vídeo, contagem) e "subir no celular".
// F4: 📄 páginas montadas com blocos, 🗓 layouts por época, o papel de designer e o 🕘 histórico para desfazer.
// Também: as colunas do programa (lateral, painel, lista do Livro Tombo) se alargam arrastando a borda.
// Usa os ajudantes de app.js ($, $$, pedir, trabalhar, esc, aviso, admin, designer, podePublicar). Nada vai para o ar sem ⟳ Atualizar o site.
'use strict';
const ES = {
  cat: null, site: null, vista: 'livro',
  normal: [], epocas: [], paginas: [], alvo: '', pag: null,   // o que está sendo montado: o layout normal, uma época ou uma página
  linhas: [], sel: null, rolagem: 0, menu: [], nomeInicio: '', ap: {}, sujo: false, timer: 0, pedido: 0,
};
// blocos que ficam apertados numa coluna estreita (a do lado, 330 px, ou uma de 3)
const ES_LARGOS = ['manchetes', 'tirinha', 'redes', 'eventos', 'campanhas', 'pastorais', 'livro', 'banner', 'video', 'blog', 'videos'];
const ES_ESTREITAS = { '1': [], '2-1': [1], '1-2': [0], '1-1': [], '1-1-1': [0, 1, 2] };
const ES_AP_VAZIA = { corApoio: '', corFundo: '', corTexto: '', fonteTexto: '', cantos: -1, sombra: '', largura: 0, css: '' };

// ------------------------------------------------------------ os dados (espelham Gerador.LinhasPortal / ArrumarLinhas)
function esNovos() { return ES.cat.blocosNovos || []; }
function esTipo(id) { const i = (id || '').indexOf('-'); return i > 0 && esNovos().some(n => n.id === id.slice(0, i)) ? id.slice(0, i) : id; }
function esNovo(id) { return esTipo(id) !== id; }
function esValido(id) { return esNovo(id) ? /^[a-z]+-[a-z0-9]{1,12}$/.test(id) : ES.cat.blocosPortal.some(c => c.id === id); }
function esRand() { return Math.random().toString(36).slice(2, 8).replace(/[^a-z0-9]/g, '') || 'x'; }
function esCopia(x) { return JSON.parse(JSON.stringify(x)); }
function esCfg(b) {
  return { id: b.id, titulo: b.titulo || '', qtd: +b.qtd || 0, variante: b.variante || '', aparelho: b.aparelho || '', de: b.de || '', ate: b.ate || '',
    celular: b.celular || '', texto: b.texto || '', link: b.link || '', imagem: b.imagem || '', data: b.data || '',
    manchete: !!b.manchete, dias: +b.dias || 0, livro: !!b.livro, registro: b.registro || '' };
}
function esHoje() { const d = new Date(); return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0'); }
function esDataBr(iso) { return /^\d{4}-\d\d-\d\d$/.test(iso || '') ? iso.slice(8) + '/' + iso.slice(5, 7) : ''; }
// (24/12/2026) 📰 o último dia da matéria nas Manchetes (o dia dela + dias − 1)
function esFimManchete(b) {
  if (!b.data) return '';
  const d = new Date(b.data + 'T12:00:00'); d.setDate(d.getDate() + Math.max(1, b.dias || 7) - 1);
  return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0');
}
function esNCol(molde) { return molde.split('-').length; }
function esArrumar(linhas) {
  const moldes = ES.cat.moldesPortal.map(m => m.id), vistos = new Set();
  return (linhas || []).filter(Boolean).map(l => {
    const molde = moldes.includes(l.molde) ? l.molde : '1', n = esNCol(molde), cols = (l.colunas || []).map(c => [...(c || [])]);
    while (cols.length > n) cols[n - 1].push(...cols.splice(n, 1)[0]);   // molde com menos colunas: o que sobra vai para a última
    while (cols.length < n) cols.push([]);
    return { molde, colunas: cols.map(c => c.filter(b => b && esValido(b.id) && !vistos.has(b.id) && vistos.add(b.id)).map(esCfg)) };
  });
}
// os lugares da fase 1, arrumados como no gerador (Gerador.LugaresPortal)
function esLugaresDe(s) {
  const cat = ES.cat.blocosPortal, zonas = ES.cat.zonasPortal.map(z => z.id), r = [], vistos = new Set();
  for (const b of (s.portalBlocos || []))
    if (b && cat.some(c => c.id === b.id) && zonas.includes(b.zona) && !vistos.has(b.id)) { vistos.add(b.id); r.push({ id: b.id, zona: b.zona, oculto: !!b.oculto }); }
  cat.forEach((c, i) => {
    if (vistos.has(c.id) || !c.zona) return;   // zona vazia = começa na paleta (tipos novos)
    const antes = cat.slice(0, i).map(x => x.id).filter(id => r.some(l => l.id === id && l.zona === c.zona)).pop();
    const pos = antes ? r.findIndex(l => l.id === antes) + 1 : r.findIndex(l => l.zona === c.zona);
    r.splice(pos < 0 ? r.length : pos, 0, { id: c.id, zona: c.zona, oculto: false }); vistos.add(c.id);
  });
  return r;
}
// sem linhas guardadas, vêm da fase 1 (faixa de cima → largura toda; principal + lado → 2/3 + 1/3)
function esLinhasDe(s) {
  if (s.portalLinhas && s.portalLinhas.length) return esArrumar(s.portalLinhas);
  const lug = esLugaresDe(s), da = z => lug.filter(l => l.zona === z && !l.oculto).map(l => esCfg({ id: l.id }));
  const r = [{ molde: '1', colunas: [da('topo')] }, { molde: '2-1', colunas: [da('principal'), da('lado')] }];
  if (da('baixo').length) r.push({ molde: '1', colunas: [da('baixo')] });
  return r;
}
function esLinhasPadrao() { return esLinhasDe({}); }
// o que está sendo montado agora (o mesmo array: mexer em ES.linhas muda o alvo)
function esAlvoLinhas() {
  if (ES.vista === 'paginas') { const p = ES.paginas.find(x => x.id === ES.pag); return p ? p.linhas : null; }
  const e = ES.alvo && ES.epocas.find(x => x.id === ES.alvo);
  return e ? e.linhas : ES.normal;
}
function esSincronizar() { ES.linhas = esAlvoLinhas() || []; }
function esTrocarLinhas(nova) {
  if (ES.vista === 'paginas') { const p = ES.paginas.find(x => x.id === ES.pag); if (p) p.linhas = nova; }
  else { const e = ES.alvo && ES.epocas.find(x => x.id === ES.alvo); if (e) e.linhas = nova; else ES.normal = nova; }
  ES.linhas = nova;
}
function esCaixa() { return ES.vista === 'paginas' ? $('#estZonasPag') : $('#estZonas'); }
function esAchar(id) {
  for (let li = 0; li < ES.linhas.length; li++)
    for (let ci = 0; ci < ES.linhas[li].colunas.length; ci++) {
      const bi = ES.linhas[li].colunas[ci].findIndex(b => b.id === id);
      if (bi >= 0) return { li, ci, bi, b: ES.linhas[li].colunas[ci][bi] };
    }
  return null;
}
function esEstreita(li, ci) { return (ES_ESTREITAS[ES.linhas[li].molde] || []).includes(ci); }
function esMenuDe(s) {
  const nomes = s.menuNomes || {};
  return (s.areas || []).map(id => ({ id, nome: nomes[id] || '', lugar: (s.menuFora || []).includes(id) ? 'fora' : (s.menuMais || []).includes(id) ? 'mais' : 'menu' }));
}
// dia/mês ↔ mm-dd (as épocas por data se repetem todo ano)
function esMd(dm) { const m = /^(\d{1,2})\/(\d{1,2})$/.exec((dm || '').trim()); return m ? String(m[2]).padStart(2, '0') + '-' + String(m[1]).padStart(2, '0') : ''; }
function esDm(md) { return /^\d\d-\d\d$/.test(md || '') ? md.slice(3) + '/' + md.slice(0, 2) : ''; }
function esEpocaHoje() {
  const d = new Date(), md = String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0'), t = ES.cat.tempoHoje;
  return ES.epocas.find(e => e.ligada && (e.tempo ? e.tempo === t : e.de && e.ate && (e.de <= e.ate ? md >= e.de && md <= e.ate : md >= e.de || md <= e.ate)));
}
function esSlug(t) { return (t || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 40); }

// o site com o que está nesta tela, por cima de "base" (o que está salvo agora: o wizard pode ter mudado outras coisas)
function esColetar(base) {
  const s = Object.assign({}, base);
  // igual ao de fábrica = nada guardado (o portal de fábrica continua valendo); as linhas substituem os lugares da fase 1
  s.portalLinhas = JSON.stringify(ES.normal) === JSON.stringify(esLinhasPadrao()) ? [] : ES.normal;
  s.portalBlocos = [];
  s.epocas = ES.epocas; s.paginas = ES.paginas;
  const ordem = ES.menu.map(m => m.id), areas = base.areas || [];
  s.areas = [...ordem.filter(id => areas.includes(id) || id.startsWith('pg-')), ...areas.filter(id => !ordem.includes(id) && !id.startsWith('pg-'))];
  s.menuNomes = {};
  for (const m of ES.menu) if (m.nome.trim()) s.menuNomes[m.id] = m.nome.trim();
  if (ES.nomeInicio.trim()) s.menuNomes.inicio = ES.nomeInicio.trim();
  s.menuMais = ES.menu.filter(m => m.lugar === 'mais').map(m => m.id);
  s.menuFora = ES.menu.filter(m => m.lugar === 'fora').map(m => m.id);
  s.tema = ES.ap.tema; s.corDestaque = ES.ap.corDestaque; s.fonteTitulos = ES.ap.fonteTitulos;
  s.aparencia = {}; for (const k of Object.keys(ES_AP_VAZIA)) s.aparencia[k] = ES.ap[k];
  return s;
}

// ------------------------------------------------------------ desenhar as linhas (página inicial, época ou página)
function esNomeBloco(id) { return ES.cat.blocosPortal.find(c => c.id === id) || esNovos().find(n => n.id === esTipo(id)) || { nome: id, desc: '' }; }
function esRotulo(b) {
  if (b.titulo) return b.titulo;
  const c = esNomeBloco(b.id);
  if (esNovo(b.id) && b.texto) return c.nome.split(' ')[0] + ' ' + (b.texto.length > 34 ? b.texto.slice(0, 32) + '…' : b.texto);
  return c.nome;
}
function esItemHtml(b, li, ci) {
  const c = esNomeBloco(b.id), apertado = esEstreita(li, ci) && ES_LARGOS.includes(esTipo(b.id));
  const mat = esTipo(b.id) === 'materia', fim = mat && b.manchete ? esFimManchete(b) : '';
  const marcas = (fim ? (fim < esHoje() ? '📰 saiu das manchetes ' : '📰 manchete até ' + esDataBr(fim) + ' ') : '') + (mat && (b.registro || b.livro) ? '📜 Livro Tombo ' : '')
    + (b.aparelho === 'pc' ? '🖥 só computador ' : b.aparelho === 'cel' ? '📱 só celular ' : '') + (b.celular === 'topo' ? '⤒ sobe no celular ' : '')
    + (b.de || b.ate ? '📅 com datas ' : '') + (!esNovo(b.id) && (b.titulo || b.qtd || b.variante) ? '⚙' : '');
  return `<li class="est-item${ES.sel === b.id ? ' sel' : ''}" data-id="${b.id}" title="${esc(c.desc)}"><span class="est-alca"></span>
    <span class="est-txt"><span class="est-nome">${esc(esRotulo(b))}</span>${marcas ? `<span class="est-marcas">${marcas.trim()}</span>` : ''}${apertado ? '<span class="est-largo">⚠ apertado aqui</span>' : ''}</span></li>`;
}
function esCampo(rotulo, html) { return `<label>${rotulo} ${html}</label>`; }
function esAjusteHtml() {
  const p = esAchar(ES.sel); if (!p) return '';
  const b = p.b, tipo = esTipo(b.id), c = esNomeBloco(b.id), o = (ES.cat.opcoesBloco || {})[tipo] || {};
  const apertado = esEstreita(p.li, p.ci) && ES_LARGOS.includes(tipo);
  const linkDica = '<span class="dica">um endereço https://…, um WhatsApp (https://wa.me/…), um e-mail (mailto:…) ou uma página do site (ex.: pastorais.html)</span>';
  const conteudo = {
    texto: esCampo('Texto', `<textarea data-a="texto" rows="5" maxlength="4000" placeholder="Parágrafos separados por uma linha em branco; **negrito**">${esc(b.texto)}</textarea>`),
    banner: `<div class="est-imagem"><img class="est-mini" alt="" ${b.imagem ? '' : 'hidden'}><button type="button" data-imagem>${b.imagem ? 'Trocar a imagem…' : 'Escolher a imagem…'}</button></div>`
      + esCampo('Legenda (opcional)', `<input data-a="texto" maxlength="200" value="${esc(b.texto)}">`) + esCampo('Link ao clicar (opcional)', `<input data-a="link" maxlength="500" value="${esc(b.link)}">${linkDica}`),
    botao: esCampo('Texto do botão', `<input data-a="texto" maxlength="60" value="${esc(b.texto)}" placeholder="Inscreva-se">`) + esCampo('Para onde vai', `<input data-a="link" maxlength="500" value="${esc(b.link)}">${linkDica}`),
    video: esCampo('Endereço do vídeo no YouTube', `<input data-a="link" maxlength="500" value="${esc(b.link)}" placeholder="https://www.youtube.com/watch?v=…">`) + esCampo('Legenda (opcional)', `<input data-a="texto" maxlength="200" value="${esc(b.texto)}">`),
    contagem: esCampo('A data', `<input type="date" data-a="data" value="${b.data}">`) + esCampo('Frase (opcional)', `<input data-a="texto" maxlength="200" value="${esc(b.texto)}" placeholder="para a Festa de São José">`),
    // (30/12/2026) 🧭 Projeto: 📦 programa/produto (com o GitHub, o botão baixa a última versão) e 🤝 parceiros
    produto: `<div class="est-imagem"><img class="est-mini" alt="" ${b.imagem ? '' : 'hidden'}><button type="button" data-imagem>${b.imagem ? 'Trocar o ícone…' : 'Escolher o ícone…'}</button></div>`
      + esCampo('Descrição', `<textarea data-a="texto" rows="4" maxlength="4000" placeholder="O que ele faz; **negrito**">${esc(b.texto)}</textarea>`)
      + esCampo('Link', `<input data-a="link" maxlength="500" value="${esc(b.link)}" placeholder="https://github.com/conta/programa"><span class="dica">Com o endereço de um repositório do GitHub, o botão vira "⬇ Baixar a última versão" e o site mostra o número da versão sozinho. Outro endereço vira um botão "Conhecer →".</span>`),
    parceiros: esCampo('Os nomes, um por linha', `<textarea data-a="texto" rows="6" maxlength="4000" placeholder="Nome | https://endereço">${esc(b.texto)}</textarea><span class="dica">Com " | " e um endereço depois do nome, ele vira link.</span>`),
    // (24/12/2026) 📰 matéria da paróquia: imagem de destaque, texto, página própria; manchete por alguns dias; Livro Tombo
    materia: `<div class="est-imagem"><img class="est-mini" alt="" ${b.imagem ? '' : 'hidden'}><button type="button" data-imagem>${b.imagem ? 'Trocar a imagem de destaque…' : 'Escolher a imagem de destaque…'}</button></div>`
      + esCampo('Dia da matéria', `<input type="date" data-a="data" value="${b.data}">`)
      + esCampo('Texto', `<textarea data-a="texto" rows="7" maxlength="4000" placeholder="Parágrafos separados por uma linha em branco; **negrito**">${esc(b.texto)}</textarea><span class="dica">O começo aparece no cartão; o texto todo, na página da matéria.</span>`)
      + esCampo('Link "Saiba mais" (opcional)', `<input data-a="link" maxlength="500" value="${esc(b.link)}">${linkDica}`)
      + `<div class="est-materia-op"><label class="est-check"><input type="checkbox" data-a="manchete"${b.manchete ? ' checked' : ''}> 📰 Pôr nas Manchetes</label>
        ${b.manchete ? `<label class="est-dias">por <input type="number" data-a="dias" min="1" max="60" value="${b.dias || 7}"> dias</label>
        <p class="dica">${b.data ? `Fica na frente das postagens das redes de ${esDataBr(b.data)} até ${esDataBr(esFimManchete(b))}; depois volta para o lugar dela na página. A Missa ao vivo continua na frente de tudo.` : 'Escolha o dia da matéria: a contagem dos dias começa nele.'}</p>` : ''}</div>`
      + `<div class="est-materia-op">${b.registro
        ? `<p class="dica">📜 Já está no Livro Tombo (registro <b>${esc(b.registro)}</b>). Mudanças feitas aqui não passam para lá: edite o registro no 📜 Livro Tombo.</p>`
        : `<label class="est-check"><input type="checkbox" data-a="livro"${b.livro ? ' checked' : ''}> 📜 Gravar também no Livro Tombo</label><p class="dica">Ao 💾 Salvar, vira um registro do Livro Tombo (com a imagem) e vai para a revisão, como os outros.</p>`}</div>`,
  }[tipo] || '';
  return `<div class="est-ajuste" data-id="${b.id}"><h4>${esc(c.nome)}</h4><p class="dica">${esc(c.desc)}</p>
    ${apertado ? '<p class="est-largo">⚠ Este bloco foi feito para coluna larga: numa coluna estreita ele fica apertado.</p>' : ''}
    ${o.titulo ? esCampo(tipo === 'materia' ? 'Título da matéria' : tipo === 'produto' ? 'Nome do programa / produto' : esNovo(b.id) ? 'Título (opcional)' : 'Título', `<input data-a="titulo" maxlength="${tipo === 'materia' ? 140 : 80}" value="${esc(b.titulo)}" placeholder="${esNovo(b.id) ? '' : esc(c.nome)}">`) : ''}
    ${conteudo}
    ${o.max ? esCampo(`Quantos ${esc(o.conta)}`, `<input type="number" data-a="qtd" min="1" max="${o.max}" value="${b.qtd || ''}" placeholder="${o.qtd} (de fábrica)">`) : ''}
    ${o.variantes && o.variantes.length ? esCampo('Jeito', `<select data-a="variante">${o.variantes.map(v => `<option value="${v.id}"${v.id === b.variante ? ' selected' : ''}>${esc(v.nome)}</option>`).join('')}</select>`) : ''}
    ${esCampo('Aparece', `<select data-a="aparelho"><option value="">no computador e no celular</option><option value="pc"${b.aparelho === 'pc' ? ' selected' : ''}>só no computador</option><option value="cel"${b.aparelho === 'cel' ? ' selected' : ''}>só no celular</option></select>`)}
    ${esCampo('No celular', `<select data-a="celular"><option value="">na ordem das linhas</option><option value="topo"${b.celular === 'topo' ? ' selected' : ''}>sobe para o alto da página</option></select>`)}
    <div class="est-datas"><label>Só a partir de <input type="date" data-a="de" value="${b.de}"></label><label>até <input type="date" data-a="ate" value="${b.ate}"></label></div>
    <p class="dica">Sem datas, o bloco fica sempre. Na prévia ele aparece mesmo fora das datas.</p>
    <div class="est-mover"><button type="button" data-mv="cima" title="Subir">↑</button><button type="button" data-mv="baixo" title="Descer">↓</button>
      <button type="button" data-mv="esq" title="Coluna da esquerda">←</button><button type="button" data-mv="dir" title="Coluna da direita">→</button>
      <button type="button" data-mv="fora">Tirar da página</button><button type="button" data-mv="limpar">Ajustes de fábrica</button><button type="button" data-mv="fechar">Fechar</button></div></div>`;
}
function esDesenharBlocos() {
  const z = esCaixa(); if (!z) return;
  if (ES.vista === 'paginas' && !ES.paginas.some(p => p.id === ES.pag)) { z.innerHTML = '<p class="dica">Nenhuma página ainda: clique em ＋ Nova página.</p>'; return; }
  const moldes = ES.cat.moldesPortal, selP = ES.sel ? esAchar(ES.sel) : null;
  if (ES.sel && !selP) ES.sel = null;
  const fora = ES.cat.blocosPortal.filter(c => !esAchar(c.id));
  z.innerHTML = ES.linhas.map((l, li) => `<div class="est-linha" data-l="${li}">
      <div class="est-linha-topo"><b>Linha ${li + 1}</b><select data-molde title="Colunas da linha">${moldes.map(m => `<option value="${m.id}"${m.id === l.molde ? ' selected' : ''}>${esc(m.nome)}</option>`).join('')}</select>
        <button type="button" data-lm="-1" title="Subir a linha">↑</button><button type="button" data-lm="1" title="Descer a linha">↓</button><button type="button" data-lx title="Tirar a linha (os blocos dela voltam para a paleta)">✕</button></div>
      <div class="est-cols m-${l.molde}">${l.colunas.map((c, ci) => `<ul class="est-lista est-col${esEstreita(li, ci) ? ' estreita' : ''}" data-l="${li}" data-c="${ci}">${c.map(b => esItemHtml(b, li, ci)).join('')}</ul>`).join('')}</div>
      ${selP && selP.li === li ? esAjusteHtml() : ''}</div>`).join('')
    + `<button type="button" class="est-nova" data-nova-linha>＋ Linha</button>
    <div class="est-paleta"><h4>✨ Blocos novos <small>quantos quiser: arraste ou ＋</small></h4><ul class="est-lista est-novos">${esNovos().map(n => `<li class="est-item" data-id="novo:${n.id}"><span class="est-alca"></span>
      <span class="est-txt"><span class="est-nome">${esc(n.nome)}</span><span class="dica">${esc(n.desc)}</span></span><button type="button" data-por title="Pôr na página (na última linha)">＋</button></li>`).join('')}</ul></div>
    <div class="est-paleta"><h4>🧩 Fora da página <small>arraste para uma coluna, ou ＋</small></h4><ul class="est-lista" data-paleta>${fora.map(c => `<li class="est-item" data-id="${c.id}"><span class="est-alca"></span>
      <span class="est-txt"><span class="est-nome">${esc(c.nome)}</span><span class="dica">${esc(c.desc)}</span></span><button type="button" data-por title="Pôr na página (na última linha)">＋</button></li>`).join('')}</ul></div>`;

  z.querySelectorAll('.est-linha').forEach(div => {
    const li = +div.dataset.l, l = ES.linhas[li];
    div.querySelector('[data-molde]').addEventListener('change', ev => {
      l.molde = ev.target.value; const n = esNCol(l.molde);
      while (l.colunas.length > n) l.colunas[n - 1].push(...l.colunas.splice(n, 1)[0]);
      while (l.colunas.length < n) l.colunas.push([]);
      esMudou(); esDesenharBlocos();
    });
    div.querySelectorAll('[data-lm]').forEach(b => b.addEventListener('click', () => {
      const j = li + +b.dataset.lm; if (j < 0 || j >= ES.linhas.length) return;
      [ES.linhas[li], ES.linhas[j]] = [ES.linhas[j], ES.linhas[li]]; esMudou(); esDesenharBlocos();
    }));
    div.querySelector('[data-lx]').addEventListener('click', () => { ES.linhas.splice(li, 1); esMudou(); esDesenharBlocos(); });
  });
  z.querySelectorAll('.est-col .est-item').forEach(li => {
    esArrastavel(li, li.dataset.id);
    li.addEventListener('click', () => { ES.sel = ES.sel === li.dataset.id ? null : li.dataset.id; esDesenharBlocos(); esMarcar(true); });
  });
  z.querySelectorAll('.est-col').forEach(ul => esAlvo(ul, antesDe => esSoltarBloco(+ul.dataset.l, +ul.dataset.c, antesDe)));
  z.querySelectorAll('.est-paleta .est-item').forEach(li => {
    esArrastavel(li, li.dataset.id);
    li.querySelector('[data-por]').addEventListener('click', () => {
      if (!ES.linhas.length) ES.linhas.push({ molde: '1', colunas: [[]] });
      const b = esBlocoDe(li.dataset.id); ES.linhas[ES.linhas.length - 1].colunas[0].push(b);
      ES.sel = b.id; esMudou(); esDesenharBlocos(); esMarcar(true);
    });
  });
  const paleta = z.querySelector('[data-paleta]');
  esAlvo(paleta, () => { const p = esAchar(ES_ARR); if (!p) return; ES.linhas[p.li].colunas[p.ci].splice(p.bi, 1); if (ES.sel === ES_ARR) ES.sel = null; esMudou(); esDesenharBlocos(); });
  z.querySelector('[data-nova-linha]').addEventListener('click', () => { ES.linhas.push({ molde: '1-1', colunas: [[], []] }); esMudou(); esDesenharBlocos(); });

  const aj = z.querySelector('.est-ajuste'); if (!aj) return;
  const b = esAchar(ES.sel).b;
  aj.querySelectorAll('[data-a]').forEach(c => c.addEventListener(c.tagName === 'SELECT' || c.type === 'date' || c.type === 'checkbox' || c.type === 'number' ? 'change' : 'input', () => {
    const a = c.dataset.a;
    b[a] = c.type === 'checkbox' ? c.checked : a === 'qtd' ? Math.max(0, parseInt(c.value, 10) || 0) : a === 'dias' ? Math.min(60, Math.max(1, parseInt(c.value, 10) || 7)) : c.value;
    if (a === 'manchete' && b.manchete && !b.dias) b.dias = 7;
    esMudou();
    if (a === 'titulo' || a === 'texto') { const n = z.querySelector(`.est-col .est-item[data-id="${b.id}"] .est-nome`); if (n) n.textContent = esRotulo(b); }
    else if (a !== 'qtd' && a !== 'link') esDesenharBlocos();
  }));
  aj.querySelectorAll('[data-mv]').forEach(btn => btn.addEventListener('click', () => esMexer(btn.dataset.mv)));
  const bi = aj.querySelector('[data-imagem]');
  if (bi) {
    const mini = aj.querySelector('.est-mini');
    if (b.imagem) pedir('urlLogo', { nome: b.imagem }).then(u => { if (u) { mini.src = u; mini.hidden = false; } }).catch(() => { });
    bi.addEventListener('click', async () => {
      try { const n = await pedir('escolherImagem'); if (n) { b.imagem = n; esMudou(); esDesenharBlocos(); } } catch (e) { $('#estErro').textContent = e.message; }
    });
  }
}
// um bloco que vem da paleta: os novos ganham um id próprio (podem entrar várias vezes)
function esBlocoDe(id) {
  if (id.startsWith('novo:')) {
    const tipo = id.slice(5), b = esCfg({ id: tipo + '-' + esRand() });
    if (tipo === 'texto') b.texto = 'Escreva aqui o seu texto.';
    if (tipo === 'botao') b.texto = 'Saiba mais';
    if (tipo === 'materia') Object.assign(b, { titulo: 'Título da matéria', texto: 'Escreva aqui o texto da matéria.', data: esHoje(), dias: 7 });
    if (tipo === 'produto') Object.assign(b, { titulo: 'Nome do programa', texto: 'O que ele faz, em uma ou duas frases.' });
    if (tipo === 'parceiros') b.texto = 'Parceiro 1\nParceiro 2';
    return b;
  }
  return esCfg({ id });
}
// os botões do ajuste: ↑ ↓ andam na coluna e passam para a linha vizinha na ponta; ← → trocam de coluna
function esMexer(mv) {
  const p = esAchar(ES.sel); if (!p) return;
  const col = ES.linhas[p.li].colunas[p.ci];
  if (mv === 'fechar') { ES.sel = null; esDesenharBlocos(); esMarcar(false); return; }
  if (mv === 'limpar') { const g = esCfg({ id: p.b.id }); for (const k of ['texto', 'link', 'imagem', 'data'].concat(esTipo(p.b.id) === 'materia' ? ['titulo', 'manchete', 'dias', 'livro', 'registro'] : esTipo(p.b.id) === 'produto' ? ['titulo'] : [])) g[k] = p.b[k]; Object.assign(p.b, g); }
  else if (mv === 'fora') { col.splice(p.bi, 1); ES.sel = null; }
  else if (mv === 'cima' || mv === 'baixo') {
    const d = mv === 'cima' ? -1 : 1, j = p.bi + d;
    if (j >= 0 && j < col.length) [col[p.bi], col[j]] = [col[j], col[p.bi]];
    else {
      const lj = p.li + d; if (lj < 0 || lj >= ES.linhas.length) return;
      col.splice(p.bi, 1);
      const destino = ES.linhas[lj].colunas[Math.min(p.ci, ES.linhas[lj].colunas.length - 1)];
      if (d < 0) destino.push(p.b); else destino.unshift(p.b);
    }
  } else {
    const cj = p.ci + (mv === 'esq' ? -1 : 1), cols = ES.linhas[p.li].colunas; if (cj < 0 || cj >= cols.length) return;
    col.splice(p.bi, 1); cols[cj].splice(Math.min(p.bi, cols[cj].length), 0, p.b);
  }
  esMudou(); esDesenharBlocos();
}
function esSoltarBloco(li, ci, antesDe) {
  const id = ES_ARR; if (!id || antesDe === id) return;
  const p = esAchar(id), b = p ? p.b : esBlocoDe(id);
  if (p) ES.linhas[p.li].colunas[p.ci].splice(p.bi, 1);
  const col = ES.linhas[li].colunas[ci], k = antesDe ? col.findIndex(x => x.id === antesDe) : -1;
  col.splice(k >= 0 ? k : col.length, 0, b);
  ES.sel = b.id; esMudou(); esDesenharBlocos();
}
// avisa a prévia qual bloco está escolhido (ela contorna o bloco e, se pedido, rola até ele)
function esMarcar(rolar) { try { $('#estFrame').contentWindow.postMessage({ estudio: 'marcar', id: ES.sel || '', rolar: !!rolar }, '*'); } catch { } }
window.addEventListener('message', ev => {
  const m = ev.data || {}, f = $('#estFrame'); if (!m.estudio || !f || ev.source !== f.contentWindow) return;
  if (m.estudio === 'rolou') ES.rolagem = m.y;
  else if (m.estudio === 'pronto') esMarcar(false);
  else if (m.estudio === 'bloco') {
    // clicar num bloco na prévia escolhe o bloco no painel
    if (ES.vista !== 'inicio' && ES.vista !== 'paginas') esVista('inicio');
    ES.sel = m.id; esDesenharBlocos(); esMarcar(false);
    const aj = esCaixa().querySelector('.est-ajuste'); if (aj) aj.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }
});

// ------------------------------------------------------------ 🗓 layouts por época (na 🏠 Página inicial)
function esDesenharAlvo() {
  const hoje = esEpocaHoje(), s = $('#estAlvo');
  s.innerHTML = `<option value="">Normal (o de sempre)${hoje ? '' : ' · valendo hoje'}</option>`
    + ES.epocas.map(e => `<option value="${e.id}">🗓 ${esc(e.nome || 'Época')}${e === hoje ? ' · valendo hoje' : e.ligada ? '' : ' (desligado)'}</option>`).join('')
    + '<option value="+">＋ Novo layout por época…</option>';
  s.value = ES.alvo || '';
  $('#estHoje').textContent = hoje ? `Hoje o site mostra: 🗓 ${hoje.nome}` : '';
  const e = ES.alvo && ES.epocas.find(x => x.id === ES.alvo);
  $('#estEpoca').hidden = !e; if (!e) return;
  $('#epTempo').innerHTML = '<option value="">pelas datas (todo ano)</option>' + (ES.cat.tempos || []).map(t => `<option value="${t.id}">${esc(t.nome)}</option>`).join('');
  $('#epNome').value = e.nome; $('#epTempo').value = e.tempo; $('#epDe').value = esDm(e.de); $('#epAte').value = esDm(e.ate); $('#epLigada').checked = e.ligada;
  $('#epDatas').hidden = !!e.tempo;
}
function esEpocaAtual() { return ES.epocas.find(x => x.id === ES.alvo); }
$('#estAlvo').addEventListener('change', ev => {
  let v = ev.target.value;
  if (v === '+') {
    const e = { id: 'ep-' + esRand(), nome: 'Natal', tempo: 'natal', de: '', ate: '', ligada: true, linhas: esCopia(ES.normal) };
    ES.epocas.push(e); v = e.id; esMudou(); aviso('Layout novo, começando como cópia do normal. Mude o que quiser para a época.');
  }
  ES.alvo = v; ES.sel = null; esSincronizar(); esDesenharAlvo(); esDesenharBlocos(); esPrevia();
});
$('#epNome').addEventListener('input', ev => { esEpocaAtual().nome = ev.target.value; esMudou(); esDesenharAlvo(); });
$('#epTempo').addEventListener('change', ev => { esEpocaAtual().tempo = ev.target.value; esMudou(); esDesenharAlvo(); });
['#epDe', '#epAte'].forEach(id => $(id).addEventListener('change', ev => {
  const v = esMd(ev.target.value); if (ev.target.value && !v) { aviso('Use dia/mês, por exemplo 20/12.'); return; }
  esEpocaAtual()[id === '#epDe' ? 'de' : 'ate'] = v; esMudou(); esDesenharAlvo();
}));
$('#epLigada').addEventListener('change', ev => { esEpocaAtual().ligada = ev.target.checked; esMudou(); esDesenharAlvo(); });
$('#epApagar').addEventListener('click', () => {
  ES.epocas = ES.epocas.filter(x => x.id !== ES.alvo); ES.alvo = ''; ES.sel = null; esSincronizar(); esMudou(); esDesenharAlvo(); esDesenharBlocos();
  aviso('Layout apagado (só vale depois de 💾 Salvar; "Desfazer mudanças" traz de volta).');
});

// ------------------------------------------------------------ 📄 páginas montadas com blocos
function esPaginaAtual() { return ES.paginas.find(p => p.id === ES.pag); }
function esDesenharPaginas() {
  const s = $('#estPagSel');
  s.innerHTML = ES.paginas.length ? ES.paginas.map(p => `<option value="${p.id}">${esc(p.titulo || p.id)}</option>`).join('') : '<option value="">(nenhuma)</option>';
  s.value = ES.pag || '';
  const p = esPaginaAtual(); $('#estPagCampos').hidden = !p; if (!p) return;
  $('#pgTitulo').value = p.titulo; $('#pgResumo').value = p.resumo; $('#pgId').value = p.id;
}
function esIdLivre(base, menos) { let id = base || 'pagina', n = 2; while (ES.paginas.some(p => p.id === id && p !== menos)) id = (base || 'pagina').slice(0, 36) + '-' + n++; return id; }
$('#estPagSel').addEventListener('change', ev => { ES.pag = ev.target.value; ES.sel = null; esSincronizar(); esDesenharPaginas(); esDesenharBlocos(); esPrevia(); });
$('#estPagNova').addEventListener('click', () => {
  const p = { id: esIdLivre('nova-pagina'), titulo: 'Nova página', resumo: '', linhas: [{ molde: '1', colunas: [[Object.assign(esCfg({ id: 'texto-' + esRand() }), { texto: 'Escreva aqui o texto da página.' })]] }] };
  ES.paginas.push(p); ES.menu.push({ id: 'pg-' + p.id, nome: '', lugar: 'menu' });
  ES.pag = p.id; ES.sel = null; esSincronizar(); esMudou(); esDesenharPaginas(); esDesenharBlocos(); esDesenharMenu();
  $('#pgTitulo').focus(); $('#pgTitulo').select();
});
$('#pgTitulo').addEventListener('input', ev => { esPaginaAtual().titulo = ev.target.value; esMudou(); const o = $(`#estPagSel option[value="${ES.pag}"]`); if (o) o.textContent = ev.target.value || ES.pag; });
$('#pgResumo').addEventListener('input', ev => { esPaginaAtual().resumo = ev.target.value; esMudou(); });
$('#pgId').addEventListener('change', ev => {
  const p = esPaginaAtual(), id = esIdLivre(esSlug(ev.target.value) || esSlug(p.titulo), p);
  const m = ES.menu.find(x => x.id === 'pg-' + p.id); if (m) m.id = 'pg-' + id;
  p.id = id; ES.pag = id; ev.target.value = id; esMudou(); esDesenharPaginas(); esDesenharMenu();
});
$('#pgApagar').addEventListener('click', () => {
  const p = esPaginaAtual(); if (!p) return;
  ES.paginas = ES.paginas.filter(x => x !== p); ES.menu = ES.menu.filter(m => m.id !== 'pg-' + p.id);
  ES.pag = ES.paginas[0]?.id || null; ES.sel = null; esSincronizar(); esMudou(); esDesenharPaginas(); esDesenharBlocos(); esDesenharMenu();
  aviso('Página apagada (só vale depois de 💾 Salvar; "Desfazer mudanças" traz de volta).');
});

// ------------------------------------------------------------ 🧭 menu
function esNomeFabrica(id) { const nomes = ES.cat.nomesMenu || {}; return nomes[id] || ES.paginas.find(p => 'pg-' + p.id === id)?.titulo || id; }
function esDesenharMenu() {
  const nomes = ES.cat.nomesMenu || {}, ul = $('#estMenu');
  $('#estNomeInicio').value = ES.nomeInicio; $('#estNomeInicio').placeholder = nomes.inicio || 'Início';
  ul.innerHTML = ES.menu.map(m => `<li class="est-item ${m.lugar}" data-id="${m.id}"><span class="est-alca" title="Arraste"></span>
    <span class="est-txt"><input value="${esc(m.nome)}" placeholder="${esc(esNomeFabrica(m.id))}" maxlength="30" title="Nome no menu (vazio = o de fábrica)">
      <span class="dica est-fabrica">${m.nome.trim() ? 'de fábrica: ' + esc(esNomeFabrica(m.id)) : m.id.startsWith('pg-') ? '📄 página do Estúdio' : ''}</span></span>
    <select title="Onde fica"><option value="menu">no menu</option><option value="mais">em Mais ▾</option><option value="fora">fora do menu</option></select>
    <button type="button" data-m="-1" title="Subir">↑</button><button type="button" data-m="1" title="Descer">↓</button></li>`).join('');
  ul.querySelectorAll('.est-item').forEach(li => {
    const m = ES.menu.find(x => x.id === li.dataset.id);
    esArrastavel(li, m.id);
    li.querySelector('select').value = m.lugar;
    li.querySelector('select').addEventListener('change', ev => { m.lugar = ev.target.value; esMudou(); esDesenharMenu(); });
    li.querySelector('input').addEventListener('input', ev => { m.nome = ev.target.value; li.querySelector('.est-fabrica').textContent = m.nome.trim() ? 'de fábrica: ' + esNomeFabrica(m.id) : ''; esMudou(); });
    li.querySelectorAll('[data-m]').forEach(b => b.addEventListener('click', () => {
      const i = ES.menu.indexOf(m), j = i + +b.dataset.m; if (j < 0 || j >= ES.menu.length) return;
      [ES.menu[i], ES.menu[j]] = [ES.menu[j], ES.menu[i]]; esMudou(); esDesenharMenu();
      const f = $(`#estMenu .est-item[data-id="${m.id}"] [data-m="${b.dataset.m}"]`); if (f) f.focus();
    }));
  });
  esAlvo(ul, antesDe => {
    const m = ES.menu.find(x => x.id === ES_ARR); if (!m || antesDe === m.id) return;
    ES.menu.splice(ES.menu.indexOf(m), 1);
    const alvo = antesDe ? ES.menu.findIndex(x => x.id === antesDe) : -1;
    ES.menu.splice(alvo >= 0 ? alvo : ES.menu.length, 0, m); esMudou(); esDesenharMenu();
  });
  const n = ES.menu.filter(m => m.lugar === 'menu').length;
  $('#estMenuDica').textContent = !ES.menu.length ? 'Nenhuma área ligada ainda: use 🪄 Montar o site.'
    : `${n + 1} itens direto no menu${ES.menu.some(m => m.lugar === 'mais') ? ' + o Mais ▾' : ''}. Área sem conteúdo não aparece no site. ${n > 7 ? 'Com muitos itens o menu quebra em duas linhas no computador: mande alguns para Mais ▾.' : ''}`;
}

// ------------------------------------------------------------ 🎨 aparência
function esDesenharAparencia() {
  const a = ES.ap, caixa = $('#estAparencia');
  const cor = (k, rotulo, dica) => `<div class="est-cor"><span>${rotulo}</span><input type="color" data-ap="${k}" value="${a[k] || '#888888'}"${a[k] ? '' : ' class="vazia"'}>
    <span class="dica">${a[k] ? esc(a[k]) : 'a do tema'}</span>${a[k] ? `<button type="button" data-limpar="${k}" title="Voltar à do tema">✕</button>` : ''}${dica ? `<span class="dica est-cor-dica">${dica}</span>` : ''}</div>`;
  const sel = (k, rotulo, ops) => esCampo(rotulo, `<select data-ap="${k}">${ops.map(([v, n]) => `<option value="${v}"${String(a[k]) === String(v) ? ' selected' : ''}>${n}</option>`).join('')}</select>`);
  caixa.innerHTML = sel('tema', 'Tema pronto', (ES.cat.temas || []).map(t => [t.id, esc(t.nome)]))
    + '<h4>Cores</h4>' + cor('corDestaque', 'Principal', 'títulos, links e faixas') + cor('corApoio', 'De apoio', 'os detalhes dourados') + cor('corFundo', 'Fundo') + cor('corTexto', 'Texto')
    + '<h4>Letras</h4>' + sel('fonteTitulos', 'Títulos', [['classica', 'clássica (com serifa)'], ['moderna', 'moderna (sem serifa)']])
    + sel('fonteTexto', 'Texto', [['', 'a do tema'], ['classica', 'clássica (com serifa)'], ['moderna', 'moderna (sem serifa)']])
    + '<h4>Forma</h4>' + sel('cantos', 'Cantos das caixas', [[-1, 'os do tema'], [0, 'retos'], [4, 'pouco arredondados'], [8, 'arredondados'], [14, 'bem arredondados'], [22, 'muito arredondados']])
    + sel('sombra', 'Sombras', [['', 'as do tema'], ['nenhuma', 'nenhuma (chapado)'], ['leve', 'leves'], ['forte', 'fortes']])
    + sel('largura', 'Largura do site no computador', [[0, 'a do tema'], [1080, 'estreito (1080 px)'], [1240, 'médio (1240 px)'], [1400, 'largo (1400 px)'], [1600, 'bem largo (1600 px)']])
    + `<h4>CSS avançado <small>para quem sabe CSS</small></h4><p class="est-largo">⚠ Entra por último e pode desfazer o resto, inclusive no celular: confira na prévia 📱 antes de salvar.</p>
      <textarea data-ap="css" rows="9" spellcheck="false" class="est-css" placeholder=".pt-faixa { letter-spacing: .2em; }">${esc(a.css)}</textarea>`;
  caixa.querySelectorAll('[data-ap]').forEach(c => c.addEventListener(c.tagName === 'TEXTAREA' ? 'input' : 'change', () => {
    const k = c.dataset.ap; a[k] = k === 'cantos' || k === 'largura' ? +c.value : c.value;
    esMudou(); if (c.type === 'color') esDesenharAparencia();
  }));
  caixa.querySelectorAll('[data-limpar]').forEach(b => b.addEventListener('click', () => { a[b.dataset.limpar] = ''; esMudou(); esDesenharAparencia(); }));
}

// ------------------------------------------------------------ arrastar (o mesmo para blocos e menu)
let ES_ARR = null;
function esArrastavel(li, id) {
  li.draggable = true;
  li.addEventListener('dragstart', ev => { ES_ARR = id; li.classList.add('arrastando'); ev.dataTransfer.effectAllowed = 'move'; ev.dataTransfer.setData('text/plain', id); });
  li.addEventListener('dragend', () => { li.classList.remove('arrastando'); ES_ARR = null; $$('.alvo').forEach(z => z.classList.remove('alvo')); });
  // os campos do menu continuam selecionáveis com o mouse
  li.querySelectorAll('input, select').forEach(c => { c.addEventListener('mousedown', () => li.draggable = false); c.addEventListener('blur', () => li.draggable = true); });
}
function esAlvo(ul, soltar) {
  const caixa = ul.closest('.est-zona, .est-paleta') || ul;
  ul.addEventListener('dragover', ev => { if (!ES_ARR) return; ev.preventDefault(); caixa.classList.add('alvo'); });
  ul.addEventListener('dragleave', ev => { if (!ul.contains(ev.relatedTarget)) caixa.classList.remove('alvo'); });
  ul.addEventListener('drop', ev => {
    ev.preventDefault(); caixa.classList.remove('alvo');
    const itens = [...ul.querySelectorAll(':scope > .est-item:not(.arrastando)')];
    const antes = itens.find(li => { const r = li.getBoundingClientRect(); return ev.clientY < r.top + r.height / 2; });
    soltar(antes ? antes.dataset.id : null);
  });
}

// ------------------------------------------------------------ prévia ao vivo (espera parar de mexer)
function esMudou() {
  ES.sujo = true; $('#estEstado').textContent = 'mudanças não salvas';
  clearTimeout(ES.timer); ES.timer = setTimeout(esPrevia, 500);
}
async function esPrevia() {
  if (!ES.site || ES.vista === 'livro') return;
  const n = ++ES.pedido; $('#estCarregando').hidden = false; $('#estErro').textContent = '';
  try {
    // na página inicial, a prévia é a do layout escolhido (o normal ou uma época); nas páginas, a página escolhida
    const extra = ES.vista === 'paginas' ? { pagina: ES.pag || '' } : ES.vista === 'inicio' ? { epoca: ES.alvo || '' } : {};
    const url = await pedir('previaSite', Object.assign({ site: esColetar(ES.site) }, extra));
    // ?y= devolve a prévia na mesma altura em que estava (a página guarda e manda a rolagem)
    if (n === ES.pedido) $('#estFrame').src = url + '?t=' + Date.now() + '&y=' + Math.round(ES.rolagem || 0);
  } catch (e) { $('#estErro').textContent = e.message; }
  finally { if (n === ES.pedido) $('#estCarregando').hidden = true; }
}

// ------------------------------------------------------------ carregar, salvar, vistas
function esCarregarDe(s) {
  ES.site = s;
  ES.normal = esLinhasDe(s);
  ES.epocas = (s.epocas || []).map(e => ({ id: e.id, nome: e.nome || '', tempo: e.tempo || '', de: e.de || '', ate: e.ate || '', ligada: e.ligada !== false, linhas: esArrumar(e.linhas) }));
  ES.paginas = (s.paginas || []).map(p => ({ id: p.id, titulo: p.titulo || '', resumo: p.resumo || '', linhas: esArrumar(p.linhas) }));
  if (!ES.epocas.some(e => e.id === ES.alvo)) ES.alvo = '';
  if (!ES.paginas.some(p => p.id === ES.pag)) ES.pag = ES.paginas[0]?.id || null;
  ES.sel = null; ES.menu = esMenuDe(s); ES.nomeInicio = (s.menuNomes || {}).inicio || '';
  ES.ap = Object.assign({ tema: s.tema || 'livro', corDestaque: s.corDestaque || '', fonteTitulos: s.fonteTitulos || 'classica' }, ES_AP_VAZIA, s.aparencia || {});
  esSincronizar();
  // (30/12/2026) 🧭 os tipos novos (Pessoal, Projeto) sempre montam a página com blocos
  const portal = (s.modelo === 'paroquia' && s.layout !== 'blocos') || (s.tipo && s.tipo !== 'paroquia');
  const av = $('#estAvisoModelo');
  av.hidden = portal;
  av.textContent = s.modelo !== 'paroquia' ? 'Este site está como "📜 Só o Livro Tombo". Para ter a página inicial em blocos e o menu de áreas, escolha "⛪ Site da paróquia" em 🪄 Montar o site.'
    : 'A página inicial está como "▤ Blocos, um embaixo do outro" (a ordem fica em 🪄 Montar o site). Esta tela arruma o "📰 Portal": escolha-o em 🪄 Montar o site → Página inicial.';
  $('#estZonas').hidden = !portal; $('#estAlvoCaixa').hidden = !portal;
  esDesenharAlvo(); esDesenharPaginas(); esDesenharBlocos(); esDesenharMenu(); esDesenharAparencia();
}
// (24/12/2026) 🗂 perfis: o Estúdio edita o perfil escolhido (o do site ou um guardado, fora do ar)
async function esLerSite() {
  const l = await pedir('perfis', { acao: 'lista' }); ES.perfis = l;
  const ativo = l.find(p => p.ativo);
  if (!ES.perfil || !l.some(p => p.id === ES.perfil)) ES.perfil = ativo.id;
  esDesenharPerfil();
  return ES.perfil === ativo.id ? pedir('site') : pedir('sitePerfil', { id: ES.perfil });
}
function esForaDoAr() { return (ES.perfis || []).some(p => p.id === ES.perfil && !p.ativo); }
function esDesenharPerfil() {
  const sel = $('#estPerfil'), l = ES.perfis || [];
  sel.innerHTML = l.map(p => `<option value="${esc(p.id)}">${p.ativo ? '🌐 ' : '🗂 '}${esc(p.nome)}${p.ativo ? ' (no site)' : ''}</option>`).join('');
  sel.value = ES.perfil;
  $('#estPerfilEstado').textContent = esForaDoAr() ? 'fora do ar: o que salvar aqui fica guardado neste perfil' : '';
  $('#estPerfilCaixa').classList.toggle('fora', esForaDoAr());
}
async function esCarregar() {
  const [cat, s] = await Promise.all([ES.cat ? Promise.resolve(ES.cat) : pedir('catalogo'), esLerSite()]);
  ES.cat = cat; esCarregarDe(s);
  ES.sujo = false; $('#estEstado').textContent = '';
  esPrevia();
}
async function esVista(v) {
  ES.vista = v;
  $$('#trilho [data-vista]').forEach(b => b.classList.toggle('sel', b.dataset.vista === v));
  $$('#telaPrincipal .vista').forEach(x => x.hidden = x.dataset.vista !== (v === 'livro' ? 'livro' : 'estudio'));
  if (v === 'livro') return;
  $$('.est-painel [data-painel]').forEach(p => p.hidden = p.dataset.painel !== v);
  $('#estPadrao').hidden = v === 'paginas';
  esEscala();
  try {
    if (!ES.site) await esCarregar();
    else { ES.sel = null; esSincronizar(); if (v === 'inicio' || v === 'paginas') esDesenharBlocos(); esPrevia(); }
  } catch (e) { $('#estErro').textContent = e.message; }
}
// chamado por app.js depois de entrar (e ao trocar de site): o administrador e o designer começam no site; os outros, no Livro Tombo
async function esDepoisDeEntrar() {
  ES.site = null; ES.sujo = false; ES.perfil = ''; ES.cat = null;   // (30/12/2026) o catálogo muda com o tipo do site
  let v = 'livro';
  if (designer()) try { const s = await pedir('site'); if (s.modelo === 'paroquia' || (s.tipo && s.tipo !== 'paroquia')) v = 'inicio'; } catch { }
  await esVista(v);
}

$$('#trilho [data-vista]').forEach(b => b.addEventListener('click', () => esVista(b.dataset.vista)));
// o site é desenhado na largura do aparelho e reduzido para caber na prévia (no computador, 1280 px)
const ES_LARGURA = { pc: 1280, tablet: 820, cel: 390 };
let ES_APARELHO = 'pc';
function esEscala() {
  const m = $('#estMoldura'), f = $('#estFrame'); if (!m || m.offsetParent === null) return;
  const alvo = ES_LARGURA[ES_APARELHO], folga = ES_APARELHO === 'pc' ? 0 : 40;
  const k = Math.min(1, (m.clientWidth - folga) / alvo), alto = m.clientHeight - (ES_APARELHO === 'pc' ? 0 : 28);
  f.style.width = alvo + 'px'; f.style.height = Math.round(alto / k) + 'px';
  f.style.transform = k < 1 ? `scale(${k})` : ''; f.style.marginBottom = k < 1 ? Math.round(alto - alto / k) + 'px' : '';
  f.style.marginRight = k < 1 ? Math.round(alvo * k - alvo) + 'px' : '';
}
window.addEventListener('resize', esEscala);
$$('.est-aparelhos [data-aparelho]').forEach(b => b.addEventListener('click', () => {
  $$('.est-aparelhos button').forEach(x => x.classList.toggle('sel', x === b));
  ES_APARELHO = b.dataset.aparelho;
  $('#estMoldura').className = 'est-moldura ' + (ES_APARELHO === 'pc' ? '' : ES_APARELHO);
  esEscala();
}));
$('#estRecarregar').addEventListener('click', esPrevia);
$('#estNomeInicio').addEventListener('input', ev => { ES.nomeInicio = ev.target.value; esMudou(); });
$('#estPadrao').addEventListener('click', () => {
  if (ES.vista === 'inicio') { esTrocarLinhas(esLinhasPadrao()); ES.sel = null; esDesenharBlocos(); }
  else if (ES.vista === 'aparencia') { Object.assign(ES.ap, ES_AP_VAZIA); esDesenharAparencia(); }
  else { ES.menu.forEach(m => { m.nome = ''; m.lugar = 'menu'; }); ES.nomeInicio = ''; esDesenharMenu(); }
  esMudou(); aviso(ES.vista === 'aparencia' ? 'Sem ajustes finos nem CSS avançado (o tema ficou). Clique em 💾 Salvar para guardar.' : 'Voltou ao de fábrica nesta tela. Clique em 💾 Salvar para guardar.');
});
$('#estDescartar').addEventListener('click', async () => {
  try { await esCarregar(); aviso('Mudanças desfeitas: voltou ao que está salvo.'); } catch (e) { $('#estErro').textContent = e.message; }
});
$('#estSalvar').addEventListener('click', async () => {
  try {
    const base = await esLerSite(), s = esColetar(base);
    const ep = ES.alvo && esEpocaAtual(), pg = esPaginaAtual();
    const resumo = { inicio: ep ? 'layout ' + ep.nome : 'página inicial', paginas: pg ? 'página ' + pg.titulo : 'páginas', menu: 'menu', aparencia: 'aparência' }[ES.vista] || 'layout';
    const r = await trabalhar('Salvando…', () => pedir('salvarEstudio', { site: s, resumo, perfil: ES.perfil }));
    // recarrega do que foi salvo: as matérias que foram para o Livro Tombo voltam com o número do registro (não grava duas vezes)
    const sel = ES.sel; esCarregarDe(await esLerSite()); ES.sel = sel; esDesenharBlocos(); ES.sujo = false; $('#estEstado').textContent = 'salvo ✓';
    const nl = r && r.noLivro ? ` ${r.noLivro === 1 ? 'A matéria foi' : r.noLivro + ' matérias foram'} para a revisão no 📜 Livro Tombo.` : '';
    if (esForaDoAr()) { aviso('Salvo no perfil guardado (o site no ar não mudou). Para pôr no site: Perfis… → ✔ Usar no site.'); return; }
    aviso((podePublicar() ? 'Salvo. Use ⟳ Atualizar o site para mandar para o ar.' : 'Salvo. Peça a um revisor ou ao administrador para ⟳ Atualizar o site.') + nl);
  } catch (e) { $('#estErro').textContent = e.message; }
});
// 🕘 histórico: o que estava salvo antes de cada vez que alguém salvou no Estúdio
$('#estHistorico').addEventListener('click', async () => {
  try {
    const l = await pedir('historicoEstudio'), d = $('#dHistEst');
    $('#histEstLista').innerHTML = l.length ? l.map((h, i) => `<div class="hist-item"><span><b>${esc(h.quando)}</b> · ${esc(h.quem)}<br><span class="dica">antes de salvar: ${esc(h.resumo)}</span></span>
      <button type="button" data-volta="${i}">Voltar a este</button></div>`).join('') : '<p class="dica">Ainda não há nada no histórico.</p>';
    $$('#histEstLista [data-volta]').forEach(b => b.addEventListener('click', () => {
      const a = l[+b.dataset.volta].antes, s = Object.assign({}, ES.site);
      for (const k of ['portalBlocos', 'portalLinhas', 'paginas', 'epocas', 'areas', 'menuNomes', 'menuMais', 'menuFora', 'aparencia', 'tema', 'corDestaque', 'fonteTitulos']) s[k] = a[k];
      esCarregarDe(s); ES.site = Object.assign({}, ES.site); esMudou(); d.close();
      aviso('O layout de ' + l[+b.dataset.volta].quando + ' está na tela. Confira na prévia e clique em 💾 Salvar para valer.');
    }));
    d.showModal();
  } catch (e) { $('#estErro').textContent = e.message; }
});
$('#estPerfil').addEventListener('change', async ev => {
  if (ES.sujo && !confirm('Há mudanças não salvas neste perfil. Trocar mesmo assim (elas se perdem)?')) { ev.target.value = ES.perfil; return; }
  ES.perfil = ev.target.value;
  try { await esCarregar(); } catch (e) { $('#estErro').textContent = e.message; }
});
function esDesenharPerfis() {
  const l = ES.perfis || [], adm = admin();
  $('#perfisLista').innerHTML = l.map(p => `<div class="hist-item"><span><b>${p.ativo ? '🌐 ' : '🗂 '}${esc(p.nome)}</b>${p.ativo ? ' <span class="dica">— é o que está no site</span>' : p.criado ? `<br><span class="dica">guardado em ${esc(p.criado)}</span>` : ''}</span>
    <span><button type="button" data-acao="editar" data-id="${esc(p.id)}">✏ Montar</button> <button type="button" data-acao="renomear" data-id="${esc(p.id)}">Renomear</button>
    ${p.ativo ? '' : `<button type="button" data-acao="ativar" data-id="${esc(p.id)}" class="pri" ${adm ? '' : 'disabled title="Só o administrador troca o perfil do site"'}>✔ Usar no site</button> <button type="button" data-acao="apagar" data-id="${esc(p.id)}" ${adm ? '' : 'disabled'}>Apagar</button>`}</span></div>`).join('');
  $$('#perfisLista [data-acao]').forEach(b => b.addEventListener('click', () => esAcaoPerfil(b.dataset.acao, b.dataset.id)));
}
async function esAcaoPerfil(acao, id) {
  const p = (ES.perfis || []).find(x => x.id === id); $('#perfisErro').textContent = '';
  try {
    if (acao === 'editar') { ES.perfil = id; $('#dPerfis').close(); await esCarregar(); return; }
    let nome = '';
    if (acao === 'renomear') { nome = prompt('Novo nome do perfil:', p.nome); if (!nome) return; }
    if (acao === 'apagar' && !confirm('Apagar o perfil "' + p.nome + '"? O site no ar não muda.')) return;
    if (acao === 'ativar' && !confirm('Pôr o perfil "' + p.nome + '" no site?\n\nO menu, a página inicial e a aparência dele passam a valer na próxima atualização do site (inclusive a automática). O perfil que está no site agora fica guardado, para voltar quando quiser.')) return;
    const r = await trabalhar('Guardando…', () => pedir('perfis', { acao, id, nome }));
    ES.perfis = r.lista; if (acao === 'ativar' || acao === 'apagar') ES.perfil = '';
    esDesenharPerfis(); await esCarregar();
    if (acao === 'ativar') aviso('Perfil em uso: ' + p.nome + '. ' + (podePublicar() ? 'Use ⟳ Atualizar o site para mandar para o ar.' : 'Peça a um revisor ou ao administrador para ⟳ Atualizar o site.'));
  } catch (e) { $('#perfisErro').textContent = e.message; }
}
$('#estPerfis').addEventListener('click', async () => {
  try { ES.perfis = await pedir('perfis', { acao: 'lista' }); esDesenharPerfis(); $('#perfisErro').textContent = ''; $('#dPerfis').showModal(); }
  catch (e) { $('#estErro').textContent = e.message; }
});
$('#perfilCriar').addEventListener('click', async () => {
  $('#perfisErro').textContent = '';
  try {
    const modelo = $('#perfilModelo').value;
    const r = await trabalhar('Criando o perfil…', () => pedir('perfis', { acao: 'criar', modelo, de: modelo ? '' : ES.perfil, nome: $('#perfilNome').value }));
    ES.perfis = r.lista; ES.perfil = r.novo; $('#perfilNome').value = '';
    $('#dPerfis').close(); await esCarregar();
    aviso('Perfil criado e aberto no Estúdio (fora do ar). Confira na prévia; os textos novos (A Paróquia, Serviço Social, história das comunidades) ficam em 🪄 Montar o site → Conteúdo.');
  } catch (e) { $('#perfisErro').textContent = e.message; }
});
// o wizard, os dados do site, as pastorais e as seções mudam o que a prévia mostra: ao fechar, a prévia se refaz
['#dWizard', '#dSite', '#dPastorais', '#dSecoes'].forEach(d => $(d)?.addEventListener('close', async () => {
  if (ES.vista === 'livro' || !ES.site) return;
  try {
    if (!ES.sujo) { await esCarregar(); return; }
    // com mudanças não salvas: fica com elas, mas pega as áreas que o wizard ligou ou desligou
    ES.site = await esLerSite(); const areas = ES.site.areas || [];
    ES.menu = ES.menu.filter(m => areas.includes(m.id) || m.id.startsWith('pg-'));
    for (const id of areas) if (!ES.menu.some(m => m.id === id)) ES.menu.push({ id, nome: '', lugar: 'menu' });
    esDesenharMenu(); esPrevia();
  } catch { }
}));

// ------------------------------------------------------------ colunas do programa com largura ajustável (arrastar a borda; dois cliques = de fábrica)
function esDivisor(el, chave, min, max) {
  if (!el) return;
  const d = document.createElement('div'), k = 'press.largura.' + chave;
  d.className = 'divisor'; d.tabIndex = 0; d.setAttribute('role', 'separator'); d.setAttribute('aria-orientation', 'vertical');
  d.title = 'Arraste para alargar ou estreitar (← → no teclado) · dois cliques: volta ao tamanho de fábrica';
  el.after(d);
  const por = w => { w = Math.round(Math.min(max, Math.max(min, w))); el.style.width = w + 'px'; el.style.flex = 'none'; return w; };
  const guardar = () => { try { localStorage.setItem(k, Math.round(el.getBoundingClientRect().width)); } catch { } };
  try { const s = +localStorage.getItem(k); if (s) por(s); } catch { }
  d.addEventListener('pointerdown', ev => {
    ev.preventDefault(); d.setPointerCapture(ev.pointerId);
    const x0 = ev.clientX, w0 = el.getBoundingClientRect().width;
    d.classList.add('ativo'); document.body.classList.add('redimensionando');
    const mover = e => { por(w0 + e.clientX - x0); esEscala(); };
    d.addEventListener('pointermove', mover);
    d.addEventListener('pointerup', () => { d.removeEventListener('pointermove', mover); d.classList.remove('ativo'); document.body.classList.remove('redimensionando'); guardar(); esEscala(); }, { once: true });
  });
  d.addEventListener('keydown', e => {
    if (e.key !== 'ArrowLeft' && e.key !== 'ArrowRight') return;
    e.preventDefault(); por(el.getBoundingClientRect().width + (e.key === 'ArrowRight' ? 20 : -20)); guardar(); esEscala();
  });
  d.addEventListener('dblclick', () => { el.style.width = ''; el.style.flex = ''; try { localStorage.removeItem(k); } catch { } esEscala(); });
}
esDivisor($('#trilho'), 'trilho', 130, 340);
esDivisor($('.est-painel'), 'painel', 300, 980);
esDivisor($('[data-vista="livro"] > .lateral'), 'lista', 220, 640);
