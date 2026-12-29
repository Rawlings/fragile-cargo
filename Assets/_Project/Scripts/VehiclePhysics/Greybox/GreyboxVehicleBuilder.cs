using UnityEngine;

namespace FragileCargo.VehiclePhysics.Greybox
{
    /// <summary>
    /// Builds a primitive-shape car (box chassis, four cylinder wheels) wired to a <see cref="RaycastVehicle"/>.
    /// Used by tests, the Phase 0 spike scene and the prefab generator, so all of them exercise the same rig.
    /// Optional materials let the editor tool use real material assets; with null the primitives keep engine defaults.
    /// </summary>
    /// <summary>Shape and drivetrain flags for a greybox rig. <see cref="GreyboxVehicleBuilder.CarLayout"/> and <see cref="GreyboxVehicleBuilder.TrailerLayout"/> are the presets.</summary>
    public struct GreyboxLayout
    {
        public Vector3 ChassisSize;
        public Vector3 ChassisCenter;
        public float TrackHalfWidth;
        public float AxleOffset;
        public float MountHeight;
        public bool Cabin;
        public bool Steered;
        public bool Driven;
        public bool Handbrake;
    }

    public static class GreyboxVehicleBuilder
    {
        /// <summary>Height of the ground below the car body centre (car-local y of the ground = -this), for the bus layout at rest.</summary>
        public const float BusGround = 0.65f;

        public static readonly GreyboxLayout CarLayout = new GreyboxLayout
        {
            // The expedition minibus (CarModels.BuildMinibus): 5.6 m long, 2.2 m wide, floor 0.72 m above the ground. The chassis box IS the floor slab (a walk-in cabin sits on it),
            // the wheel mounts sit 0.2 m above its centre, so the ground is 0.2 + 0.4 (rest) + 0.45 (radius) = 0.65 m below the body centre.
            ChassisSize = new Vector3(2.1f, 0.14f, 5.0f), TrackHalfWidth = 1.0f, AxleOffset = 1.65f, MountHeight = 0.2f,
            Cabin = true, Steered = true, Driven = true, Handbrake = true,
        };

        /// <summary>A passive flatbed: four unpowered, unsteered wheels, a flat deck for the crate.</summary>
        /// <summary>The trailer is the authored 2.2 x 3.6 m flatbed scaled by this (looked small behind the BusScale 1.65 minibus). Track is only scaled by <see cref="TrailerTrackScale"/> so the wheels still fit the 2.4-2.8 m plank bridges.</summary>
        public const float TrailerScale = 1.25f, TrailerTrackScale = 1.15f;

        public static readonly GreyboxLayout TrailerLayout = new GreyboxLayout
        {
            ChassisSize = new Vector3(2.2f * TrailerScale, 0.3f * TrailerScale, 3.6f * TrailerScale), TrackHalfWidth = 0.95f * TrailerTrackScale, AxleOffset = 1.2f * TrailerScale, MountHeight = -0.1f * TrailerScale, // deck 3.08 x 5.04 m, top 1.26 m above the ground
            Cabin = false, Steered = false, Driven = false, Handbrake = false,
        };

        public static RaycastVehicle Build(VehicleConfig config, Vector3 position, Quaternion rotation,
            Material bodyMaterial = null, Material wheelMaterial = null, string name = "GreyboxCar", bool separateGraphicsRoot = false)
        {
            return Build(config, CarLayout, position, rotation, bodyMaterial, wheelMaterial, name, separateGraphicsRoot);
        }

        public static RaycastVehicle Build(VehicleConfig config, GreyboxLayout layout, Vector3 position, Quaternion rotation,
            Material bodyMaterial = null, Material wheelMaterial = null, string name = "GreyboxCar", bool separateGraphicsRoot = false)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, rotation);
            root.AddComponent<Rigidbody>();

            // The minibus art is scaled up as a whole (BusArtConfig.BusScale; authored look = 1.25): stretch the wheelbase and the chassis slab by the same factor beyond 1.25 so
            // the arches/overhangs keep their proportions and the car stays stable. Width/track are not stretched (the wheel visuals are pushed out instead).
            float zStretch = layout.Cabin ? FragileCargo.Core.BusArtConfig.Active.BusScale / 1.25f : 1f;
            float axleOffset = layout.AxleOffset * zStretch;
            var chassis = root.AddComponent<BoxCollider>();
            chassis.size = new Vector3(layout.ChassisSize.x, layout.ChassisSize.y, layout.ChassisSize.z * zStretch);
            chassis.center = layout.ChassisCenter;

