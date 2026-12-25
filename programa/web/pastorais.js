'use strict';
// (23/12/2026) ⛪ Páginas das pastorais: a lista vem da Secretaria (site/pastorais.json, lida de hora em hora);
// a Pascom escreve o texto público de cada uma. Usa pedir, trabalhar, aviso, esc e $ / $$ do app.js.
const PA = { dados: null, atual: null, logo: '' };

function paSituacao(p) {
  if (p.foraDoSite) return '🚫 fora do site';
  if (p.noSite) return p.eventos ? `✅ no site · ${p.eventos} evento(s) da Secretaria` : '✅ no site';
  return '… ainda sem texto (não aparece no site)';
}
function paLista() {
  const l = PA.dados?.lista || [];
  $('#paLista').innerHTML = l.length ? l.map(p => `<li><button type="button" data-pa="${esc(p.id)}" class="${PA.atual?.id === p.id ? 'sel' : ''}">
      <b>${esc((p.icone ? p.icone + ' ' : '') + p.nome)}</b>${p.proposta ? '<span class="pa-novo">📝 texto novo da coordenação</span>' : ''}<span class="dica">${esc(paSituacao(p))}${p.daSecretaria ? '' : ' · só no Press'}</span></button></li>`).join('')
    : '<li class="dica">A Secretaria ainda não mandou a lista das pastorais (ela manda sozinha de hora em hora, se a nuvem estiver ligada nela). Você pode criar uma aqui.</li>';
  const d = PA.dados || {};
  $('#paLida').textContent = d.erro ? '⚠ ' + d.erro : d.lida ? 'Secretaria lida ' + new Date(d.lida).toLocaleString('pt-BR') + (d.resultado ? ': ' + d.resultado : '') : '';
  if (d.agendaAberta === false) $('#paLida').textContent += ' · a agenda do portal está fechada: os eventos não vão para o site';
}
async function paMostrarLogo() {
  const url = PA.logo ? await pedir('urlLogo', { nome: PA.logo }) : null;
  $('#paLogoImg').hidden = !url; $('#paLogoVazio').hidden = !!url; if (url) $('#paLogoImg').src = url;
}
function paAbrir(p) {
  PA.atual = p; const f = $('#fPastoral'); f.hidden = false;
  for (const k of ['icone', 'nome', 'sobre', 'encontros', 'participar', 'contato']) f[k].value = p[k] || '';
  f.foraDoSite.checked = !!p.foraDoSite; f.social.checked = !!p.social;
  f.nome.readOnly = !!p.daSecretaria; $('#paDaSec').hidden = !p.daSecretaria;
  $('#paExcluir').hidden = !p.id || (p.daSecretaria && !p.sobre && !p.encontros && !p.participar);
  $('#paExcluir').textContent = p.daSecretaria ? 'Apagar o texto' : 'Apagar esta pastoral';
  $('#paSituacao').textContent = p.id ? paSituacao(p) : '';
  $('#paErro').textContent = ''; PA.logo = p.logo || ''; paMostrarLogo(); paLista();
  // (portal 0.7.0) o texto que a coordenação mandou pelo portal: a Pascom confere e usa com um clique (ou ignora)
  const x = p.proposta, cx = $('#paProposta');
  cx.hidden = !x;
  if (x) cx.innerHTML = `<b>📝 A coordenação mandou um texto pelo portal em ${esc(new Date(x.em).toLocaleString('pt-BR'))}</b>
    <p class="dica">Confira (sem nomes nem celular de pessoas) antes de usar. Ele só vai ao site depois de ✅ Usar e ⟳ Atualizar o site.</p>
    ${[['Quem somos', x.sobre], ['Encontros', x.encontros], ['Como participar', x.participar], ['Contato', x.contato || '(vazio: "procure a secretaria")']]
      .map(([t, v]) => v ? `<div class="pa-prop-campo"><i>${t}</i><div>${esc(v).replace(/\n/g, '<br>')}</div></div>` : '').join('')}
    <div class="botoes"><button type="button" id="paIgnorar">Ignorar</button><button type="button" id="paUsar" class="pri">✅ Usar no site</button></div>`;
}
async function paCarregar(manterId) {
  PA.dados = await pedir('pastorais');
  paLista();
  const p = manterId && PA.dados.lista.find(x => x.id === manterId);
  if (p) paAbrir(p); else { $('#fPastoral').hidden = true; PA.atual = null; }
}
$('#btnPastorais').addEventListener('click', async () => {
  try { await paCarregar(); $('#dPastorais').showModal(); } catch (e) { aviso(e.message, true); }
});
$('#paLista').addEventListener('click', e => {
  const b = e.target.closest('[data-pa]'); if (!b) return;
  const p = PA.dados.lista.find(x => x.id === b.dataset.pa); if (p) paAbrir(p);
});
$('#paNova').addEventListener('click', () => paAbrir({ id: '', nome: '', daSecretaria: false }));
$('#paLogoTrocar').addEventListener('click', async () => {
  try { const n = await trabalhar('Enviando a imagem…', () => pedir('escolherLogo')); if (n) { PA.logo = n; paMostrarLogo(); } }
  catch (e) { $('#paErro').textContent = e.message; }
});
$('#paLogoTirar').addEventListener('click', () => { PA.logo = ''; paMostrarLogo(); });
$('#fPastoral').addEventListener('submit', async ev => {
  ev.preventDefault(); const f = ev.target;
  const pastoral = { id: PA.atual?.id || '', logo: PA.logo, foraDoSite: f.foraDoSite.checked, social: f.social.checked };
  for (const k of ['icone', 'nome', 'sobre', 'encontros', 'participar', 'contato']) pastoral[k] = f[k].value.trim();
  try {
    const id = await trabalhar('Salvando…', () => pedir('salvarPastoral', { pastoral }));
    await paCarregar(id); aviso('Pastoral salva. Use ⟳ Atualizar o site para mandar.');
  } catch (e) { $('#paErro').textContent = e.message; }
});
$('#paExcluir').addEventListener('click', async () => {
  const p = PA.atual; if (!p?.id) return;
  if (!confirm(p.daSecretaria ? `Apagar o texto de "${p.nome}"? (a pastoral continua na lista da Secretaria)` : `Apagar a pastoral "${p.nome}" do Press?`)) return;
  try { await pedir('excluirPastoral', { id: p.id }); await paCarregar(); } catch (e) { $('#paErro').textContent = e.message; }
});
$('#paFechar').addEventListener('click', () => { $('#dPastorais').close(); paContar(); });
$('#paProposta').addEventListener('click', async e => {
  const usar = e.target.closest('#paUsar'), ign = e.target.closest('#paIgnorar'); if (!usar && !ign) return;
  const id = PA.atual?.id; if (!id) return;
  try {
    await trabalhar(usar ? 'Usando o texto da coordenação…' : 'Ignorando…', () => pedir(usar ? 'usarProposta' : 'ignorarProposta', { id }));
    await paCarregar(id); paContar();
    if (usar) aviso('Texto da coordenação aprovado. Use ⟳ Atualizar o site para mandar.');
  } catch (er) { $('#paErro').textContent = er.message; }
});
// o número de textos esperando no botão ⛪ Pastorais (só quando há alguém dentro)
async function paContar() {
  const b = $('#btnPastorais'); if (!b) return;
  try { const n = await pedir('propostasPendentes'); b.textContent = '⛪ Pastorais' + (n ? ` (${n} 📝)` : ''); b.title = n ? `${n} texto(s) novo(s) das coordenações esperando você conferir` : 'O texto público de cada pastoral (quem somos, encontros, como participar)'; }
  catch (_) { /* ninguém dentro ainda */ }
}
setTimeout(paContar, 15000); setInterval(paContar, 300000);