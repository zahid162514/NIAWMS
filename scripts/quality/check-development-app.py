"""Opt-in real SQL-backed localhost smoke check. Credentials remain DPAPI protected at rest.
Uses actual password/TOTP sign-in. Never exports cookies, tokens, passwords or MFA keys.
"""
import base64
import ctypes
from ctypes import wintypes
import hashlib
import hmac
import json
import os
from pathlib import Path
import time
from playwright.sync_api import sync_playwright

ORIGIN = 'https://localhost:7243'
ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / 'artifacts/quality'
OUTPUT.mkdir(parents=True, exist_ok=True)


def load_vault():
    class Blob(ctypes.Structure):
        _fields_ = [('size', wintypes.DWORD), ('data', ctypes.POINTER(ctypes.c_ubyte))]
    encrypted = (Path(os.environ['LOCALAPPDATA']) / 'Niawms/development-data/accounts.dpapi').read_bytes()
    buffer = (ctypes.c_ubyte * len(encrypted)).from_buffer_copy(encrypted)
    source = Blob(len(encrypted), buffer)
    result = Blob()
    crypt = ctypes.WinDLL('crypt32', use_last_error=True)
    crypt.CryptUnprotectData.argtypes = [ctypes.POINTER(Blob), ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, ctypes.c_void_p, wintypes.DWORD, ctypes.POINTER(Blob)]
    crypt.CryptUnprotectData.restype = wintypes.BOOL
    if not crypt.CryptUnprotectData(ctypes.byref(source), None, None, None, None, 0, ctypes.byref(result)):
        raise RuntimeError('Cannot unlock the local Windows development account store')
    try:
        return json.loads(ctypes.string_at(result.data, result.size))
    finally:
        ctypes.memset(result.data, 0, result.size)
        kernel = ctypes.WinDLL('kernel32')
        kernel.LocalFree.argtypes = [ctypes.c_void_p]
        kernel.LocalFree(ctypes.cast(result.data, ctypes.c_void_p))


