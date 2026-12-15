# Generator and analyzer

Maintainer uses .NET SDK **8.0.408**, Roslyn **4.3.1**. Reviewer runs in this directory:

```powershell
dotnet restore RiseOn.Utility.Pause.Generator.csproj --locked-mode
../tools~/build-generator.ps1 -Check
dotnet restore Tests/GeneratorChecks.csproj --locked-mode
dotnet run --project Tests/GeneratorChecks.csproj -c Release --no-restore
```

The generator editor runs the script to remove `-Check` to update the DLL and then commit the DLL with source and lock files. CI build deterministic using fixed PathMap and comparing SHA256 with DLL; The checker runs generator/analyzer using Roslyn, and can check the generated and compiled code. The SDK is pinned in global.json.

| Code | Reader and handling method |
|---|---|
| PAUSE001 | Dev converts implementation to top-level class, concrete, no generic, constructor no public/internal parameters, no required members |
| PAUSE002 | Dev only holds one implementation per seam, including other assemblies |
| PAUSE003 | Dev implements seam directly instead of creating a derived interface |
| PAUSE004 | Dev uses handle instead of writing directly Time.timeScale/AudioListener.pause; slow motion intentionally uses local pragma with reason |
| PAUSE005 | Dev manually unregistered; self-generating generator registration |

Dev places implementation in the assembly runtime. Registration is generated in AfterAssembliesLoaded after resetting SubsystemRegistration and before BeforeSceneLoad; AlwaysLinkAssembly keeps the assembly current in the build. Editor TypeCache blocks duplication of the entire project before Play/build; runtime does not scan/reflect for implementation. Registration does not create instances until the first request.

[About main README](../README.md).
