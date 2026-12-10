/* U08: searchable native selects for existing bounded lookups. No extra submitted fields. */
(() => {
  for (const select of document.querySelectorAll('select[data-entity-select]')) {
    if (select.disabled || !select.id || select.querySelector('optgroup') || select.options.length < 8) continue;
    const options = Array.from(select.options);
    const named = options.filter(o => o.value).map(option => ({option, searchText: option.textContent.toLocaleLowerCase()}));
    const label = select.labels?.[0]?.textContent.trim() || 'options';
    const wrap = document.createElement('div'); wrap.className = 'entity-filter';
    const prompt = document.createElement('label'); prompt.htmlFor = `${select.id}-lookup`; prompt.className = 'sr-only'; prompt.textContent = `Filter choices for ${label}`;
    const search = document.createElement('input'); search.type = 'search'; search.id = prompt.htmlFor; search.autocomplete = 'off'; search.maxLength = 100;
    search.placeholder = 'Filter by code or name'; search.setAttribute('aria-controls', select.id);
    const status = document.createElement('p'); status.className = 'field-help'; status.setAttribute('role', 'status'); status.setAttribute('aria-atomic', 'true');
    status.id = `${select.id}-lookup-status`; search.setAttribute('aria-describedby', status.id);
    wrap.append(prompt, search, status); select.before(wrap);
    function apply() {
      const term = search.value.trim().toLocaleLowerCase(), current = select.value, hadSelection = select.selectedIndex >= 0;
      const matches = new Set(named.filter(o => o.searchText.includes(term)).map(o => o.option));
      const kept = options.filter(o => !o.value || o.value === current || matches.has(o));
      // Avoid replacing identical native options (especially on change and pageshow).
      const unchanged = select.options.length === kept.length && kept.every((o, i) => select.options[i] === o);
      if (!unchanged) {
        select.replaceChildren(...kept);
        if (hadSelection) select.value = current; else select.selectedIndex = -1;
      }
      const pinned = current && ![...matches].some(o => o.value === current);
      const message = term && matches.size !== named.length
        ? `${matches.size} of ${named.length} choices match.${pinned ? ' Current selection retained.' : ''}${matches.size === 0 ? ' Clear the search to see all choices.' : ''}`
        : `${named.length} choices available. Filter by code or name.`;
      if (status.textContent !== message) status.textContent = message;
    }
    search.addEventListener('input', apply);
    search.addEventListener('keydown', event => { if (event.key === 'Enter') { event.preventDefault(); select.focus(); } });
    select.addEventListener('change', apply);
    select.form?.addEventListener('reset', () => { search.value = ''; select.replaceChildren(...options); setTimeout(apply, 0); });
    window.addEventListener('pageshow', apply);
    apply();
  }
})();
