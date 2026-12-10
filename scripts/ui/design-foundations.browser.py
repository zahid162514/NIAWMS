"""Local static foundation checks. Requires Python Playwright and Chromium; no MVC/SQL.
Run from repository root: python scripts/ui/design-foundations.browser.py
Optional: set NIAWMS_CHROME to a Chromium executable and NIAWMS_U01_CAPTURE_DIR to save fixture screenshots.
"""
import os, re, json, mimetypes
from pathlib import Path
from urllib.parse import urlparse, parse_qs
from playwright.sync_api import sync_playwright
from browser_fixture import launch_chromium
ROOT = Path(__file__).resolve().parents[2]
WEB = ROOT / 'src/NIAWMS.Web/wwwroot'
FIXTURE = Path(__file__).with_name('design-foundations.fixture.html')
OUT = os.getenv('NIAWMS_U01_CAPTURE_DIR')
checks = []
def check(name, condition):
    assert condition, name
    checks.append(name)
# All global token references resolve; component-local button properties are included.
styles = '\n'.join(p.read_text(encoding='utf-8') for p in (WEB/'css').rglob('*.css'))
refs = set(re.findall(r'var\((--[\w-]+)', styles))
defs = set(re.findall(r'(--[\w-]+)\s*:', styles))
check('All CSS custom-property references have declarations', refs <= defs)
for p in (WEB.parent/'Views').rglob('*.cshtml'):
    for tag in re.findall(r'<button\b[^>]*>', p.read_text(encoding='utf-8')):
        assert 'class="button ' in tag or 'class="nav-link sign-out"' in tag, (p, tag)
check('All Razor buttons explicitly select shared or navigation styling', True)
def rgb(hexcolor): return tuple(int(hexcolor[i:i+2],16)/255 for i in (1,3,5))
def lum(h): return sum(v*w for v,w in zip((x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in rgb(h)),(.2126,.7152,.0722)))
def contrast(a,b): return (max(lum(a),lum(b))+.05)/(min(lum(a),lum(b))+.05)
tokens=dict(re.findall(r'(--[\w-]+):\s*(#[0-9a-fA-F]{6})(?:;|\s)',(WEB/'css/core/foundation.css').read_text(encoding='utf-8')))
for fg,bg,threshold in [('ink','surface',4.5),('muted','surface',4.5),('muted','canvas',4.5),('muted','surface-soft',4.5),('on-primary','primary',4.5),('on-primary','danger',4.5),('sidebar-muted','sidebar',4.5),('sidebar-text','sidebar-active',4.5),('accent','sidebar',4.5),('success','success-bg',4.5),('warning','warning-bg',4.5),('danger','danger-bg',4.5),('control-border','surface',3),('focus','surface',3)]:
    ratio=contrast(tokens['--'+fg],tokens['--'+bg]);check(f'Contrast {fg}/{bg}: {ratio:.2f}:1',ratio>=threshold)
with sync_playwright() as pw:
    browser=launch_chromium(pw)
    posts=[]
    def route(r):
        path=urlparse(r.request.url).path
        if path=='/submit':
            posts.append(parse_qs(r.request.post_data or ''));r.fulfill(status=200,body='Fixture response');return
        file=FIXTURE if path=='/' else WEB/path.lstrip('/')
        if file.is_file(): r.fulfill(path=str(file),content_type=mimetypes.guess_type(file)[0] or 'application/octet-stream')
        else: r.fulfill(status=404,body='Not found')
    page=browser.new_page(viewport={'width':1440,'height':1000})
    page.route('http://127.0.0.1:8765/**',route)
    errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
    for width in (320,375,390,768,1024,1440):
        page.set_viewport_size({'width':width,'height':1000});page.goto('http://127.0.0.1:8765/');page.evaluate('document.fonts.ready')
        check(f'No horizontal overflow at {width}px',page.evaluate('document.documentElement.scrollWidth <= innerWidth+1'))
        check(f'Button target >=44px at {width}px',page.locator('#primary').bounding_box()['height']>=44)
        check(f'Title scale at {width}px',page.locator('h1').evaluate('(e)=>getComputedStyle(e).fontSize')==('24px' if width<768 else '30px'))
        if OUT and width in (390,1440):
            Path(OUT).mkdir(parents=True,exist_ok=True);page.screenshot(path=str(Path(OUT)/f'u01-fixture-{width}.png'),full_page=True)
    check('Disabled input visual state',page.locator('#DisabledInput').evaluate('(e)=>getComputedStyle(e).backgroundColor')=='rgb(237, 240, 243)')
    check('Primary button palette',page.locator('#primary').evaluate('(e)=>getComputedStyle(e).backgroundColor')=='rgb(39, 51, 66)')
    check('Secondary button palette',page.locator('#secondary').evaluate('(e)=>getComputedStyle(e).backgroundColor')=='rgb(255, 255, 255)')
    check('Destructive button palette',page.locator('#danger').evaluate('(e)=>getComputedStyle(e).backgroundColor')=='rgb(180, 35, 24)')
    check('Missing validation target rendered as plain text',page.locator('a[href="#Missing"]').count()==0)
    page.locator('a[href="#AssetId"]').click();check('Validation link focuses group',page.evaluate('document.activeElement.id')=='AssetId')
    page.get_by_role('button',name='Reject request').click();check('Native validation prevents invalid submission',len(posts)==0 and page.locator('.form-pending').inner_text()=='')
    page.locator('input[value="CAM-001"]').check();page.locator('#Purpose').fill('Synthetic test')
    with page.expect_request(lambda req:req.url.endswith('/submit')): page.get_by_role('button',name='Reject request').click()
    page.wait_for_function('document.querySelector(".form-pending").textContent === "Submitting…"')
    check('Pending state is announced',page.locator('.form-pending').get_attribute('role')=='status')
    check('Selected button retains native enabled state',page.locator('button[value=false]').evaluate('(e)=>!e.disabled && e.getAttribute("aria-disabled")==="true"'))
    page.evaluate('document.querySelector("#editor").requestSubmit(document.querySelector("button[value=true]"))')
    page.wait_for_timeout(150)
    check('Second submission is blocked',len(posts)==1)
    check('Original submitter, version, operation key and CSRF field retained',posts[0]['Approve']==['false'] and posts[0]['OperationKey']==['test-only-key'] and posts[0]['Version']==['test-version'] and posts[0]['__RequestVerificationToken']==['fixture-only-token'])
    page.evaluate('window.dispatchEvent(new PageTransitionEvent("pageshow",{persisted:true}))')
    check('Back/forward restoration clears pending state',page.locator('.form-pending').inner_text()=='' and page.locator('button[value=false]').get_attribute('aria-disabled') is None)
    check('No browser JavaScript errors',not errors)
    nojs=browser.new_context(java_script_enabled=False);p=nojs.new_page();p.route('http://127.0.0.1:8765/**',route);p.goto('http://127.0.0.1:8765/')
    p.locator('input[value="CAM-001"]').check();p.locator('#Purpose').fill('Native fallback')
    with p.expect_response(lambda response:response.url.endswith('/submit')): p.get_by_role('button',name='Approve request').click()
    p.wait_for_timeout(100);check('No-JS native form submission works',len(posts)==2 and posts[-1]['Approve']==['true'])
    browser.close()
print(json.dumps({'passed':len(checks),'checks':checks,'scope':'Static HTML fixture using production CSS and JS; not MVC or SQL acceptance.'},indent=2))
