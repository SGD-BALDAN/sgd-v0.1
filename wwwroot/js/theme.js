/* SGD • Tema claro/escuro.
   O tema salvo é aplicado no <head> (antes da pintura). Aqui fica só o botão.
   Sem escolha salva, o sistema segue o modo do sistema operacional. */
(function () {
  'use strict';
  var KEY = 'sgd-theme';
  var root = document.documentElement;
  var mq = window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null;

  function atual() {
    var t = root.getAttribute('data-theme');
    if (t === 'light' || t === 'dark') return t;
    return mq && mq.matches ? 'dark' : 'light';
  }
  function aplicar(t) {
    root.setAttribute('data-theme', t);
    try { localStorage.setItem(KEY, t); } catch (e) { /* storage bloqueado: vale só nesta sessão */ }
    document.querySelectorAll('[data-theme-toggle]').forEach(function (b) {
      b.setAttribute('aria-pressed', t === 'dark' ? 'true' : 'false');
    });
  }

  document.addEventListener('click', function (e) {
    var b = e.target.closest('[data-theme-toggle]');
    if (!b) return;
    aplicar(atual() === 'dark' ? 'light' : 'dark');
  });
  document.querySelectorAll('[data-theme-toggle]').forEach(function (b) {
    b.setAttribute('aria-pressed', atual() === 'dark' ? 'true' : 'false');
  });
})();
