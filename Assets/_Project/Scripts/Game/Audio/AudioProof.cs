using System.Collections;
using FragileCargo.Core.Audio;
using FragileCargo.Core.Events;
using UnityEngine;

namespace FragileCargo.Game
{
    /// <summary>
    /// <c>-audioproof -audiodebug</c> (dev only): raises every audio trigger once through the real channels, so a player log shows each one reaching a
    /// voice with its clip. It proves the routing, not that gameplay raises the event.
    /// </summary>
    public sealed class AudioProof : MonoBehaviour
    {
        private IEnumerator Start()
        {
            var wait = new WaitForSecondsRealtime(1f);
            yield return new WaitForSecondsRealtime(3f);
            foreach (ImpactKind k in System.Enum.GetValues(typeof(ImpactKind)))
            {
                Debug.Log("[Audio] proof impact " + k);
                AudioEvents.Impact.Raise(new ImpactEvent(k, 9f));
                yield return wait;
            }

            foreach (UiBlipKind k in System.Enum.GetValues(typeof(UiBlipKind))) { AudioEvents.UiBlip.Raise(k); yield return null; }
            foreach (SurfaceKind k in System.Enum.GetValues(typeof(SurfaceKind))) { AudioEvents.Foot.Raise(new FootState(4f, true, k)); yield return wait; }
            Debug.Log("[Audio] proof strain");
            CargoEvents.CargoStrain.Raise(0.9f);
            yield return wait;
            Debug.Log("[Audio] proof crate broken");
            CargoEvents.LocalCrateIntegrity.Raise(new CargoIntegrity(0f, 100f, 30f));
            yield return wait;
            SfxPlayer.Honk();
            Debug.Log("[Audio] proof done");
        }
    }
}
