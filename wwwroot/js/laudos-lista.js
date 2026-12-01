/* SGD - Lista "Meus laudos": busca e filtros (painel "Filtros") nas linhas já renderizadas pelo servidor. */
(() => {
  'use strict';
  function iniciar() {
    const rows = document.getElementById('rows');
    if (!rows) return;
    const linhas = [...rows.querySelectorAll('tr[data-busca]')];
    const vazio = document.getElementById('vazio');
    const n = document.getElementById('n');

    function filtrar(e) {
      let visiveis = 0;
      linhas.forEach((tr) => {
        const d = tr.dataset;
        const ok = (!e.q || d.busca.includes(e.q)) &&
                   (!e.multi.status || e.multi.status.includes(d.status)) &&
                   (!e.multi.categoria || e.multi.categoria.includes(d.categoria)) &&
                   (!e.um.de || d.data >= e.um.de) &&
                   (!e.um.ate || d.data <= e.um.ate);
        tr.hidden = !ok;
        if (ok) visiveis++;
      });
      if (n) n.textContent = visiveis;
      if (vazio) vazio.hidden = visiveis > 0;
    }

    const filtros = window.SGDFiltros && window.SGDFiltros.iniciar(filtrar);
    if (filtros) filtrar(filtros.estado());
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', iniciar); else iniciar();
})();
