"""Offline tests for runner and workload tools; no network calls."""
import importlib.util
from pathlib import Path
import sys
import unittest
from unittest.mock import patch
import subprocess
import verify
spec = importlib.util.spec_from_file_location('performance', Path(__file__).with_name('read-performance.py'))
performance = importlib.util.module_from_spec(spec)
spec.loader.exec_module(performance)

class VerificationTests(unittest.TestCase):
    def test_successful_report(self):
        self.assertEqual(verify.run('test', [sys.executable, '-c', 'print(\'{"passed":1,"checks":["x"]}\')'])['status'], 'passed')
    def test_missing_executable(self):
        self.assertEqual(verify.run('test', ['nonexistent-r11-executable'])['status'], 'blocked')
    def test_nonzero_exit(self):
        self.assertEqual(verify.run('test', [sys.executable, '-c', 'raise SystemExit(4)'])['status'], 'failed')
    def test_empty_and_invalid_report(self):
        for content in ('not json', '{"passed":0,"checks":[]}', '{"passed":2,"checks":["x"]}'):
            self.assertEqual(verify.run('test', [sys.executable, '-c', f'print({content!r})'])['status'], 'failed')
    def test_timeout(self):
        with patch.object(verify.subprocess, 'run', side_effect=subprocess.TimeoutExpired('test', 1)):
            self.assertEqual(verify.run('test', ['test'])['status'], 'failed')
    def test_origin_guard(self):
        self.assertEqual(performance.validate_origin('https://staging.example:443/', 'staging.example:443'), 'https://staging.example:443')
        for url in ('http://staging.example', 'https://other.example', 'https://user@staging.example', 'https://staging.example/path', 'https://staging.example?x=1'):
            with self.assertRaises(ValueError):
                performance.validate_origin(url, 'staging.example')
    def test_sessions(self):
        self.assertEqual(performance.validate_sessions(['a=1', 'a=2'], 2), ['a=1', 'a=2'])
        for sessions in (['a=1', 'a=1'], [''], ['a=1\r\nfoo: x'], 'a=1'):
            with self.assertRaises(ValueError):
                performance.validate_sessions(sessions, 2 if len(sessions) == 2 else 1)
    def test_percentile(self):
        self.assertEqual(performance.percentile95(list(range(1, 21))), 19)
        self.assertIsNone(performance.percentile95([]))
        self.assertEqual(performance.percentile95([100]), 100)
    def test_failed_and_missing_routes(self):
        report = performance.summarize([('/assets', 100, True), ('/assets', 1000, False)])
        self.assertEqual(report['/assets'], {'requests': 2, 'errors': 1, 'p95_ms': 100})
        self.assertIsNone(report['/stock']['p95_ms'])
    def test_heading(self):
        parser = performance.Heading()
        parser.feed('<h1>Equipment <span>register</span></h1><p>other</p>')
        self.assertEqual(parser.headings, ['Equipment register'])

if __name__ == '__main__':
    unittest.main(verbosity=2)
