using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>
    /// A walking player (CharacterController) acts like an immovable object to PhysX: a bus moving into one was slammed into the ground,
    /// flipped, and lost cargo. This drops the SOLVER contacts between registered rig bodies and registered players. The player's own
    /// movement sweep is unaffected, so they still stand on and bump into the bus; they just cannot shove it (pushing is its own verb).
    /// </summary>
    public static class PlayerGhost
    {
        private static readonly HashSet<int> Players = new HashSet<int>();
        private static readonly HashSet<int> Rigs = new HashSet<int>();
        private static bool _hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_hooked) { Physics.ContactModifyEvent -= OnContacts; Physics.ContactModifyEventCCD -= OnContacts; }
            _hooked = false;
            Players.Clear();
            Rigs.Clear();
        }

        public static void RegisterRig(Rigidbody body)
        {
            Rigs.Add(body.GetInstanceID());
            Hook();
        }

        public static void RegisterPlayer(Collider player)
        {
            player.hasModifiableContacts = false; // Unity keeps reporting true after a re-enable although PhysX lost it: toggle to re-apply
            player.hasModifiableContacts = true;
            Players.Add(player.GetInstanceID());
            Hook();
        }

        private static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            Physics.ContactModifyEvent += OnContacts;
            Physics.ContactModifyEventCCD += OnContacts;
        }

        private static void OnContacts(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                ModifiableContactPair p = pairs[i];
                bool hit = Players.Contains(p.colliderInstanceID) && Rigs.Contains(p.otherBodyInstanceID)
                           || Players.Contains(p.otherColliderInstanceID) && Rigs.Contains(p.bodyInstanceID);
                if (!hit) continue;
                for (int c = 0; c < p.contactCount; c++) p.IgnoreContact(c);
            }
        }
    }
}
