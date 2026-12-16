"""Check the packaged Core source generator using Unity's .NET runtime and compiler.

Pass Editor/Data and a scratch directory outside the repo. No installed SDK is needed.
"""
import argparse
import json
from pathlib import Path
import shutil
import struct
import subprocess
import sys


# Share process supervision with the Core maintenance tools, including under Python -I.
sys.path.insert(0, str(Path(__file__).resolve().parent))
from process_progress import run_process

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--unity-data', type=Path, required=True)
    parser.add_argument('--workdir', type=Path, required=True)
    parser.add_argument('--nuget-packages', type=Path, default=Path.home() / '.nuget/packages')
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[1]
    folder = args.workdir.resolve()
    if folder == repo or repo in folder.parents:
        parser.error('The scratch directory must be outside the repo.')
    folder.mkdir(parents=True, exist_ok=True)
    unity = args.unity_data
    dotnet = unity / 'NetCoreRuntime' / ('dotnet.exe' if sys.platform == 'win32' else 'dotnet')
    compiler = unity / 'DotNetSdkRoslyn'
    framework, = (unity / 'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir()

    def managed(path):
        data = path.read_bytes()
        pe = struct.unpack_from('<I', data, 0x3c)[0]
        magic = struct.unpack_from('<H', data, pe + 24)[0]
        return magic in (0x10b, 0x20b) and struct.unpack_from('<I', data, pe + 24 + (112 if magic == 0x20b else 96) + 112)[0] != 0

    references = [path for path in framework.glob('*.dll') if managed(path)]
    for package, name in [('common', 'Microsoft.CodeAnalysis.dll'), ('csharp', 'Microsoft.CodeAnalysis.CSharp.dll')]:
        path = args.nuget_packages / f'microsoft.codeanalysis.{package}/4.3.0/lib/netstandard2.0' / name
        references.append(path)
        shutil.copyfile(path, folder / name)
    generator = repo / 'Core/Runtime/Generator/RiseOnCoreGenerator.dll'
    references.append(generator)
    shutil.copyfile(generator, folder / generator.name)
    shutil.copyfile(compiler / 'csc.runtimeconfig.json', folder / 'GeneratorChecks.runtimeconfig.json')
    commands = []

    def run(command, label):
        command = list(map(str, command))
        result = run_process(command, capture_output=True)
        output = result.stdout + result.stderr
        (folder / (label + '.log')).write_bytes(output)
        commands.append({'label': label, 'command': command, 'exit': result.returncode})
        (folder / 'commands.json').write_text(json.dumps(commands, indent=2), encoding='utf-8')
        if result.returncode:
            raise RuntimeError(f'{label} failed: {output.decode("utf-8", errors="replace")}')
        print(output.decode('utf-8', errors='replace').strip())

    output = folder / 'GeneratorChecks.dll'
    run([dotnet, 'exec', compiler / 'csc.dll', '-nologo', '-noconfig', '-nostdlib', '-target:exe',
         '-langversion:9', '-out:' + str(output), *['-reference:' + str(path) for path in references],
         repo / 'Core/Generator~/Tests/Program.cs'], 'compile')
    run([dotnet, output], 'checks')


if __name__ == '__main__':
    main()
