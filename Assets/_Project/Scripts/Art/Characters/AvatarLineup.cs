using System.Collections;
using FragileCargo.Core;
using UnityEngine;

namespace FragileCargo.Game.Art
{
    /// <summary>
    /// Dev stills only: with <c>-avatarlineup X Y Z yawDegrees [speed]</c> on the command line, clones the local player's four rider looks into a row facing the given yaw (one per seat, each with its
    /// own clothing colour via <see cref="IRiderIdentity"/>), so tours can photograph every look front-on. Does nothing in a normal run. Visual only.
    /// </summary>
    public sealed class AvatarLineup : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(a, "-seatlineup") >= 0) new GameObject("SeatLineup").AddComponent<AvatarLineup>().StartCoroutine(RunSeats());
            int at = System.Array.IndexOf(a, "-avatarlineup");
            if (at < 0 || at + 4 >= a.Length) return;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var pos = new Vector3(float.Parse(a[at + 1], c), float.Parse(a[at + 2], c), float.Parse(a[at + 3], c));
            float yaw = float.Parse(a[at + 4], c);
            float speed = at + 5 < a.Length && float.TryParse(a[at + 5], System.Globalization.NumberStyles.Float, c, out float s) ? s : 0f;
            Debug.Log("[LINEUP] boot");
            new GameObject("AvatarLineup").AddComponent<AvatarLineup>().StartCoroutine(Run(pos, yaw, speed));
        }

        private static IEnumerator Run(Vector3 pos, float yaw, float speed)
        {
            Transform graphics = null;
            for (int i = 0; i < 3000 && graphics == null; i++)
            {
                var cc = FindFirstObjectByType<CharacterController>();
                graphics = cc != null ? cc.transform.Find("Graphics") : null;
                yield return null;
            }
            Debug.Log("[LINEUP] graphics " + (graphics != null));
            if (graphics == null) yield break;
            for (int i = 0; i < 60; i++) yield return null;
            Animator[] looks = graphics.GetComponentsInChildren<Animator>(true);
            Debug.Log("[LINEUP] looks " + looks.Length);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = rot * Vector3.right;
            for (int i = 0; i < looks.Length; i++)
            {
                var holder = new GameObject("Lineup_" + i);
                holder.SetActive(false);
                var id = holder.AddComponent<AvatarLineupSeat>(); id.Index = i;
                Vector3 p = pos + right * ((i - (looks.Length - 1) * 0.5f) * 0.9f);
                if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f)) p.y = hit.point.y;
                holder.transform.SetPositionAndRotation(p, rot);
                GameObject clone = Instantiate(looks[i].gameObject, holder.transform);
                clone.transform.localPosition = Vector3.zero; clone.transform.localRotation = Quaternion.identity;
                clone.name = looks[i].name;
                foreach (string shell in new[] { "Shirt", "Trousers", "Boots" })
                {
                    Transform t = clone.transform.parent == null ? null : FindDeep(clone.transform, shell);
                    if (t != null) DestroyImmediate(t.gameObject);
                }
                clone.SetActive(true);
                holder.SetActive(true);
                var anim = clone.GetComponent<Animator>();
                if (anim != null && speed > 0f) anim.SetFloat("Speed", speed);
            }
            // hide the real player look so the row is the only avatar in view
            foreach (Renderer r in graphics.GetComponentsInChildren<Renderer>(false)) r.enabled = false;
        }

        /// <summary>Dev stills: seats clones of the other three rider looks in the bus's front passenger, second-row and rear seats (the real player is the driver), each running DriverPoseIK.</summary>
        private static IEnumerator RunSeats()
        {
            CarBodyArt car = null;
            Transform graphics = null;
            for (int i = 0; i < 4000 && (car == null || graphics == null); i++)
            {
                car = FindFirstObjectByType<CarBodyArt>();
                var cc = FindFirstObjectByType<CharacterController>();
                graphics = cc != null ? cc.transform.Find("Graphics") : null;
                yield return null;
            }
            if (car == null || graphics == null) yield break;
            for (int i = 0; i < 120; i++) yield return null;
            Animator[] looks = graphics.GetComponentsInChildren<Animator>(true);
            Debug.Log("[SEATLINEUP] looks " + looks.Length);
            for (int slot = 1; slot < BusSeatLayout.Count && slot < looks.Length; slot++)
            {
                var holder = new GameObject("SeatLineup_" + slot);
                holder.SetActive(false);
                var id = holder.AddComponent<AvatarLineupSeat>(); id.Index = slot; id.Slot = slot;
                holder.transform.SetParent(car.transform, false);
                holder.transform.position = car.SeatHip[slot].position - Vector3.up * 0.6f;
                holder.transform.rotation = car.SeatHip[slot].rotation;
                GameObject clone = Instantiate(looks[slot].gameObject, holder.transform);
                clone.transform.localPosition = looks[slot].transform.localPosition; clone.transform.localRotation = Quaternion.identity;
                foreach (string shell in new[] { "Shirt", "Trousers", "Boots" })
                {
                    Transform t = FindDeep(clone.transform, shell);
                    if (t != null) DestroyImmediate(t.gameObject);
                }
                clone.SetActive(true);
                holder.SetActive(true);
                var anim = clone.GetComponent<Animator>();
                if (anim != null) anim.SetBool("Seated", true);
            }
            Debug.Log("[SEATLINEUP] seated");
        }

        private static Transform FindDeep(Transform root, string n)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }
    }
}
