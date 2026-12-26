/* Clara Press (MIT) — 📲 app do site (26/12/2026).
   No celular, oferece "instalar" o site: ícone na tela inicial e abre em tela cheia. Android: o próprio Chrome instala
   (botão Instalar); iPhone: mostra como fazer (Compartilhar → Adicionar à Tela de Início). Sem internet, o sw.js mostra
   a última versão vista. Não guarda nada de quem visita, só a escolha "agora não" neste aparelho. */
(function () {
  'use strict';
  var eu = document.currentScript, raiz = (eu && eu.dataset.raiz) || '', nome = (eu && eu.dataset.nome) || 'a paróquia';
  if ('serviceWorker' in navigator && location.protocol !== 'file:')
    window.addEventListener('load', function () { navigator.serviceWorker.register(raiz + 'sw.js').catch(function () {}); });

  var instalado = (window.matchMedia && matchMedia('(display-mode: standalone)').matches) || navigator.standalone === true;
  var ua = navigator.userAgent || '';
  var ios = /iPhone|iPad|iPod/i.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1);
  var android = /Android/i.test(ua);
  if (instalado || !(ios || android)) return;
  try { var ate = +localStorage.getItem('app-agora-nao') || 0; if (Date.now() < ate) return; } catch (e) { }

  var pedido = null, barra = null;
  window.addEventListener('beforeinstallprompt', function (e) { e.preventDefault(); pedido = e; mostrar(); });
  window.addEventListener('appinstalled', function () { fechar(); });
  // iPhone nunca avisa; Android sem o aviso (Samsung Internet, Firefox…) recebe as instruções do menu
  window.addEventListener('load', function () { setTimeout(function () { if (!pedido) mostrar(); }, ios ? 1500 : 4000); });

  function mostrar() {
    if (barra || !document.body) return;
    barra = document.createElement('div');
    barra.className = 'app-instalar';
    barra.setAttribute('role', 'region'); barra.setAttribute('aria-label', 'Instalar o app');
    barra.innerHTML = '<span class="app-instalar-txt">📲 Tenha <b></b> no celular, como um app</span>' +
      '<button type="button" class="app-instalar-sim">Instalar</button>' +
      '<button type="button" class="app-instalar-nao" aria-label="Agora não">×</button>';
    barra.querySelector('b').textContent = nome;
    barra.querySelector('.app-instalar-sim').onclick = instalar;
    barra.querySelector('.app-instalar-nao').onclick = function () {
      try { localStorage.setItem('app-agora-nao', String(Date.now() + 30 * 864e5)); } catch (e) { }
      fechar();
    };
    document.body.appendChild(barra);
    document.body.classList.add('com-app-instalar');
  }
  function fechar() { if (barra) { barra.remove(); barra = null; } document.body.classList.remove('com-app-instalar'); }

  function instalar() {
    if (pedido) {
      pedido.prompt();
      pedido.userChoice.then(function (r) { if (r && r.outcome === 'accepted') fechar(); pedido = null; });
      return;
    }
    var passos = ios
      ? '<li>Toque em <b>Compartilhar</b> <span class="app-ico">⬆︎</span> (embaixo, no Safari; no Chrome fica em cima).</li>' +
        '<li>Desça e toque em <b>Adicionar à Tela de Início</b>.</li><li>Toque em <b>Adicionar</b>.</li>'
      : '<li>Toque no menu do navegador <span class="app-ico">⋮</span> (no canto de cima ou de baixo).</li>' +
        '<li>Toque em <b>Instalar app</b> ou <b>Adicionar à tela inicial</b>.</li><li>Confirme.</li>';
    var caixa = document.createElement('div');
    caixa.className = 'app-instalar-ajuda';
    caixa.innerHTML = '<div class="app-instalar-caixa" role="dialog" aria-modal="true" aria-label="Como instalar">' +
      '<p class="app-instalar-tit">Instalar no celular</p><ol>' + passos + '</ol>' +
      '<p class="app-instalar-miudo">O ícone aparece na tela inicial e o site abre em tela cheia. Não precisa de loja nem de cadastro.</p>' +
      '<button type="button">Entendi</button></div>';
    caixa.onclick = function (e) { if (e.target === caixa || e.target.tagName === 'BUTTON') caixa.remove(); };
    document.body.appendChild(caixa);
  }
})();
