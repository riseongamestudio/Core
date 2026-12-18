# Generator and analyzer

Maintainer uses .NET SDK **8.0.408**, Roslyn **4.3.1**. Reviewer runs in this directory:

 ```powershell
dotnet restore RiseOn.Core.Pause.Generator.csproj --locked-mode
../tools~/build-generator.ps1 -Check
dotnet restore Tests/GeneratorChecks.csproj --locked-mode
dotnet run --project Tests/GeneratorChecks.csproj -c Release --no-restore
``` 

The generator editor runs the script removing `-Check` to update the DLL and then commits the DLL with source and lock files. CI build deterministic using fixed PathMap and comparing SHA256 with DLL; The checker runs generator/analyzer using Roslyn, and can check the generated and compiled code. The SDK is pinned in global.json.

| Code | Readers and handling |
|---|---|
| PAUSE001 | Dev changes implementation to top-level class, concrete, no generics, constructor with no public/internal parameters, no required members |
| PAUSE002 | Dev only keeps one implementation per seam, including other assemblies |
| PAUSE003 | Dev implements seam directly instead of creating a derived interface |
| PAUSE004 | Dev uses handle instead of writing directly Time.timeScale/AudioListener.pause; Slow motion intentionally uses local pragma with reason |
| PAUSE005 | Dev unsubscribes manually; generator automatically generates registration |

Place the implementation in a runtime assembly. Registration is generated at AfterAssembliesLoaded after the SubsystemRegistration reset and before BeforeSceneLoad; Unity 6000.3 retains this hook at Minimal and Low stripping in a runtime assembly that no scene references, so the generator does not insert an assembly attribute. Editor TypeCache rejects project-wide duplicates before Play/build; runtime does not scan or reflect for implementations. Registration does not create an instance until the first request.

[About main README](../README.md).
