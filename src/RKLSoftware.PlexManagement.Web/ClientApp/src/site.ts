import 'bootstrap/dist/css/bootstrap.min.css';
import 'bootstrap-icons/font/bootstrap-icons.css';
import './styles/theme.css';
import 'bootstrap';

const toggle = document.getElementById('plex-rail-toggle');
const backdrop = document.getElementById('plex-drawer-backdrop');

function setDrawerOpen(open: boolean): void {
  document.body.classList.toggle('plex-drawer-open', open);
  toggle?.setAttribute('aria-expanded', open ? 'true' : 'false');
  toggle?.setAttribute('aria-label', open ? 'Close menu' : 'Open menu');
}

toggle?.addEventListener('click', () => {
  setDrawerOpen(!document.body.classList.contains('plex-drawer-open'));
});

backdrop?.addEventListener('click', () => setDrawerOpen(false));

document.addEventListener('keydown', (event) => {
  if (event.key === 'Escape') {
    setDrawerOpen(false);
  }
});

const searchForm = document.getElementById('plex-search') as HTMLFormElement | null;
if (searchForm) {
  const sectionKey = new URLSearchParams(window.location.search).get('sectionKey');
  if (sectionKey) {
    let input = searchForm.querySelector<HTMLInputElement>('input[name="sectionKey"]');
    if (!input) {
      input = document.createElement('input');
      input.type = 'hidden';
      input.name = 'sectionKey';
      searchForm.appendChild(input);
    }
    input.value = sectionKey;
  }
}
