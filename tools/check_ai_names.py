"""Read-only Core AI naming gate, Python 3.11+. No Unity/network/subprocess use.
Usage: python -B tools/check_ai_names.py --project <project> [--core-source <repo>]
External resolved packages require explicit --allow-input <directory>. Otherwise
their exact paths are printed as unavailable and exit code 2 withholds full closure.
"""
import argparse
import json
import re
from pathlib import Path

LEGACY = re.compile(r'(?<![\w.])utils(?:\.[A-Za-z][\w.]*|/(?:[\w-]+/){2}[\w-]+)|--pack(?:\s+|=)[`"\x27]?utils\b|\bId\s*(?:=>|=)\s*"utils"|\b(?:TryGetProvider|DescribeActions)\(\s*"utils"|\bpack\s*:\s*"utils"|\b(?:provider|pack)\s+(?:ID|id)\s+(?:remains\s+)?[`"\x27]?utils\b', re.I)
SUFFIXES = {'.cs','.md','.json','.py','.ps1','.sh','.txt','.yaml','.yml','.asmdef','.asmref'}

def violations(name, data):
    if Path(name).suffix.lower() not in SUFFIXES or name.endswith('/Docs/AI/CoreMigration.md'):
        return []
    text = data.decode('utf-8-sig', errors='replace')
    if Path(name).name == 'CHANGELOG.md':
        match = re.search(r'(?m)^## \[(?!Unreleased)', text)
        if match:
            text = text[:match.start()]
    # Package-ID history and diagnostic allocation live in independently pinned tooling.
    # Dot-separated AI identities are still checked everywhere else, including tests.
    return [dict(file=name,line=n,token=m.group()) for n,line in enumerate(text.splitlines(),1) for m in LEGACY.finditer(line)]

def resolved(project):
    manifest=json.loads((project/'Packages/manifest.json').read_text(encoding='utf-8-sig'))['dependencies']
    lock=json.loads((project/'Packages/packages-lock.json').read_text(encoding='utf-8-sig'))['dependencies']
    cache=(project/'Library/PackageManager/ProjectCache').read_text(encoding='utf-8-sig')
    roots={}
    for block in re.split(r'(?m)^- packageId:',cache)[1:]:
        name=re.search(r'(?m)^  name: (com\.riseon\.[^\r\n]+)',block)
        path=re.search(r'(?m)^  resolvedPath: ([^\r\n]+)',block)
        if name and path:
            roots[name[1]]=Path(path[1])
    names={n for n in manifest if n.startswith('com.riseon.')}
    if names != set(roots) or names != {n for n in lock if n.startswith('com.riseon.')}:
        raise ValueError('Manifest/lock/resolution membership mismatch')
    for name in names:
        if manifest[name] != lock[name]['version']:
            raise ValueError('Manifest/lock version mismatch: '+name)
    return roots

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--project',required=True,type=Path)
    parser.add_argument('--core-source',type=Path)
    parser.add_argument('--allow-input',action='append',default=[],type=Path)
    args=parser.parse_args()
    permitted=[args.project.resolve()]+[p.resolve() for p in args.allow_input]
    if args.core_source:
        permitted.append(args.core_source.resolve())
    roots=resolved(args.project)
    if args.core_source:
        roots['core-source']=args.core_source
    hits=[]; unavailable=[]; inspected=0
    for name,root in sorted(roots.items()):
        if not any(root.resolve().is_relative_to(p) for p in permitted):
            unavailable.append(dict(package=name,path=str(root))); continue
        inspected+=1
        for p in sorted(root.rglob('*')):
            if not p.is_file() or any(x in p.relative_to(root).parts for x in ('.git','.riseon-cache','__pycache__')):
                continue
            if p.suffix.lower() in SUFFIXES:
                hits.extend(violations(name+'/'+p.relative_to(root).as_posix(),p.read_bytes()))
    for rel in ('Docs/AI/RiseOnSetup.md','.claude/skills/riseon-setup/SKILL.md','.agents/skills/riseon-setup/SKILL.md','AGENTS.md','CLAUDE.md'):
        p=args.project/rel
        if p.is_file(): hits.extend(violations('project/'+rel,p.read_bytes()))
    print(json.dumps(dict(rootCount=len(roots),inspected=inspected,violations=hits,unavailable=unavailable),indent=2))
    return 1 if hits else 2 if unavailable else 0

if __name__=='__main__':
    raise SystemExit(main())
