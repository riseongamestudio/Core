"""Execute cross-pack generator contracts against explicitly frozen inputs.

Inputs are either pinned Git objects or files listed with their SHA256 in a frozen
manifest. Neither route writes a source checkout or changes Git metadata.
"""
from pathlib import Path
import argparse
import hashlib
import json
import os
import shutil
import struct
import subprocess
import sys

sys.path.insert(0,str(Path(__file__).resolve().parent))
from unity67_dotnet import Unity67Sdk
from process_progress import run_process

DEFAULT_UNITY=Path('C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Data')
SPECS={
 'core':('core','Core/Generator~/RiseOnCoreGenerator.cs','Core/Runtime/Generator/RiseOnCoreGenerator.dll'),
 'core.pause':('core','Pause/Generator~/PauseGenerator.cs','Pause/Analyzer/RiseOnPauseGenerator.dll'),
 'bootstrap':('bootstrap','Generator~/BootGenerator.cs','Runtime/Analyzer/RiseOn.Bootstrap.Generator.dll'),
 'debug':('debug','Generator~/DebugGenerator.cs','Analyzer/RiseOnDebugGenerator.dll')}

def sha(data): return hashlib.sha256(data).hexdigest()

def snapshot(root, revision, relative, stage):
    if not revision or not revision.strip(): raise ValueError('An explicit nonempty commit revision is required')
    relative_path=Path(relative)
    if relative_path.is_absolute() or '..' in relative_path.parts:
        raise ValueError('Snapshot path must remain inside its stage')
    root=Path(root).resolve()
    def git(*args):
        return subprocess.run(['git','-C',str(root),*args],check=True,capture_output=True,timeout=30,
                              creationflags=subprocess.CREATE_NO_WINDOW if os.name=='nt' else 0).stdout
    commit=git('rev-parse','--verify',revision+'^{commit}').decode().strip()
    target=stage/root.name/relative
    target.parent.mkdir(parents=True,exist_ok=True)
    target.write_bytes(git('show',commit+':'+relative))
    return target,commit

def frozen(manifest,key,stage):
    record=manifest[key]
    path=Path(record['path']).resolve()
    data=path.read_bytes()
    if sha(data)!=record['sha256']: raise ValueError('Frozen input hash mismatch: '+key)
    target=stage/key.replace('.','_')/path.name
    target.parent.mkdir(parents=True,exist_ok=True)
    target.write_bytes(data)
    return target,{'path':str(path),'sha256':sha(data)}

def managed(path):
    try:
        data=path.read_bytes(); pe=struct.unpack_from('<I',data,0x3c)[0]
        magic=struct.unpack_from('<H',data,pe+24)[0]
        return magic in (0x10b,0x20b) and struct.unpack_from('<I',data,pe+24+(112 if magic==0x20b else 96)+112)[0]!=0
    except (OSError,struct.error): return False

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--unity-data',type=Path,default=DEFAULT_UNITY)
    p.add_argument('--frozen-inputs',type=Path)
    for owner in ('core','bootstrap','debug','achievement'):
        p.add_argument('--'+owner+'-root',type=Path); p.add_argument('--'+owner+'-ref')
    p.add_argument('--mode',choices=('source','packaged'),default='packaged')
    p.add_argument('--workdir',type=Path,required=True)
    p.add_argument('--receipt',type=Path,required=True)
    a=p.parse_args(); work=a.workdir.resolve(); repo=Path(__file__).resolve().parents[1]
    if work==repo or repo in work.parents: p.error('Scratch must be outside the repository')
    if work.exists() and any(work.iterdir()): p.error('Scratch must be empty')
    work.mkdir(parents=True,exist_ok=True); sdk=Unity67Sdk(a.unity_data); env=sdk.environment(work)
    manifest=json.loads(a.frozen_inputs.read_text(encoding='utf-8')) if a.frozen_inputs else None
    receipt={'mode':a.mode,'status':'started','sources':{},'commands':[]}
    try:
        def input_file(key,owner,relative):
            if manifest is not None:
                path,info=frozen(manifest,key,work/'inputs')
            else:
                root=getattr(a,owner+'_root'); revision=getattr(a,owner+'_ref')
                if root is None or revision is None: raise ValueError('Pinned roots/refs required without --frozen-inputs')
                path,commit=snapshot(root,revision,relative,work/'inputs')
                info={'root':str(root),'commit':commit,'relative':relative,'sha256':sha(path.read_bytes())}
            receipt['sources'][key]=info; return path
        sources=[]; binaries=[]
        for key,(owner,source,binary) in SPECS.items():
            sources.append(input_file(key+'.source',owner,source))
            binaries.append(input_file(key+'.binary',owner,binary))
        cloud=input_file('achievement.cloud','achievement','Cloud/Editor/Generation/CloudArtifacts.cs')
        if 'AlwaysLinkAssembly' in cloud.read_text(encoding='utf-8-sig'): raise ValueError('Achievement.Cloud still emits AlwaysLinkAssembly')
        harness=Path(__file__).with_name('common_generator_test.cs')
        receipt['harness_sha256']=sha(harness.read_bytes())
        references=[path for path in sdk.framework.glob('*.dll') if managed(path)]
        roslyn=[sdk.compiler/'Microsoft.CodeAnalysis.dll',sdk.compiler/'Microsoft.CodeAnalysis.CSharp.dll']
        references+=roslyn
        def q(path): return '"'+str(path).replace('\\','/')+'"'
        output=work/'common_generator_test.dll'; response=work/'compile.rsp'
        lines=['-nologo','-nostdlib','-target:exe','-langversion:9','-out:'+q(output)]
        lines+=['-reference:'+q(path) for path in references]
        lines+=[q(harness)]
        lines+=['-reference:'+q(path) for path in binaries] if a.mode=='packaged' else [q(path) for path in sources]
        response.write_text('\n'.join(lines),encoding='utf-8')
        def run(command,label):
            result=run_process(list(map(str,command)),env=env,capture_output=True)
            (work/(label+'.log')).write_bytes(result.stdout+result.stderr)
            receipt['commands'].append({'label':label,'command':list(map(str,command)),'exit':result.returncode})
            if result.returncode: raise RuntimeError(label+' failed; see '+str(work/(label+'.log')))
        run([sdk.dotnet,'exec',sdk.compiler/'csc.dll','-noconfig','@'+str(response)],'compile')
        shutil.copyfile(sdk.compiler/'csc.runtimeconfig.json',output.with_suffix('.runtimeconfig.json'))
        for ref in roslyn: shutil.copyfile(ref,work/ref.name)
        if a.mode=='packaged':
            for binary in binaries: shutil.copyfile(binary,work/binary.name)
        run([sdk.dotnet,output],'execute')
        receipt['status']='passed'; print((work/'execute.log').read_text(encoding='utf-8')); return 0
    except Exception as error:
        receipt.update(status='failed',error=repr(error)); raise
    finally:
        a.receipt.parent.mkdir(parents=True,exist_ok=True)
        a.receipt.write_text(json.dumps(receipt,indent=2),encoding='utf-8')

if __name__=='__main__': raise SystemExit(main())
