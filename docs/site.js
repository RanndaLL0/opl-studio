const english = new URLSearchParams(location.search).get('lang') === 'en';
const language = document.getElementById('language');

if (english) {
  document.documentElement.lang = 'en';
  document.title = 'OPL Studio — Your PS2 library on Linux';
  document.querySelector('meta[name="description"]').content =
    'Manage your PS2 library, convert ISO and ZSO files and prepare your drive for Open PS2 Loader on Linux. Free and open source.';
  document.querySelectorAll('[data-en]').forEach(element => {
    const lines = element.dataset.en.split('<br>');
    element.textContent = lines[0];
    for (const line of lines.slice(1)) element.append(document.createElement('br'), line);
  });
  language.href = './';
  language.hreflang = 'pt-BR';
  language.setAttribute('aria-label', 'Português');
  language.querySelector('span').textContent = 'PT';
  document.getElementById('guide').href =
    'https://github.com/RanndaLL0/opl-studio/blob/main/docs/english.md#getting-started';
}

const views = document.querySelector('.switch');
const preview = document.getElementById('screen');
const expand = document.getElementById('expand');
const descriptions = {
  library: ['Lista de jogos com filtros e detalhes do jogo selecionado', 'Games list with filters and details for the selected game'],
  grid: ['Biblioteca em grade com capas de demonstração', 'Grid view with sample cover art'],
  review: ['Revisão dos títulos, mídias e destinos antes da importação', 'Review of titles, media and destinations before importing']
};

function showView(view) {
  const file = 'assets/' + view + (english ? '-en.png' : '-pt.png');
  expand.href = file;
  preview.src = file;
  preview.alt = descriptions[view][english ? 1 : 0];
  views.querySelectorAll('button').forEach(button => {
    button.setAttribute('aria-pressed', String(button.dataset.view === view));
  });
}

views.hidden = false;
views.querySelectorAll('button').forEach(button => {
  button.addEventListener('click', () => showView(button.dataset.view));
});
showView('library');

if (navigator.clipboard) {
  document.querySelectorAll('button.copy').forEach(button => {
    button.hidden = false;
    const code = button.parentElement.querySelector('code');
    const label = button.querySelector('span');
    const original = label.textContent;
    let reset;
    button.addEventListener('click', async () => {
      clearTimeout(reset);
      try {
        await navigator.clipboard.writeText(code.textContent);
        label.textContent = english ? 'Copied' : 'Copiado';
      } catch {
        const range = document.createRange();
        range.selectNodeContents(code);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);
        label.textContent = english ? 'Selected' : 'Selecionado';
      }
      reset = setTimeout(() => { label.textContent = original; }, 2200);
    });
  });
}
