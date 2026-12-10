/* U01 progressive submission feedback. Native form submission remains authoritative. */
(() => {
  const pending = new Map();
  const forms = document.querySelectorAll('form[method="post" i]');
  function reset(form) {
    const state = pending.get(form);
    if (!state) return;
    if (state.submitter) {
      state.submitter.removeAttribute('data-pending');
      if (state.previousDisabled === null) state.submitter.removeAttribute('aria-disabled');
      else state.submitter.setAttribute('aria-disabled', state.previousDisabled);
    }
    if (state.timer != null) window.clearTimeout?.(state.timer);
    state.status.textContent = '';
    pending.delete(form);
  }
  for (const form of forms) {
    // The live region exists before its text is changed. It does not replace the submitter.
    const status = document.createElement('p');
    status.className = 'form-pending';
    status.setAttribute('role', 'status');
    status.setAttribute('aria-live', 'polite');
    status.setAttribute('aria-atomic', 'true');
    form.append(status);
    form.addEventListener('submit', event => {
      if (event.defaultPrevented) return;
      if (pending.has(form)) { event.preventDefault(); return; }
      // Native constraint validation has already passed. Keep the original named button
      // enabled: Approve=false/true and other successful controls must reach the server.
      const submitter = event.submitter;
      const previousDisabled = submitter?.getAttribute('aria-disabled') ?? null;
      pending.set(form, {submitter, previousDisabled, status});
      if (submitter) {
        submitter.setAttribute('data-pending', 'true');
        submitter.setAttribute('aria-disabled', 'true');
      }
      status.textContent = 'Submitting…';
      // A long wait is not a failure or a confirmation. Never unlock or retry on a timer.
      const state = pending.get(form);
      state.timer = window.setTimeout?.(() => {
        if (pending.get(form) !== state) return;
        status.textContent = 'Still waiting for the server. Do not submit again. If the page fails to load, check the original outcome before repeating a transaction.';
      }, 8000);
      // Another listener may cancel the event. Do not lock an unsubmitted form.
      queueMicrotask(() => { if (event.defaultPrevented) reset(form); });
    });
  }
  // Back/forward cache may restore a previously submitted document.
  window.addEventListener('pageshow', () => {
    for (const form of pending.keys()) reset(form);
  });
})();
