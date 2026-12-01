// A filtragem principal é feita no servidor para respeitar os registros do banco.
// Este arquivo mantém o comportamento de conveniência para datas no formulário.
(() => {
  const form = document.querySelector('.hist-filters');
  if (!form) return;
  const de = form.querySelector('[name="de"]');
  const ate = form.querySelector('[name="ate"]');
  if (!de || !ate) return;
  de.addEventListener('change', () => {
    if (de.value) ate.min = de.value;
    else ate.removeAttribute('min');
  });
  ate.addEventListener('change', () => {
    if (ate.value) de.max = ate.value;
    else de.removeAttribute('max');
  });
})();
