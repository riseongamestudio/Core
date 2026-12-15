using NUnit.Framework;
using RiseOn.Utility.Editor;

namespace RiseOn.Utility.Tests {
    public sealed class SkillLegacyMigrationTests {
        static string Marker => "<!-- RISEON-AI-MANAGED " + UtilityActions.HashText(AiInstallAction.SkillContent) + " -->";
        [TestCase("\n")][TestCase("\r\n")]
        public void OnlyExactCurrentBodyInLegacyGeneratedLayoutCanMigrate(string newline) {
            string expected = AiInstallAction.Managed(AiInstallAction.SkillContent);
            string legacy = Marker + newline + AiInstallAction.SkillContent;
            Assert.That(AiInstallAction.CanReplace(legacy, expected), Is.True);
            Assert.That(AiInstallAction.CanReplace(legacy + "\n", expected), Is.False);
            Assert.That(AiInstallAction.CanReplace(legacy + "user edit", expected), Is.False);
            Assert.That(AiInstallAction.CanReplace(legacy.Replace("Discover", "Custom"), expected), Is.False);
        }
        [Test] public void MarkerHashCannotAuthorizeArbitraryBody() {
            string expected = AiInstallAction.Managed(AiInstallAction.SkillContent);
            Assert.That(AiInstallAction.CanReplace(Marker + "\nuser-owned text", expected), Is.False);
            Assert.That(AiInstallAction.CanReplace(Marker.Replace("<!--", "<!--changed") + "\n" + AiInstallAction.SkillContent, expected), Is.False);
        }
        [Test] public void ExactLegacyBodyDoesNotAuthorizeUnrelatedReplacement() {
            Assert.That(AiInstallAction.CanReplace(Marker + "\n" + AiInstallAction.SkillContent, "other replacement"), Is.False);
        }
    }
}