def totp(key):
    secret = base64.b32decode(key + '=' * ((-len(key)) % 8))
    digest = hmac.new(secret, (int(time.time()) // 30).to_bytes(8, 'big'), hashlib.sha1).digest()
    offset = digest[-1] & 15
    return f'{(int.from_bytes(digest[offset:offset + 4], "big") & 0x7fffffff) % 1000000:06d}'


vault = load_vault()
if not vault['Complete']:
    raise RuntimeError('Finish the synthetic dataset before checking the live app')
checks = []
failures = []


def check(name, condition):
    checks.append({'name': name, 'passed': bool(condition)})
    if not condition:
        failures.append(name)


def secret_fill(locator, value):
    try:
        locator.fill(value)
    except Exception:
        raise RuntimeError('Secret field interaction failed; private diagnostics suppressed') from None


def safe_post(context, path, payload):
    try:
        return context.request.post(ORIGIN + path, form=payload, max_redirects=0)
    except Exception:
        raise RuntimeError('Local form request failed; private request diagnostics suppressed') from None


roles = [
    ('demo.admin', ['/Admin/Accounts', '/Admin/Organization', '/Admin/Audit'], ['/stock', '/assets']),
    ('demo.manager', ['/reports', '/assets', '/catalog', '/locations', '/stock', '/stock/movements', '/stock/counts', '/stock/adjustments', '/requests?mine=false', '/custody', '/maintenance', '/reports/reconciliation'], ['/Admin/Accounts']),
    ('demo.operator', ['/reports', '/assets', '/stock', '/stock/movements', '/stock/counts', '/stock/adjustments', '/custody/approved', '/maintenance'], ['/Admin/Accounts', '/reports/reconciliation']),
    ('demo.approver.1', ['/reports', '/assets', '/requests/queue', '/requests', '/custody', '/maintenance'], ['/stock', '/Admin/Accounts']),
    ('demo.employee', ['/reports', '/assets', '/catalog', '/requests', '/custody'], ['/stock', '/Admin/Accounts', '/requests/queue']),
    ('demo.auditor', ['/reports', '/assets', '/stock', '/stock/movements', '/requests?mine=false', '/custody', '/maintenance', '/reports/reconciliation'], ['/Admin/Accounts']),
]

with sync_playwright() as playwright:
    browser = playwright.chromium.launch(executable_path=os.environ.get('NIAWMS_CHROME'), headless=True)
    for index, (name, allowed, denied) in enumerate(roles):
        started = time.monotonic()
        account = vault['Accounts'][name]
        context = browser.new_context(ignore_https_errors=True, viewport={'width': 1280, 'height': 900})
        external = []
        page_errors = []
        resource_errors = []

        def route_request(route):
            if route.request.url.startswith(ORIGIN + '/'):
                route.continue_()
            else:
                external.append(True)
                route.abort()

        context.route('**/*', route_request)
        page = context.new_page()
        page.on('pageerror', lambda error: page_errors.append(True))
        page.on('response', lambda response: resource_errors.append(response.status) if response.request.resource_type in ('stylesheet', 'script', 'font') and response.status >= 400 else None)
        response = page.goto(ORIGIN + '/Account/Login', wait_until='load')
        check(name + ': login available', response.status == 200)
        page.locator('#UserName').fill(name)
        secret_fill(page.locator('#Password'), account['Password'])
        with page.expect_navigation(wait_until='load'):
            page.get_by_role('button', name='Sign in', exact=False).click()
        check(name + ': real MFA challenge', '/Account/Mfa' in page.url)
        secret_fill(page.locator('#Code'), totp(account['AuthenticatorKey']))
        with page.expect_navigation(wait_until='load'):
            page.get_by_role('button', name='Verify authenticator code', exact=True).click()
        check(name + ': password and TOTP sign-in completed', '/Account/' not in page.url)
        for path in allowed:
            response = page.goto(ORIGIN + path, wait_until='load')
            check(name + ' ' + path + ': authorized rendered page', response.status == 200 and page.locator('main h1').count() == 1 and '/Account/' not in page.url)
            check(name + ' ' + path + ': security headers', bool(response.headers.get('content-security-policy')) and response.headers.get('x-content-type-options') == 'nosniff')
        for path in denied:
            response = page.goto(ORIGIN + path, wait_until='load')
            check(name + ' ' + path + ': forbidden', response.status == 403)
        if name == 'demo.manager':
            page.goto(ORIGIN + '/reports', wait_until='load')
            page.screenshot(path=str(OUTPUT / 'development-dashboard-desktop.png'), full_page=True)
            page.set_viewport_size({'width': 390, 'height': 844})
            page.goto(ORIGIN + '/assets', wait_until='load')
            check('populated assets: mobile document reflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
            page.screenshot(path=str(OUTPUT / 'development-assets-mobile.png'), full_page=True)
        if name == 'demo.operator':
            item = vault['Steps']['DEMO-I017']
            location = vault['Steps']['DEMO-B01-01']
            page.goto(f'{ORIGIN}/stock/receive?itemId={item}&locationId={location}', wait_until='load')
            page.locator('#Quantity').fill('3')
            page.locator('#Reference').fill('SYNTHETIC browser receipt')
            payload = page.locator('form.stock-transaction-form').evaluate('(form) => Object.fromEntries(new FormData(form))')
            with page.expect_navigation(wait_until='load'):
                page.get_by_role('button', name='Post receipt', exact=True).click()
            posted_url = page.url
            check('SQL-backed receipt posts through real MVC form', '/stock/movements/' in posted_url and page.get_by_text('SYNTHETIC browser receipt', exact=False).count() > 0)
            replay = safe_post(context, '/stock/receive', payload)
            check('same browser receipt key replays its saved result', replay.status == 302 and ORIGIN + replay.headers.get('location', '') == posted_url)
            bad = dict(payload)
            bad.pop('__RequestVerificationToken', None)
            rejection = safe_post(context, '/stock/receive', bad)
            check('stock POST without antiforgery token is rejected', rejection.status == 400)
        check(name + ': scripts/assets stay local and load without errors', not external and not page_errors and not resource_errors)
        context.close()
        # Preserve the application's normal login rate limit; never disable it for the check.
        if index < len(roles) - 1:
            time.sleep(max(0, 22 - (time.monotonic() - started)))
    browser.close()

result = {'passed': len(checks) - len(failures), 'failed': len(failures), 'checks': checks, 'failures': failures,
          'scope': 'Synthetic SQL-backed localhost app with real password/TOTP, scoped reads, receipt/replay and CSRF checks; not pilot acceptance.'}
(OUTPUT / 'development-app-smoke.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
print(json.dumps({'passed': result['passed'], 'failed': result['failed'], 'failures': failures}))
raise SystemExit(bool(failures))
