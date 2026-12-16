"""Portable read-only regression tests for check_ai_names.py. No Unity needed."""
import unittest
from check_ai_names import violations
OLD='utils'  # Assemble obsolete fixture data without creating an active consumer.

class NamingGateTests(unittest.TestCase):
    def test_actions_and_future_ids(self):
        for suffix in ['pack.change','pack.result','ai.install','unity.install','future.action']:
            token=OLD+'.'+suffix
            self.assertTrue(violations('Editor/Consumer.cs',('"'+token+'"').encode()),token)

    def test_filters_and_provider_references(self):
        for token in ['--pack '+OLD,'--pack='+OLD,'Id => "'+OLD+'"','Id = "'+OLD+'"','TryGetProvider("'+OLD+'", out _)','DescribeActions("'+OLD+'")','Collect(pack: "'+OLD+'")','Core provider ID remains `'+OLD+'`']:
            self.assertTrue(violations('Docs/consumer.md',token.encode()),token)

    def test_issue_ids(self):
        for suffix in ['ai-guide/missing/all','unity-cli/unavailable/all','new-issue/missing/all']:
            token=OLD+'/'+suffix
            self.assertTrue(violations('Editor/Consumer.cs',token.encode()),token)

    def test_core_ids_pass(self):
        self.assertEqual(violations('Editor/Consumer.cs',b'Id => "core"; "core.pack.change"; "core/ai-guide/missing/all"; --pack core'),[])

    def test_legitimate_utils_contracts_pass(self):
        self.assertEqual(violations('tools/utility.py',b'class TransformUtility {}\n"Editor/Utils/TargetFieldUtils.cs"\n"Local Utils/Core package"\n"com.riseon.utils.network"\n"RiseOn.Utils.LitMotion"\n"RISEONUTILS001"\nparser.add_argument("--utils")'),[])

    def test_only_released_changelog_is_exempt(self):
        self.assertEqual(violations('Core/CHANGELOG.md',('## [Unreleased]\n## [7.0.0]\n'+OLD+'.pack.change').encode()),[])
        self.assertTrue(violations('Core/CHANGELOG.md',('## [Unreleased]\n'+OLD+'.pack.change\n## [7.0.0]').encode()))

    def test_every_consumer_path_uses_same_gate(self):
        for n in range(43):
            self.assertTrue(violations('packages/consumer'+str(n)+'/Editor/Settings.cs',('"'+OLD+'.pack.change"').encode()))
        self.assertTrue(violations('project/Docs/AI/RiseOnSetup.md',('--pack '+OLD).encode()))
        self.assertTrue(violations('core-source/tools/consumer.py',('"'+OLD+'.pack.result"').encode()))

if __name__=='__main__':unittest.main(verbosity=2)
