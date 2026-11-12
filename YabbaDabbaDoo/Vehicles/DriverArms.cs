using UnityEngine;

namespace YabbaDabbaDoo.Vehicles
{
    /// <summary>
    /// The driver's hands on the steering wheel (or the bike's handlebars), in every game: after the game has posed the sitting player, each arm is bent (shoulder
    /// and elbow, elbows down and out) so the hand rests on the rim at ten to two, and turns with the wheel. It eases in as they sit.
    /// </summary>
    internal sealed class DriverArms
    {
        private const float GripAngle = 60f;   // degrees either side of the top of the wheel: ten to two

        private readonly FlintstoneCar m_car;
        private Player m_player;
        private Transform[] m_left, m_right;   // upper arm, forearm, hand
        private float m_weight;

        internal DriverArms(FlintstoneCar car)
        {
            m_car = car;
        }

        /// <summary>After the seats are settled each frame: <paramref name="driver"/> is who is at the wheel (null if nobody).</summary>
        internal void Tick(Player driver, Transform seat)
        {
            if (driver != m_player)
            {
                m_player = driver;
                m_weight = 0f;
                m_left = m_right = null;
                if (driver != null)
                {
                    m_left = Bones(driver, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, "LeftArm", "LeftForeArm", "LeftHand");
                    m_right = Bones(driver, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, "RightArm", "RightForeArm", "RightHand");
                }
            }
            if (m_player == null || m_left == null || m_right == null || m_car.m_steeringWheel == null)
            {
                return;
            }
            m_weight = Mathf.MoveTowards(m_weight, 1f, Time.deltaTime * 3f);

            // The player's body may be put onto the seat after this (the game does that late in the frame): everything is worked out
            // as seen from the seat, so it lands right either way
            Transform root = m_player.transform;
            Quaternion toBody = root.rotation * Quaternion.Inverse(seat.rotation);
            Vector3 seatPos = seat.position, rootPos = root.position;
            Vector3 Body(Vector3 world) => rootPos + toBody * (world - seatPos);

            Transform t = m_car.transform;
            Transform wheel = m_car.m_steeringWheel;
            Vector3 axis = wheel.TransformDirection(m_car.m_steeringAxis).normalized;   // out of the wheel, towards the driver
            Vector3 up = Vector3.ProjectOnPlane(wheel.up, axis).normalized;
            Vector3 right = Vector3.Cross(up, axis).normalized;
            if (Vector3.Dot(right, wheel.right) < 0f)
            {
                right = -right;
            }
            float rim = m_car.m_steeringRim * t.lossyScale.x;
            float s = Mathf.Sin(GripAngle * Mathf.Deg2Rad), c = Mathf.Cos(GripAngle * Mathf.Deg2Rad);
            Vector3 centre = wheel.position + axis * 0.06f;   // (the wrist sits a little short of the rim, where the palm holds it)

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 grip = m_car.m_grips != null && m_car.m_grips.Length == 2
                    ? wheel.TransformPoint(m_car.m_grips[i])   // handlebars: on each grip
                    : centre + (right * (side * s) + up * c) * rim;
                Vector3 elbows = toBody * (-t.up + t.right * (side * 0.6f));
                Reach(i == 0 ? m_left : m_right, Body(grip), elbows, m_weight);
            }
        }

        /// <summary>
        /// A shoulder and elbow bent so the hand reaches <paramref name="target"/> (as near as the arm allows), the elbow swung towards
        /// <paramref name="elbowHint"/>; blended over the pose the game gave by <paramref name="weight"/>.
        /// </summary>
        internal static void Reach(Transform[] arm, Vector3 target, Vector3 elbowHint, float weight)
        {
            Transform upper = arm[0], lower = arm[1], hand = arm[2];
            Quaternion upperWas = upper.localRotation, lowerWas = lower.localRotation;

            Vector3 a = upper.position, b = lower.position, h = hand.position;
            float upperLength = (b - a).magnitude, lowerLength = (h - b).magnitude;
            if (upperLength < 0.01f || lowerLength < 0.01f)
            {
                return;
            }
            float reach = Mathf.Clamp((target - a).magnitude, Mathf.Abs(upperLength - lowerLength) + 0.01f, (upperLength + lowerLength) * 0.999f);

            // The elbow: bent to the angle that puts the hand that far from the shoulder (law of cosines). Bending it one way or the other
            // about the arm's own plane: whichever gets the reach right.
            float wanted = Mathf.Acos(Mathf.Clamp((upperLength * upperLength + lowerLength * lowerLength - reach * reach) / (2f * upperLength * lowerLength), -1f, 1f)) * Mathf.Rad2Deg;
            float now = Vector3.Angle(a - b, h - b);
            Vector3 bend = Vector3.Cross(b - a, h - b);
            if (bend.sqrMagnitude < 1e-6f)
            {
                bend = Vector3.Cross(target - a, elbowHint);   // (a straight arm: bend it the way the elbow should go)
            }
            bend.Normalize();
            Quaternion lowerFrom = lower.rotation;
            lower.rotation = Quaternion.AngleAxis(now - wanted, bend) * lowerFrom;
            float error = Mathf.Abs((hand.position - a).magnitude - reach);
            lower.rotation = Quaternion.AngleAxis(wanted - now, bend) * lowerFrom;
            if (Mathf.Abs((hand.position - a).magnitude - reach) > error)
            {
                lower.rotation = Quaternion.AngleAxis(now - wanted, bend) * lowerFrom;
            }

            // The shoulder: the hand swung onto the target, then the whole arm turned about that line to put the elbow down and out
            upper.rotation = Quaternion.FromToRotation(hand.position - a, target - a) * upper.rotation;
            Vector3 line = (target - a).normalized;
            Vector3 elbowNow = Vector3.ProjectOnPlane(lower.position - a, line);
            Vector3 elbowWant = Vector3.ProjectOnPlane(elbowHint, line);
            if (elbowNow.sqrMagnitude > 1e-6f && elbowWant.sqrMagnitude > 1e-6f)
            {
                upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbowNow, elbowWant, line), line) * upper.rotation;
            }

            if (weight < 1f)
            {
                upper.localRotation = Quaternion.Slerp(upperWas, upper.localRotation, weight);
                lower.localRotation = Quaternion.Slerp(lowerWas, lower.localRotation, weight);
            }
        }

        /// <summary>An arm's bones: from the humanoid rig if it is one, else by the bone names the game's player uses.</summary>
        internal static Transform[] Bones(Player player, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand, string upperName, string lowerName, string handName)
        {
            Animator animator = player.GetComponentInChildren<Animator>();
            Transform[] bones = new Transform[3];
            if (animator != null && animator.isHuman)
            {
                bones[0] = animator.GetBoneTransform(upper);
                bones[1] = animator.GetBoneTransform(lower);
                bones[2] = animator.GetBoneTransform(hand);
            }
            if (bones[0] == null || bones[1] == null || bones[2] == null)
            {
                bones[0] = Find(player.transform, upperName);
                bones[1] = Find(player.transform, lowerName);
                bones[2] = Find(player.transform, handName);
            }
            return bones[0] != null && bones[1] != null && bones[2] != null ? bones : null;
        }

        private static Transform Find(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name)
                {
                    return child;
                }
                Transform found = Find(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
