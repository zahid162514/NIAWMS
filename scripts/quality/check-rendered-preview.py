#!/usr/bin/env python3
"""Opt-in browser smoke test against the separately launched synthetic PreviewHost.
No business mutations; role selection changes only the synthetic session.
"""
import json
from pathlib import Path
import sys
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'ui'))
from browser_fixture import launch_chromium, create_checks

ORIGIN = 'https://localhost:7343'
checks, check = create_checks()
roles = ('WarehouseOperator', 'WarehouseManager', 'Employee', 'DepartmentManager', 'Auditor')
with sync_playwright() as pw:
    browser = launch_chromium(pw)
    for role in roles:
        context = browser.new_context(ignore_https_errors=True, viewport={'width': 1280, 'height': 900})
        # Fixed loopback preview origin only; reject external requests.
        external = []
        def route_request(route):
            url = urlsplit(route.request.url)
            if url.scheme in ('data', 'blob') or (url.scheme, url.netloc) == ('https', 'localhost:7343'):
                route.continue_()
            else:
                external.append(True)
                route.abort()
        context.route('**/*', route_request)
        page = context.new_page()
        errors = []
        page.on('pageerror', lambda e: errors.append(str(e)))
        response = page.goto(ORIGIN + '/preview', wait_until='load')
        check(f'{role}: synthetic preview available', response.status == 200 and page.locator('.preview-controls #preview-role').count() == 1)
        page.locator('.preview-controls summary').click()
        page.locator('#preview-role').select_option(role)
        with page.expect_navigation(wait_until='load'):
            page.locator('.preview-controls button').click()
        routes = ['/assets', '/reports']
        if role in ('WarehouseOperator', 'WarehouseManager', 'Auditor'):
            routes.extend(['/stock', '/stock/movements'])
        for width, height in ((320, 800), (390, 844), (1280, 900)):
            page.set_viewport_size({'width': width, 'height': height})
            for path in routes:
                response = page.goto(ORIGIN + path, wait_until='load')
                check(f'{role} {path} {width}: rendered route', response.status == 200 and page.locator('main h1').count() == 1 and page.url == ORIGIN + path)
                check(f'{role} {path} {width}: document reflow', page.evaluate('document.documentElement.scrollWidth <= innerWidth + 1'))
        check(f'{role}: no script errors or external requests', not errors and not external)
        context.close()
    browser.close()
print(json.dumps({'passed': len(checks), 'checks': checks, 'scope': 'Compiled synthetic preview; not production identity, SQL, physical device or UAT acceptance.'}, indent=2))
