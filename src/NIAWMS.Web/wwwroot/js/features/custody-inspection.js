/* U10: advisory inspection preview; server validates and posts the transaction. */
(() => {
  for(const form of document.querySelectorAll('[data-return-inspection]')) {
    const condition=form.querySelector('[name="ConditionIn"]'), inspection=form.querySelector('[name="Inspection"]');
    const missing=form.querySelector('[name="MissingComponents"]'), label=form.querySelector('[data-missing-label]'), preview=form.querySelector('[data-inspection-preview]');
    if(!condition||!inspection||!missing||!label||!preview) continue;
    const update=()=>{
      missing.required=condition.value==='MissingComponents';
      label.textContent=missing.required?'Missing components (required)':'Missing components (if any)';
      const unsafe=['Damaged','MissingComponents'].includes(condition.value)||missing.value.trim()!=='';
      const mismatch=unsafe&&inspection.value==='Passed';
      inspection.setCustomValidity(mismatch?'Damage or missing components require a failed inspection.':'');
      preview.classList.toggle('feedback--warning',unsafe||inspection.value==='Failed');
      preview.textContent=mismatch?'The selected condition cannot pass inspection. Correct the inspection outcome.':unsafe||inspection.value==='Failed'?'If accepted, this return requires fault recording and preserves service restrictions.':condition.value&&inspection.value?'A healthy return closes custody but does not clear an existing service hold.':'Confirm condition and inspection to preview the result.';
    };
    for(const control of [condition,inspection,missing]) {control.addEventListener('input',update);control.addEventListener('change',update);}
    window.addEventListener('pageshow',update);update();
  }
})();
