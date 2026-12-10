/* Progressive decision feedback. The native radio and POST remain authoritative. */
(() => {
  for (const form of document.querySelectorAll('[data-request-decision="true"]')) {
    const choices = form.querySelectorAll('input[name="Approve"]');
    const reason = form.querySelector('textarea[name="Reason"]');
    const label = form.querySelector('[data-decision-label]');
    const summary = form.querySelector('[data-decision-summary]');
    const button = form.querySelector('[data-decision-submit]');
    function update() {
      const choice = form.querySelector('input[name="Approve"]:checked')?.value;
      const reject = choice === 'false';
      reason.required = reject;
      label.textContent = reject ? 'Rejection reason (required)' : choice === 'true' ? 'Approval reason (optional)' : 'Review reason (required for rejection)';
      button.textContent = reject ? 'Confirm rejection' : choice === 'true' ? 'Confirm approval' : 'Confirm decision';
      button.classList.toggle('button--danger', reject);
      button.classList.toggle('button--primary', !reject);
      summary.textContent = reject ? 'Rejection ends this request. The reason will be recorded.' : choice === 'true' ? 'Approval does not reserve or issue equipment.' : 'Choose a decision, then confirm it below.';
    }
    for (const choice of choices) choice.addEventListener('change', update);
    window.addEventListener('pageshow', update);
    update();
  }
})();
