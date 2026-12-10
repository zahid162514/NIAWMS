// Native disclosure fallback works without JS. Enhancement is deliberately local.
(() => {
  const shell = document.querySelector('body.workspace');
  if (!shell) return;
  const toggle = shell.querySelector('[data-sidebar-toggle]');
  const desktop = window.matchMedia('(min-width:1024px)');
  const storageKey = 'niawms.workspace.sidebar.collapsed';
  let collapsed = false;
  try { collapsed = localStorage.getItem(storageKey) === 'true'; } catch { /* storage may be disabled */ }
  const sync = () => {
    const effective = desktop.matches && collapsed;
    shell.dataset.sidebarCollapsed = String(effective);
    if (toggle) {
      toggle.hidden = !desktop.matches;
      toggle.setAttribute('aria-expanded', String(!effective));
      toggle.setAttribute('aria-label', effective ? 'Expand navigation' : 'Collapse navigation');
      toggle.title = effective ? 'Expand navigation' : 'Collapse navigation';
    }
  };
  if (toggle) toggle.addEventListener('click', () => {
    collapsed = !collapsed;
    try { localStorage.setItem(storageKey, String(collapsed)); } catch { /* session-only preference */ }
    sync();
  });
  const menus = Array.from(shell.querySelectorAll('.nav-disclosure'));
  for (const menu of menus) {
    menu.addEventListener('toggle', () => {
      if (menu.open) for (const other of menus) if (other !== menu) other.open = false;
    });
  }
  document.addEventListener('pointerdown', event => {
    for (const menu of menus) if (menu.open && !menu.contains(event.target)) menu.open = false;
  });
  // Focus stays on the triggering summary on Escape, via the shared site.js handler.
  const phone = window.matchMedia('(max-width:767px)');
  const breakpointChanged = () => { for (const menu of menus) menu.open = false; sync(); };
  desktop.addEventListener('change', breakpointChanged);
  phone.addEventListener('change', breakpointChanged);
  sync();
})();
