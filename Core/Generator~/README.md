# Generator by Utility

Maintainer fixed `RiseOnUtilityGenerator.cs`, then rebuilt `Core/Runtime/Generator/RiseOnUtilityGenerator.dll` before committing. Unity loads the DLL is labeled `RoslynAnalyzer`; `Generator~` folder contains source and test, not accessible compilation of the game.

Maintainer running from the repo root using Git Bash:

```bash
bash Core/Generator~/build.sh
```

Script uses Unity 6000.3.19f1 compiler/runtime and reference netstandard 2.0, Microsoft.CodeAnalysis 4.3.0, System.Collections.Immutable 6.0.0 in the NuGet cache. Maintainer prepares package caches in advance; can set `UNITY` to directory Another editor or `NUGET` to another cache package when checking the toolchain.

The maintainer checks the newly built DLL with Python 3.11+ and the Unity runtime/compiler, does not need to install .NET SDK:

```text
python -I tools/test_utility_generator.py --unity-data "C:/Program Files/Unity/Hub/Editor/6000.3.19f1/Editor/Data" --workdir D:/Temp/utils-generator-checks
```

The maintainer transmits `--nuget-packages` if the cache is not at `~/.nuget/packages`. Runner uses Roslyn 4.3.0 from cache, writes commands, exit codes and logs to the audit directory outside the repo. Control includes emission Editor/Player, multiple keys, inherited/generic/nested, multiple assemblies, hold assembly via linker and diagnostic Singleton/Editor pause.

Maintainer runs additional assembly `RiseOn.Utility.Tests` using Unity batchmode: fixture Singleton checks lifecycle, duplicate instances, destroyed cache object and two Play Mode sessions disable domain reload. Compile Player Android/iOS has a consumer component for testing generates code outside the Editor. Dev uses Singleton to read [instructions](../Runtime/Singleton/README.md).
