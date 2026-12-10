/* U11: exact thousandth-unit previews; never a substitute for server posting. */
(() => {
  const shared = globalThis.NiawmsInteractions;
  if (!shared) return; // Native submission remains available if enhancement fails to load.
  const { maximum, parse, format: display, valid: validQuantity } = shared.quantity;
  for (const preview of document.querySelectorAll('[data-stock-preview]')) {
    const form=preview.closest('form'), quantity=form?.querySelector('[name="Quantity"]');
    if(!quantity || quantity.disabled || quantity.matches?.(":disabled")) continue;
    const {mode,unit,itemId,previewUrl}=preview.dataset, source=parse(preview.dataset.balance);
    const transfer=mode==='transfer', to=form.querySelector('[name="ToId"]');
    const message=preview.querySelector('[data-stock-message]');
    const destinationStatus=preview.querySelector('[data-destination-status]');
    const refresh=preview.querySelector('[data-destination-refresh]');
    let destination = null;
    const latest = shared.latestRead();
    function put(key,value){const node=preview.querySelector(`[data-${key}]`);if(node)node.textContent=value;}
    function update(){
      const q=parse(quantity.value), valid=validQuantity(q,unit,'positive');
      const delta=valid?(mode==='receive'?q:-q):null;
      const after=source!==null&&delta!==null?source+delta:null;
      const destAfter=transfer&&destination!==null&&valid?destination+q:null;
      put('source-change',delta===null?'—':display(delta,unit,true));
      put('source-after',after===null?'—':display(after,unit));
      put('destination-before',destination===null?'—':display(destination,unit));
      put('destination-change',transfer&&valid?display(q,unit,true):'—');
      put('destination-after',destAfter===null?'—':display(destAfter,unit));
      let text='Enter a quantity to estimate the change.', warn=false;
      if(quantity.value&&!valid){text=unit==='EA'?'Enter a positive whole quantity within the supported range.':'Enter a positive quantity with up to three decimal places within the supported range.';warn=true;}
      else if(after!==null&&after<0n){text='Estimated source stock is insufficient. Review the quantity; the server checks the latest balance.';warn=true;}
      else if((after!==null&&after>maximum)||(destAfter!==null&&destAfter>maximum)){text='Estimated balance exceeds the supported limit. Review the quantity.';warn=true;}
      else if(valid&&transfer&&destination===null){text='Destination estimate unavailable. The server will validate both locations before posting.';}
      else if(valid){text='Estimate only. No stock has changed yet.';}
      if(message.textContent!==text)message.textContent=text;
      message.classList.toggle('stock-preview-warning',warn);
    }
    async function loadDestination(){
      const id = latest.invalidate();
      destination = null; update();
      if(!to?.value){refresh.disabled=false;destinationStatus.textContent='Select a destination to see its current balance.';refresh.hidden=true;return;}
      const controller = latest.start(id);
      refresh.hidden=false;refresh.disabled=true;
      destinationStatus.textContent='Loading destination balance…';
      try {
        const url=new URL(previewUrl,location.origin);if(url.origin!==location.origin)throw Error('Invalid URL');
        url.searchParams.set('itemId',itemId);url.searchParams.set('locationId',to.value);
        const result=await fetch(url,{signal:controller.signal,credentials:'same-origin',cache:'no-store',headers:{Accept:'application/json'}});
        if(!result.ok)throw Error('Balance unavailable');
        const data=await result.json();if(!latest.current(id))return;
        if(data.unit!==unit||typeof data.balance!=='string'||parse(data.balance)===null)throw Error('Invalid balance');
        destination=parse(data.balance);destinationStatus.textContent='Destination balance loaded. Refresh if needed before posting.';
      }catch(error){if(!latest.current(id))return;destinationStatus.textContent='Could not load destination balance. Refresh to try again; server validation remains available.';}
      finally{if(latest.current(id)){latest.finish(id);refresh.disabled=false;update();}}
    }
    quantity.addEventListener('input',update);quantity.addEventListener('change',update);
    if(transfer&&to&&refresh&&destinationStatus){to.addEventListener('change',loadDestination);refresh.addEventListener('click',loadDestination);loadDestination();window.addEventListener('pagehide',()=>latest.invalidate());window.addEventListener('pageshow',e=>{if(e.persisted)loadDestination();});}
    window.addEventListener('pageshow',update);update();
  }
  for(const group of document.querySelectorAll('[data-recipient]')){
    const employee=group.querySelector('[name="RecipientEmployeeId"]'), department=group.querySelector('[name="RecipientDepartmentId"]');
    const eField=group.querySelector('[data-recipient-employee]'),dField=group.querySelector('[data-recipient-department]');
    const modes=group.querySelector('[data-recipient-modes]'), radios=Array.from(modes.querySelectorAll('input'));
    if(employee.disabled||department.disabled||employee.matches?.(":disabled"))continue;
    modes.hidden=false;
    function set(mode){
      // Don't discard a previously selected recipient; only the active select is submitted.
      eField.hidden=mode==='department';dField.hidden=mode==='employee';
      employee.disabled=eField.hidden;department.disabled=dField.hidden;
      employee.required=mode==='employee';department.required=mode==='department';
      for(const radio of radios)radio.checked=radio.value===mode;
    }
    function restore(){const choice=radios.find(r=>r.checked)?.value;
      if(choice)set(choice);else set(employee.value&&!department.value?'employee':department.value&&!employee.value?'department':'');}
    for(const radio of radios)radio.addEventListener('change',()=>set(radio.value));
    employee.addEventListener('change',()=>{if(employee.value&&!department.value)set('employee');});
    department.addEventListener('change',()=>{if(department.value&&!employee.value)set('department');});
    window.addEventListener('pageshow',restore);restore();
  }
})();
