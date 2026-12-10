"""Shared setup for standalone browser fixtures; never a compiled MVC substitute."""
import base64
import os
from pathlib import Path
import re
import shutil

WEB = Path(__file__).resolve().parents[2] / 'src/NIAWMS.Web/wwwroot'


def inline_resources(html, *, embed_font=False):
    font_path = '/fonts/inter/InterVariable.v4.1.woff2'
    font = base64.b64encode((WEB / font_path.lstrip('/')).read_bytes()).decode() if embed_font else None

    def stylesheet(match):
        css = (WEB / match[1]).read_text(encoding='utf-8')
        if font is not None:
            css = css.replace(font_path, 'data:font/woff2;base64,' + font)
        return '<style>' + css + '</style>'

    def script(match):
        js = (WEB / match[1]).read_text(encoding='utf-8')
        return '<script>document.addEventListener("DOMContentLoaded",()=>{' + js + '});</script>'

    html = re.sub(r'<link rel="stylesheet" href="/([^"]+)">', stylesheet, html)
    return re.sub(r'<script defer src="/([^"]+)"></script>', script, html)


def launch_chromium(playwright):
    return playwright.chromium.launch(
        executable_path=os.getenv('NIAWMS_CHROME') or shutil.which('chromium'),
        args=['--no-sandbox', '--disable-dev-shm-usage'], timeout=10000)


def create_checks():
    checks = []

    def check(name, condition):
        if not condition:
            raise AssertionError(name)
        checks.append(name)

    return checks, check
