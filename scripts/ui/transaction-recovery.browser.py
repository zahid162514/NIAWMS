"""Standalone Chromium fixture: actual JS/CSS, not compiled Razor or SQL."""
import json
from pathlib import Path
from playwright.sync_api import sync_playwright
from browser_fixture import inline_resources, launch_chromium, create_checks
root=Path(__file__).resolve().parents[2]; web=root/'src/NIAWMS.Web/wwwroot'
html=Path(__file__).with_name('transaction-recovery.fixture.html').read_text(encoding='utf-8')
html=inline_resources(html, embed_font=False)
checks, check = create_checks()
with sync_playwright() as pw:
    b=launch_chromium(pw)
    page=b.new_page(viewport={'width':320,'height':640}); errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.set_content(html,timeout=5000)
    check('Summary receives focus',page.locator('.validation-summary').evaluate('(e)=>e===document.activeElement'))
    check('Missing and hidden target links removed',page.locator('.validation-summary a').count()==1)
    page.locator('a[href="#Reason"]').click();check('Linked field opens details and receives focus',page.locator('#Reason').evaluate('(e)=>e===document.activeElement && e.closest("details").open'))
    check('Field error description preserved',page.locator('#Reason').get_attribute('aria-describedby')=='Reason-error')
    check('Native required validation blocks empty submit',page.locator('form').evaluate('(e)=>!e.checkValidity()'))
    page.locator('#Reason').fill('Test review');
    # Synthetic submit tests actual browser event listeners without navigation or backend.
    page.evaluate('''()=>{const f=document.querySelector('form'),b=f.querySelector('button');window.first=new SubmitEvent('submit',{bubbles:true,cancelable:true,submitter:b});f.dispatchEvent(window.first)}''')
    check('Pending status visible',page.locator('.form-pending').inner_text()=='Submitting…')
    check('Named action remains in native FormData',page.evaluate('''()=>{const f=document.querySelector('form');return new FormData(f,f.querySelector('button')).get('Approve')==='false'&&new FormData(f).get('OperationKey')==='example-key'}'''))
    check('Duplicate submission blocked',page.evaluate('''()=>{const f=document.querySelector('form');return !f.dispatchEvent(new SubmitEvent('submit',{cancelable:true,submitter:f.querySelector('button')}))}'''))
    page.evaluate("window.dispatchEvent(new Event('pageshow'))")
    check('History reset restores control',page.locator('button[type=submit]').get_attribute('data-pending') is None and page.locator('.form-pending').inner_text()=='')
    check('No mobile document overflow',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    check('No script errors',not errors)
    b.close()
print(json.dumps({'passed':len(checks),'scope':'Standalone Chromium fixture, not compiled MVC or SQL.','checks':checks},indent=2))
