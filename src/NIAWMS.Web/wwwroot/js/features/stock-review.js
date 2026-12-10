/* U12 advisory reconciliation; native submission and server rules are authoritative. */
(() => {
  const shared = globalThis.NiawmsInteractions;
  if (!shared) return;
  const { maximum: max, parse, format: fmt, valid: validQuantity } = shared.quantity;
  for(const panel of document.querySelectorAll('[data-review-preview]')){
    const {unit,balance,mode}=panel.dataset;const count=mode==='count',base=parse(balance,true);
    const input=panel.closest('form')?.querySelector(count?'[name="CountedQuantity"]':'[name="Quantity"]');if(!input)continue;
    const entered=panel.querySelector('[data-review-entered]'),result=panel.querySelector('[data-review-result]'),message=panel.querySelector('[data-review-message]');
    function update(){const n=parse(input.value,true);const valid=base!==null&&validQuantity(n,unit,count?'nonnegative':'correction');
      const output=valid?(count?n-base:base+n):null;entered.textContent=valid?fmt(n,unit,!count):'—';result.textContent=valid?fmt(output,unit,count):'—';
      let warning=false,text='';if(!input.value)text='Enter a quantity to preview the difference.';else if(!valid){warning=true;text=count?'Enter a nonnegative count (zero is valid), with up to three decimal places; EA requires whole units.':'Enter a nonzero signed correction with up to three decimal places; EA requires whole units.';}else if(!count&&(output<0n||output>max)){warning=true;text='Estimated balance outside the supported range. Stock will be checked again at approval.';}else if(count)text=output===0n?'No variance. Independent review is still required.':'Variance preview only. Submitting the observation does not change stock.';else text='Estimated balance if approved. Submitting the proposal does not change stock.';
      message.textContent=text;message.dataset.warning=String(warning);
    }input.addEventListener('input',update);update();
  }
  for(const button of document.querySelectorAll('[data-review-confirm]')){
    const radios=button.closest('form').querySelectorAll('[name="Approve"]');
    function update(){const choice=Array.from(radios).find(r=>r.checked&&!r.disabled);const reject=choice?.value==='false';button.textContent=!choice?'Confirm decision':reject?'Confirm rejection':'Confirm approval & post';button.classList.toggle('button--danger',reject);button.classList.toggle('button--primary',!reject);}
    for(const radio of radios)radio.addEventListener('change',update);update();
  }
})();
