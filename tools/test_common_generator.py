"""Run the cross-pack generator regression against pinned repository revisions."""
from pathlib import Path
import argparse, hashlib, json, shutil, struct, subprocess, sys, tempfile
ROOT = Path(__file__).resolve().parent
DEFAULT_UNITY = Path(r"C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Data")
DEFAULT_NUGET = Path(r"C:/Users/NGDtuanh/.nuget/packages")

def managed(path):
    try:
        data=path.read_bytes(); pe=struct.unpack_from("<I",data,0x3c)[0]; magic=struct.unpack_from("<H",data,pe+24)[0]
        return magic in (0x10b,0x20b) and struct.unpack_from("<I",data,pe+24+(112 if magic==0x20b else 96)+112)[0] != 0
    except (OSError,struct.error): return False

def q(path): return '"'+str(path).replace('\\','/')+'"'
def git(root,*args): return subprocess.run(['git','-C',str(root),*args],check=True,capture_output=True,text=True,timeout=30).stdout.strip()
def snapshot(root, revision, relative, stage):
    if not revision.strip(): raise ValueError('An explicit nonempty commit revision is required')
    root=Path(root).resolve(); sha=git(root,'rev-parse','--verify',f'{revision}^{{commit}}')
    target=stage/root.name/relative
    target.parent.mkdir(parents=True,exist_ok=True)
    target.write_bytes(subprocess.run(['git','-C',str(root),'show',f'{sha}:{relative}'],check=True,capture_output=True,timeout=30).stdout)
    return target,sha

