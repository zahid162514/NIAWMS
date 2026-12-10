/* U03: optional interaction enhancements. Native forms/disclosures work without JS. */
(() => {
  const toggles = [];
  for (const button of document.querySelectorAll('[data-password-toggle]')) {
    const field = document.getElementById(button.dataset.passwordToggle);
    if (!field || field.disabled || field.matches(':disabled') || field.type !== 'password') continue;
    const label = field.labels?.[0]?.textContent.trim().toLowerCase() || 'password';
    const setVisible = visible => {
      field.type = visible ? 'text' : 'password';
      button.textContent = visible ? 'Hide' : 'Show';
      button.setAttribute('aria-label', `${visible ? 'Hide' : 'Show'} ${label}`);
    };
    setVisible(false);
    button.hidden = false;
    button.addEventListener('click', () => setVisible(field.type === 'password'));
    field.form?.addEventListener('submit', () => setVisible(false));
    toggles.push(() => setVisible(false));
  }
  const recovery = document.querySelector('[data-recovery-method]');
  const authenticator = document.querySelector('[data-auth-method="authenticator"]');
  if (recovery && authenticator) {
    const summary = recovery.querySelector('summary');
    const code = authenticator.querySelector('#Code');
    const recoveryCode = recovery.querySelector('#RecoveryCode');
    let last = recovery.open;
    function sync() {
      // Independent native forms already submit only their own credential.
      // In enhanced mode show one method at a time and discard inactive secrets.
      authenticator.hidden = recovery.open;
      summary.textContent = recovery.open ? 'Use authenticator code instead' : 'Use a recovery code instead';
      if (last !== recovery.open) {
        if (recovery.open) code.value = '';
        else recoveryCode.value = '';
        last = recovery.open;
      }
    }
    recovery.addEventListener('toggle', sync);
    document.querySelectorAll('.validation-summary a[href="#Code"], .validation-summary a[href="#RecoveryCode"]').forEach(link => {
      link.addEventListener('click', () => { recovery.open = link.getAttribute('href') === '#RecoveryCode'; sync(); });
    });
    sync();
  }
  window.addEventListener('pageshow', () => { for (const mask of toggles) mask(); });
})();
