# Generator of Utils

The maintainer fixed `RiseOnUtilsGenerator.cs`, then rebuilt it
 `Core/Runtime/Generator/RiseOnUtilsGenerator.dll` before committing. Unity loads the DLL
labeled `RoslynAnalyzer` ; The folder `Generator~` contains source and tests, but is not accessible
compilation of the game.

Maintainer runs from the repo root using Git Bash:

 ```bash
bash Core/Generator~/build.sh
``` 

Script uses Unity 6000.3.19f1 compiler/runtime and reference netstandard 2.0,
Microsoft.CodeAnalysis 4.3.0, System.Collections.Immutable 6.0.0 in NuGet cache.
Maintainers prepare package caches in advance; can set `UNITY` to folder
Another editor or `NUGET` to another cache package when checking the toolchain.

The maintainer checks the newly built DLL using Python 3.11+ and the runtime/compiler that comes with Unity,
No need to install .NET SDK:

 ```text
python -I tools/test_utils_generator.py --unity-data "C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Data" --workdir D:/Temp/utils-generator-checks
``` 

The maintainer transmits `--nuget-packages` if the cache is not at `~/.nuget/packages` .
Runner uses Roslyn 4.3.0 from cache, writes commands, exit code and log to the test directory
outside the repo. Control includes emission Editor/Player, multiple keys, inherited/generic/nested,
multiple assemblies, diagnostic Singleton/Editor pauses and does not generate duplicate assembly linker attributes with other generators.

The maintainer runs additional assembly `RiseOn.Core.Tests` using Unity batchmode: fixture
Singleton checks lifecycle, duplicate instances, destroyed cache objects and two Play Mode sessions
Turn off domain reload. Compile Player Android/iOS has a consumer component for testing
Generate code outside the Editor. Devs using Singleton read [instructions](../Runtime/Singleton/README.md).
