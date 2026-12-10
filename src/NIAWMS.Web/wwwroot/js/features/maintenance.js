/* U13: advisory feedback; no service transitions happen in JavaScript. */
(() => {
  for (const form of document.querySelectorAll('[data-maintenance-action]')) {
    const notes = form.querySelector('textarea[name="Notes"]');
    const count = form.querySelector('[data-notes-count]');
    if (notes && count) {
      const update = () => { count.textContent = `${notes.value.length} / ${notes.maxLength} characters`; };
      notes.addEventListener('input', update);
      count.hidden = false;
      update();
    }
    const hint = form.querySelector('[data-clearance-hint]');
    const outcome = form.querySelector('[name="Outcome"]');
    if (hint && outcome) {
      const update = () => {
        hint.textContent = outcome.value === 'Failed'
          ? 'A failed inspection cannot clear service. Record a passing inspection only after the equipment passes.'
          : 'A passed inspection and good or fair condition are required. Clearance does not create a handover.';
      };
      outcome.addEventListener('change', update);
      update();
    }
  }
})();
