// Clara Press — 📚 Seções do Livro Tombo, editáveis por site (23/12/2026).
// Renomear, reordenar, esconder e criar; apagar só sem registros. O endereço (id) de cada seção nunca muda.
'use strict';
let SE = { lista: [], padrao: 'acontecimentos' };

function seDesenhar() {
  const l = SE.lista;
  $('#seLista').innerHTML = l.map((s, i) => `
    <div class="se-item${s.oculta ? ' oculta' : ''}" data-i="${i}">
      <div class="se-ordem"><button type="button" class="se-sobe" title="Subir"${i === 0 ? ' disabled' : ''}>↑</button><button type="button" class="se-desce" title="Descer"${i === l.length - 1 ? ' disabled' : ''}>↓</button></div>
      <div class="se-campos">
        <input class="se-nome" maxlength="60" value="${esc(s.nome)}" placeholder="Nome da seção" aria-label="Nome da seção">
        <input class="se-desc" maxlength="160" value="${esc(s.desc)}" placeholder="Descrição curta (aparece no cartão e no topo da página)" aria-label="Descrição">
        <span class="dica">${s.id ? 'secao/' + esc(s.id) + '.html · ' : 'seção nova · '}${s.registros === 1 ? '1 registro' : (s.registros || 0) + ' registros'}${s.id === SE.padrao ? ' · é a seção de quem não escolhe (não sai nem se esconde)' : ''}${s.oculta ? ' · <b>escondida</b>' : ''}</span>
      </div>
      <div class="se-acoes">
        <button type="button" class="se-ver" title="${s.oculta ? 'Mostrar no site' : 'Esconder do site'}"${s.id === SE.padrao ? ' disabled' : ''}>${s.oculta ? '🙈' : '👁'}</button>
        <button type="button" class="se-apagar perigo" title="${s.registros ? 'Tem registros: só dá para esconder' : 'Apagar a seção'}"${s.registros || s.id === SE.padrao ? ' disabled' : ''}>🗑</button>
      </div>
    </div>`).join('');
  $('#seNova').disabled = l.length >= 20;
}
function seLerCampos() {
  $$('#seLista .se-item').forEach(d => { const s = SE.lista[+d.dataset.i]; s.nome = d.querySelector('.se-nome').value; s.desc = d.querySelector('.se-desc').value; });
}
$('#seLista').addEventListener('click', ev => {
  const b = ev.target.closest('button'); if (!b) return;
  seLerCampos(); const i = +b.closest('.se-item').dataset.i, l = SE.lista;
  if (b.classList.contains('se-sobe') && i > 0) [l[i - 1], l[i]] = [l[i], l[i - 1]];
  else if (b.classList.contains('se-desce') && i < l.length - 1) [l[i + 1], l[i]] = [l[i], l[i + 1]];
  else if (b.classList.contains('se-ver')) l[i].oculta = !l[i].oculta;
  else if (b.classList.contains('se-apagar')) { if (!confirm(`Apagar a seção "${l[i].nome || 'nova'}"?`)) return; l.splice(i, 1); }
  else return;
  seDesenhar();
});
$('#btnSecoes').addEventListener('click', async () => {
  try {
    SE = await pedir('secoesEditar');
    $('#seInfo').textContent = SE.personalizadas ? 'Este site já tem as seções do seu jeito.' : 'Este site usa as seções de fábrica (a da congregação segue o campo "Congregação" em ⚙ Dados do site, até você mudar algo aqui).';
    $('#seErro').textContent = ''; seDesenhar(); $('#dSecoes').showModal();
  } catch (e) { aviso(e.message, true); }
});
$('#seNova').addEventListener('click', () => {
  seLerCampos(); SE.lista.push({ id: '', nome: '', desc: '', oculta: false, registros: 0 }); seDesenhar();
  const ns = $$('#seLista .se-nome'); ns[ns.length - 1].focus();
});
async function seGravar(dados, ok) {
  $('#seErro').textContent = '';
  try {
    await pedir('salvarSecoes', dados); $('#dSecoes').close(); await encherSecoes();
    aviso(ok + ' Use ⟳ Atualizar o site para mandar.');
    if (typeof carregarLista === 'function') await carregarLista();
  } catch (e) { $('#seErro').textContent = e.message; }
}
$('#seSalvar').addEventListener('click', () => {
  seLerCampos();
  seGravar({ secoes: SE.lista.map(s => ({ id: s.id, nome: s.nome, desc: s.desc, oculta: s.oculta })) }, 'Seções salvas.');
});
$('#sePadrao').addEventListener('click', () => {
  if (!confirm('Voltar às seções de fábrica? Os nomes, a ordem e as seções novas que você fez saem (só dá se nenhuma seção nova tiver registros).')) return;
  seGravar({ voltarPadrao: true }, 'As seções voltaram às de fábrica.');
});
