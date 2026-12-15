using System;

namespace RiseOn.Utility.Pause {
    internal sealed class EmptyPause : IDisposable {
        internal static readonly EmptyPause instance = new();

        private EmptyPause() { }

        public void Dispose() { }
    }
}