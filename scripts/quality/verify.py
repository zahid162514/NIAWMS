#!/usr/bin/env python3
"""Current regression entry point. Offline success never means release acceptance."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import sys
import time

ROOT = Path(__file__).resolve().parents[2]
UI = ROOT / 'scripts/ui'
QUALITY = ROOT / 'scripts/quality'
UI_SUITES = ['design-foundations', 'workspace-shell', 'authentication', 'dashboard', 'data-tables', 'assets', 'catalog-setup', 'entity-picker', 'request-approval', 'custody', 'stock-transactions', 'stock-reconciliation', 'maintenance', 'administration', 'reporting', 'responsive-layout', 'transaction-recovery', 'ui-acceptance']


def run(name, command, *, report=True, timeout=180):
    start = time.monotonic()
    result = {'name': name, 'status': 'failed'}
    try:
        process = subprocess.run(command, cwd=ROOT, capture_output=True, text=True, timeout=timeout)
        if process.returncode:
            result.update(exit_code=process.returncode)
            if name == "design-foundations.browser" and "net::ERR_BLOCKED_BY_ADMINISTRATOR" in process.stderr:
                result.update(status="blocked", reason="Local HTTP navigation blocked by browser policy")
            # Print diagnostics to the local terminal, not the machine report.
            print(process.stderr[-4000:], file=sys.stderr)
        else:
            if report:
                data = json.loads(process.stdout)
                if not isinstance(data, dict) or not isinstance(data.get('passed'), int) or data['passed'] <= 0 or len(data.get('checks', [])) != data['passed']:
                    raise ValueError('invalid or empty assertion report')
                result['assertions'] = data['passed']
                result['checks'] = data['checks']
                for key in ('browser_checks', 'contrast_checks'):
                    if key in data:
                        result[key] = data[key]
            result['status'] = 'passed'
    except FileNotFoundError:
        result['status'] = 'blocked'
        result['reason'] = 'required executable unavailable'
    except (subprocess.TimeoutExpired, ValueError) as error:
        result['reason'] = type(error).__name__
    result['seconds'] = round(time.monotonic() - start, 3)
    print(f"{name}: {result['status']} ({result.get('assertions', 'n/a')} assertions)", file=sys.stderr, flush=True)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--preview', action='store_true', help='also test the running loopback compiled synthetic PreviewHost')
    parser.add_argument('--browser', action='store_true', help='also run current standalone Chromium fixtures')
    parser.add_argument('--runtime', choices=('without-sql', 'with-sql'), help='explicitly run existing PowerShell/.NET validation')
    parser.add_argument('--output', type=Path, default=ROOT / 'artifacts/quality/results.json')
    args = parser.parse_args()
    suites = []
    groups = [('foundations', range(1, 6)), ('operational-workflows', range(6, 14)), ('administration-and-quality', range(14, 19))]
    for group, numbers in groups:
        for number in numbers:
            script = UI / f'{UI_SUITES[number-1]}.test.cjs'
            item = run(script.stem, ['node', str(script)])
            item['group'] = group
            suites.append(item)
    suites.append(run('shared-interaction-utilities', ['node', str(QUALITY / 'check-js-interactions.cjs')]))
    suites.append(run('people-directory-architecture', [sys.executable, str(QUALITY / 'check-people-directory.py')]))
    suites.append(run('namespace-alignment', [sys.executable, str(QUALITY / 'check-namespace-alignment.py')]))
    suites.append(run('inventory-tool', [sys.executable, str(QUALITY / 'check-measure-codebase.py')], report=False))
    suites.append(run('verification-tool-tests', [sys.executable, str(QUALITY / 'check-verification.py')], report=False))
    if args.browser:
        for number in (1, 16, 17, 18):
            script = UI / f'{UI_SUITES[number-1]}.browser.py'
            suites.append(run(script.stem, [sys.executable, str(script)]))
    if args.preview:
        suites.append(run('compiled-preview-smoke', [sys.executable, str(QUALITY / 'check-rendered-preview.py')], timeout=300))
    if args.runtime:
        shell = shutil.which('pwsh') or shutil.which('powershell')
        if not shell or not shutil.which('dotnet'):
            suites.append({'name': 'runtime-validation', 'status': 'blocked', 'reason': 'PowerShell or .NET unavailable on PATH'})
        else:
            command = [shell, '-NoProfile', '-File', str(ROOT / 'scripts/build/validate.ps1')]
            if args.runtime == 'without-sql':
                command.append('-WithoutSql')
            suites.append(run('runtime-validation', command, report=False, timeout=1800))
    complete = all(s['status'] == 'passed' for s in suites)
    result = {'requested_checks_passed': complete, 'browser_requested': args.browser, 'preview_requested': args.preview,
              'runtime_requested': args.runtime, 'release_accepted': False,
              'scope': 'Only requested checks; no implicit SQL, real-device, load or UAT acceptance.',
              'suites': suites}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
    return 0 if complete else 1


if __name__ == '__main__':
    sys.exit(main())
