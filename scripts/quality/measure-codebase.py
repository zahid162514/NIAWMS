#!/usr/bin/env python3
"""Deterministic, read-only source inventory. Heuristics are candidates, not deletion authority."""
import argparse
import collections as c
import hashlib
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET

SOURCE = {'.cs', '.cshtml', '.css', '.js'}
SKIP = {'.git', 'bin', 'obj', 'node_modules', 'artifacts', '__pycache__', '.vs'}

def category(p):
    if p.startswith('src/'):
        return 'generated_migrations' if '/Migrations/' in p else 'production'
    if p.startswith('docs/ui/review/'): return 'historical_ui_review'
    if p.startswith('docs/evidence/'): return 'evidence'
    if p.startswith('docs/'): return 'documentation'
    if p.startswith('tests/'): return 'tests'
    if p.startswith('scripts/'): return 'scripts'
    if p.startswith('tools/'): return 'preview_tools'
    if p.startswith('references/'): return 'references'
    return 'root_configuration'

def inventory(root, output=None):
    files, groups, layers = [], c.defaultdict(lambda: c.Counter()), c.defaultdict(lambda: c.Counter())
    lines = c.defaultdict(list)
    routes, forms, contracts, dependencies, resources, migrations, complexity = [], [], [], [], [], [], []
    for f in sorted(root.rglob('*')):
        p = f.relative_to(root).as_posix()
        if not f.is_file() or f.is_symlink() or SKIP.intersection(f.relative_to(root).parts) or f.resolve() == output: continue
        b = f.read_bytes(); kind = category(p); ext = f.suffix.lower()
        row = {'path':p,'category':kind,'bytes':len(b),'sha256':hashlib.sha256(b).hexdigest()}
        groups[kind].update(files=1, bytes=len(b))
        if p.startswith('src/') and ext in SOURCE:
            s=b.decode('utf-8-sig'); ls=s.splitlines()
            row['physical_lines']=len(ls)
            row['nonblank_lines']=sum(bool(x.strip()) for x in ls)
            row['layer']=p.split('/')[1] if ext=='.cs' else ext[1:]
            layers[row['layer']].update(files=1, physical_lines=len(ls), bytes=len(b), nonblank_lines=row['nonblank_lines'])
            if kind=='generated_migrations':
                migrations.append(p)
            else:
                # Exact normalized physical-line matches across distinct files, no token/AST equivalence claim.
                for n,l in enumerate(ls,1):
                    norm=' '.join(l.split())
                    if len(norm)>=65 and not norm.startswith(('//','/*','*','using ','@using ','namespace ','<script','<link')):
                        lines[norm].append({'path':p,'line':n})
                # Textual branch-marker density, not cyclomatic complexity (includes strings/comments).
                if ext in ('.cs','.js'):
                    complexity.append({'path':p,'physical_lines':len(ls),'branch_markers':len(re.findall(r'\b(?:if|else|switch|case|catch|for|foreach|while)\b|&&|\|\|',s))})
                if '/Controllers/' in p and ext=='.cs':
                    for n,l in enumerate(ls,1):
                        for m in re.finditer(r'\[(?:Route|HttpGet|HttpPost|HttpPut|HttpDelete|HttpPatch|AcceptVerbs)\b[^\]]*\]',l):
                            routes.append({'path':p,'line':n,'attribute':m.group()})
                if ext=='.cshtml':
                    for m in re.finditer(r'<(?:form|button)\b[^>]*>',s,re.I):
                        tag=m.group()
                        if tag.lower().startswith('<form') or re.search(r'\b(?:formaction|asp-action|asp-route-)',tag):
                            forms.append({'path':p,'line':s.count('\n',0,m.start())+1,'markup':tag})
                    for m in re.finditer(r'(?:href|src)="~/([^"\s]+)"',s):
                        target=root/'src/NIAWMS.Web/wwwroot'/m[1]
                        resources.append({'path':p,'line':s.count('\n',0,m.start())+1,'asset':m[1],'exists':target.is_file()})
                if ext=='.cs' and '/NIAWMS.Application/' in p:
                    for n,l in enumerate(ls,1):
                        if re.search(r'\bpublic\s+(?:(?:sealed|static|abstract|partial|readonly)\s+)*(?:interface|record|class|enum|struct)\b',l):
                            contracts.append({'path':p,'line':n,'declaration':l.strip()})
        if ext=='.csproj':
            for element in ET.fromstring(b).iter():
                if element.tag in ('PackageReference','ProjectReference'):
                    dependencies.append({'path':p,'kind':element.tag,'include':element.get('Include'),'version':element.get('Version')})
        files.append(row)
    duplicates=[{'normalized_line':k,'occurrences':v} for k,v in lines.items() if len({x['path'] for x in v})>1]
    duplicates.sort(key=lambda x:(-len(x['occurrences']),x['normalized_line']))
    return {'methodology':{'scope':'All files except build/cache directories, symlinks and output file; physical lines include comments; generated migrations separate.','duplicates':'Exact whitespace-normalized physical lines >=65 characters across distinct handwritten source files; may include intentional repetition.','complexity':'Textual branch marker counts, not method-level cyclomatic complexity.','routes':'Literal controller attribute occurrences, not runtime endpoint inventory.','contracts':'Application public type declaration lines; signatures require source review.','forms':'Textual form and action-button opening tags; dynamic values unresolved.','unused':'Not established by this scanner; require compiler/runtime/reference review.'},'file_count':len(files),'bytes':sum(x['bytes'] for x in files),'categories':dict(groups),'source_layers':dict(layers),'files':files,'migration_files':migrations,'duplicate_candidates':duplicates,'complexity_candidates':sorted(complexity,key=lambda x:(-x['branch_markers'],x['path'])),'route_attributes':routes,'form_actions':forms,'application_public_types':contracts,'project_references':dependencies,'literal_resource_references':resources}

def compare(old,new):
    a={x['path']:x for x in old['files']}; b={x['path']:x for x in new['files']}
    return {'added':sorted(b.keys()-a.keys()),'removed':sorted(a.keys()-b.keys()),'changed':sorted(p for p in a.keys()&b.keys() if a[p]['sha256']!=b[p]['sha256']),'file_count_delta':len(b)-len(a),'bytes_delta':new['bytes']-old['bytes']}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--root',type=Path,default=Path(__file__).resolve().parents[2]);p.add_argument('--output',type=Path,required=True);p.add_argument('--compare',type=Path)
    args=p.parse_args();root=args.root.resolve();output=args.output.resolve()
    if not (root/'NIAWMS.sln').is_file(): p.error('root must contain NIAWMS.sln')
    result=inventory(root,output)
    if args.compare: result['comparison']=compare(json.loads(args.compare.read_text()),result)
    output.parent.mkdir(parents=True,exist_ok=True);output.write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    print(f"{result['file_count']} files; {len(result['duplicate_candidates'])} duplicate candidates; {len(result['route_attributes'])} route attributes; {len(result['form_actions'])} form/action tags")
if __name__=='__main__': main()
