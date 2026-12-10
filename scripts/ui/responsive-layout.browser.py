"""Standalone browser fixture, not compiled MVC or physical device acceptance."""
import json, re
from pathlib import Path
from playwright.sync_api import sync_playwright
from browser_fixture import inline_resources, launch_chromium, create_checks
ROOT=Path(__file__).resolve().parents[2]
WEB=ROOT/'src/NIAWMS.Web/wwwroot'
FIXTURE=Path(__file__).with_name('responsive-layout.fixture.html')
checks, check = create_checks()
with sync_playwright() as pw:
    b=launch_chromium(pw)
    page=b.new_page(viewport={'width':390,'height':844})
    # Inline the actual fixture resources to avoid requiring a local HTTP server.
    # The font file is not loaded in this fixture; fallback typography is tested.
    html=inline_resources(FIXTURE.read_text(encoding='utf-8'))
    def load():
        page.set_content(html,timeout=5000)
    errors=[]; page.on('pageerror',lambda e:errors.append(str(e)))
    for w,h in [(320,640),(375,667),(390,844),(430,932),(667,375),(768,900),(1024,768),(1440,900)]:
        page.set_viewport_size({'width':w,'height':h});load()
        page.evaluate('document.fonts.ready')
        check(f'No document-wide horizontal overflow {w}x{h}',page.evaluate('document.documentElement.scrollWidth <= innerWidth+1'))
        if w<768:
            check(f'Primary touch target {w}x{h}',page.locator('button[type=submit]').bounding_box()['height']>=48)
            check(f'Lookup visible {w}x{h}',page.locator('.global-lookup').is_visible())
            check(f'Navigation positioning {w}x{h}',page.locator('.mobile-nav').evaluate('(e)=>getComputedStyle(e).position')==('relative' if h<=480 else 'sticky'))
            if h>480:
                check(f'Bottom nav initially inside viewport {w}x{h}',page.locator('.mobile-nav').evaluate('(e)=>e.getBoundingClientRect().bottom <= innerHeight+1 && e.getBoundingClientRect().top >= 0'))
            check(f'Native table semantics {w}x{h}',page.locator('table').evaluate('(e)=>getComputedStyle(e).display')=='table')
            check(f'Overflow controls visible {w}x{h}',page.locator('.table-scroll-tools').is_visible())
            check(f'Native form actions full width {w}x{h}',abs(page.locator('.form-actions button').bounding_box()['width']-page.locator('.form-actions').bounding_box()['width'])<2)
    page.set_viewport_size({'width':390,'height':844});load()
    left=page.get_by_role('button',name='Scroll columns left: Equipment register');right=page.get_by_role('button',name='Scroll columns right: Equipment register')
    check('Left at start is unavailable',left.get_attribute('aria-disabled')=='true')
    right.click();check('Right click scrolls native region',page.locator('.directory-scroll').evaluate('(e)=>e.scrollLeft')>0)
    check('Left becomes available',left.get_attribute('aria-disabled')=='false')
    left.click();check('Left returns to start',page.locator('.directory-scroll').evaluate('(e)=>e.scrollLeft')==0)
    right.focus();page.set_viewport_size({'width':1440,'height':900});page.wait_for_timeout(100)
    check('Resize hides obsolete controls',not page.locator('.table-scroll-tools').is_visible())
    check('Focus restored to table region',page.locator('.directory-scroll').evaluate('(e)=>document.activeElement===e'))
    page.emulate_media(media='print');check('Print excludes navigation and scroll tools',not page.locator('.mobile-nav').is_visible() and not page.locator('.table-scroll-tools').is_visible())
    check('No browser script errors',not errors)
    page.emulate_media(media='screen');page.set_viewport_size({'width':390,'height':844})
    page.set_content(re.sub(r'<script>.*?</script>','',html,flags=re.S))
    check('No-JS native scroll hint retained',page.locator('.directory-scroll-hint').is_visible())
    check('No-JS native submit remains enabled',page.locator('button[type=submit]').is_enabled())
    check('No-JS table scroll is still available',page.locator('.directory-scroll').evaluate('(e)=>e.scrollWidth>e.clientWidth'))
    b.close()
print(json.dumps({'passed':len(checks),'scope':'Standalone Chromium fixture using actual CSS and JS; not compiled MVC or device/SQL acceptance.','checks':checks},indent=2))
