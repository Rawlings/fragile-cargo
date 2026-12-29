using System;

namespace FragileCargo.Core.Events
{
    /// <summary>
    /// Minimal typed event channel. State changes are announced through channels instead of
    /// being polled in Update, so systems stay decoupled and cheap.
    /// </summary>
    public sealed class EventChannel<T>
    {
        private event Action<T> Raised;

        public int ListenerCount => Raised?.GetInvocationList().Length ?? 0;

        public void Subscribe(Action<T> listener)
        {
            if (listener == null) throw new ArgumentNullException(nameof(listener));
            Raised += listener;
        }

        /// <summary>Drops every listener (Enter Play Mode without a domain reload: statics survive, so a new session must start clean).</summary>
        public void Clear() => Raised = null;

        public void Unsubscribe(Action<T> listener)
        {
            Raised -= listener;
        }

        public void Raise(T payload)
        {
            Raised?.Invoke(payload);
        }
    }
}
