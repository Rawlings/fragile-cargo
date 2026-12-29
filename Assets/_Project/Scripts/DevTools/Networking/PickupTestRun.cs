using System.Collections;
using System.Collections.Generic;
using FragileCargo.Core.Build;
using FragileCargo.Core.Items;
using FragileCargo.Core.Level;
using FragileCargo.Core.Mounts;
using FragileCargo.Core.UI;
using UnityEngine;

namespace FragileCargo.Networking
{
    /// <summary>
    /// Dev-only (<c>-pickuptest</c>, no effect otherwise; the host process needs the flag too). The local on-foot player visits one pile of EVERY loot item type, every
    /// car mount and a package, presses the real E key (a queued Input System keyboard event, so the whole chain GameInput -> PlayerBridge -> WorldItemUse/MountPickupUse/Carry
    /// -> ServerRpc -> host is exercised), and checks the pile vanished and the shared vehicle stash gained the items. Prints one <c>[PICKUPTEST]</c> line per case,
    /// then <c>[PICKUPTEST] RESULT pass=N fail=M</c> and quits with exit code 1 on any failure. A final case spends the picked rope on a tow line.
    /// </summary>
    public sealed class PickupTestRun : MonoBehaviour
    {
        private int _pass, _fail;
        private readonly List<string> _failed = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a != "-pickuptest") continue;
                var go = new GameObject("PickupTestRun");
                go.AddComponent<PickupTestRun>();
                DontDestroyOnLoad(go);
                return;
            }
        }

        private void Start() => StartCoroutine(Run());

        private static string Opt(string name, string fallback)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return fallback;
        }

        private IEnumerator Run()
        {
            float t0 = Time.realtimeSinceStartup;
            LootPlan plan = null;
            while (Time.realtimeSinceStartup - t0 < 60f)
            {
                if (plan == null) plan = FindFirstObjectByType<LootPlan>();
                NetworkedPlayer me = NetworkedPlayer.Local;
                if (plan != null && me != null && !me.Driving && NetworkedVehicle.Rig != null && VehicleInventory.Instance != null && InventoryHub.Vehicle.UsedSlots > 0) break;
                yield return null;
            }

            if (plan == null || NetworkedPlayer.Local == null) { Finish("never got an on-foot player and a loot plan"); yield break; }
            if (PickupTestHooks.SetKeyE == null) { Finish("no key injector registered (Game assembly missing)"); yield break; }
            yield return new WaitForSeconds(1f);
            Debug.Log("[PICKUPTEST] start role=" + (FishNet.InstanceFinder.IsServerStarted ? "host" : "client") + " specs=" + plan.Specs.Length + " stashSlotsUsed=" + InventoryHub.Vehicle.UsedSlots);

            LootSpec[] specs = plan.Specs;
            string only = Opt("-pickuponly", null);
            // 1. every loot item type, bus left where it is (no personal pockets: every pile must still land in the stash)
            for (int item = 0; item < LootCatalog.Count; item++)
            {
                if (only != null && only != LootCatalog.Ids[item]) continue;
                int idx = FindSpec(specs, item);
                if (idx < 0) { Fail(LootCatalog.Ids[item], "no pile of this type in the loot plan"); continue; }
                yield return LootCase(specs[idx], false);
            }

            // 2. stash path: the bus beside the pile (rope first: the builder then spends it)
            int ropeSpec = FindSpec(specs, LootCatalog.Rope, FindSpec(specs, LootCatalog.Rope)); // a second rope pile: the first was just taken
            if (only == null || only == "Rope")
            {
                if (ropeSpec >= 0)
                {
                    yield return LootCase(specs[ropeSpec], true);
                    yield return SpendRope(specs[ropeSpec]);
                }
            }

            // 3. car mounts (the host fits them to the bus when it is in range)
            if (only == null)
            {
                for (int i = 0; i < specs.Length; i++)
                {
                    if (specs[i].Kind != LootKind.Mount) continue;
                    yield return MountCase(specs[i]);
                }

                // 4. cargo package carried by hand
                yield return PackageCase();
            }

            Finish(null);
        }

        /// <summary>The best pile of an item: a crossing pile first (the owner's report), else the first one along the route.</summary>
        private static int FindSpec(LootSpec[] specs, int item, int skip = -1)
        {
            int best = -1;
            for (int i = 0; i < specs.Length; i++)
            {
                if (i == skip || specs[i].Item != item || specs[i].Kind == LootKind.Mount) continue;
                if (specs[i].Kind == LootKind.Bridge) return i;
                if (best < 0) best = i;
            }

            return best;
        }

        private IEnumerator PlaceAt(Vector3 pile, bool bus, bool clearHands)
        {
            NetworkedPlayer me = NetworkedPlayer.Local;
            me.ServerDevPickupPlace(pile + new Vector3(1.2f, 0.4f, 0f), bus, pile + new Vector3(-9f, 0.6f, 0f), 90f, clearHands);
            float t = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t < 0.8f) yield return null;
        }

        private static WorldItem FindPile(int item, Vector3 near)
        {
            WorldItem best = null;
            float bd = 9f;
            for (int i = 0; i < WorldItem.All.Count; i++)
            {
                WorldItem w = WorldItem.All[i];
                if (w == null || !w.IsSpawned || w.ItemIndex != item) continue;
                float d = (w.transform.position - near).magnitude;
                if (d < bd) { bd = d; best = w; }
            }

            return best;
        }

        private IEnumerator PressE()
        {
            PickupTestHooks.SetKeyE(true);
            yield return null;
            yield return null;
            PickupTestHooks.SetKeyE(false);
            yield return null;
        }

        private static string PromptText()
        {
            for (int i = 0; i < InteractionPrompts.Count; i++)
            {
                IInteractionPrompt p = InteractionPrompts.At(i);
                if (p != null && p.PromptActive) return "[" + p.PromptKey + "] " + p.PromptVerb + " " + p.PromptTarget;
            }

            return "none";
        }

        private IEnumerator LootCase(LootSpec spec, bool withBus)
        {
            string name = LootCatalog.Ids[spec.Item] + (withBus ? "+bus" : "");
            ItemId id = LootSink.ToItemId(spec.Item);
            yield return PlaceAt(spec.Position, withBus, true);
            WorldItem pile = null;
            for (float w = 0f; w < 6f && pile == null; w += Time.unscaledDeltaTime)
            {
                pile = FindPile(spec.Item, spec.Position);
                yield return null;
            }

            if (pile == null) { Fail(name, "pile never streamed in at " + spec.Position); yield break; }
            yield return new WaitForSeconds(0.3f);
            int before = pile.Count, veh0 = InventoryHub.Vehicle.Count(id);
            string prompt = PromptText();
            yield return PressE();
            float t = 0f;
            int veh1 = veh0;
            while (t < 3f)
            {
                veh1 = InventoryHub.Vehicle.Count(id);
                bool gone = pile == null || !pile.IsSpawned || pile.Count < before;
                if (gone && veh1 > veh0) break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            bool pileGone = pile == null || !pile.IsSpawned || pile.Count < before;
            bool gained = veh1 > veh0;
            string where = veh1 > veh0 ? "stash" : "nowhere";
            string line = name + " pile=" + before + " prompt='" + prompt + "' stash " + veh0 + "->" + veh1 + " dest=" + where + " pileGone=" + pileGone + " t=" + t.ToString("F1");
            if (gained && pileGone && where == "stash") Pass(line); else Fail(name, line);
        }

        private IEnumerator MountCase(LootSpec spec)
        {
            var mount = (MountId)spec.Item;
            string name = "mount:" + mount;
            yield return PlaceAt(spec.Position, true, false);
            MountPickup pile = null;
            for (float w = 0f; w < 6f && pile == null; w += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < MountPickup.All.Count; i++)
                {
                    MountPickup m = MountPickup.All[i];
                    if (m != null && m.IsSpawned && m.Mount == mount && (m.transform.position - spec.Position).sqrMagnitude < 81f) pile = m;
                }

                yield return null;
            }

            if (pile == null) { Fail(name, "mount pile never streamed in at " + spec.Position); yield break; }
            yield return new WaitForSeconds(0.3f);
            string prompt = PromptText();
            bool had = NetworkedVehicle.Rig != null && NetworkedVehicle.Rig.HasMount(mount);
            yield return PressE();
            float t = 0f;
            while (t < 3f && !(pile == null || !pile.IsSpawned)) { t += Time.unscaledDeltaTime; yield return null; }
            bool gone = pile == null || !pile.IsSpawned;
            bool fitted = NetworkedVehicle.Rig != null && NetworkedVehicle.Rig.HasMount(mount);
            string line = name + " prompt='" + prompt + "' hadBefore=" + had + " fitted=" + fitted + " pileGone=" + gone + " t=" + t.ToString("F1");
            if (gone && fitted) Pass(line); else Fail(name, line);
        }

        private IEnumerator PackageCase()
        {
            NetworkedPackage pick = null;
            for (int i = 0; i < NetworkedPackage.All.Count; i++)
            {
                NetworkedPackage p = NetworkedPackage.All[i];
                if (p != null && p.IsSpawned && !p.IsCarried && (pick == null || p.Index < pick.Index)) pick = p;
            }

            if (pick == null) { Fail("package", "no package spawned on this machine"); yield break; }
            yield return PlaceAt(pick.Body.position + new Vector3(0f, -0.3f, 0f), false, false);
            var ragdoll = NetworkedPlayer.Local.GetComponent<NetworkedRagdoll>();
            for (float w = 0f; ragdoll != null && ragdoll.IsRagdolled && w < 6f; w += Time.unscaledDeltaTime) yield return null; // the teleports above can knock the player limp; E does nothing until they stand
            yield return new WaitForSeconds(0.3f);
            string prompt = PromptText();
            yield return PressE();
            float t = 0f;
            while (t < 3f && !NetworkedPlayer.Local.Carrying) { t += Time.unscaledDeltaTime; yield return null; }
            string line = "package#" + pick.Index + " dist=" + (NetworkedPlayer.Local.transform.position - pick.Body.position).magnitude.ToString("F1") + " me=" + NetworkedPlayer.Local.transform.position.ToString("F1") + " body=" + pick.Body.position.ToString("F1") + " tf=" + pick.transform.position.ToString("F1") + " carried=" + pick.IsCarried + " spawned=" + pick.IsSpawned + " prompt='" + prompt + "' carrying=" + NetworkedPlayer.Local.Carrying + " t=" + t.ToString("F1");
            if (NetworkedPlayer.Local.Carrying) Pass(line); else Fail("package", line);
        }

        /// <summary>The builder spends the rope that was just picked up: a tow line from the bus to a point 14 m ahead; the hotbar count (BuildBridge.Have) must drop by the cost.</summary>
        private IEnumerator SpendRope(LootSpec spec)
        {
            NetworkedVehicle bus = NetworkedVehicle.Rig;
            if (bus == null || BuildBridge.Local == null) { Fail("builder-rope", "no bus or build agent"); yield break; }
            yield return new WaitForSeconds(1.5f); // build cooldown
            BuildBridge.DevIgnoreRange = false; // a debug-build bypass would also skip the stock charge: this run must pay like a player
            int have0 = BuildBridge.Have(BuildItems.Rope);
            Vector3 local = new Vector3(0f, 0.7f, 2.2f);
            int cost = RopeMath.Cost(RopeKind.TowLine, 10f);
            Vector3 from = bus.transform.TransformPoint(local);
            for (int h = 0; h < 12; h++)
            {
                Vector3 dir = Quaternion.Euler(0f, h * 30f, 0f) * bus.transform.forward;
                Vector3 anchor = from + dir * 10f;
                if (!Physics.Raycast(anchor + Vector3.up * 40f, Vector3.down, out RaycastHit gh, 80f, ~0, QueryTriggerInteraction.Ignore)) continue;
                anchor.y = gh.point.y + 1.2f;
                if (RopeMath.CheckSpan(RopeKind.TowLine, from, anchor) != RopeVerdict.None || !RopeBridge.IsClear(from, anchor)) continue;
                RopeBridge.Place(RopeKind.TowLine, local, anchor, 1);
                cost = RopeMath.Cost(RopeKind.TowLine, (anchor - from).magnitude);
                break;
            }

            float t = 0f;
            int have1 = have0;
            while (t < 3f && have1 >= have0) { have1 = BuildBridge.Have(BuildItems.Rope); t += Time.unscaledDeltaTime; yield return null; }
            string line = "builder-rope hotbar rope " + have0 + "->" + have1 + " (tow line costs " + cost + ") t=" + t.ToString("F1");
            if (have0 > 0 && have1 == have0 - cost) Pass(line); else Fail("builder-rope", line);
        }

        private void Pass(string line) { _pass++; Debug.Log("[PICKUPTEST] PASS " + line); }

        private void Fail(string name, string line) { _fail++; _failed.Add(name); Debug.Log("[PICKUPTEST] FAIL " + name + ": " + line); }

        private void Finish(string abort)
        {
            if (abort != null) { _fail++; _failed.Add("abort"); Debug.Log("[PICKUPTEST] FAIL abort: " + abort); }
            Debug.Log("[PICKUPTEST] RESULT pass=" + _pass + " fail=" + _fail + (_fail > 0 ? " failed=" + string.Join(",", _failed) : "") + (_fail == 0 ? " PASS" : " FAIL"));
            if (Opt("-pickupquit", "1") == "1") Application.Quit(_fail > 0 ? 1 : 0);
        }
    }
}
