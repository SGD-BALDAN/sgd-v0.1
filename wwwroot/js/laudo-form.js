/* SGD - Formulário de laudo (liberação, preventiva e corretiva; criação e edição).
   Mantém o layout das telas e envia os dados ao servidor (nada de alertas de "fluxo do Marco 6"). */
(() => {
  'use strict';
  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const num = v => { const t = String(v ?? '').trim(); return Number(t.includes(',') ? t.replace(/\./g, '').replace(',', '.') : t); };
  const fmt = v => v.toLocaleString('pt-BR', { maximumFractionDigits: 4 });

  function iniciar() {
    const form = $('#f');
    if (!form) return;
    const leitura = form.dataset.leitura === 'true';
    const estrutura = form.dataset.estrutura === 'true';
    // ---- Evita envio por Enter (o botão padrão poderia ser Excluir/Assumir etc.)
    form.addEventListener('keydown', e => {
      if (e.key === 'Enter' && e.target.matches('input:not([type=submit])')) e.preventDefault();
    });

    // ---- Nome dos campos: lista sem "buracos" (Medidas[0], Medidas[1]...) antes de enviar
    const grupos = [['#medidas', 'tr', 'Medidas'], ['#check', 'tr', 'Checklist'], ['#acts', '.action', 'Acoes']];
    const reindexar = () => grupos.forEach(([sel, item, prefixo]) => {
      const c = $(sel); if (!c) return;
      $$(`:scope > ${item}`, c).forEach((linha, i) => $$('[data-f]', linha).forEach(el => { el.name = `${prefixo}[${i}].${el.dataset.f}`; }));
    });


      // ---- Linhas novas a partir dos <template> renderizados pelo servidor
      const adicionar = (container, tplId) => {
          const tpl = document.getElementById(tplId);
          if (!container || !tpl) return null;

          container.insertAdjacentHTML(
              'beforeend',
              tpl.innerHTML.replace(/__I__/g, container.children.length)
          );

          const linha = container.lastElementChild;
          const numero = $('[data-f=Numero]', linha);

          if (numero) {
              numero.value = container.children.length;
          }

          reindexar();
          return linha;
      };

      // ---- Medidas
      const medidas = $('#medidas');

      // Cria quatro linhas vazias somente se não houver medidas
      if (medidas && medidas.children.length === 0) {
          for (let i = 0; i < 4; i++) {
              adicionar(medidas, 'tplMedida');
          }
      }

      // Adiciona novas medidas
      $('#addM')?.addEventListener('click', () => {
          adicionar(medidas, 'tplMedida');
      });

      // ---- Checklist
      const checklist = $('#check');

      // Adiciona novos itens ao checklist
      $('#addC')?.addEventListener('click', () => {
          adicionar(checklist, 'tplChecklist');
      });

      // ---- Ações da corretiva
      $('#addA')?.addEventListener('click', () => {
          adicionar($('#acts'), 'tplAcao');
      });

      // ---- Remover linhas
      form.addEventListener('click', e => {
          const remover = e.target.closest('.remover-linha');

          if (remover) {
              (remover.closest('tr') || remover.closest('.action'))?.remove();
              reindexar();
          }
      });

      // ---- Cálculo automático das medidas
      const calcularLinha = tr => {
          const espec = $('.medida-especificacao', tr);
          const min = $('.medida-min', tr);
          const max = $('.medida-max', tr);
          const val = $('.medida-valor', tr);
          const out = $('.medida-resultado', tr);

          if (!espec || !min || !max || !val || !out) return;

          const texto = espec.value.trim().replace(/,/g, '.');

          const m = texto.match(
              /^(-?\d+(?:\.\d+)?)\s*(\+\/-|±|\+|-)\s*(\d+(?:\.\d+)?)$/
          );

          let lo = null;
          let hi = null;

          if (m) {
              const nominal = Number(m[1]);
              const tolerancia = Number(m[3]);
              const operador = m[2];

              if (operador === '±' || operador === '+/-') {
                  lo = nominal - tolerancia;
                  hi = nominal + tolerancia;
              } else if (operador === '+') {
                  lo = nominal;
                  hi = nominal + tolerancia;
              } else if (operador === '-') {
                  lo = nominal - tolerancia;
                  hi = nominal;
              }

              min.value = fmt(lo);
              max.value = fmt(hi);
          } else {
              min.value = '';
              max.value = '';
          }

          let resultado = '—';
          let classe = 'pendente';

          if (m && val.value.trim() !== '') {
              const valor = num(val.value);

              if (Number.isFinite(valor)) {
                  const aprovado =
                      valor >= lo - 1e-9 &&
                      valor <= hi + 1e-9;

                  resultado = aprovado ? 'Aprovado' : 'Reprovado';
                  classe = aprovado ? 'aprovado' : 'reprovado';
              }
          }

          out.textContent = resultado;
          out.classList.remove('pendente', 'aprovado', 'reprovado');
          out.classList.add(classe);
      };

      // Atualiza o cálculo quando a pessoa digitar
      medidas?.addEventListener('input', e => {
          const linha = e.target.closest('tr');

          if (
              linha &&
              e.target.matches('.medida-especificacao, .medida-valor')
          ) {
              calcularLinha(linha);
          }
      });

      // Calcula as medidas que já vieram do servidor
      $$('tr', medidas || document.createElement('tbody'))
          .forEach(calcularLinha);


    // Opção do Catálogo já desativada: o select não a tem, então ela é criada para o valor não se perder.
    const garantirOpcao = (el, valor) => {
      if (el.tagName !== 'SELECT' || !valor) return;
      if ([...el.options].some(o => o.value === valor)) return;
      el.add(new Option(valor, valor));
    };

    // ---- Número do dispositivo existente → pré-seleciona produto e categoria
      // ---- Número do dispositivo existente → pré-seleciona produto e categoria
      // ---- e carrega automaticamente estruturas marcadas para replicação.
      const cod = $('#cod');
      // Tela de laudo novo aberta já com o código (vindo de Dispositivos): o servidor já trouxe as linhas
      // replicadas, então não busca de novo para o mesmo código.
      let ultimoCodigoReplicado = (cod && cod.value.trim() && /\/novo(\?|$)/.test(form.getAttribute('action') || location.pathname))
          ? cod.value.trim().toUpperCase() : '';
      const norm = s => String(s ?? '').trim().toUpperCase().replace(/,/g, '.').replace(/\s+/g, ' ');
      const valor = (tr, campo) => norm(tr.querySelector(`[data-f="${campo}"]`)?.value);
      const chaveMedida = tr => [valor(tr, 'Descricao'), valor(tr, 'Especificacao'), valor(tr, 'Metodo')].join('|');
      const chaveCheck = tr => valor(tr, 'Descricao');
      let requisicaoReplicacao = 0;

      // Laudo novo aberto sem dispositivo: as linhas do checklist que vieram do servidor são a lista padrão.
      // Se o dispositivo digitado já tiver checklist em outro laudo, a lista padrão sai e ficam só os itens marcados.
      const ehNovo = /\/novo(\?|$)/.test(form.getAttribute('action') || location.pathname);
      let padraoGuardado = [];
      if (ehNovo && !(cod && cod.value.trim()))
          $$('#check > tr').forEach(tr => { tr.dataset.padrao = valor(tr, 'Descricao'); });
      const renumerarChecklist = () =>
          $$('#check > tr').forEach((tr, i) => { const n = $('[data-f=Numero]', tr); if (n) n.value = i + 1; });

      const atualizarDispositivo = () => {
          if (!cod) return;

          const codigoAtual = cod.value.trim().toUpperCase();

          const opt = $$('#dispositivos-existentes option')
              .find(o => o.value.trim().toUpperCase() === codigoAtual);

          if (opt) {
              const p = $('#prod');
              const c = $('#categoria');

              if (p && !p.disabled)
                  p.value = opt.dataset.produto || p.value;

              if (c && !c.disabled)
                  c.value = opt.dataset.categoria || c.value;
          }
      };

      const carregarReplicacaoAutomatica = async () => {
          if (!cod || !form || !estrutura || leitura) return;

          const codigoAtual = cod.value.trim().toUpperCase();

          if (!codigoAtual || codigoAtual === ultimoCodigoReplicado)
              return;

          ultimoCodigoReplicado = codigoAtual;

          const idRequisicao = ++requisicaoReplicacao;

          // Remove apenas as linhas anteriormente adicionadas automaticamente.
          $$('#medidas tr[data-replicacao-automatica]')
              .forEach(linha => linha.remove());

          $$('#check tr[data-replicacao-automatica]')
              .forEach(linha => linha.remove());

          reindexar();

          const url = `/laudos/replicacao-automatica/${encodeURIComponent(codigoAtual)}/${encodeURIComponent(form.dataset.tipo)}`;

          try {
              const resposta = await fetch(url, {
                  headers: { 'Accept': 'application/json' },
                  credentials: 'same-origin'
              });

              const dados = await resposta.json().catch(() => ({}));

              // Ignora resposta de uma consulta anterior.
              if (idRequisicao !== requisicaoReplicacao)
                  return;

              if (!resposta.ok) {
                  if (resposta.status !== 404) {
                      console.warn(
                          dados.mensagem || 'Falha ao buscar replicação automática.'
                      );
                  }
                  return;
              }

              // Lista padrão: sai se o dispositivo já tem checklist em outro laudo; volta se não tem.
              if (ehNovo) {
                  if (dados.temOrigemChecklist) {
                      $$('#check > tr[data-padrao]').forEach(tr => {
                          if (valor(tr, 'Descricao') === tr.dataset.padrao) { padraoGuardado.push(tr); tr.remove(); }
                      });
                  } else if (padraoGuardado.length) {
                      padraoGuardado.forEach(tr => $('#check').append(tr));
                      padraoGuardado = [];
                  }
              }

              // Linhas em branco (as 4 vazias do início) saem para dar lugar às replicadas.
              if ((dados.medidas || []).length)
                  $$('#medidas > tr').filter(tr => !valor(tr, 'Especificacao') && !valor(tr, 'Medicao'))
                      .forEach(tr => tr.remove());
              if ((dados.checklist || []).length)
                  $$('#check > tr').filter(tr => !valor(tr, 'Descricao')).forEach(tr => tr.remove());

              // O que já está na tela (digitado, vindo do servidor ou do checklist padrão) não entra de novo.
              const jaMedidas = new Set($$('#medidas > tr').map(chaveMedida));
              const jaChecklist = new Set($$('#check > tr').map(chaveCheck));

              // ---- Medidas
              (dados.medidas || []).forEach(item => {
                  const chave = [norm(item.descricao), norm(item.especificacao), norm(item.metodo)].join('|');
                  if (jaMedidas.has(chave)) return;
                  jaMedidas.add(chave);
                  const linha = adicionar($('#medidas'), 'tplMedida');
                  if (!linha) return;

                  linha.dataset.replicacaoAutomatica = 'true';

                  const definir = (campo, valor) => {
                      const el = linha.querySelector(`[data-f="${campo}"]`);
                      if (el && valor != null) { garantirOpcao(el, valor); el.value = valor; }
                  };

                  definir('Descricao', item.descricao);
                  definir('Especificacao', item.especificacao || '');
                  definir('Metodo', item.metodo || '');
                  definir('Medicao', '');

                  const min = linha.querySelector('.medida-min');
                  const max = linha.querySelector('.medida-max');

                  if (min) min.value = '';
                  if (max) max.value = '';

                  const resultado = linha.querySelector('.medida-resultado');

                  if (resultado) {
                      resultado.textContent = '—';
                      resultado.className =
                          'medida-resultado resultado-medida pendente';
                  }
              });

              // ---- Checklist
              (dados.checklist || []).forEach(item => {
                  const chave = norm(item.descricao);
                  if (jaChecklist.has(chave)) return;
                  jaChecklist.add(chave);
                  const linha = adicionar($('#check'), 'tplChecklist');
                  if (!linha) return;

                  linha.dataset.replicacaoAutomatica = 'true';

                  const descricao = linha.querySelector('[data-f="Descricao"]');
                  const resultado = linha.querySelector('[data-f="Resultado"]');

                  if (descricao)
                      descricao.value = item.descricao || '';

                  if (resultado)
                      resultado.value = 'Aguardando';
              });

              renumerarChecklist();
              reindexar();

          } catch (erro) {
              if (idRequisicao === requisicaoReplicacao) {
                  console.error(
                      'Erro ao carregar estruturas do dispositivo:',
                      erro
                  );
              }
          }
      };

      // Atualiza produto/categoria enquanto o código é digitado.
      cod?.addEventListener('input', atualizarDispositivo);

      // Busca as estruturas quando o usuário terminar de digitar.
      cod?.addEventListener('change', carregarReplicacaoAutomatica);
      cod?.addEventListener('blur', carregarReplicacaoAutomatica);

    // ---- Pré-visualização de arquivos (o envio acontece ao salvar)
    const file = $('#file'), prev = $('#prev'), trocar = $('#trocarDesenho');
    const LIMITE_MB = 50;
    let urlDesenho = null;
    // O clique na imagem abre o zoom (e bloqueia o seletor do <label>): a troca é feita por este botão.
    trocar?.addEventListener('click', e => { e.preventDefault(); e.stopPropagation(); file?.click(); });
    file?.addEventListener('change', () => {
      if (!prev) return;
      const f = file.files?.[0];
      if (!f) return;   // seletor cancelado: mantém o que já estava na tela
      const ok = /^image\/(jpeg|png)$/.test(f.type) || f.type === 'application/pdf' || /\.(jpe?g|png|pdf)$/i.test(f.name);
      if (!ok || f.size > LIMITE_MB * 1024 * 1024) {
        alert(!ok ? 'Tipo de arquivo não permitido. Envie JPEG, PNG ou PDF.' : `O arquivo excede o limite de ${LIMITE_MB} MB.`);
        file.value = '';
        return;
      }
      if (urlDesenho) { URL.revokeObjectURL(urlDesenho); urlDesenho = null; }
      prev.replaceChildren();
      if (f.type.startsWith('image/')) {
        const img = document.createElement('img');
        img.alt = f.name; img.title = f.name; urlDesenho = URL.createObjectURL(f); img.src = urlDesenho;
        prev.appendChild(img);
      } else prev.textContent = f.name;
      if (trocar) trocar.hidden = false;
    });
    [['uploadOcorrencia', 'previewOcorrencia'], ['uploadTrabalho', 'previewTrabalho']].forEach(([inputId, alvoId]) => {
      const input = document.getElementById(inputId), alvo = document.getElementById(alvoId);
      input?.addEventListener('change', () => {
        if (!alvo) return;
        $$('.foto-nova', alvo).forEach(x => (x.closest('.zmwrap') || x).remove());
        [...(input.files || [])].forEach(f => {
          if (!f.type.startsWith('image/')) return;
          const img = document.createElement('img');
          img.className = 'foto-nova'; img.alt = f.name; img.title = f.name; img.src = URL.createObjectURL(f);
          alvo.appendChild(img);
        });
      });
    });

    // ---- Ishikawa 6M (corretiva): causas vêm do servidor e voltam em campos repetidos (CausasMetodo, ...)
    const fish = $('#fish');
    if (fish) {
      const dados = (() => { try { return JSON.parse(fish.dataset.causas || '{}'); } catch { return {}; } })();
      const editaFish = fish.dataset.edita === 'true';
      const categorias = [
        ['Método', '＋', 'sgd-ishikawa__category--1', 'top', 'metodo', 'CausasMetodo'],
        ['Máquina', '⚙', 'sgd-ishikawa__category--2', 'top', 'maquina', 'CausasMaquina'],
        ['Material', '◆', 'sgd-ishikawa__category--3', 'top', 'material', 'CausasMaterial'],
        ['Medição', '⌖', 'sgd-ishikawa__category--4', 'bottom', 'medicao', 'CausasMedicao'],
        ['Meio ambiente', '☼', 'sgd-ishikawa__category--5', 'bottom', 'meioAmbiente', 'CausasMeioAmbiente'],
        ['Mão de obra', '♙', 'sgd-ishikawa__category--6', 'bottom', 'maoDeObra', 'CausasMaoDeObra']
      ];
      const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
      const causa = (campo, valor) => `<div class="cause"><input name="${campo}" value="${esc(valor)}" placeholder="Possível causa..." maxlength="300"${editaFish ? '' : ' readonly'}>${editaFish ? '<button type="button" class="btn-icon remover-causa" aria-label="Remover causa">×</button>' : ''}</div>`;
      fish.innerHTML = categorias.map(([nome, icone, classe, pos, chave, campo], i) => {
        const lista = (dados[chave] && dados[chave].length) ? dados[chave] : [''];
        return `
        <section class="cat ${classe} cat--${pos}">
          <header class="sgd-ishikawa__category-header"><span class="sgd-ishikawa__category-icon">${icone}</span><h3>${nome}</h3>${editaFish ? `<button type="button" class="adicionar-causa" data-categoria="${i}" aria-label="Adicionar causa em ${nome}">+</button>` : ''}</header>
          <div class="sgd-ishikawa__causes" data-causes="${i}" data-campo="${campo}">${lista.map(v => causa(campo, v)).join('')}</div>
        </section>`;
      }).join('') + `
        <section class="cat cat--root"><span class="sgd-ishikawa__root-icon">!</span><h3>EFEITO</h3><p>Descreva o efeito (problema) resultante das causas identificadas nos 6M.</p><textarea id="causaRaiz" name="CausaRaiz" placeholder="Efeito principal..." aria-label="Efeito"${editaFish ? '' : ' readonly'}>${esc(dados.causaRaiz)}</textarea><small class="sgd-ishikawa__root-counter">0 / 500</small></section>`;
      fish.addEventListener('click', e => {
        const add = e.target.closest('.adicionar-causa');
        if (add) { const area = $(`[data-causes="${add.dataset.categoria}"]`, fish); area.insertAdjacentHTML('beforeend', causa(area.dataset.campo, '')); }
        e.target.closest('.remover-causa')?.closest('.cause')?.remove();
      });
      const raiz = $('#causaRaiz', fish), cont = $('.sgd-ishikawa__root-counter', fish);
      if (raiz) { raiz.maxLength = 500; const atualiza = () => { cont.textContent = `${raiz.value.length} / 500`; }; raiz.addEventListener('input', atualiza); atualiza(); }
    }

    // ---- Botões com confirmação / motivo obrigatório (formaction)
    form.addEventListener('click', e => {
      const b = e.target.closest('button[data-confirmar], button[data-exige]');
      if (!b) return;
      if (b.dataset.exige) {
        const campo = document.getElementById(b.dataset.exige);
        if (campo && !campo.value.trim()) { e.preventDefault(); campo.focus(); alert('Informe o motivo da reprovação.'); return; }
      }
      if (b.dataset.confirmar && !confirm(b.dataset.confirmar)) e.preventDefault();
    });

    // ---- Envio: reindexa, evita clique duplo
    form.addEventListener('submit', e => {
      reindexar();
      // select desabilitado não é enviado: nada a fazer, o servidor só usa o que a pessoa pode alterar
      const botao = e.submitter;
      if (botao) setTimeout(() => $$('button[type=submit]', form).forEach(b => { b.disabled = true; }), 0);
    });
    window.addEventListener('pageshow', () => $$('button[type=submit]', form).forEach(b => { b.disabled = false; }));

    if (leitura) $$('.remover-linha, .adicionar-causa, .remover-causa', form).forEach(b => b.remove());
    reindexar();

    // ---- Reserva de edição (autor alterando um laudo já enviado): mantém a reserva enquanto ele usa a tela
    // e libera ao sair. Sem atividade por 10 minutos a renovação para e a reserva vence sozinha no servidor.
    const reserva = $('#reserva-edicao');
    if (reserva) {
      const token = $('input[name=__RequestVerificationToken]', form)?.value ?? '';
      const aviso = $('#reservaAviso');
      const INTERVALO = 60 * 1000, LIMITE_INATIVIDADE = 10 * 60 * 1000;
      let ultimaAtividade = Date.now();
      let saindoPeloFormulario = false;   // salvar, cancelar ou excluir: o servidor já cuida da reserva
      const corpo = extra => new URLSearchParams({ __RequestVerificationToken: token, ...extra });
      ['input', 'keydown', 'click', 'change', 'touchstart'].forEach(ev =>
        form.addEventListener(ev, () => { ultimaAtividade = Date.now(); }, { passive: true }));

      const renovar = async () => {
        if (saindoPeloFormulario || Date.now() - ultimaAtividade > LIMITE_INATIVIDADE) return;
        try {
          const r = await fetch(reserva.dataset.renovar, { method: 'POST', credentials: 'same-origin', body: corpo({ versao: reserva.dataset.versao }) });
          if (r.ok) { if (aviso) aviso.hidden = true; return; }
          const j = await r.json().catch(() => ({}));
          if (aviso) { aviso.textContent = j.mensagem || 'Não foi possível manter a reserva de edição.'; aviso.hidden = false; }
        } catch { /* sem rede: tenta de novo no próximo ciclo */ }
      };
      setInterval(renovar, INTERVALO);

      form.addEventListener('submit', () => { saindoPeloFormulario = true; });
      window.addEventListener('pageshow', () => { saindoPeloFormulario = false; });
      window.addEventListener('pagehide', () => {
        if (!saindoPeloFormulario) navigator.sendBeacon(reserva.dataset.liberar, corpo({}));
      });
    }

    // ---- Tela aberta de quem pode gravar, mas que não está com a reserva: se outra pessoa (ex.: o projetista editando
    // um laudo já enviado) passar a editar, ou o laudo mudar, a tela trava na hora, sem esperar o clique em Salvar.
    const consulta = $('#consulta-edicao');
    if (consulta) {
      const avisoEdicao = $('#edicaoAviso');
      const versaoAberta = consulta.dataset.versao;
      let travado = false;
      const travar = mensagem => {
        travado = true;
        $$('input:not([type=hidden]), select, textarea, button', form).forEach(el => { el.disabled = true; });
        if (!avisoEdicao) return;
        const atualizar = document.createElement('a');
        atualizar.href = location.href; atualizar.textContent = 'Atualizar a página';
        avisoEdicao.replaceChildren(mensagem + ' ', atualizar);
        avisoEdicao.hidden = false;
        avisoEdicao.scrollIntoView({ block: 'nearest' });
      };
      const checar = async () => {
        if (travado || document.hidden) return;
        try {
          const r = await fetch(consulta.dataset.url, { credentials: 'same-origin', headers: { Accept: 'application/json' } });
          if (!r.ok) return;
          const s = await r.json();
          if (s.bloqueado) travar(`${s.por || 'Outra pessoa'} começou a editar este laudo. Você só pode consultar; poderá continuar quando a edição terminar.`);
          else if (String(s.versao) !== versaoAberta) travar('Este laudo foi alterado por outra pessoa depois que você abriu a tela.');
        } catch { /* sem rede: tenta de novo no próximo ciclo */ }
      };
      setInterval(checar, 8000);
      document.addEventListener('visibilitychange', () => { if (!document.hidden) checar(); });
      window.addEventListener('pageshow', () => { if (travado) $$('button', form).forEach(b => { b.disabled = true; }); });
    }
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', iniciar); else iniciar();
})();
