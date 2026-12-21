using UnityEngine;

// Arm pose for a character holding the pizza (a Customer NPC, and also the player in Sandbox_Viseth):
// after the Animator has written the Idle pose, the arms are pushed forward so the hands meet around
// the PizzaHoldPoint. The pizza is attached to the hold point by
// NPCCustomer; this only looks at whether something is parented there, so it switches off by itself
// when the shop's pickup takes the pizza away again.
// The left arm's weight fades to 0 while the Wave state plays.
public class NPCHoldPose : MonoBehaviour
{
    [Header("Bones (the prefab builder fills these in)")]
    [SerializeField] private Transform holdPoint;
    [SerializeField] private Transform upperArmLeft;
    [SerializeField] private Transform lowerArmLeft;
    [SerializeField] private Transform upperArmRight;
    [SerializeField] private Transform lowerArmRight;

    // Euler offsets applied on top of the animated local rotation. Values were solved so that with the
    // shared Quaternius rig the wrists end up in front of the body, about 0.27 m apart, at hip-to-chest height.
    [Header("Offsets (degrees: added to the animated pose, or the target rotations when Offsets Are Absolute is on)")]
    [SerializeField] private Vector3 upperArmLeftOffset = new Vector3(-41f, 24f, 9f);
    [SerializeField] private Vector3 lowerArmLeftOffset = new Vector3(0f, 0f, 15f);
    [SerializeField] private Vector3 upperArmRightOffset = new Vector3(-41f, -24f, -9f);
    [SerializeField] private Vector3 lowerArmRightOffset = new Vector3(0f, 0f, -15f);

    // The customers' Idle pose has the arms hanging down, so adding offsets on top of it works for them. The
    // player's controller plays other poses (e.g. Idle_Gun_Pointing raises the right arm, Walk swings both),
    // so there the offsets above are used as the bone's whole local rotation and the animation is faded out.
    [Tooltip("Off: offsets are added on top of the animated pose (customers). On: offsets are the target local rotations the arms blend to, whatever is animated (player).")]
    [SerializeField] private bool offsetsAreAbsolute;

    [Tooltip("How fast the pose fades in and out, in weight per second.")]
    [SerializeField] private float blendSpeed = 5f;

    static readonly int WaveStateHash = Animator.StringToHash("Wave");

    Animator animator;
    float holdWeight;
    // Left arm only: the shared Wave clip animates UpperArm.L / LowerArm.L (checked in the clip curves).
    float waveArmFactor = 1f;
    bool warned;

    /// <summary>Where the pizza is attached; the builder reads it to place the point between the hands.</summary>
    public Transform HoldPoint => holdPoint;
    /// <summary>Current strength of the pose, 0 (animation only) to 1 (full hold pose).</summary>
    public float Weight => holdWeight;

    void Awake()
    {
        animator = GetComponentInChildren<Animator>();
    }

    void LateUpdate()
    {
        if (!HasAllBones())
        {
            if (!warned)
            {
                warned = true;
                Debug.LogWarning($"[NPC] {name}: NPCHoldPose is missing a hold point or arm bone; no hold pose. Rebuild the prefabs.", this);
            }
            return;
        }

        float dt = Time.deltaTime;
        float target = holdPoint.childCount > 0 ? 1f : 0f;
        holdWeight = Mathf.MoveTowards(holdWeight, target, blendSpeed * dt);
        waveArmFactor = Mathf.MoveTowards(waveArmFactor, IsWaving() ? 0f : 1f, blendSpeed * dt);
        if (holdWeight <= 0f) return;

        Apply(holdWeight * waveArmFactor, holdWeight);
    }

    /// <summary>Blends the arms towards the offsets (added to the current local rotations, or used as target rotations when Offsets Are Absolute is on), scaled by the given weights (0-1).</summary>
    public void Apply(float leftWeight, float rightWeight)
    {
        Blend(upperArmLeft, upperArmLeftOffset, leftWeight);
        Blend(lowerArmLeft, lowerArmLeftOffset, leftWeight);
        Blend(upperArmRight, upperArmRightOffset, rightWeight);
        Blend(lowerArmRight, lowerArmRightOffset, rightWeight);
    }

    void Blend(Transform bone, Vector3 offsetEuler, float weight)
    {
        Quaternion offset = Quaternion.Euler(offsetEuler);
        bone.localRotation = offsetsAreAbsolute
            ? Quaternion.Slerp(bone.localRotation, offset, weight)
            : bone.localRotation * Quaternion.Slerp(Quaternion.identity, offset, weight);
    }

    bool HasAllBones() =>
        holdPoint != null && upperArmLeft != null && lowerArmLeft != null && upperArmRight != null && lowerArmRight != null;

    // True during the Wave state and while the Animator is blending into it.
    bool IsWaving()
    {
        if (animator == null) return false;
        return animator.GetCurrentAnimatorStateInfo(0).shortNameHash == WaveStateHash
            || animator.GetNextAnimatorStateInfo(0).shortNameHash == WaveStateHash;
    }
}
