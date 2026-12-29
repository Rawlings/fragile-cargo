using System;

namespace FragileCargo.Core
{
    /// <summary>
    /// Marks a type or static field whose static state needs no per-session reset (immutable tables built once from
    /// constants, process-constant switches). Everything else with mutable statics must have a
    /// <c>[RuntimeInitializeOnLoadMethod]</c> reset so Enter Play Mode with domain reload disabled starts each session clean;
    /// <c>StaticResetTests</c> enforces this.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field, Inherited = false)]
    public sealed class AllowStaticAttribute : Attribute
    {
        public string Reason { get; }

        public AllowStaticAttribute(string reason) { Reason = reason; }
    }
}
