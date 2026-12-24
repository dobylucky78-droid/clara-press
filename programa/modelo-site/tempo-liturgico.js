/* Cor litúrgica do dia nas laterais do site (Clara Press, MIT). O cálculo é o do MiguelAngelus (liturgia.js, o mesmo
   que pinta o telão no tema "por tempo litúrgico": tempo, solenidades, festas e santos do Brasil), feito no navegador de
   quem visita, no dia de hoje — o site é estático e a cor troca sozinha. O centro continua claro.
   Branco aparece em dourado (branco sobre o papel não se veria); rosa no Gaudete e no Laetare. */
(function () {
  if (typeof Liturgia === 'undefined') return;
  var NO_SITE = { verde: '#3d8b40', roxo: '#6a3d9a', branco: '#d4b45a', vermelho: '#b3261e', rosa: '#d77fa1' };
  var t; try { t = Liturgia.info(new Date()); } catch (e) { return; }
  var hex = NO_SITE[t.cor] || t.corHex, raiz = document.documentElement;
  raiz.style.setProperty('--lit', hex); raiz.classList.add('lit'); raiz.setAttribute('data-cor-liturgica', t.cor);
  var m = document.querySelector('meta[name=theme-color]');
  if (!m) { m = document.createElement('meta'); m.name = 'theme-color'; document.head.appendChild(m); }
  m.content = hex;   // barra do navegador no celular na cor do dia
  document.addEventListener('DOMContentLoaded', function () {
    var e = document.querySelectorAll('.tempo-lit'), txt = t.titulo + (t.tituloTempo && t.tituloTempo !== t.titulo ? ' · ' + t.tituloTempo : '');
    for (var i = 0; i < e.length; i++) { e[i].textContent = txt; e[i].insertAdjacentHTML('afterbegin', '<span class="tempo-lit-cor" aria-hidden="true"></span>'); e[i].hidden = false; }
  });
})();
