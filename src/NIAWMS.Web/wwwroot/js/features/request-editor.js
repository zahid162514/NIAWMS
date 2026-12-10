/* U08: independently query eligible assets; keep the editor and operation identity mounted. */
(() => {
  const form = document.querySelector('[data-request-editor]');
  if (!form || !window.fetch || !window.AbortController || !globalThis.NiawmsInteractions) return;
  const latest = globalThis.NiawmsInteractions.latestRead();
  const search = form.querySelector('[data-asset-search]');
  const results = form.querySelector('[data-asset-results]');
  const selected = form.querySelector('[data-selected-asset]');
  const status = form.querySelector('[data-asset-status]');
  const prev = form.querySelector('[data-asset-prev]');
  const next = form.querySelector('[data-asset-next]');
  const duration = form.querySelector('[data-request-duration]');
  const field = name => form.querySelector(`[name="${name}"]`);
  const choice = () => form.querySelector('input[name="AssetId"]:checked');
  let timer, leaving = false, shownTerm = search.value;
  const snapshot = () => JSON.stringify([choice()?.value || '', field('Purpose').value, field('From').value, field('Due').value]);
  const baseline = snapshot();
  const dirty = () => form.dataset.unsaved === 'true' || snapshot() !== baseline;
  function cancel() {
    clearTimeout(timer); timer = null; return latest.invalidate();
  }
  function option(id, label, detail, checked = false) {
    const row = document.createElement('label'); row.className = 'request-asset-option';
    const radio = document.createElement('input'); radio.type = 'radio'; radio.name = 'AssetId'; radio.value = id; radio.required = true;
    const body = document.createElement('span'), title = document.createElement('strong'), meta = document.createElement('small');
    title.dataset.assetLabel = ''; title.textContent = label; meta.textContent = detail;
    body.append(title, meta); row.append(radio, body); radio.checked = checked;
    return row;
  }
  function pageButton(button, number, hidden) {
    button.value = String(number); button.dataset.assetPage = String(number); button.hidden = hidden;
  }
  function render(data, term, trigger) {
    // Read the current choice at response time, not when the search began.
    const current = choice();
    const lostFocus = results.contains(document.activeElement) || selected.contains(document.activeElement);
    const focusedChoice = document.activeElement === current;
    const saved = current ? { id: current.value, label: current.closest('label').querySelector('[data-asset-label]').textContent } : null;
    const rows = data.rows.filter(row => row.id !== saved?.id).map(row => option(row.id, row.label, row.detail));
    if (!rows.length) {
      const message = document.createElement('p'); message.className = 'field-help';
      message.textContent = data.total === 0 ? 'No eligible assets match. Try a different search.' : 'No other assets on this page.';
      rows.push(message);
    }
    // Remove old radios before restoring the checked radio so name grouping stays correct.
    results.replaceChildren(...rows);
    selected.replaceChildren(...(saved ? [option(saved.id, saved.label, 'Carried from earlier results', true)] : []));
    results.scrollTop = 0;
    shownTerm = term;
    pageButton(prev, data.page - 1, data.page <= 1);
    pageButton(next, data.page + 1, data.page >= data.pages);
    status.textContent = `${data.total} matches · page ${data.page} of ${data.pages}${saved ? ' · selection retained' : ''}`;
    if (lostFocus && focusedChoice) choice()?.focus();
    else if (lostFocus || trigger?.hidden || (trigger && (trigger === prev || trigger === next))) status.focus();
  }
  async function load(term, page, trigger, token) {
    if (!latest.current(token)) return;
    timer = null;
    const controller = latest.start(token);
    status.textContent = 'Searching equipment…'; results.setAttribute('aria-busy', 'true');
    try {
      const url = new URL(form.dataset.pickerUrl, window.location.href);
      if (url.origin !== new URL(window.location.href).origin) throw new Error('Invalid search URL');
      url.searchParams.set('term', term); url.searchParams.set('page', String(page));
      const response = await fetch(url, { signal: controller.signal, credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json' } });
      if (!response.ok || response.redirected || !response.headers.get('content-type')?.includes('application/json')) throw new Error('Search unavailable');
      const data = await response.json();
      if (!latest.current(token)) return;
      if (!Array.isArray(data.rows) || !Number.isInteger(data.page) || !Number.isInteger(data.pages) || !Number.isInteger(data.total)) throw new Error('Invalid results');
      render(data, term, trigger);
    } catch (error) {
      if (!latest.current(token) || error.name === 'AbortError') return;
      status.textContent = 'Search could not complete. Previous results and your draft are retained. Select Search to retry; if your session expired, sign in again in a separate tab.';
    } finally {
      if (latest.current(token)) { results.setAttribute('aria-busy', 'false'); latest.finish(token); }
    }
  }
  function run(page = 1, trigger = null, delay = 0) {
    const token = cancel(), term = search.value.trim();
    results.setAttribute('aria-busy', 'true'); status.textContent = 'Searching equipment…';
    if (delay) timer = setTimeout(() => load(term, page, trigger, token), delay);
    else load(term, page, trigger, token);
  }
  search.addEventListener('input', event => { if (!event?.isComposing) run(1, null, 250); });
  search.addEventListener('compositionend', () => run(1, null, 250));
  search.addEventListener('keydown', event => { if (event.key === 'Enter' && !event.isComposing) { event.preventDefault(); run(); } });
  // Capture first: U01's generic submission handler must not lock an AJAX search.
  form.addEventListener('submit', event => {
    if (event.submitter?.dataset.assetPage !== undefined) {
      event.preventDefault();
      run(search.value.trim() === shownTerm.trim() ? Number(event.submitter.dataset.assetPage) : 1, event.submitter);
      return;
    }
    if (!event.defaultPrevented) {
      if (timer != null || latest.pending()) status.textContent = 'Search paused. Select Search to refresh results.';
      cancel(); results.setAttribute('aria-busy', 'false');
      queueMicrotask(() => { leaving = !event.defaultPrevented; });
    }
  }, true);
  function updateDuration() {
    const from = field('From').value, due = field('Due').value;
    duration.hidden = !from || !due;
    if (duration.hidden) return;
    const minutes = (Date.parse(`${due}+06:00`) - Date.parse(`${from}+06:00`)) / 60000;
    if (!Number.isFinite(minutes) || minutes <= 0) { duration.textContent = 'Expected return must be after the start.'; return; }
    const days = Math.floor(minutes / 1440), hours = Math.floor(minutes % 1440 / 60), rest = Math.floor(minutes % 60);
    duration.textContent = 'Requested duration: ' + [days && `${days}d`, hours && `${hours}h`, rest && `${rest}m`].filter(Boolean).join(' ') + ' · Dhaka time';
  }
  field('From').addEventListener('input', updateDuration); field('Due').addEventListener('input', updateDuration); updateDuration();
  window.addEventListener('beforeunload', event => { if (!leaving && dirty()) { event.preventDefault(); event.returnValue = ''; } });
  window.addEventListener('pageshow', () => {
    leaving = false;
    if (timer != null || latest.pending()) { cancel(); results.setAttribute('aria-busy', 'false'); status.textContent = 'Search paused. Select Search to refresh results.'; }
    updateDuration();
  });
})();
