using System;
using NUnit.Framework;

namespace RiseOn.Core.Editor.Tests {
    public sealed class PlayCheckTests {
        private const string Page = "Project/RiseOn/Sample";

        [Test]
        public void ReadySetupReportsNothing() {
            Assert.That(PlayCheck.Message("Sample", Page, () => null), Is.Null);
            Assert.That(PlayCheck.Message("Sample", Page, () => Array.Empty<string>()), Is.Null);
            Assert.That(PlayCheck.Message("Sample", Page, () => new[] { "", null, " " }), Is.Null);
        }

        [Test]
        public void SeveralProblemsBecomeOneMessageThatNamesThePage() {
            var message = PlayCheck.Message("Sample", Page, () => new[] { "First\nSecond", "Third" });
            Assert.That(message, Does.StartWith("RiseOn Sample setup is incomplete.").And.Contain("Project Settings > RiseOn > Sample."));
            Assert.That(message, Does.EndWith("\n- First\n- Second\n- Third"));
        }

        [Test]
        public void AFailingCheckIsReportedInsteadOfThrown() {
            var message = PlayCheck.Message("Sample", Page, () => throw new InvalidOperationException("Broken asset"));
            Assert.That(message, Does.EndWith("\n- Broken asset"));
        }

        [Test]
        public void RegistrationNeedsANamePageAndCheck() {
            Assert.Throws<ArgumentException>(() => PlayCheck.Register("", Page, () => null));
            Assert.Throws<ArgumentException>(() => PlayCheck.Register("Sample", " ", () => null));
            Assert.Throws<ArgumentNullException>(() => PlayCheck.Register("Sample", Page, null));
        }
    }
}