def main():
    p=argparse.ArgumentParser(description=__doc__)
    for name in ('utils','bootstrapper','debug','achievement'):
        p.add_argument(f'--{name}-root',required=True, type=Path); p.add_argument(f'--{name}-ref',required=True)
    p.add_argument('--unity-data',type=Path,default=DEFAULT_UNITY); p.add_argument('--nuget-packages',type=Path,default=DEFAULT_NUGET)
    p.add_argument('--mode', choices=('source','packaged'), default='packaged')
    p.add_argument('--tooling-root', type=Path, required=True, help='UPM checkout containing dotnet_env and tooling_test_support')
    p.add_argument('--receipt',type=Path,default=ROOT/'common_generator_test.receipt.json'); p.add_argument('--log',type=Path,default=ROOT/'common_generator_test.log')
    a=p.parse_args(); unity=a.unity_data.resolve(); dotnet=unity/'NetCoreRuntime/dotnet.exe'; csc=unity/'DotNetSdkRoslyn/csc.dll'; config=unity/'DotNetSdkRoslyn/csc.runtimeconfig.json'; frameworks=list((unity/'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir())
    if len(frameworks)!=1: raise SystemExit(f'expected one framework, found {frameworks}')
    refs=[x for x in frameworks[0].glob('*.dll') if managed(x)]+[a.nuget_packages/'microsoft.codeanalysis.common/4.3.1/lib/netstandard2.0/Microsoft.CodeAnalysis.dll',a.nuget_packages/'microsoft.codeanalysis.csharp/4.3.1/lib/netstandard2.0/Microsoft.CodeAnalysis.CSharp.dll',a.nuget_packages/'system.collections.immutable/6.0.0/lib/netstandard2.0/System.Collections.Immutable.dll']
    for x in [dotnet,csc,config,*refs]:
        if not x.is_file(): raise SystemExit(f'missing compiler input: {x}')
    a.receipt=a.receipt.resolve(); a.log=a.log.resolve(); a.receipt.parent.mkdir(parents=True,exist_ok=True); a.log.parent.mkdir(parents=True,exist_ok=True)
    sys.path[:0] = [str(a.tooling_root/'tools'), str(a.tooling_root/'tests')]
    from riseon.dotnet_process import dotnet_env
    from tooling_test_support import guard_user_wide_state, finish_user_wide_guard
    import unittest
    guard=unittest.FunctionTestCase(lambda: None); guard_user_wide_state(guard)
    env=dotnet_env(NUGET_PACKAGES=str(a.nuget_packages), DOTNET_CLI_HOME=str(a.receipt.parent/'dotnet-home'))
    receipt={'command':['python',str(Path(__file__).resolve()),*sys.argv[1:]],'mode':a.mode,'sources':{},'status':'started'}
    try:
      with tempfile.TemporaryDirectory(prefix='g_linkfix_common_') as temp:
        stage=Path(temp); specs=[('utils',a.utils_root,a.utils_ref,'Core/Generator~/RiseOnUtilsGenerator.cs'),('utils.pause',a.utils_root,a.utils_ref,'Pause/Generator~/PauseGenerator.cs'),('bootstrapper',a.bootstrapper_root,a.bootstrapper_ref,'Generator~/BootGenerator.cs'),('debug',a.debug_root,a.debug_ref,'Generator~/DebugGenerator.cs')]; sources=[]
        for name,root,ref,rel in specs:
            src,sha=snapshot(root,ref,rel,stage); sources.append(src); receipt['sources'][name]={'root':str(Path(root).resolve()),'revision':ref or 'HEAD','sha':sha,'path':rel}
        binary_specs=[('utils',a.utils_root,a.utils_ref,'Core/Runtime/Generator/RiseOnUtilsGenerator.dll'),('utils.pause',a.utils_root,a.utils_ref,'Pause/Analyzer/RiseOnPauseGenerator.dll'),('bootstrapper',a.bootstrapper_root,a.bootstrapper_ref,'Runtime/Analyzer/RiseOn.Bootstrap.Generator.dll'),('debug',a.debug_root,a.debug_ref,'Analyzer/RiseOnDebugGenerator.dll')]
        binaries=[]
        for name,root,ref,rel in binary_specs:
            binary,sha=snapshot(root,ref,rel,stage); binaries.append(binary)
            receipt['sources'][name]['binary_sha256']=hashlib.sha256(binary.read_bytes()).hexdigest()
        cloud,sha=snapshot(a.achievement_root,a.achievement_ref,'Cloud/Editor/Generation/CloudArtifacts.cs',stage); text=cloud.read_text(encoding='utf-8-sig'); receipt['sources']['achievement.cloud']={'root':str(a.achievement_root.resolve()),'revision':a.achievement_ref or 'HEAD','sha':sha,'path':'Cloud/Editor/Generation/CloudArtifacts.cs','static_attribute_check':'pass' if 'AlwaysLinkAssembly' not in text else 'fail'}
        if 'AlwaysLinkAssembly' in text: raise RuntimeError('Achievement.Cloud codegen still emits AlwaysLinkAssembly')
        harness,_=snapshot(a.utils_root,a.utils_ref,'tools/common_generator_test.cs',stage)
        receipt['harness_sha256']=hashlib.sha256(harness.read_bytes()).hexdigest()
        out=stage/'common_generator_test.dll'; rsp=stage/'common_generator_test.rsp'; rsp.write_text('\n'.join(['-nologo','-nostdlib','-target:exe','-langversion:9',f'-out:{q(out)}',*[f'-reference:{q(x)}' for x in refs],q(harness),*([f'-reference:{q(x)}' for x in binaries] if a.mode=='packaged' else [q(x) for x in sources])]),encoding='utf-8')
        comp=subprocess.run([str(dotnet),'exec',str(csc),f'@{rsp}'],capture_output=True,text=True,timeout=600,env=env); run=None
        if comp.returncode==0:
            shutil.copyfile(config,out.with_suffix('.runtimeconfig.json'))
            for ref in refs[-3:]: shutil.copyfile(ref,stage/ref.name)
            if a.mode=='packaged':
                for binary in binaries: shutil.copyfile(binary,stage/binary.name)
            run=subprocess.run([str(dotnet),str(out)],capture_output=True,text=True,timeout=600,env=env)
        output=comp.stdout+comp.stderr+((run.stdout+run.stderr) if run else ''); a.log.write_text(output,encoding='utf-8'); receipt.update({'compile_exit':comp.returncode,'run_exit':None if run is None else run.returncode,'output':output})
        if comp.returncode: receipt['status']='compile_failed'; return comp.returncode
        if run is None or run.returncode: receipt['status']='run_failed'; return 1 if run is None else run.returncode
        receipt['status']='passed'; print(output,end=''); return 0
    except Exception as exc:
      receipt.update({'status':'error','error':repr(exc)}); raise
    finally:
      receipt['user_wide_guard']=finish_user_wide_guard(guard)
      if not receipt['user_wide_guard']['ok']: receipt['status']='guard_failed'
      a.receipt.write_text(json.dumps(receipt,ensure_ascii=False,indent=2),encoding='utf-8')
      if not receipt['user_wide_guard']['ok']: raise RuntimeError('User-wide state guard failed')
if __name__=='__main__': raise SystemExit(main())
