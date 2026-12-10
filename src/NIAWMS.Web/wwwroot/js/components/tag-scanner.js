/* U10: optional native QR detection. No automatic navigation or mutation. */
(() => {
  for (const box of document.querySelectorAll('[data-tag-scanner]')) {
    const input = document.getElementById(box.dataset.tagTarget);
    const start = box.querySelector('[data-camera-start]'), stop = box.querySelector('[data-camera-stop]');
    const video = box.querySelector('[data-camera-video]'), status = box.querySelector('[data-camera-status]');
    if (!input || !window.isSecureContext || !navigator.mediaDevices?.getUserMedia || !('BarcodeDetector' in window)) continue;
    let stream, timer, generation = 0, request;
    const halt = () => {
      generation++; clearTimeout(timer); request?.abort(); request = null;
      stream?.getTracks().forEach(t => t.stop()); stream = null;
      video.pause(); video.srcObject = null; video.hidden = true;
      start.disabled = false; stop.hidden = true;
    };
    const finish = message => { halt(); status.textContent = message; };
    start.hidden = false;
    start.addEventListener('click', async () => {
      halt(); const run = generation; start.disabled = true; stop.hidden = false;
      status.textContent = 'Opening camera…';
      try {
        const detector = new BarcodeDetector({formats:['qr_code']});
        const next = await navigator.mediaDevices.getUserMedia({video:{facingMode:{ideal:'environment'}},audio:false});
        if (run !== generation) { next.getTracks().forEach(t => t.stop()); return; }
        stream = next; video.srcObject = stream; video.hidden = false; await video.play();
        if (run !== generation) return;
        status.textContent = 'Point the camera at a NIAWMS asset label.';
        const tick = async () => {
          if (run !== generation) return;
          try {
            const codes = await detector.detect(video);
            if (run !== generation) return;
            if (codes.length > 1) { status.textContent = 'Show only one QR label at a time.'; }
            else if (codes.length === 1) {
              const payload = codes[0].rawValue;
              if (typeof payload !== 'string' || payload.length > 512) { finish('Unrecognized label. Use the printed tag.'); return; }
              status.textContent = 'Checking label…';
              const endpoint = new URL(box.dataset.resolveUrl, location.origin);
              if (endpoint.origin !== location.origin) throw new Error('Invalid resolver');
              endpoint.searchParams.set('payload', payload);
              request = new AbortController();
              const response = await fetch(endpoint, {signal:request.signal,credentials:'same-origin',cache:'no-store',redirect:'error',headers:{Accept:'application/json'}});
              if (!response.ok) throw new Error('Label unavailable');
              const result = await response.json();
              if (run !== generation) return;
              if (typeof result.tag !== 'string' || !result.tag || result.tag.length > 64) throw new Error('Invalid tag');
              input.value = result.tag;
              input.dispatchEvent(new Event('input',{bubbles:true}));
              finish('Tag read. Verify it against the equipment, then submit the lookup or match.'); input.focus(); return;
            }
            timer = setTimeout(tick, 200);
          } catch { if (run === generation) finish('Could not read or verify this label. Try again or type the printed tag.'); }
        };
        tick();
      } catch { if (run === generation) finish('Camera unavailable or permission denied. Type the printed tag instead.'); }
    });
    stop.addEventListener('click', () => { finish('Camera stopped.'); start.focus(); });
    box.closest('form')?.addEventListener('submit', halt);
    window.addEventListener('pagehide', halt);
    document.addEventListener('visibilitychange', () => { if(document.hidden) halt(); });
  }
})();
