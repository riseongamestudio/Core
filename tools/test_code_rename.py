"""Exercise the packaged Roslyn helper without opening Unity.

Pass Unity's Editor/Data folder and an empty scratch directory outside the repo.
"""
import argparse
import base64
import json
import os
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
    parser.add_argument('--helper-source', type=Path)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[1]
    source = args.helper_source or repo / 'Core/CodeRename~/Rename.cs'
    folder = args.workdir.resolve()
    if folder == repo or repo in folder.parents:
        parser.error('The scratch directory must be outside the repo.')
    folder.mkdir(parents=True, exist_ok=True)
    unity = args.unity_data
    dotnet = unity / 'NetCoreRuntime' / ('dotnet.exe' if sys.platform == 'win32' else 'dotnet')
    compiler = unity / 'DotNetSdkRoslyn'
    framework, = (unity / 'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir()
    commands = []
    environment = os.environ.copy()
    environment["DOTNET_gcServer"] = "0"

    def run(command, label):
        result = run_process(list(map(str, command)), capture_output=True, env=environment)
        (folder / (label + '.log')).write_bytes(result.stdout + result.stderr)
        commands.append({'label': label, 'command': list(map(str, command)), 'exit': result.returncode})
        (folder / 'commands.json').write_text(json.dumps(commands, indent=2), encoding='utf-8')
        if result.returncode:
            raise AssertionError(f'{label} failed; see {folder / (label + ".log")}')

    def managed(path):
        data = path.read_bytes()
        pe = struct.unpack_from('<I', data, 0x3c)[0]
        magic = struct.unpack_from('<H', data, pe + 24)[0]
        return magic in (0x10b, 0x20b) and struct.unpack_from('<I', data, pe + 24 + (112 if magic == 0x20b else 96) + 112)[0] != 0

    references = [path for path in framework.glob('*.dll') if managed(path)]
    def compile(paths, output, label, extra=(), docs=False):
        command = [dotnet, 'exec', compiler / 'csc.dll', '-nologo', '-noconfig', '-nostdlib',
                   '-target:' + ('exe' if output.stem == 'Rename' else 'library'), '-out:' + str(output)]
        command += ['-reference:' + str(path) for path in [*references, *extra]]
        if docs:
            command += ['-warnaserror+', '-nowarn:1591', '-doc:' + str(output.with_suffix('.xml'))]
        run([*command, *paths], label)

    compile([source], folder / 'Rename.dll', 'build-helper',
            [compiler / 'Microsoft.CodeAnalysis.dll', compiler / 'Microsoft.CodeAnalysis.CSharp.dll'])
    for name in ('Microsoft.CodeAnalysis.dll', 'Microsoft.CodeAnalysis.CSharp.dll', 'System.Collections.Immutable.dll', 'System.Reflection.Metadata.dll'):
        path = compiler / name
        if path.exists():
            shutil.copyfile(path, folder / name)
    shutil.copyfile(compiler / 'csc.runtimeconfig.json', folder / 'Rename.runtimeconfig.json')
    definitions = '''using System;
[AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
public sealed class MarkerAttribute : Attribute { public MarkerAttribute(object value) {} }
namespace Fixture { public enum Mode { Old, New, @event } }
namespace Fixture { public class Box<T> { public enum Kind { Old, New, @event } } }
namespace Fixture { public class Outer<T> { public class Box<U> { public enum Kind { Old, New, @event } } } }
namespace Other { public enum Mode { Old } public class Box<T> { public enum Kind { Old } } }
'''
    fixtures = {
        'Imported.cs': ('static', 'utf-8-sig', '''using static Fixture.Mode;
/// <summary><see cref="§Old§"/> Old stays prose.</summary>
[Marker(§Old§), Marker(nameof(§Old§))]
public class Imported { public object Value = §Old§; public string Name = nameof(§Old§); }
'''),
        'Qualified.cs': ('static', 'utf-16', '''using Alias = Fixture.Mode;
using Space = Fixture;
/// <summary><see cref="Alias.§Old§"/> <see cref="global::Fixture.Mode.§Old§"/> Old stays prose.</summary>
[Marker(Alias.§Old§)]
public class Qualified {
 public object A = Alias.§Old§, B = Space.Mode.§Old§, C = global::Fixture.Mode.§Old§;
 public string Name = nameof(Alias.§Old§);
 public object Homonym = Other.Mode.Old;
 public string Text = "Old Fixture.Mode.Old"; // Fixture.Mode.Old
 public int Local() { var Old = 3; return Old; }
}
public class Member { public int Old; public int Value() => Old; }
'''),
        'Generic.cs': ('generic', 'utf-8', '''using IntAlias = Fixture.Box<int>.Kind;
using StringAlias = Fixture.Box<string>.Kind;
using static Fixture.Box<int>.Kind;
/// <summary><see cref="Fixture.Box{T}.Kind.§Old§"/> <see cref="IntAlias.§Old§"/> <see cref="§Old§"/></summary>
[Marker(StringAlias.§Old§), Marker(§Old§), Marker(nameof(§Old§))]
public class Generic {
 public object A = IntAlias.§Old§, B = StringAlias.§Old§, C = Fixture.Box<long>.Kind.§Old§, D = §Old§;
 public string Name = nameof(Fixture.Box<string>.Kind.§Old§) + nameof(§Old§);
 public object Homonym = Other.Box<int>.Kind.Old;
 public string Text = "Old IntAlias.Old"; // Old IntAlias.Old
}
'''),
        'Nested.cs': ('nested', 'utf-16', '''using Alias = Fixture.Outer<int>.Box<string>.Kind;
using static Fixture.Outer<int>.Box<string>.Kind;
/// <summary><see cref="Alias.§Old§"/> <see cref="Fixture.Outer{T}.Box{U}.Kind.§Old§"/></summary>
[Marker(Alias.§Old§), Marker(§Old§), Marker(nameof(§Old§))]
public class Nested {
 public object A = Alias.§Old§, B = Fixture.Outer<string>.Box<int>.Kind.§Old§, C = §Old§;
 public string Name = nameof(Alias.§Old§) + nameof(§Old§);
 public string Text = "Old Alias.Old"; // Old Alias.Old
}
''')}
    def encoded(text, encoding='utf-8-sig'):
        return text.rstrip().replace('\n', '\r\n').encode(encoding)
    target = folder / 'Targets.cs'
    target.write_bytes(encoded(definitions))
    originals = {str(target): target.read_bytes()}
    for name, (_, encoding, template) in fixtures.items():
        path = folder / name
        path.write_bytes(encoded(template.replace('§Old§', 'Old'), encoding))
        originals[str(path)] = path.read_bytes()
    excluded = folder / 'Excluded.cs'
    excluded.write_bytes(encoded('public class Excluded { public object Value = Fixture.Mode.Old; }'))
    originals[str(excluded)] = excluded.read_bytes()
    compile([target], folder / 'FixtureTargets.dll', 'build-targets')
    compile(list(originals), folder / 'Before.dll', 'compile-before', docs=True)
    inputs = [
        {'Name': 'FixtureTargets', 'Sources': list(originals), 'References': list(map(str, references)), 'Defines': []},
        {'Name': 'FixtureCallers', 'Sources': [path for path in originals if path != str(target)],
         'References': list(map(str, [*references, folder / 'FixtureTargets.dll'])), 'Defines': []}]
    lines = []
    for group, type_name, declaration in (
        ('static', 'Fixture.Mode', 'namespace Fixture { public enum Mode { Old, New, @event } }'),
        ('generic', 'Fixture.Box`1+Kind', 'namespace Fixture { public class Box<T> { public enum Kind { Old, New, @event } } }'),
        ('nested', 'Fixture.Outer`1+Box`1+Kind', 'namespace Fixture { public class Outer<T> { public class Box<U> { public enum Kind { Old, New, @event } } } }')):
        for renamed in ('New', 'event'):
            label = group + '-' + renamed
            expected = {str(folder / name): encoded(template.replace('§Old§', '@event' if renamed == 'event' else renamed), encoding)
                        for name, (kind, encoding, template) in fixtures.items() if kind == group}
            request = {'TypeName': type_name, 'TypeAssembly': 'FixtureTargets', 'Renames': [{'From': 'Old', 'To': renamed}],
                       'Assemblies': inputs, 'Writable': [path for path in originals if path != str(excluded)]}
            request_path, response_path = folder / (label + '.json'), folder / (label + '-response.json')
            request_path.write_text(json.dumps(request), encoding='utf-8')
            run([dotnet, folder / 'Rename.dll', request_path, response_path], label)
            changes = json.loads(response_path.read_text())['Changes']
            assert {change['Path'] for change in changes} == set(expected), (label, 'incomplete preview')
            for change in changes:
                assert base64.b64decode(change['Before']) == originals[change['Path']], label
                assert base64.b64decode(change['After']) == expected[change['Path']], (label, change['Path'], 'incorrect replacement')
            assert all(Path(path).read_bytes() == data for path, data in originals.items()), 'preview wrote source'
            repaired = folder / (label + '-repaired')
            repaired.mkdir(exist_ok=True)
            for path, before in originals.items():
                if path == str(excluded):
                    continue
                content = expected.get(path, before)
                if path == str(target):
                    content = encoded(definitions.replace(declaration, declaration.replace('Old, ', '')))
                (repaired / Path(path).name).write_bytes(content)
            compile(list(repaired.glob('*.cs')), repaired / 'Repaired.dll', label + '-compile-after', docs=True)
            request['TypeAssembly'] = 'WrongAssembly'
            request_path.write_text(json.dumps(request), encoding='utf-8')
            run([dotnet, folder / 'Rename.dll', request_path, response_path], label + '-wrong-assembly')
            assert json.loads(response_path.read_text())['Changes'] == [], label
            lines.append('PASS ' + label + ': exact bytes, local/external symbols, cref, repaired compile after removing Old, wrong assembly, allowlist, no writes')
    alias_source = folder / 'TypeAliases.cs'
    alias_before = '''using Child = AliasFixture.Container.Child;
using Alias = AliasFixture.Container.Child;
namespace AliasFixture { public class Container { public enum Child { Old } public enum RenamedChild { Old } } }
/// <summary><see cref="Child.Old"/> <see cref="AliasFixture.Container.Child.Old"/></summary>
public class Aliased { public object A = Child.Old, B = Alias.Old, C = AliasFixture.Container.Child.Old; }
'''
    alias_after = alias_before.replace('= AliasFixture.Container.Child;', '= AliasFixture.Container.RenamedChild;').replace('cref="AliasFixture.Container.Child.Old"', 'cref="AliasFixture.Container.RenamedChild.Old"').replace('C = AliasFixture.Container.Child.Old', 'C = AliasFixture.Container.RenamedChild.Old')
    alias_source.write_bytes(encoded(alias_before))
    request = {'TypeName': 'AliasFixture.Container', 'TypeAssembly': 'AliasFixture',
               'Renames': [{'From': 'Child', 'To': 'RenamedChild'}], 'Writable': [str(alias_source)],
               'Assemblies': [{'Name': 'AliasFixture', 'Sources': [str(alias_source)], 'References': list(map(str, references)), 'Defines': []}]}
    request_path, response_path = folder / 'type-alias.json', folder / 'type-alias-response.json'
    request_path.write_text(json.dumps(request), encoding='utf-8')
    run([dotnet, folder / 'Rename.dll', request_path, response_path], 'type-alias')
    change, = json.loads(response_path.read_text())['Changes']
    assert base64.b64decode(change['After']) == encoded(alias_after), 'alias names must keep their own symbol identity'
    assert alias_source.read_bytes() == encoded(alias_before), 'preview wrote alias source'
    repaired_alias = folder / 'TypeAliases-repaired.cs'
    repaired_alias.write_bytes(encoded(alias_after.replace('public enum Child { Old } ', '')))
    compile([repaired_alias], folder / 'Aliases.dll', 'type-alias-compile-after', docs=True)
    lines.append('PASS type-alias: alias symbols keep their names, targets/direct references/cref change, repaired compile after removing Child')
    # Member groups are valid nameof bindings, but every candidate must agree.
    cases = [
        ('qualified-overload', 'public static class Keys { public static int Max; }\npublic class Use { public int Value = Keys.Max; public string Label = nameof(System.Math.Max); }', 1, None),
        ('imported-overload', 'using static System.Math;\npublic static class Keys { public static int Max; }\npublic class Use { public int Value = Keys.Max; public string Label = nameof(Max); }', 1, None),
        ('target-overloads', 'public static class Keys { public static int Max(int x) => x; public static int Max(int x, int y) => x; }\npublic class Use { public int Value = Keys.Max(1); public string Label = nameof(Keys.Max); }', 2, None),
        ('mixed-overloads', 'using static Keys; using static Other;\npublic static class Keys { public static int Max(int x) => x; }\npublic static class Other { public static int Max(string x) => 0; }\npublic class Use { public string Label = nameof(Max); }', None, 'Cannot prove rename binding'),
        ('unresolved-nameof', 'public static class Keys { public static int Max; }\npublic class Use { public string Label = nameof(Missing.Max); }', None, 'Cannot prove rename binding'),
        ('ambiguous-nameof', 'using Left; using Right;\npublic static class Keys { public static int Max; }\nnamespace Left { public class Both { public static int Max; } }\nnamespace Right { public class Both { public static int Max; } }\npublic class Use { public string Label = nameof(Both.Max); }', None, 'Cannot prove rename binding'),
        ('failed-overload', 'public static class Keys { public static int Max(int x) => x; }\npublic class Use { public int Value = Keys.Max("bad"); }', None, 'Cannot prove rename binding'),
        ('conditional-overload', '#if TARGET\nusing K = Keys;\n#else\nusing K = System.Math;\n#endif\npublic static class Keys { public static int Max; }\npublic class Use { public int Value = Keys.Max; public string Label = nameof(K.Max); }', None, 'Conflicting conditional binding'),
    ]
    for label, content, count, error in cases:
        case = folder / label
        case.mkdir(exist_ok=True)
        fixture = case / 'Fixture.cs'
        before = encoded(content)
        fixture.write_bytes(before)
        if error is None or label == 'mixed-overloads':
            compile([fixture], case / 'Before.dll', label + '-compile-before')
        request = {'TypeName': 'Keys', 'TypeAssembly': 'NameofFixture', 'Renames': [{'From': 'Max', 'To': 'Maximum'}],
                   'Writable': [str(fixture)], 'Assemblies': [{'Name': 'NameofFixture', 'Sources': [str(fixture)],
                   'References': list(map(str, references)), 'Defines': []}]}
        input_file, output_file = case / 'request.json', case / 'response.json'
        input_file.write_text(json.dumps(request), encoding='utf-8')
        command = list(map(str, [dotnet, folder / 'Rename.dll', input_file, output_file]))
        result = run_process(command, capture_output=True, env=environment)
        (case / 'scan.log').write_bytes(result.stdout + result.stderr)
        commands.append({'label': label, 'command': command, 'exit': result.returncode, 'expectedExit': 1 if error else 0})
        (folder / 'commands.json').write_text(json.dumps(commands, indent=2), encoding='utf-8')
        assert fixture.read_bytes() == before, label + ': Preview wrote source.'
        if error:
            assert result.returncode == 1 and error in result.stderr.decode(), (label, result.stderr.decode())
            assert not output_file.exists(), label + ': failed Preview produced a response.'
        else:
            assert result.returncode == 0, (label, result.stderr.decode())
            changes = json.loads(output_file.read_text())['Changes']
            assert len(changes) == 1 and changes[0]['ReferenceCount'] == count, label
            assert base64.b64decode(changes[0]['Before']) == before, label
            after = encoded(content.replace('Keys.Max', 'Keys.Maximum'))
            assert base64.b64decode(changes[0]['After']) == after, label
            # The owning generator updates declarations after the caller preview.
            fixture.write_bytes(after.replace(b'int Max', b'int Maximum'))
            try:
                compile([fixture], case / 'After.dll', label + '-compile-after')
            finally:
                fixture.write_bytes(before)
        lines.append('PASS ' + label + ': exact preview bytes and counts, no writes, semantic candidate classification')
    (folder / 'results.txt').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    print('\n'.join(lines))


if __name__ == '__main__':
    main()
