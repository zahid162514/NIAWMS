#!/usr/bin/env python3
"""Self-tests for the read-only inventory and change comparison."""
import importlib.util
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

spec=importlib.util.spec_from_file_location('measure',Path(__file__).with_name('measure-codebase.py'))
measure=importlib.util.module_from_spec(spec);spec.loader.exec_module(measure)

class InventoryTests(unittest.TestCase):
    def test_classification_and_comparison(self):
        with TemporaryDirectory() as temp:
            root=Path(temp)
            def put(path,text):
                p=root/path;p.parent.mkdir(parents=True,exist_ok=True);p.write_text(text);return p
            long='var value = await example.GetSomethingVeryLongWithArgumentsAsync(identifier, cancellationToken);'
            a=put('src/NIAWMS.Web/Controllers/A.cs','[Route("items")]\n'+long)
            put('src/NIAWMS.Web/Controllers/B.cs','[HttpPost("new")]\n  '+long)
            put('src/NIAWMS.Infrastructure/Persistence/Migrations/M.cs',long)
            put('docs/ui/review/v4/a.png','mock')
            put('src/NIAWMS.Web/Views/A.cshtml','<form method="post" asp-action="New"><input name="Id"></form>')
            put('src/NIAWMS.Web/bin/ignored.cs','ignored')
            output=put('current.json','old output')
            first=measure.inventory(root,output.resolve())
            self.assertEqual(first['file_count'],5)
            self.assertEqual(first['categories']['generated_migrations']['files'],1)
            self.assertEqual(first['categories']['historical_ui_review']['files'],1)
            self.assertEqual(len(first['duplicate_candidates']),1)
            self.assertEqual(len(first['duplicate_candidates'][0]['occurrences']),2)
            self.assertEqual(len(first['route_attributes']),2)
            self.assertEqual(len(first['form_actions']),1)
            self.assertEqual(first,measure.inventory(root,output.resolve()))
            a.write_text('changed');put('README.md','new');(root/'docs/ui/review/v4/a.png').unlink()
            diff=measure.compare(first,measure.inventory(root,output.resolve()))
            self.assertEqual(diff['changed'],['src/NIAWMS.Web/Controllers/A.cs'])
            self.assertEqual(diff['added'],['README.md'])
            self.assertEqual(diff['removed'],['docs/ui/review/v4/a.png'])
            self.assertEqual(diff['file_count_delta'],0)

if __name__=='__main__': unittest.main(verbosity=2)
