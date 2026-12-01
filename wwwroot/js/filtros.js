/* SGD - Barra de busca + painel de filtros compartilhado.
   Modo cliente: aplica os filtros imediatamente.
   Modo servidor: atualiza a interface e aplica ao enviar o formulário.
*/
(function () {
    'use strict';

    const dataBR = (iso) => {
        if (!iso) return '';
        const partes = iso.split('-');
        return partes.length === 3
            ? `${partes[2]}/${partes[1]}/${partes[0]}`
            : iso;
    };

    function iniciar(aoMudar) {
        const form = document.querySelector('form[data-filtros]');
        if (!form) return null;

        const servidor = form.dataset.filtros === 'servidor';
        const toggle = form.querySelector('[data-flt-toggle]');
        const painel = form.querySelector('[data-flt-painel]');
        const chips = form.querySelector('[data-flt-chips]');
        const contador = form.querySelector('[data-flt-n]');
        const busca = form.querySelector('[data-flt-busca]');
        const botaoLimpar = form.querySelector('[data-flt-limpar]');
        const botaoFechar = form.querySelector('[data-flt-fechar]');

        if (!painel || !toggle) return null;

        const campos = () => Array.from(painel.querySelectorAll('input'));

        const ativo = (c) => {
            if (c.type === 'checkbox') return c.checked;
            if (c.type === 'radio') return c.checked && c.value !== '';
            return c.value !== '';
        };

        function estado() {
            const multi = {};
            const um = {};

            campos().forEach((c) => {
                if (c.type === 'checkbox') {
                    if (c.checked) {
                        (multi[c.name] = multi[c.name] || []).push(c.value);
                    }
                } else if (c.type === 'radio') {
                    if (c.checked) um[c.name] = c.value;
                } else {
                    um[c.name] = c.value;
                }
            });

            return {
                q: busca ? busca.value.trim().toLowerCase() : '',
                multi,
                um
            };
        }

        function limparCampo(c) {
            if (c.type === 'checkbox') {
                c.checked = false;
            } else if (c.type === 'radio') {
                const padrao = Array.from(
                    painel.querySelectorAll('input[type="radio"]')
                ).find((r) => r.name === c.name && r.value === '');

                if (padrao) padrao.checked = true;
            } else {
                c.value = '';
            }
        }

        function acoplarDatas() {
            painel.querySelectorAll('[data-flt-datas]').forEach((bloco) => {
                const datas = bloco.querySelectorAll('input[type="date"]');
                const de = datas[0];
                const ate = datas[1];

                if (!de || !ate) return;

                if (de.value) ate.min = de.value;
                else ate.removeAttribute('min');

                if (ate.value) de.max = ate.value;
                else de.removeAttribute('max');
            });
        }

        function aplicar() {
            if (servidor) {
                // O envio é feito somente ao clicar em Aplicar/Buscar.
                return;
            }

            if (aoMudar) aoMudar(estado());
        }

        function limparTudo() {
            campos().forEach(limparCampo);

            // Limpa também a busca, caso esteja preenchida.
            if (busca) busca.value = '';

            acoplarDatas();
            desenhar();
            aplicar();

            // No modo servidor, envia os campos limpos.
            if (servidor) form.requestSubmit();
        }

        function desenhar() {
            const itens = campos().filter(ativo);

            if (contador) {
                contador.textContent = String(itens.length);
                contador.hidden = itens.length === 0;
            }

            if (!chips) return;

            chips.replaceChildren();
            chips.hidden = itens.length === 0;

            itens.forEach((c) => {
                const sec = c.closest('[data-titulo]');
                const titulo = sec ? sec.dataset.titulo : c.name;

                const texto = c.type === 'date'
                    ? (c.dataset.rotulo || titulo) + ': ' + dataBR(c.value)
                    : titulo + ': ' + (c.dataset.rotulo || c.value);

                const b = document.createElement('button');
                b.type = 'button';
                b.className = 'flt__chip';
                b.setAttribute('aria-label', 'Remover filtro ' + texto);

                const x = document.createElement('span');
                x.textContent = '×';
                x.setAttribute('aria-hidden', 'true');

                b.append(document.createTextNode(texto), x);

                b.addEventListener('click', () => {
                    limparCampo(c);
                    acoplarDatas();
                    desenhar();

                    if (servidor) {
                        form.requestSubmit();
                    } else {
                        aplicar();
                    }
                });

                chips.append(b);
            });

            if (itens.length > 1) {
                const t = document.createElement('button');
                t.type = 'button';
                t.className = 'flt__tudo';
                t.textContent = 'Limpar tudo';
                t.addEventListener('click', limparTudo);
                chips.append(t);
            }
        }

        function alternar(abrir) {
            const vai = abrir === undefined ? painel.hidden : abrir;

            painel.hidden = !vai;
            toggle.setAttribute('aria-expanded', String(vai));
        }

        toggle.addEventListener('click', () => alternar());

        if (botaoLimpar) {
            botaoLimpar.addEventListener('click', limparTudo);
        }

        if (botaoFechar) {
            botaoFechar.addEventListener('click', () => {
                alternar(false);
                toggle.focus();
            });
        }

        painel.addEventListener('change', () => {
            acoplarDatas();
            desenhar();

            if (!servidor) aplicar();
        });

        if (busca) {
            busca.addEventListener('input', () => {
                if (!servidor && aoMudar) aoMudar(estado());
            });
        }

        form.addEventListener('submit', (e) => {
            if (!servidor) e.preventDefault();
        });

        document.addEventListener('click', (e) => {
            if (!painel.hidden && !e.composedPath().includes(form)) {
                alternar(false);
            }
        });

        form.addEventListener('keydown', (e) => {
            if (e.key === 'Escape' && !painel.hidden) {
                alternar(false);
                toggle.focus();
            }
        });

        acoplarDatas();
        desenhar();

        return { estado, form };
    }

    window.SGDFiltros = { iniciar };
})();