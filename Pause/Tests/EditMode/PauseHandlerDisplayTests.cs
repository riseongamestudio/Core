using System;
using NUnit.Framework;
using RiseOn.Core.Pause.Editor;

namespace RiseOn.Core.Pause.Tests {
    public sealed class PauseHandlerDisplayTests {
        [Test]
        public void OneCustomHandlerHasTheExactTypeForScriptPing() {
            Assert.That(HandlerValidation.SingleHandler(new[] { typeof(PauseHandlerDisplayTests) }), Is.EqualTo(typeof(PauseHandlerDisplayTests)));
        }

        [Test]
        public void DefaultAndAmbiguousHandlersHaveNoMisleadingScript() {
            Assert.That(HandlerValidation.SingleHandler(Array.Empty<Type>()), Is.Null);
            Assert.That(HandlerValidation.SingleHandler(new[] { typeof(PauseHandlerDisplayTests), typeof(string) }), Is.Null);
        }
    }
}