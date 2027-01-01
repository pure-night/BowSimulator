using System;
using UnityEngine;

namespace BowSimulator.Composition
{
    /// <summary>외부 원장이 추적하는 단일 스코프 호스트 항목.</summary>
    public sealed class TrackedScopeEntry
    {
        public string ScopeKey { get; }
        public int Generation { get; }
        public bool IsChild { get; }
        public GameObject Host { get; }
        public ManualLifetimeScope Scope { get; private set; }
        public bool HasScopeComponent => Scope != null;
        public bool IsClosing { get; private set; }
        public bool IsDisposed { get; private set; }
        public bool IsEngineDestroying { get; private set; }
        public bool HasRequestedHostDestroy { get; private set; }
        public int HostDestroyRequestCount { get; private set; }

        public TrackedScopeEntry(string scopeKey, int generation, bool isChild, GameObject host)
        {
            if (string.IsNullOrEmpty(scopeKey)) throw new ArgumentException("ScopeKey required", nameof(scopeKey));
            if (generation <= 0) throw new ArgumentOutOfRangeException(nameof(generation));
            if (!host) throw new ArgumentNullException(nameof(host));
            ScopeKey = scopeKey;
            Generation = generation;
            IsChild = isChild;
            Host = host;
        }

        public void AttachScope(ManualLifetimeScope scope)
        {
            if (!scope) throw new ArgumentNullException(nameof(scope));
            if (Scope != null) throw new InvalidOperationException("Scope already attached");
            Scope = scope;
        }

        public void MarkClosing() => IsClosing = true;
        public void MarkDisposed() => IsDisposed = true;
        public void MarkEngineDestroying() => IsEngineDestroying = true;

        internal void MarkHostDestroyRequested()
        {
            HasRequestedHostDestroy = true;
            HostDestroyRequestCount++;
        }
    }
}
