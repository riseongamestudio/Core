using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;

namespace RiseOn.Core.Pause.Editor {
    [InitializeOnLoad]
    internal static class PauseIssueProviderRegistration {
        static PauseIssueProviderRegistration() { ProviderRegistry.Register(new PauseIssueProvider()); }
    }
    internal sealed class PauseIssueProvider : IIssueProvider {
        public string Id => "core.pause";
        public string DisplayName => "RiseOn Pause";
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            try {
                return Describe(TypeCache.GetTypesDerivedFrom<IGameplayPauseHandler>(), TypeCache.GetTypesDerivedFrom<IAudioPauseHandler>());
            } catch { throw new InvalidOperationException("Pause issue collection failed."); }
        }
        internal static IssueDescriptor[] Describe(IEnumerable<Type> gameplay, IEnumerable<Type> audio) {
            try {
                return PauseHandlerIssues.Validate(gameplay, nameof(IGameplayPauseHandler), "gameplay")
                    .Concat(PauseHandlerIssues.Validate(audio, nameof(IAudioPauseHandler), "audio"))
                    .Select(issue => SettingsIssueProjection.Describe("core.pause", issue)).ToArray();
            } catch { throw new InvalidOperationException("Pause issue collection failed."); }
        }
    }
}