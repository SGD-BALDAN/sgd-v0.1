/* SGD • Lista de dispositivos: busca, filtros (painel "Filtros") e troca de laudo por linha.
   As linhas vêm prontas do servidor; cada <tr> traz em data-laudos o status e as datas do laudo
   mais recente ("geral") e do mais recente de cada tipo (Liberacao, Preventiva, Corretiva). */
(function () {
  'use strict';
    const rows = document.getElementById('rows');
    const cnt = document.getElementById('cnt');
    const vazio = document.getElementById('semResultado');

    // Evita erros caso a página não tenha a tabela de dispositivos.
    if (!rows) return;

    const linhas = Array.from(rows.querySelectorAll('tr[data-codigo]'));

  const cache = new WeakMap();
  function dados(tr) {
    let d = cache.get(tr);
    if (!d) {
      try { d = JSON.parse(tr.dataset.laudos); } catch (e) { d = {}; }
      cache.set(tr, d);
    }
    return d;
  }
  const laudoDe = (tr, chave) => dados(tr)[chave] || dados(tr).geral;
  const focoDe = (tr) => tr.dataset.foco || 'geral';

  // Mostra na linha o status e as datas do laudo escolhido ('geral' = mais recente de todos).
  function mostrar(tr, chave) {
    const l = laudoDe(tr, chave);
    tr.dataset.foco = chave === 'geral' ? '' : chave;
    tr.querySelector('.c-ini').textContent = l.iniTxt;
    tr.querySelector('.c-fim').textContent = l.fimTxt;

    const td = tr.querySelector('.c-st');
    const dot = document.createElement('span');
    dot.className = 'dot ' + l.dot;
    td.replaceChildren(dot, l.rot);
    const nota = (texto) => { const s = document.createElement('small'); s.textContent = texto; td.append(s); };
    if (l.cap) nota(l.cap);
    if (tr.dataset.pend === '1') nota('Cadastro aguardando aprovação');

    tr.querySelectorAll('a.lb').forEach((a) => a.classList.toggle('lb--on', a.dataset.tipo === chave));
  }

  const noPeriodo = (valor, de, ate) => {
    if (!de && !ate) return true;
    if (!valor) return false; // sem data não entra num filtro de datas
    return (!de || valor >= de) && (!ate || valor <= ate);
  };

  let laudoGlobal = '';
  function filtrar(e) {
    // "Laudo mostrado" do painel vale para todas as linhas (e zera o que foi clicado em cada uma).
    const escolhido = e.um.laudo || '';
    if (escolhido !== laudoGlobal) {
      laudoGlobal = escolhido;
      linhas.forEach((tr) => mostrar(tr, escolhido || 'geral'));
    }

    let n = 0;
    linhas.forEach((tr) => {
      const l = laudoDe(tr, focoDe(tr));
      const ok = (!e.q || tr.dataset.busca.includes(e.q)) &&
                 (!e.multi.status || e.multi.status.includes(l.st)) &&
                 (!e.multi.categoria || e.multi.categoria.includes(tr.dataset.categoria)) &&
                 noPeriodo(l.ini, e.um.ini_de, e.um.ini_ate) &&
                 noPeriodo(l.fim, e.um.fim_de, e.um.fim_ate);
      tr.hidden = !ok;
      if (ok) n += 1;
    });
    vazio.hidden = n > 0;
    cnt.textContent = 'Mostrando ' + n + ' de ' + linhas.length + ' dispositivos';
  }

  const filtros = window.SGDFiltros && window.SGDFiltros.iniciar(filtrar);
  if (filtros) filtrar(filtros.estado());

  const abrir = (tr) => { if (tr) location.href = tr.dataset.href; };

  rows.addEventListener('click', (e) => {
    const chip = e.target.closest('a.lb');
    if (chip) {
      // 1º clique: a linha passa a mostrar o status daquele laudo. 2º clique (já ativo): abre o laudo.
      if (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || chip.classList.contains('lb--on')) return;
      e.preventDefault();
      mostrar(chip.closest('tr'), chip.dataset.tipo);
      return;
    }
    abrir(e.target.closest('tr[data-codigo]'));
  });
  rows.addEventListener('keydown', (e) => {
    if (e.key === 'Enter' && !e.target.closest('a')) abrir(e.target.closest('tr[data-codigo]'));
  });
})();
