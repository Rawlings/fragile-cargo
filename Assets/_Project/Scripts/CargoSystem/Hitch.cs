using UnityEngine;

namespace FragileCargo.CargoSystem
{
    /// <summary>Creates the hitch joint between a towing body and a trailer body from a <see cref="HitchConfig"/>.</summary>
    public static class Hitch
    {
        /// <summary>
        /// Joins the trailer to the towing body. The joint lives on the trailer, so destroying the joint (or a break force) detaches it.
        /// Linear motion is locked at the anchors; the trailer may swing within the configured yaw/pitch/roll limits.
        /// Positions are taken from the config, so the trailer must already be placed so the anchors coincide.
        /// </summary>
        public static ConfigurableJoint Attach(Rigidbody towing, Rigidbody trailer, HitchConfig config)
        {
            var joint = trailer.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = towing;
            joint.autoConfigureConnectedAnchor = false;
            Apply(joint, config);
            return joint;
        }

        /// <summary>Writes every <see cref="HitchConfig"/> value onto an existing hitch joint (used by Attach and by live tuning).</summary>
        public static void Apply(ConfigurableJoint joint, HitchConfig config)
        {
            joint.anchor = config.AnchorOnTrailer;
            joint.connectedAnchor = config.AnchorOnTow;

            joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = ConfigurableJointMotion.Limited; // pitch (about the shared X axis)
            joint.angularYMotion = ConfigurableJointMotion.Limited; // yaw
            joint.angularZMotion = ConfigurableJointMotion.Limited; // roll

            joint.lowAngularXLimit = new SoftJointLimit { limit = -config.PitchLimit };
            joint.highAngularXLimit = new SoftJointLimit { limit = config.PitchLimit };
            joint.angularYLimit = new SoftJointLimit { limit = config.YawLimit };
            joint.angularZLimit = new SoftJointLimit { limit = config.RollLimit };

            // Damper-only drives (spring 0): resist relative angular velocity without pulling toward a pose.
            var drive = new JointDrive { positionSpring = 0f, positionDamper = config.AngularDamping, maximumForce = float.MaxValue };
            joint.rotationDriveMode = RotationDriveMode.XYAndZ;
            joint.angularXDrive = drive;
            joint.angularYZDrive = drive;

            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = config.ProjectionDistance;
            joint.enablePreprocessing = false;
            joint.enableCollision = false;
            joint.breakForce = config.BreakForce > 0f ? config.BreakForce : float.PositiveInfinity;
            joint.breakTorque = float.PositiveInfinity;
        }
    }
}
