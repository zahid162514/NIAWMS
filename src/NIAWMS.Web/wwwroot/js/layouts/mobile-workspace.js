/* U16: optional, keyboard-accessible horizontal table navigation. No data fetching or mutation. */
(() => {
  const regions = document.querySelectorAll('.directory-scroll, .ops-stock-table');
  for (const region of regions) {
    const tools = document.createElement('div');
    tools.className = 'table-scroll-tools no-print';
    tools.hidden = true;
    const label = region.getAttribute('aria-label') || 'Table';
    const message = document.createElement('p');
    message.textContent = 'Swipe or use the buttons to see more columns.';
    const buttons = document.createElement('div');
    buttons.className = 'table-scroll-buttons';
    function makeButton(text, direction, description) {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'button button--secondary';
      button.textContent = text;
      button.setAttribute('aria-label', `${description}: ${label}`);
      button.addEventListener('click', () => {
        if (button.getAttribute('aria-disabled') === 'true') return;
        region.scrollBy({left: direction * Math.max(48, Math.floor(region.clientWidth * 0.8)), behavior: 'auto'});
        sync();
      });
      return button;
    }
    const previous = makeButton('←', -1, 'Scroll columns left');
    const next = makeButton('→', 1, 'Scroll columns right');
    buttons.append(previous, next);
    tools.append(message, buttons);
    region.before(tools);
    const hint = region.previousElementSibling?.previousElementSibling;
    function sync() {
      const limit = Math.max(0, region.scrollWidth - region.clientWidth);
      const overflow = limit > 2;
      // Retain focus when a resize removes overflow. Native region is focusable.
      if (!overflow && tools.contains(document.activeElement)) region.focus();
      tools.hidden = !overflow;
      if (hint?.classList.contains('directory-scroll-hint')) hint.hidden = true;
      previous.setAttribute('aria-disabled', String(!overflow || region.scrollLeft <= 2));
      next.setAttribute('aria-disabled', String(!overflow || region.scrollLeft >= limit - 2));
    }
    region.addEventListener('scroll', sync, {passive:true});
    window.addEventListener('resize', sync, {passive:true});
    window.addEventListener('pageshow', sync);
    if (typeof ResizeObserver !== 'undefined') {
      const observer = new ResizeObserver(sync);
      observer.observe(region);
      const table = region.querySelector('table');
      if (table) observer.observe(table);
    }
    sync();
  }
})();