            // Networked cars need ONE child holding all visuals so the netcode can smooth it independently of the physics body.
            Transform graphics = root.transform;
            if (separateGraphicsRoot)
            {
                graphics = new GameObject("Graphics").transform;
                graphics.SetParent(root.transform, false);
            }

            if (layout.Cabin) AddBusShell(root.transform);
            else if (!layout.Driven) AddDeckRails(root.transform, layout.ChassisSize, layout.ChassisCenter);
            AddVisual(graphics, "Body", PrimitiveType.Cube, Vector3.zero, layout.ChassisSize, bodyMaterial);
            if (layout.Cabin)
            {
                AddVisual(graphics, "Cabin", PrimitiveType.Cube, new Vector3(0f, 0.45f, -0.3f),
                    new Vector3(1.5f, 0.45f, 1.6f), bodyMaterial);
            }

            var wheels = new RaycastVehicle.Wheel[4];
            int index = 0;
            for (int axle = 0; axle < 2; axle++)
            {
                bool front = axle == 0;
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    var mount = new GameObject((front ? "Front" : "Rear") + (left ? "Left" : "Right") + "Mount").transform;
                    mount.SetParent(root.transform, false);
                    mount.localPosition = new Vector3(left ? -layout.TrackHalfWidth : layout.TrackHalfWidth, layout.MountHeight,
                        front ? axleOffset : -axleOffset);

                    Transform visual = AddVisual(graphics, mount.name.Replace("Mount", "Wheel"), PrimitiveType.Cylinder,
                        mount.localPosition, new Vector3(config.WheelRadius * 2f, 0.12f, config.WheelRadius * 2f), wheelMaterial);
                    // Cylinder axis is Y; wheel axle must be X. Put the mesh in a child so the parent can spin about X.
                    Transform mesh = visual.GetChild(0);
                    mesh.localRotation = Quaternion.Euler(0f, 0f, 90f);

                    wheels[index++] = new RaycastVehicle.Wheel
                    {
                        Mount = mount,
                        Visual = visual,
                        Steered = layout.Steered && front,
                        Driven = layout.Driven && !front, // rear-wheel drive
                        Handbrake = layout.Handbrake && !front,
                        Axle = axle,
                        Left = left,
                    };
                }
            }

            var vehicle = root.AddComponent<RaycastVehicle>();
            // Configure while active: the Rigidbody only derives inertia from its colliders once it exists in the physics scene.
            vehicle.Configure(config, wheels, ~0);
            return vehicle;
        }

        /// <summary>
        /// The minibus as a hollow shell of box colliders (all "Stand*": no effect on mass), so an on-foot capsule can walk in through the right-hand sliding door and stand
        /// inside: walls (left solid; right with the door opening z -0.65..0.55), roof, tailgate, nose/dash block, seats, wheel-arch covers, running boards, a rear step.
        /// Coordinates are car-local; written in "art" ground-up metres (y above the ground, z forward) and shifted by <see cref="BusGround"/>.
        /// </summary>
        public static void AddBusShell(Transform root)
        {
            const float floor = 0.72f, roofIn = 2.60f, roofTop = 2.84f;
            float k = FragileCargo.Core.BusArtConfig.Active.BusScale; // the art is scaled about the ground point; the walk-in shell follows it
            void B(string n, float x0, float x1, float y0, float y1, float z0, float z1) =>
                AddStandCollider(root, "Stand" + n, new Vector3((x0 + x1) * 0.5f * k, (y0 + y1) * 0.5f * k - BusGround, (z0 + z1) * 0.5f * k), new Vector3(x1 - x0, y1 - y0, z1 - z0) * k);
            // Left wall (driver side) solid, right wall in two pieces round the sliding-door opening; the header above the opening is a third piece.
            B("WallL", -1.08f, -0.98f, 0.55f, roofIn, -2.72f, 1.85f);
            B("WallRFront", 0.98f, 1.08f, 0.55f, roofIn, 0.55f, 1.85f);
            B("WallRRear", 0.98f, 1.08f, 0.55f, roofIn, -2.72f, -0.65f);
            B("DoorHeader", 0.98f, 1.08f, 2.57f, roofIn, -0.65f, 0.55f);
            B("Roof", -1.10f, 1.10f, roofIn, roofTop, -2.84f, 1.80f);
            B("Tailgate", -1.08f, 1.08f, 0.55f, roofIn, -2.80f, -2.70f);
            B("Nose", -1.08f, 1.08f, 0.55f, 2.40f, 1.62f, 2.80f);       // dash, scuttle, windscreen base and bonnet: solid up to the roof line
            B("SeatDriver", -0.72f, -0.18f, floor, 1.14f + FragileCargo.Core.BusSeatLayout.FrontSeatRise, 0.82f, 1.38f);
            B("SeatPass", 0.18f, 0.72f, floor, 1.14f + FragileCargo.Core.BusSeatLayout.FrontSeatRise, 0.82f, 1.38f);
            B("BenchL2", -0.98f, -0.20f, floor, 1.10f, -0.28f, 0.22f);
            B("BenchLRear", -0.98f, -0.55f, floor, 1.10f, -2.60f, -0.95f);
            B("BenchRRear", 0.55f, 0.98f, floor, 1.10f, -2.60f, -0.95f);
            B("ArchFrontL", -0.98f, -0.80f, floor, 1.00f, 1.10f, 1.62f);
            B("ArchFrontR", 0.80f, 0.98f, floor, 1.00f, 1.10f, 1.62f);
            B("ArchRearL", -0.98f, -0.80f, floor, 1.00f, -2.20f, -1.10f);
            B("ArchRearR", 0.80f, 0.98f, floor, 1.00f, -2.20f, -1.10f);
            // Running boards (0.36 m: a capsule with 0.4 m step offset walks up them onto the 0.72 m floor) and the rear bumper step.
            B("BoardR", 1.08f, 1.40f, 0.30f, 0.36f, -0.95f, 0.85f);
            // Boarding steps under the sliding-door opening (a capsule steps up 0.4 m; the floor is 0.72 art-m = 1.19 m up at BusScale 1.65): kerb 0.38 m, board 0.59 m, sill 0.88 m, floor.
            // The kerb hangs 0.2 m clear of the ground so a cambered track cannot catch it.
            B("StepRKerb", 1.08f, 1.45f, 0.12f, 0.23f, -0.60f, 0.50f);
            B("StepRBoard", 1.08f, 1.30f, 0.20f, 0.36f, -0.60f, 0.50f);
            B("StepRSill", 0.98f, 1.12f, 0.30f, 0.53f, -0.60f, 0.50f);
            B("BoardL", -1.40f, -1.08f, 0.30f, 0.36f, 0.45f, 1.85f);
            B("RearStep", -1.00f, 1.00f, 0.30f, 0.38f, -3.15f, -2.80f);
            // Player-only parts (RaycastVehicle.IsPlayerOnlyName -> StepGhost.RegisterPlayerOnly): the drawn bull bar / rear bumper and the spare wheel stick out 0.4-1.0 m beyond the solid shell,
            // but a solid collider there broke the walk-in test and the pyramid cascades. These ghost every solver contact (scenery, props, bodies) and still stop the on-foot capsule sweep.
            // Measured on the drawn bus (RigCollisionAudit [RIGPROF]) at the reference BusScale 1.18, ground-up, written in art units.
            const float r = 1.18f;
            // (rear bumper: the StandRearStep box already reaches -3.71 m; a third player box made PlayerCanWalkIntoTheBus... fail in an unexplained way: any two of three pass)
            B("PlayerBumperF", -1.25f / r, 1.25f / r, 0.35f / r, 0.71f / r, 2.67f / r, 3.64f / r);
            B("PlayerSpare", -0.15f / r, 0.98f / r, 0.80f / r, 1.90f / r, -3.82f / r, -3.30f / r);
        }

        /// <summary>Stake-rail height above the deck (m), thickness (m). 0.55 m is above a 0.45 m package: a box can wobble and tip against a rail but not slide off the side or tail.</summary>
        public const float DeckRailHeight = 0.55f, DeckRailThickness = 0.12f;
        /// <summary>Height of the invisible crate cage above the deck (m): clear of the crate (1.35 m) plus the biggest hop.</summary>
        public const float CageHeight = 2.6f;

        /// <summary>
        /// The drawn flatbed (Blender model + TrailerBodyArt, authored 2.6 x 4.5 m in art units, scaled by <see cref="TrailerScale"/>) is wider and longer than the mass-bearing chassis box
        /// (2.2 x 3.6 authored). The player-facing colliders follow the DRAWN outline: outer face of the side/tail boards and the headboard, in art units (Tools/blender/props_trailer_cargo.py:
        /// hx 1.3 + 0.065 board, tailZ 2.7 + 0.045, hz 1.8 + 0.02 + ...). Tests (RigCollisionAudit, TrailerFitTests) fail if the art moves away from these.
        /// </summary>
        public const float ArtSideOuter = 1.365f, ArtTailOuter = 2.745f, ArtHeadOuter = 1.82f;
        /// <summary>Drawbar (art units): tube radius, the A-frame ends, height below the deck top, coupling length.</summary>
        public const float ArtDrawbarHalfWidth = 0.65f, ArtDrawbarDrop = 0.24f, ArtHitchOffset = 0.85f;

        /// <summary>
        /// Invisible stake rails round the flatbed (both sides and the tail; the front stays open so the headboard/hitch never catch the car). Named "Stand*" so they add no mass.
        /// Cheap, static in the trailer's frame, no per-frame cost. The rails, the deck slab and the drawbar follow the DRAWN model (see <see cref="ArtSideOuter"/>), so a walking
        /// player is stopped where the boards are and cannot step into the tail overhang, the side boards or the A-frame.
        /// </summary>
        public static void AddDeckRails(Transform root, Vector3 chassisSize, Vector3 chassisCenter)
        {
            float top = chassisCenter.y + chassisSize.y * 0.5f, t = DeckRailThickness;
            float hx = ArtSideOuter * TrailerScale, zTail = -ArtTailOuter * TrailerScale, zHead = Mathf.Max(ArtHeadOuter * TrailerScale, chassisCenter.z + chassisSize.z * 0.5f);
            float lenZ = zHead - zTail, midZ = (zHead + zTail) * 0.5f;
            float cy = top + DeckRailHeight * 0.5f;
            float zOld = chassisCenter.z - chassisSize.z * 0.5f;   // rear edge of the mass-bearing chassis box
            // Behind zOld the drawn deck overhangs the chassis by 1.1 m. Only the planks (a thin slab, "StandDeckTail", a ghost against static scenery: RaycastVehicle.IsStepName) are modelled there:
            // they stop a walking player at torso height and never dig into a ramp toe or kerb. The rails, cage and tail wall stay at the chassis end (crate retention is tuned there; PyramidCascadeTests,
            // RampClimbTests fail when the 1.1 m overhang is solid all the way up); a ground-level player cannot reach the overhanging boards over the slab edge anyway.
            void Seg(string name, float x, float y, float sx, float sy, float za, float zb, bool tail)
            {
                GameObject g = AddStandCollider(root, (tail ? "StandDeckTail" : "Stand") + name, new Vector3(x, y, (za + zb) * 0.5f), new Vector3(sx, sy, zb - za));
                // The crate cage is a lashing for the cargo only: on its own layer the on-foot player passes through the empty air above the boards (FragileCargo.Core.RigLayers).
                if (name.StartsWith("Cage", System.StringComparison.Ordinal)) g.layer = FragileCargo.Core.RigLayers.Cage;
            }
            FragileCargo.Core.RigLayers.Ensure();
            Seg("Deck", chassisCenter.x, top - 0.14f, hx * 2f, 0.28f, zOld, zHead, false);
            Seg("", chassisCenter.x, top - TailDeckThickness * 0.5f, hx * 2f, TailDeckThickness, zTail, zOld, true);   // StandDeckTail: the overhanging planks
            Seg("RailL", chassisCenter.x - hx + t * 0.5f, cy, t, DeckRailHeight, zOld, zHead, false);
            Seg("RailR", chassisCenter.x + hx - t * 0.5f, cy, t, DeckRailHeight, zOld, zHead, false);
            Seg("RailTail", chassisCenter.x, cy, hx * 2f, DeckRailHeight, zOld, zOld + t, false);
            // Player-only rails over the tail overhang (solid for the on-foot capsule, a ghost to every solver contact: RaycastVehicle.IsPlayerOnlyName).
            Seg("PlayerRailL", chassisCenter.x - hx + t * 0.5f, cy, t, DeckRailHeight, zTail, zOld, false);
            Seg("PlayerRailR", chassisCenter.x + hx - t * 0.5f, cy, t, DeckRailHeight, zTail, zOld, false);
            Seg("PlayerRailTail", chassisCenter.x, cy, hx * 2f, DeckRailHeight, zTail, zTail + t, false);
            // Crate cage (PROVE2): chained drops make the 1.35 m crate hop 2 m above the deck; a 0.55 m rail does not stop it leaving by the tail. Invisible walls above the rails (tail, both sides) keep it on through 3+ drops.
            float cageH = CageHeight - DeckRailHeight, cageY = top + DeckRailHeight + cageH * 0.5f;
            Seg("CageL", chassisCenter.x - hx + t * 0.5f, cageY, t, cageH, zOld, zHead, false);
            Seg("CageR", chassisCenter.x + hx - t * 0.5f, cageY, t, cageH, zOld, zHead, false);
            // The drawn headboard (rail height up to the corner posts) for the on-foot sweep only: the cage front is on the cargo layer now.
            Seg("PlayerHeadboard", chassisCenter.x, top + 0.4f, hx * 2f, 0.8f, zHead - t, zHead, false);
            // Headboard: the crate also slid FORWARD off the open front in steep drops. The car is jointed to the trailer (no collision between them), so the wall is safe.
            Seg("CageFront", chassisCenter.x, top + CageHeight * 0.5f, hx * 2f, CageHeight, zHead - t, zHead, false);
            // Lid: a tumbling trailer (steep chained drops) also threw the crate out over the top. An invisible ceiling makes the cage a lashing: the crate can hop but never leave.
            Seg("CageLid", chassisCenter.x, top + CageHeight + t * 0.5f, hx * 2f, t, zOld, zHead, false);
            Seg("CageTail", chassisCenter.x, cageY, hx * 2f, cageH, zOld, zOld + t, false);
            AddDrawbar(root, top);
        }

        /// <summary>The A-frame drawbar and coupling in front of the headboard (the drawn tubes are 0.09 m thick; the colliders are 0.14 m so a capsule cannot slip between tube and box).</summary>
        private static void AddDrawbar(Transform root, float deckTop)
        {
            const float artHz = 1.8f; // headboard line in art units
            float k = TrailerScale, drawY = deckTop - ArtDrawbarDrop * k;
            float zStart = (artHz - 0.1f) * k, zEnd = (artHz + ArtHitchOffset - 0.15f) * k;   // tubes run (±0.65, hz-0.1) -> (±0.06, hitchZ-0.15)
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = new Vector3(s * ArtDrawbarHalfWidth * k, drawY, zStart), b = new Vector3(s * 0.06f * k, drawY, zEnd), d = b - a;
                var go = new GameObject(s < 0 ? "StandDrawbarL" : "StandDrawbarR");
                go.transform.SetParent(root, false);
                go.transform.localPosition = (a + b) * 0.5f;
                go.transform.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(0.14f, 0.14f, d.magnitude);
            }

            AddStandCollider(root, "StandDrawbarCross", new Vector3(0f, drawY, (artHz + 0.2f) * k), new Vector3(1.2f * k, 0.12f, 0.12f));
            AddStandCollider(root, "StandCoupler", new Vector3(0f, drawY, (artHz + ArtHitchOffset - 0.08f) * k), new Vector3(0.22f, 0.14f, 0.3f));
        }

        /// <summary>
        /// A box to stand on, on a child object so it can be told apart: <see cref="RaycastVehicle"/> leaves colliders named <see cref="RaycastVehicle.StandColliderPrefix"/>* out of the
        /// mass distribution, so adding them never changes how the vehicle drives. Cabin box: car-local centre/size.
        /// </summary>
        public static GameObject AddStandCollider(Transform root, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var box = go.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            return go;
        }

        /// <summary>Thickness (m) of the deck overhang behind the chassis box.</summary>
        public const float TailDeckThickness = 0.10f;

        // Returns a holder transform; the primitive mesh is its first child (so callers can re-orient it).
        private static Transform AddVisual(Transform parent, string name, PrimitiveType type, Vector3 localPosition,
            Vector3 scale, Material material)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = localPosition;

            GameObject mesh = GameObject.CreatePrimitive(type);
            mesh.name = "Mesh";
            DestroyCollider(mesh);
            mesh.transform.SetParent(holder, false);
            mesh.transform.localScale = type == PrimitiveType.Cylinder ? new Vector3(scale.x, scale.y * 0.5f, scale.z) : scale;
            if (material != null) mesh.GetComponent<Renderer>().sharedMaterial = material;
            return holder;
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) Object.Destroy(c);
            else Object.DestroyImmediate(c);
        }
    }
}
