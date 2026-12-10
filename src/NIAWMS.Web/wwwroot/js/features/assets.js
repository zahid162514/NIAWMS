/* U06: only enable the label's print action after the QR image loads. */
(() => {
  const image = document.querySelector('[data-asset-qr]');
  const print = document.querySelector('[data-print]');
  const status = document.querySelector('[data-qr-status]');
  if (!image || !print || !status) return;
  function update() {
    const ready = image.complete && image.naturalWidth > 0;
    print.disabled = !ready;
    status.hidden = ready;
    status.textContent = image.complete ? 'QR image could not load. Reload the page before printing.' : 'Loading QR code…';
  }
  image.addEventListener('load', update);
  image.addEventListener('error', update);
  window.addEventListener('pageshow', update);
  update();
})();
