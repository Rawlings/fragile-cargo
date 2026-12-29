using System.Runtime.CompilerServices;

// Dev-only diagnostics (screenshot recorder, bots, benches, net smoke) live in FragileCargo.DevTools and probe internals.
[assembly: InternalsVisibleTo("FragileCargo.DevTools")]
