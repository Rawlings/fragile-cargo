using System.Collections.Generic;
using FragileCargo.Game.Art;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// Budget for the camp point lights (about 2.5 ms when all burn): off in full daylight, fading in at dusk, and only near the camera.
    /// No per-frame allocations; the fire flicker keeps driving its own light and is scaled through <see cref="FireFlicker.Weight"/>.
    /// </summary>
    public sealed partial class DayCycle
    {
        private const float DuskStart = 0.06f, DuskFull = 0.3f;    // DayKey.Night: golden hour starts them, full well before dusk
        private const float NearBeyondRange = 60f, FadeBand = 25f; // full within range + 60 m of the camera, gone 25 m later
        private const float LanternIntensity = 3.2f, LanternNightFull = 0.65f;

        private struct Budgeted
        {
            public Light Light;
            public FireFlicker Flicker;
            public float Intensity, Near;
            public bool Lantern;
            public Vector3 Pos;
        }

        private Budgeted[] _budget = System.Array.Empty<Budgeted>();
        private float _night;

        private void BuildLightBudget()
        {
            var list = new List<Budgeted>();
            var flickers = new Dictionary<Light, FireFlicker>();
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (GameObject root in roots)
                foreach (FireFlicker f in root.GetComponentsInChildren<FireFlicker>(true))
                    if (f.Light != null) flickers[f.Light] = f;
            foreach (GameObject root in roots)
                foreach (Light l in root.GetComponentsInChildren<Light>(true))
                {
                    if (l.name != "FireLight" && l.name != "CampFill" && l.name != "ApronFireLight") continue;
                    flickers.TryGetValue(l, out FireFlicker f);
                    list.Add(Entry(l, l.intensity, f, false));
                }
            if (_camps != null)
                foreach (Camp c in _camps) list.Add(Entry(c.Lantern, LanternIntensity, null, true));
            _budget = list.ToArray();
        }

        private static Budgeted Entry(Light l, float intensity, FireFlicker f, bool lantern) =>
            new Budgeted { Light = l, Flicker = f, Intensity = intensity, Near = l.range + NearBeyondRange, Lantern = lantern, Pos = l.transform.position };

        private void BudgetLights()
        {
            if (_cam == null) { Camera main = Camera.main; if (main == null) return; _cam = main.transform; }
            float dusk = Mathf.Clamp01((_night - DuskStart) / (DuskFull - DuskStart));
            float lantern = Mathf.Clamp01((_night - 0.15f) / (LanternNightFull - 0.15f));
            Vector3 eye = _cam.position;
            for (int i = 0; i < _budget.Length; i++)
            {
                Budgeted b = _budget[i];
                if (b.Light == null) continue;
                float w = b.Lantern ? lantern : dusk;
                if (w > 0f) w *= Mathf.Clamp01((b.Near + FadeBand - Vector3.Distance(eye, b.Pos)) / FadeBand);
                if (b.Flicker != null) { b.Flicker.Weight = w; if (w <= 0f) b.Light.enabled = false; continue; }
                bool on = w > 0f;
                if (b.Light.enabled != on) b.Light.enabled = on;
                if (on) b.Light.intensity = b.Intensity * w;
            }
        }
    }
}
