using System.Runtime.CompilerServices;

// Art was split out of Game: Game, DevTools and the Editor builders still use its internal helpers (ArtMaterials, WaterSplash.Sprite ...).
[assembly: InternalsVisibleTo("FragileCargo.Game")]
[assembly: InternalsVisibleTo("FragileCargo.DevTools")]
[assembly: InternalsVisibleTo("FragileCargo.EditorTools")]
