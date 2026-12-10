#!/usr/bin/env python3
"""Check physical namespace ownership; EF entity exceptions are deliberate."""
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]
EXCEPTIONS = {
    'src/NIAWMS.Domain/Requests/ApprovalDecision.cs',
    'src/NIAWMS.Domain/Requests/EquipmentRequest.cs',
    'src/NIAWMS.Domain/Custody/AssetCustody.cs',
    'src/NIAWMS.Domain/Custody/Checkout.cs',
    'src/NIAWMS.Domain/Custody/ReturnRecord.cs',
}
RETIRED = re.compile(r'\bNIAWMS\.(?:Application\.EquipmentOperations|Infrastructure\.EquipmentOperations|Web\.Presentation)\b')
checks = []

def check(name, condition):
    if not condition:
        raise AssertionError(name)
    checks.append(name)

for path in sorted((ROOT / 'src').rglob('*.cs')):
    if any(x in path.parts for x in ('bin', 'obj')):
        continue
    rel = path.relative_to(ROOT)
    source = path.read_text(encoding='utf-8-sig')
    match = re.search(r'^namespace\s+([\w.]+)\s*[;{]', source, re.M)
    if not match:
        # Top-level Program has no declared namespace.
        check(f'{rel.as_posix()}: intentional top-level entry point', rel.as_posix() in {'src/NIAWMS.Web/Program.cs', 'src/NIAWMS.Infrastructure/Properties/AssemblyInfo.cs'})
        continue
    expected = 'NIAWMS.Domain.EquipmentOperations' if rel.as_posix() in EXCEPTIONS else '.'.join(rel.parts[1:-1])
    check(f'{rel.as_posix()}: namespace ownership', match[1] == expected)
for folder in ('src', 'tests', 'tools'):
    for path in sorted((ROOT / folder).rglob('*')):
        if path.suffix not in ('.cs', '.cshtml') or any(x in path.parts for x in ('bin', 'obj')):
            continue
        source = path.read_text(encoding='utf-8-sig')
        check(f'{path.relative_to(ROOT).as_posix()}: no retired namespaces', not RETIRED.search(source))
for path in sorted(EXCEPTIONS):
    check(f'{path}: persisted entity exception exists', (ROOT / path).is_file())
print(json.dumps({'passed': len(checks), 'checks': checks}))
