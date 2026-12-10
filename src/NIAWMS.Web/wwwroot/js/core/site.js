document.querySelectorAll('.nav-disclosure, .preview-controls').forEach(disclosure => {
  disclosure.addEventListener('keydown', event => {
    if (event.key === 'Escape' && disclosure.open) {
      disclosure.open = false;
      disclosure.querySelector('summary').focus();
    }
  });
  disclosure.addEventListener('focusout', event => {
    if (event.relatedTarget && !disclosure.contains(event.relatedTarget)) disclosure.open = false;
  });
});
document.querySelectorAll('.validation-summary a[href^="#"]').forEach(link => {
  const target = document.getElementById(link.getAttribute('href').slice(1));
  // Some domain-level errors are not associated with a visible input. Never send
  // the user to an absent or hidden field; keep the error text instead.
  if (!target || target.matches('input[type="hidden"], :disabled') || target.closest('[hidden], [inert]')) {
    link.replaceWith(document.createTextNode(link.textContent));
    return;
  }
  link.addEventListener('click', event => {
    for (let parent = target.parentElement; parent; parent = parent.parentElement) {
      if (parent instanceof HTMLDetailsElement) parent.open = true;
    }
    event.preventDefault();
    if (target.matches(':disabled') || target.closest('[hidden], [inert]') || !target.getClientRects().length) return;
    target.focus();
    target.scrollIntoView({block:'nearest'});
  });
});
const validation = [...document.querySelectorAll('[data-focus-on-load]')].find(e => e.getClientRects().length && e.textContent.trim());
if (validation) validation.focus();
// The button is not actionable until this handler is installed; native browser print remains available.
document.querySelectorAll('[data-print]').forEach(button => {
  button.addEventListener('click', () => { if (!button.disabled) window.print(); });
  button.hidden = false;
});
