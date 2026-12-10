"""Standalone acceptance fixture using current CSS/JS and bundled font, not MVC/SQL."""
import json, re
from pathlib import Path
from playwright.sync_api import sync_playwright
from browser_fixture import inline_resources, launch_chromium, create_checks
root=Path(__file__).resolve().parents[2]; web=root/'src/NIAWMS.Web/wwwroot'
html=Path(__file__).with_name('ui-acceptance.fixture.html').read_text(encoding='utf-8').replace('__OPTIONS__',''.join(f'<option value="{i}"{" selected" if i==1 else ""}>Item {i:03d}</option>' for i in range(1,501)))
html=inline_resources(html, embed_font=True)
checks, check = create_checks()
# Token-level contrast verification, distinct from a page-level accessibility audit.
colors=dict(re.findall(r'(--[\w-]+):\s*(#[0-9a-fA-F]{6})(?:;|\s)',(web/'css/core/foundation.css').read_text(encoding='utf-8')))
def luminance(color):
    rgb=[int(color[i:i+2],16)/255 for i in (1,3,5)]
    linear=[v/12.92 if v<=0.04045 else ((v+0.055)/1.055)**2.4 for v in rgb]
    return sum(v*w for v,w in zip(linear,(.2126,.7152,.0722)))
for fg,bg,minimum in [('ink','surface',4.5),('muted','surface',4.5),('muted','canvas',4.5),('muted','surface-soft',4.5),('on-primary','primary',4.5),('on-primary','danger',4.5),('sidebar-muted','sidebar',4.5),('sidebar-text','sidebar-active',4.5),('accent','sidebar',4.5),('success','success-bg',4.5),('warning','warning-bg',4.5),('danger','danger-bg',4.5),('control-border','surface',3),('focus','surface',3)]:
    a,b=sorted([luminance(colors['--'+fg]),luminance(colors['--'+bg])]);ratio=(b+.05)/(a+.05)
    check(f'Token contrast {fg}/{bg}: {ratio:.2f}:1',ratio>=minimum)
with sync_playwright() as pw:
    b=launch_chromium(pw)
    page=b.new_page(viewport={'width':1280,'height':900}); errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    page.set_content(html,timeout=10000)
    page.evaluate('document.fonts.ready')
    check('Bundled Inter font loaded',page.evaluate("[...document.fonts].some(f=>f.family.includes('Niawms Inter')&&f.status==='loaded')"))
    page.keyboard.press('Tab');check('Skip link is first keyboard stop',page.locator('.skip').evaluate('(e)=>e===document.activeElement'))
    page.keyboard.press('Enter');check('Skip link focuses main landmark',page.locator('#main').evaluate('(e)=>e===document.activeElement'))
    check('Hidden/inert validation links removed',page.locator('.validation-summary a').count()==1)
    page.locator('.validation-summary a').click();check('Validation opens disclosure and focuses field',page.locator('#Reason').evaluate('(e)=>e===document.activeElement && e.closest("details").open'))
    select=page.locator('#ItemId');search=page.locator('#ItemId-lookup');status=page.locator('#ItemId-lookup-status')
    page.evaluate('''()=>{window.optionMutations=0;window.statusMutations=0;new MutationObserver(r=>window.optionMutations+=r.length).observe(document.querySelector('#ItemId'),{childList:true});new MutationObserver(r=>window.statusMutations+=r.length).observe(document.querySelector('#ItemId-lookup-status'),{childList:true});}''')
    search.fill('Item');check('Identical 500-option filter performs no DOM mutation',page.evaluate('window.optionMutations===0 && window.statusMutations===0'))
    search.fill('Item 500');check('Filter preserves selection and matching option',select.locator('option').count()==3 and select.input_value()=='1')
    select.select_option('500');check('Changing selection drops formerly pinned option',select.locator('option').count()==2 and select.input_value()=='500')
    search.fill('missing');check('No results retains selected value',select.locator('option').count()==2 and 'Current selection retained' in status.inner_text())
    search.fill('');check('Clear restores 500 choices and selection',select.locator('option').count()==501 and select.input_value()=='500')
    check('Only native selected value is submitted',page.evaluate("Array.from(new FormData(document.querySelector('form')).entries()).length===1 && new FormData(document.querySelector('form')).get('ItemId')==='500'"))
    search.press('Enter');check('Enter focuses native selector',select.evaluate('(e)=>e===document.activeElement'))
    page.evaluate('()=>{window.printCalls=0;window.print=()=>{window.printCalls++}}')
    btn=page.locator('[data-print]');check('Print button revealed with handler',btn.is_visible());btn.click();check('Print calls native browser API once',page.evaluate('window.printCalls===1'))
    btn.evaluate('(e)=>{e.disabled=true;e.dispatchEvent(new MouseEvent("click",{bubbles:true}))}');check('Disabled print cannot invoke API',page.evaluate('window.printCalls===1'))
    for w,h in [(320,640),(390,844),(768,900),(1280,900)]:
        page.set_viewport_size({'width':w,'height':h});check(f'No document horizontal overflow {w}x{h}',page.evaluate('document.documentElement.scrollWidth<=innerWidth+1'))
    page.emulate_media(forced_colors='active',reduced_motion='reduce');nav=page.locator('.sidebar .nav-link').first;nav.focus()
    check('Forced-colors active navigation retains outline',nav.evaluate('(e)=>getComputedStyle(e).outlineStyle==="solid" && parseFloat(getComputedStyle(e).outlineWidth)>=2'))
    check('Forced-colors focus removes decorative shadow',nav.evaluate('(e)=>getComputedStyle(e).boxShadow==="none"'))
    check('Reduced-motion transition disabled',btn.evaluate('(e)=>getComputedStyle(e).transitionDuration==="0s"'))
    check('No page script errors',not errors)
    ctx=b.new_context(java_script_enabled=False,viewport={'width':390,'height':844});fallback=ctx.new_page();fallback.set_content(html,timeout=10000)
    check('No-JS print hidden and browser instructions shown',not fallback.locator('[data-print]').is_visible() and fallback.locator('noscript p').is_visible())
    check('No-JS native select intact',fallback.locator('#ItemId option').count()==501 and fallback.locator('#ItemId').is_enabled())
    ctx.close();b.close()
print(json.dumps({'passed':len(checks),'contrast_checks':14,'browser_checks':len(checks)-14,'scope':'Token contrast plus standalone Chromium with actual source CSS/JS and embedded local font; not compiled MVC, device or SQL acceptance.','checks':checks},indent=2))
