/* SGD • Lupa nas imagens de anexo (desenho técnico e fotos): abre um visualizador com zoom.
   Zoom: botões, roda do mouse, duplo clique e pinça; arraste para mover; Esc fecha. */
(() => {
  'use strict';

  const SELETOR = '#prev img, .sgd-corretiva-ocorrencia-visualizacao img';
  const ICONES = {
    lupa: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5M11 8v6M8 11h6"/></svg>',
    mais: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>',
    menos: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M5 12h14"/></svg>',
    fechar: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>'
  };

  // ---------------------------------------------------------------- moldura + botão da lupa
  const melhorar = (img) => {
    if (!(img instanceof HTMLImageElement) || img.closest('.zmwrap') || img.closest('.zm')) return;
    const moldura = document.createElement('span');
    moldura.className = 'zmwrap';
    img.replaceWith(moldura);
    moldura.appendChild(img);
    const botao = document.createElement('button');
    botao.type = 'button';
    botao.className = 'zmbtn';
    botao.title = 'Ampliar imagem';
    botao.setAttribute('aria-label', 'Ampliar imagem');
    botao.innerHTML = ICONES.lupa;
    moldura.appendChild(botao);
  };
  const varrer = (raiz = document) => raiz.querySelectorAll(SELETOR).forEach(melhorar);

  // Imagens que entram depois (prévia de arquivo escolhido) também ganham a lupa.
  const observador = new MutationObserver(() => varrer());
  const observar = () => {
    varrer();
    ['#prev', '#previewOcorrencia', '#previewTrabalho'].forEach(sel => {
      const alvo = document.querySelector(sel);
      if (alvo) observador.observe(alvo, { childList: true, subtree: true });
    });
  };

  // Clique na imagem ou na lupa abre o visualizador. preventDefault evita que o <label> do upload abra o seletor de arquivo.
  document.addEventListener('click', (e) => {
    if (e.target.closest?.('.zmtrocar')) return;
    const moldura = e.target.closest?.('.zmwrap');
    if (!moldura) return;
    const img = moldura.querySelector('img');
    if (!img) return;
    e.preventDefault();
    e.stopPropagation();
    abrir(img);
  }, true);

  // ---------------------------------------------------------------- visualizador
  let raiz, stage, imgV, rotuloPct, nomeEl;
  let natW = 0, natH = 0, escala = 1, ajuste = 1, tx = 0, ty = 0, foco = null;
  const ponteiros = new Map();
  let arraste = null, pinca = null, moveu = false, alvoDown = null;

  const limitar = (v, a, b) => Math.min(b, Math.max(a, v));
  const aplicar = () => {
    imgV.style.transform = `translate(${tx}px, ${ty}px) scale(${escala})`;
    rotuloPct.textContent = Math.round(escala * 100) + '%';
  };
  // Mantém a imagem visível: se menor que a área, centraliza; se maior, não deixa sair toda.
  const prender = () => {
    const w = natW * escala, h = natH * escala, sw = stage.clientWidth, sh = stage.clientHeight;
    tx = w <= sw ? (sw - w) / 2 : limitar(tx, sw - w, 0);
    ty = h <= sh ? (sh - h) / 2 : limitar(ty, sh - h, 0);
  };
  const ajustar = () => {
    ajuste = Math.min(stage.clientWidth / natW, stage.clientHeight / natH) || 1;
    escala = ajuste; tx = ty = 0; prender(); aplicar();
  };
  const zoomEm = (cx, cy, nova) => {
    nova = limitar(nova, ajuste * 0.5, Math.max(ajuste * 12, 8));
    const r = nova / escala;
    tx = cx - (cx - tx) * r; ty = cy - (cy - ty) * r; escala = nova;
    prender(); aplicar();
  };
  const centro = () => [stage.clientWidth / 2, stage.clientHeight / 2];

  const construir = () => {
    raiz = document.createElement('div');
    raiz.className = 'zm'; raiz.hidden = true;
    raiz.setAttribute('role', 'dialog'); raiz.setAttribute('aria-modal', 'true'); raiz.setAttribute('aria-label', 'Visualizador de imagem');
    raiz.innerHTML =
      '<div class="zm__bar"><span class="zm__nome"></span><div class="zm__ctrl">' +
      `<button type="button" data-a="menos" title="Diminuir" aria-label="Diminuir zoom">${ICONES.menos}</button>` +
      '<span class="zm__pct">100%</span>' +
      `<button type="button" data-a="mais" title="Aumentar" aria-label="Aumentar zoom">${ICONES.mais}</button>` +
      '<button type="button" data-a="ajustar" title="Ajustar à tela">Ajustar</button>' +
      '<button type="button" data-a="real" title="Tamanho real">100%</button>' +
      `<button type="button" data-a="fechar" title="Fechar (Esc)" aria-label="Fechar">${ICONES.fechar}</button>` +
      '</div></div><div class="zm__stage"><img class="zm__img" alt="" draggable="false"></div>' +
      '<div class="zm__dica">Roda do mouse ou pinça para ampliar • arraste para mover • duplo clique alterna o zoom • Esc fecha</div>';
    document.body.appendChild(raiz);
    stage = raiz.querySelector('.zm__stage'); imgV = raiz.querySelector('.zm__img');
    rotuloPct = raiz.querySelector('.zm__pct'); nomeEl = raiz.querySelector('.zm__nome');

    raiz.querySelector('.zm__bar').addEventListener('click', (e) => {
      const b = e.target.closest('button[data-a]'); if (!b) return;
      const [cx, cy] = centro();
      ({ menos: () => zoomEm(cx, cy, escala / 1.25), mais: () => zoomEm(cx, cy, escala * 1.25),
         ajustar, real: () => zoomEm(cx, cy, 1), fechar }[b.dataset.a])();
    });

    stage.addEventListener('wheel', (e) => {
      e.preventDefault();
      const r = stage.getBoundingClientRect();
      zoomEm(e.clientX - r.left, e.clientY - r.top, escala * (e.deltaY < 0 ? 1.15 : 1 / 1.15));
    }, { passive: false });

    stage.addEventListener('dblclick', (e) => {
      const r = stage.getBoundingClientRect();
      if (escala > ajuste * 1.05) ajustar(); else zoomEm(e.clientX - r.left, e.clientY - r.top, Math.max(1, ajuste * 2.5));
    });

    stage.addEventListener('pointerdown', (e) => {
      alvoDown = e.target;   // com o ponteiro capturado, o alvo do pointerup seria sempre o palco
      stage.setPointerCapture(e.pointerId);
      ponteiros.set(e.pointerId, { x: e.clientX, y: e.clientY });
      moveu = false;
      if (ponteiros.size === 1) { arraste = { x: e.clientX, y: e.clientY, tx, ty }; stage.classList.add('zm--arrastando'); }
      if (ponteiros.size === 2) {
        const [a, b] = [...ponteiros.values()];
        pinca = { d: Math.hypot(a.x - b.x, a.y - b.y), escala }; arraste = null;
      }
    });
    stage.addEventListener('pointermove', (e) => {
      if (!ponteiros.has(e.pointerId)) return;
      ponteiros.set(e.pointerId, { x: e.clientX, y: e.clientY });
      if (pinca && ponteiros.size >= 2) {
        const [a, b] = [...ponteiros.values()], r = stage.getBoundingClientRect();
        const d = Math.hypot(a.x - b.x, a.y - b.y);
        zoomEm((a.x + b.x) / 2 - r.left, (a.y + b.y) / 2 - r.top, pinca.escala * d / pinca.d);
        moveu = true;
      } else if (arraste) {
        const dx = e.clientX - arraste.x, dy = e.clientY - arraste.y;
        if (Math.abs(dx) + Math.abs(dy) > 3) moveu = true;
        tx = arraste.tx + dx; ty = arraste.ty + dy; prender(); aplicar();
      }
    });
    const soltar = (e) => {
      ponteiros.delete(e.pointerId);
      if (ponteiros.size < 2) pinca = null;
      if (ponteiros.size === 0) { arraste = null; stage.classList.remove('zm--arrastando'); }
      else if (ponteiros.size === 1) { const [p] = ponteiros.values(); arraste = { x: p.x, y: p.y, tx, ty }; }
    };
    stage.addEventListener('pointerup', (e) => {
      const foiClique = !moveu && alvoDown === stage && ponteiros.size === 1;   // clique no fundo (fora da imagem) fecha
      soltar(e);
      if (foiClique) fechar();
    });
    stage.addEventListener('pointercancel', soltar);

    document.addEventListener('keydown', (e) => {
      if (raiz.hidden) return;
      const [cx, cy] = centro();
      if (e.key === 'Escape') { e.preventDefault(); fechar(); }
      else if (e.key === '+' || e.key === '=') zoomEm(cx, cy, escala * 1.25);
      else if (e.key === '-') zoomEm(cx, cy, escala / 1.25);
      else if (e.key === '0') ajustar();
    });
    window.addEventListener('resize', () => { if (!raiz.hidden) { const era = escala / ajuste; ajustar(); if (Math.abs(era - 1) > .01) { const [cx, cy] = centro(); zoomEm(cx, cy, ajuste * era); } } });
  };

  function abrir(origem) {
    if (!raiz) construir();
    foco = document.activeElement;
    nomeEl.textContent = origem.alt || origem.title || 'Imagem';
    raiz.hidden = false;
    document.body.classList.add('zm-aberto');
    imgV.onload = () => { natW = imgV.naturalWidth || 1; natH = imgV.naturalHeight || 1; imgV.style.width = natW + 'px'; imgV.style.height = natH + 'px'; ajustar(); };
    imgV.alt = origem.alt || '';
    imgV.src = origem.currentSrc || origem.src;
    if (imgV.complete && imgV.naturalWidth) imgV.onload();
    raiz.querySelector('[data-a="fechar"]').focus({ preventScroll: true });
  }

  function fechar() {
    if (!raiz || raiz.hidden) return;
    raiz.hidden = true;
    document.body.classList.remove('zm-aberto');
    ponteiros.clear(); arraste = pinca = null;
    imgV.removeAttribute('src');
    foco?.focus?.({ preventScroll: true });
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', observar);
  else observar();
})();
