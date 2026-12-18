"""Focused controls for the compiler layout, environment and frozen snapshots."""
from pathlib import Path
import hashlib
import os
import tempfile
import unittest
from unittest.mock import patch
from unity67_dotnet import Unity67Sdk
from test_common_generator import frozen, snapshot

class CompilerChecks(unittest.TestCase):
    def test_installed_unity67_inputs_are_exact(self):
        sdk=Unity67Sdk('C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Data')
        self.assertTrue(str(sdk.compiler).replace('\\','/').endswith('DotNetSdk/sdk/10.0.303/Roslyn/bincore'))
        self.assertEqual(sdk.framework.name,'10.0.11')

    def test_old_layout_cannot_silently_fallback(self):
        with tempfile.TemporaryDirectory() as folder:
            old=Path(folder)/'NetCoreRuntime'; old.mkdir()
            (old/'dotnet.exe').write_bytes(b'not executed')
            with self.assertRaisesRegex(ValueError,'Unity 6000.7.0f1 DotNetSdk'):
                Unity67Sdk(folder)

    def test_private_environment_has_every_required_optout(self):
        before=os.environ.copy()
        sdk=Unity67Sdk('C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Data')
        with tempfile.TemporaryDirectory() as folder:
            env=sdk.environment(folder)
            for key,value in {'DOTNET_GENERATE_ASPNET_CERTIFICATE':'false','DOTNET_ADD_GLOBAL_TOOLS_TO_PATH':'false','DOTNET_CLI_TELEMETRY_OPTOUT':'1','DOTNET_NOLOGO':'1'}.items(): self.assertEqual(env[key],value)
            for key in ['DOTNET_CLI_HOME','TEMP','TMP','NUGET_PACKAGES']:
                self.assertIn(Path(folder),Path(env[key]).parents); self.assertTrue(Path(env[key]).is_dir())
        self.assertEqual(before,dict(os.environ))

    def test_frozen_snapshot_copies_only_matching_bytes(self):
        with tempfile.TemporaryDirectory() as folder:
            root=Path(folder); src=root/'input.cs'; src.write_bytes(b'original')
            manifest={'key':{'path':str(src),'sha256':hashlib.sha256(src.read_bytes()).hexdigest()}}
            target,receipt=frozen(manifest,'key',root/'stage')
            self.assertEqual(target.read_bytes(),b'original'); self.assertEqual(receipt['sha256'],manifest['key']['sha256'])
            src.write_bytes(b'new bytes')
            with self.assertRaisesRegex(ValueError,'hash mismatch'): frozen(manifest,'key',root/'rejected')
            self.assertFalse((root/'rejected').exists())

    def test_git_snapshot_rejects_empty_ref_and_escape_before_any_process(self):
        with patch('test_common_generator.subprocess.run',side_effect=AssertionError('must not run')):
            for revision,relative in [('', 'file.cs'),('HEAD','../escape.cs')]:
                with self.assertRaises(ValueError): snapshot(Path('unopened'),revision,relative,Path('unwritten'))

if __name__=='__main__': unittest.main()
