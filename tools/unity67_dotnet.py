"""Strict Unity 6.7 compiler inputs and private child-process state."""
import os
from pathlib import Path

class Unity67Sdk:
    def __init__(self, data):
        self.data = Path(data).resolve()
        self.root = self.data/'DotNetSdk'
        self.dotnet = self.root/('dotnet.exe' if os.name == 'nt' else 'dotnet')
        self.compiler = self.root/'sdk/10.0.303/Roslyn/bincore'
        self.framework = self.root/'shared/Microsoft.NETCore.App/10.0.11'
        required = [self.dotnet, self.compiler/'csc.dll', self.compiler/'csc.runtimeconfig.json',
                    self.compiler/'Microsoft.CodeAnalysis.dll', self.compiler/'Microsoft.CodeAnalysis.CSharp.dll',
                    self.framework/'System.Runtime.dll']
        missing = [str(p) for p in required if not p.is_file()]
        if missing:
            raise ValueError('Unity 6000.7.0f1 DotNetSdk inputs required: '+', '.join(missing))

    def environment(self, scratch):
        scratch = Path(scratch).resolve()
        paths = {'DOTNET_CLI_HOME': scratch/'dotnet-home', 'TEMP': scratch/'temp',
                 'TMP': scratch/'temp', 'NUGET_PACKAGES': scratch/'nuget-cache'}
        for path in paths.values(): path.mkdir(parents=True, exist_ok=True)
        env = os.environ.copy()
        env.update({name: str(path) for name,path in paths.items()})
        env.update(DOTNET_GENERATE_ASPNET_CERTIFICATE='false', DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false',
                   DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_gcServer='0',
                   DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='true',
                   DOTNET_ROOT=str(self.root))
        return env
