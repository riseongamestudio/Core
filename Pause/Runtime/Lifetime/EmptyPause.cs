using System;

namespace RiseOn.Core.Pause {
    internal sealed class EmptyPause : IDisposable {
        internal static readonly EmptyPause instance = new();

        private EmptyPause() { }

        public void Dispose() { }
    }
}