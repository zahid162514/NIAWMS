#!/usr/bin/env python3
"""Opt-in read-only staging HTTP workload; no login, writes or seeding."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from html.parser import HTMLParser
import json
import math
from pathlib import Path
import ssl
import time
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPSHandler, HTTPRedirectHandler, Request

ROUTES = (('/assets', 'Equipment register'), ('/assets?term=CAM', 'Equipment register'),
          ('/stock', 'Quantity stock'), ('/stock/movements', 'Stock movements'))

class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None

class Heading(HTMLParser):
    def __init__(self):
        super().__init__()
        self.inside = False
        self.headings = []
    def handle_starttag(self, tag, attrs):
        if tag == 'h1':
            self.inside = True
            self.headings.append('')
    def handle_endtag(self, tag):
        if tag == 'h1':
            self.inside = False
    def handle_data(self, data):
        if self.inside:
            self.headings[-1] += data

def validate_origin(origin, allowed_host):
    parsed = urlsplit(origin)
    if (parsed.scheme != 'https' or parsed.netloc != allowed_host or not parsed.hostname
            or parsed.username or parsed.password or parsed.path not in ('', '/') or parsed.query or parsed.fragment):
        raise ValueError('explicit HTTPS origin and matching staging host[:port] required')
    return f'https://{parsed.netloc}'

def percentile95(samples):
    return sorted(samples)[math.ceil(.95 * len(samples)) - 1] if samples else None

def summarize(samples):
    results = {}
    for path, _ in ROUTES:
        rows = [(ms, ok) for route, ms, ok in samples if route == path]
        successful = [ms for ms, ok in rows if ok]
        results[path] = {'requests': len(rows), 'errors': len(rows) - len(successful), 'p95_ms': percentile95(successful)}
    return results

def validate_sessions(sessions, readers):
    if (not isinstance(sessions, list) or len(sessions) != readers or
            any(not isinstance(s, str) or not s.strip() or '\r' in s or '\n' in s for s in sessions)
            or len(set(sessions)) != readers):
        raise ValueError('provide one distinct authenticated Cookie header per reader')
    return sessions

def reader(origin, cookie, offset, duration):
    opener = build_opener(HTTPSHandler(context=ssl.create_default_context()), NoRedirect())
    deadline = time.monotonic() + duration
    samples = []
    index = offset
    while time.monotonic() < deadline:
        path, heading = ROUTES[index % len(ROUTES)]
        index += 1
        start = time.monotonic()
        ok = False
        try:
            req = Request(origin + path, headers={'Cookie': cookie, 'Accept': 'text/html'}, method='GET')
            with opener.open(req, timeout=10) as response:
                body = response.read(4_000_001)
                parser = Heading()
                if len(body) <= 4_000_000:
                    parser.feed(body.decode('utf-8', errors='replace'))
                    ok = response.status == 200 and heading in [' '.join(h.split()) for h in parser.headings]
        except Exception:
            # Never log response content, headers or credentials.
            pass
        samples.append((path, round((time.monotonic() - start) * 1000, 3), ok))
        if not ok:
            break
    return samples

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--origin', required=True)
    p.add_argument('--allow-host', required=True)
    p.add_argument('--sessions', type=Path, required=True, help='private local JSON array of Cookie headers; never commit')
    p.add_argument('--readers', type=int, default=20, choices=range(1, 21))
    p.add_argument('--seconds', type=int, default=300)
    p.add_argument('--assets', type=int, required=True)
    p.add_argument('--movement-lines', type=int, required=True)
    p.add_argument('--hardware', required=True, help='non-sensitive staging hardware description')
    p.add_argument('--confirm-isolated-staging', action='store_true', required=True)
    p.add_argument('--output', type=Path, default=Path('artifacts/quality/performance.json'))
    args = p.parse_args()
    if not 1 <= args.seconds <= 300 or min(args.assets, args.movement_lines) < 0:
        p.error('duration must be 1–300 seconds and dataset counts nonnegative')
    try:
        origin = validate_origin(args.origin, args.allow_host)
        sessions = validate_sessions(json.loads(args.sessions.read_text(encoding='utf-8')), args.readers)
    except (OSError, ValueError):
        p.error('invalid staging origin or private session file')
    with ThreadPoolExecutor(max_workers=args.readers) as pool:
        futures = [pool.submit(reader, origin, cookie, i, args.seconds) for i, cookie in enumerate(sessions)]
        samples = [sample for f in futures for sample in f.result()]
    routes = summarize(samples)
    meets = (args.readers == 20 and args.seconds == 300 and args.assets >= 5000 and args.movement_lines >= 100000
             and all(r['requests'] and not r['errors'] and r['p95_ms'] is not None and r['p95_ms'] <= 2000 for r in routes.values()))
    result = {'proposed_thresholds_met': bool(meets), 'readers': args.readers, 'duration_seconds': args.seconds,
              'operator_reported_assets': args.assets, 'operator_reported_movement_lines': args.movement_lines,
              'hardware': args.hardware, 'routes': routes,
              'scope': 'Read-only HTTP round trips; dataset and distinct user identities require operator verification. No release acceptance.'}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
    return 0 if meets else 1

if __name__ == '__main__':
    raise SystemExit(main())
