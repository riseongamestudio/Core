using System;

namespace RiseOn.Core.Editor {
    /// <summary>One explicit UI command, deferred out of OnGUI and cancelled with its page.</summary>
    internal sealed class RootDeferredCommands : IDisposable {
        readonly Action<Action> schedule, cancel;
        Action pending;
        bool disposed;
        internal bool Pending => pending != null;
        internal string Error { get; private set; }
        internal event Action Changed;
        internal RootDeferredCommands(Action<Action> schedule, Action<Action> cancel) {
            this.schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
            this.cancel = cancel ?? throw new ArgumentNullException(nameof(cancel));
        }
        internal bool Post(Action command) {
            if (disposed || Pending) return false;
            if (command == null) throw new ArgumentNullException(nameof(command));
            Action run = null;
            run = () => {
                if (disposed || !ReferenceEquals(pending, run)) return;
                pending = null;
                try { command(); Error = null; }
                catch (Exception error) { Error = "Overview command failed: " + error.Message; }
                Changed?.Invoke();
            };
            pending = run;
            schedule(run);
            return true;
        }
        public void Dispose() {
            if (disposed) return;
            disposed = true;
            if (pending != null) cancel(pending);
            pending = null;
            Changed = null;
        }
    }
}