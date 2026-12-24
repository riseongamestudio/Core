using System.Text.RegularExpressions;
using NUnit.Framework;

namespace RiseOn.Core.Editor.Tests {
    internal sealed class PodfileMinimumVersionTests {
        private const string Podfile = "platform :ios, '15.0'\n\ntarget 'UnityFramework' do\n  pod 'Some'\nend\n";

        [Test] public void APodfileWithoutAHookGetsOne() {
            var raised = PodfileMinimumVersion.Raise(Podfile, "15.0");
            Assert.That(raised, Does.StartWith(Podfile.TrimEnd()));
            Assert.That(raised, Does.Contain("installer.pods_project.targets").And.Contain("= '15.0' if"));
            Assert.That(raised, Does.Not.Contain("\r"));
        }

        [Test] public void TheHookOfAnotherPackageStaysTheOnlyOne() {
            var raised = PodfileMinimumVersion.Raise(Podfile + "post_install do |pods|\n  keep(pods)\nend\n", "16.0");
            Assert.That(Regex.Matches(raised, "post_install do").Count, Is.EqualTo(1));
            Assert.That(raised, Does.Contain("pods.pods_project.targets").And.Contain("keep(pods)"));
        }

        [Test] public void ASecondPassChangesNothing() {
            var raised = PodfileMinimumVersion.Raise(Podfile, "15.0");
            Assert.That(PodfileMinimumVersion.Raise(raised, "15.0"), Is.EqualTo(raised));
        }
    }
}