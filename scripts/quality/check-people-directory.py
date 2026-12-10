#!/usr/bin/env python3
"""Source-level architecture guard; compiled and behavioral tests remain mandatory."""
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]
APP = ROOT / 'src/NIAWMS.Application'
checks = []


def check(name, condition):
    if not condition:
        raise AssertionError(name)
    checks.append(name)


contract = (APP / 'Organization/IPeopleDirectory.cs').read_text()
check('focused directory interface', bool(re.search(r'public interface IPeopleDirectory\s*\{\s*Task<RequestPerson\?> PersonAsync\(Guid userId\);\s*\}', contract)))
request = (APP / 'Requests/IRequestStore.cs').read_text()
check('request store retains inherited lookup', 'IPeopleDirectory' in request and 'PersonAsync(' not in request)
for file in ('Maintenance/MaintenanceService.cs', 'Reporting/ReportingQueries.cs', 'Import/PilotImporter.cs'):
    source = (APP / file).read_text()
    check(file + ' depends on directory only', 'IPeopleDirectory people' in source and 'IRequestStore' not in source)
    check(file + ' uses personnel lookup', 'people.PersonAsync(' in source)
for file in ('Requests/RequestService.cs', 'Custody/CustodyService.cs'):
    check(file + ' retains request workflow', 'IRequestStore' in (APP / file).read_text())
for file, lifetime in (('src/NIAWMS.Infrastructure/DependencyInjection.cs', 'Scoped'), ('tools/NIAWMS.PreviewHost/Program.cs', 'Singleton')):
    source = (ROOT / file).read_text()
    check(file + ' aliases existing store with matching lifetime', bool(re.search(r'Add' + lifetime + r'<(?:[\w.]+\.)?IPeopleDirectory>\(s\s*=>\s*s.GetRequiredService<(?:[\w.]+\.)?IRequestStore>\(\)\)', source)))
print(json.dumps({'passed': len(checks), 'checks': checks}))
