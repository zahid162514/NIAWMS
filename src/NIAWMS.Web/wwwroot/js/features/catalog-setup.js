/* U07: native forms remain the source of truth; enhancements are local only. */
(() => {
  const choice = document.querySelector('[data-tracking-choice]');
  const unit = document.querySelector('[data-tracking-unit]');
  const note = document.querySelector('[data-unit-status]');
  if (choice && unit && note) {
    function sync(explicitChange = false) {
      const selected = choice.querySelector('input:checked');
      const serialized = selected?.value === 'Serialized';
      if (serialized && explicitChange) unit.value = 'EA';
      // Preserve invalid server-returned draft values until the user corrects them.
      for (const option of unit.options) option.disabled = serialized && option.value !== 'EA' && option.value !== unit.value;
      note.textContent = serialized
        ? (unit.value === 'EA' ? 'Individual equipment uses EA (each).' : 'Select EA (each) to correct this tracking / unit combination.')
        : 'Choose the fixed unit used for every movement of this supply.';
    }
    choice.addEventListener('change', () => sync(true));
    unit.addEventListener('change', () => sync());
    window.addEventListener('pageshow', () => sync());
    sync();
  }
  for (const section of document.querySelectorAll('[data-setup-section]')) {
    const toolbar = section.querySelector('[data-setup-filter]');
    if (!toolbar) continue;
    const search = toolbar.querySelector('[data-setup-search]');
    const state = toolbar.querySelector('[data-setup-state]');
    const count = toolbar.querySelector('[data-setup-count]');
    const rows = Array.from(section.querySelectorAll('[data-setup-row]'));
    function filter() {
      const term = search.value.trim().toLocaleLowerCase();
      let matches = 0, openOutside = 0;
      for (const row of rows) {
        const match = row.dataset.setupText.toLocaleLowerCase().includes(term) && (state.value === 'all' || state.value === row.dataset.setupActive);
        const open = !!row.querySelector('details[open]');
        if (match) matches++;
        else if (open) openOutside++;
        row.hidden = !match && !open;
      }
      count.textContent = `${matches} of ${rows.length} loaded records match.` + (openOutside ? ` ${openOutside} open editor(s) remain visible.` : '');
    }
    search.addEventListener('input', filter);
    state.addEventListener('change', filter);
    toolbar.querySelector('[data-setup-clear]').addEventListener('click', () => { search.value = ''; state.value = 'all'; filter(); search.focus(); });
    // Re-evaluate on input, not on disclosure close: closing a focused editor must
    // not hide its summary and unexpectedly drop keyboard focus.
    toolbar.hidden = false;
    filter();
  }
})();
