/* SGD • Catálogo: abas (guardadas na âncora da URL), filtro das listas e confirmação de exclusão. */
(() => {
  'use strict';
  const abas = [...document.querySelectorAll('.cat-tab')];
  const paineis = [...document.querySelectorAll('.cat-panel')];
  if (!abas.length || !paineis.length) return;

  const abrir = (id) => {
    const alvo = paineis.find(p => p.id === id) || paineis[0];
    paineis.forEach(p => { p.hidden = p !== alvo; });
    abas.forEach(a => a.setAttribute('aria-selected', a.dataset.alvo === alvo.id ? 'true' : 'false'));
  };

  abas.forEach(a => a.addEventListener('click', () => {
    history.replaceState(null, '', '#' + a.dataset.alvo);
    abrir(a.dataset.alvo);
  }));
  window.addEventListener('hashchange', () => abrir(location.hash.slice(1)));
  abrir(location.hash.slice(1));   // depois de salvar, o servidor volta para a aba em que a pessoa estava

  // Filtro por nome dentro de cada lista.
  document.querySelectorAll('[data-filtro]').forEach(campo => {
    campo.addEventListener('input', () => {
      const q = campo.value.trim().toLowerCase();
      campo.closest('.cat-panel').querySelectorAll('.cat-row:not(.cat-row--cab)').forEach(linha => {
        const nome = (linha.querySelector('input[name="nome"]')?.defaultValue || '').toLowerCase();
        linha.hidden = q !== '' && !nome.includes(q);
      });
    });
  });

  // Exclusão pede confirmação.
  document.addEventListener('click', (e) => {
    const botao = e.target.closest('button[data-confirmar]');
    if (botao && !confirm(botao.dataset.confirmar)) e.preventDefault();
  });
})();
