using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace FragileCargo.VehiclePhysics
{
    /// <summary>
    /// Low side steps/boards of the walk-in bus shell are ghosts against STATIC scenery (contact modification): a 0.2 m lip, plank or log never catches them, so the car crawls over.
    /// Players (CharacterController) and rigid props still touch them. Pure function of the contact pair, so host and client prediction agree.
    /// </summary>
    internal static class StepGhost
    {
        private static readonly HashSet<int> Ids = new HashSet<int>();
        private static readonly HashSet<int> PlayerOnly = new HashSet<int>();
        private static bool _hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (_hooked) { Physics.ContactModifyEvent -= OnContacts; Physics.ContactModifyEventCCD -= OnContacts; }
            _hooked = false;
            Ids.Clear();
            PlayerOnly.Clear();
        }

        public static void Register(Collider c)
        {
            c.hasModifiableContacts = true;
            Ids.Add(c.GetInstanceID());
            if (_hooked) return;
            _hooked = true;
            Physics.ContactModifyEvent += OnContacts;
            Physics.ContactModifyEventCCD += OnContacts;
        }

        /// <summary>A collider that exists only for the on-foot player's movement sweep (bull bar, spare wheel, tail rails): every solver contact with it is dropped, scenery and bodies alike.</summary>
        public static void RegisterPlayerOnly(Collider c)
        {
            PlayerOnly.Add(c.GetInstanceID());
            Register(c);
        }

        private static void OnContacts(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            for (int i = 0; i < pairs.Length; i++)
            {
                ModifiableContactPair p = pairs[i];
                bool aStep = Ids.Contains(p.colliderInstanceID), bStep = Ids.Contains(p.otherColliderInstanceID);
                if (!aStep && !bStep) continue;
                if (PlayerOnly.Contains(p.colliderInstanceID) || PlayerOnly.Contains(p.otherColliderInstanceID))
                {
                    for (int c = 0; c < p.contactCount; c++) p.IgnoreContact(c);
                    continue;
                }

                int otherBody = aStep ? p.otherBodyInstanceID : p.bodyInstanceID;
                if (aStep && bStep || otherBody != 0 && !FragileCargo.Core.GhostScenery.Contains(otherBody)) continue; // static scenery (or registered kinematic scenery) only
                for (int c = 0; c < p.contactCount; c++) p.IgnoreContact(c);
            }
        }
    }
}
