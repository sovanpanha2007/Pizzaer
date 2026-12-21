using UnityEngine;

// Walker behaviour of the NPC_* prefabs: strolls to random points around where it was placed,
// pauses now and then, and avoids obstacles and edges with raycasts (decision D-004, no NavMesh).
// Only active when NPC.Role is Walker; the Customer role has its own component.
[RequireComponent(typeof(NPC))]
[RequireComponent(typeof(CharacterController))]
public class NPCWalker : MonoBehaviour
{
    [Header("Roaming")]
    [Tooltip("How far (metres) from its start position the NPC may wander.")]
    [SerializeField] private float radius = 6f;
    [Tooltip("Walking speed in metres per second.")]
    [SerializeField] private float moveSpeed = 1.2f;
    [Tooltip("Turn speed in degrees per second.")]
    [SerializeField] private float turnSpeed = 200f;

    [Header("Pausing")]
    [Tooltip("Chance (0-1) that the NPC stops for a moment when it reaches a point.")]
    [SerializeField, Range(0f, 1f)] private float pauseChance = 0.5f;
    [SerializeField] private float pauseMinSeconds = 1f;
    [SerializeField] private float pauseMaxSeconds = 4f;

    [Header("Animation")]
    [Tooltip("Ground speed (m/s) the Walk clip was authored for. Playback is scaled by speed / this value so the feet don't slide.")]
    [SerializeField] private float walkClipNaturalSpeed = 1.32f;

    [Header("Advanced")]
    [Tooltip("Tick to use Fixed Seed instead of a random one, so the same walk can be replayed (for tracking down a bug).")]
    [SerializeField] private bool useFixedSeed;
    [Tooltip("Seed for the random choices when Use Fixed Seed is on.")]
    [SerializeField] private int fixedSeed;

    const float ArriveDistance = 0.3f;
    const float MinTargetDistance = 1.5f;
    const float Acceleration = 6f;
    const float LeashMultiplier = 1.5f;
    const float FallResetDepth = 5f;
    const float AlignedAngle = 35f;
    const int MaxFailuresBeforeHome = 3;
    const int TargetGroundTries = 8;
    // Recovery targets: the first tries stay roughly behind the NPC; the later ones may go sideways,
    // so an NPC pinned between two obstacles (blocked ahead and behind) can still step out.
    const int NarrowRecoveryTries = 4;
    const float WideRecoveryCone = 150f;

    // Obstacle probe: a sphere that starts above stepOffset so ground and small steps don't count as walls.
    const float ProbeRadius = 0.25f;
    const float ProbeDistance = 0.6f;
    // Ground probe: a point this far ahead must have ground within MaxDrop below the feet.
    const float EdgeLookAhead = 0.7f;
    const float MaxDrop = 0.5f;

    static readonly int SpeedParam = Animator.StringToHash("Speed");
    static readonly int WalkSpeedMulParam = Animator.StringToHash("WalkSpeedMul");

    readonly RaycastHit[] hitBuffer = new RaycastHit[8];
    // Built in Awake because its progress threshold depends on the transform scale (read once there).
    NPCStuckDetector stuckDetector;

    CharacterController controller;
    Animator animator;
    System.Random rng;

    Vector3 home;
    Vector3 target;
    float pauseTimer;
    float currentSpeed;
    float verticalVelocity;
    // Transform scale (lossyScale.y). moveSpeed and the metre constants above are for a scale-1 NPC,
    // so everything that measures or covers ground is multiplied by this. Refreshed every Update.
    float scale = 1f;
    int failures;
    bool headingHome;
    bool warnedNoAnimator;

    /// <summary>True while the NPC is standing still on purpose (a random pause), not trying to walk.</summary>
    public bool IsPausing => pauseTimer > 0f;
    public float Radius => radius;
    public float MoveSpeed => moveSpeed;
    /// <summary>Where the NPC was placed; it roams around this point.</summary>
    public Vector3 Home => home;
    /// <summary>Seed of this walker's random choices; tests log it so a failing run can be reproduced.</summary>
    public int Seed { get; private set; }

    void Awake()
    {
        // Cache everything before the role check: a component switched off for its role can be
        // re-enabled later (e.g. a role changed from a script), and must not hit null references then.
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        Seed = useFixedSeed ? fixedSeed : GetInstanceID() ^ System.Environment.TickCount;
        rng = new System.Random(Seed);
        radius = Mathf.Max(radius, 0.5f);

        scale = Mathf.Max(transform.lossyScale.y, 0.0001f);
        // Progress needed per second to not count as stuck is 0.3 m for a scale-1 NPC. Read once here:
        // if the scale changes at runtime the threshold is not updated (the other values are).
        stuckDetector = new NPCStuckDetector(1f, 0.3f * scale);
        // Unity does not scale CharacterController.stepOffset (a world value), so a 0.3 m step would let a
        // 0.3-scale NPC climb things as tall as itself. Cap it to the scaled value; no change at scale >= 1.
        controller.stepOffset = Mathf.Min(controller.stepOffset, 0.3f * scale);

        // The Customer role is handled by its own component, so a Customer NPC does nothing here.
        if (GetComponent<NPC>().Role != NPCRole.Walker) enabled = false;
    }

    void Start()
    {
        home = transform.position;
        BeginRoaming();
    }

    /// <summary>
    /// Replays the walk for <paramref name="seed"/> from the current position: new random choices and a
    /// fresh roaming state (first pause, no target, no recovery in progress). For tests and debugging;
    /// the walker does not move to its home point. Needs Start to have run (Home is set there).
    /// </summary>
    public void Reseed(int seed)
    {
        Seed = seed;
        rng = new System.Random(seed);
        failures = 0;
        headingHome = false;
        currentSpeed = 0f;
        stuckDetector.Reset();
        BeginRoaming();
    }

    void BeginRoaming()
    {
        target = home;
        // Random first pause so several walkers placed together don't move in step.
        pauseTimer = (float)rng.NextDouble() * pauseMaxSeconds;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        scale = Mathf.Max(transform.lossyScale.y, 0.0001f);

        if (transform.position.y < home.y - FallResetDepth)
        {
            ResetToHome();
            return;
        }

        float desiredSpeed = 0f;
        if (pauseTimer > 0f)
        {
            pauseTimer -= dt;
            if (pauseTimer <= 0f) ChooseTarget();
        }
        else
        {
            desiredSpeed = StepTowardsTarget(dt);
        }

        currentSpeed = Mathf.MoveTowards(currentSpeed, desiredSpeed, Acceleration * dt);
        Move(dt);
        UpdateAnimator();

        if (stuckDetector.Tick(transform.position, dt, desiredSpeed > 0f)) HandleBlocked(transform.forward);
    }

    // Turns towards the target and returns the speed the NPC wants to walk at this frame.
    float StepTowardsTarget(float dt)
    {
        if (!headingHome && HorizontalDistance(transform.position, home) > radius * LeashMultiplier)
        {
            headingHome = true;
            target = home;
        }

        Vector3 toTarget = target - transform.position;
        toTarget.y = 0f;
        if (toTarget.magnitude <= ArriveDistance * scale)
        {
            OnArrived();
            return 0f;
        }

        Vector3 dir = toTarget.normalized;
        Quaternion wanted = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnSpeed * dt);

        // Turn on the spot first so the NPC never slides sideways.
        if (Vector3.Angle(transform.forward, dir) > AlignedAngle) return 0f;

        if (IsBlockedAhead())
        {
            HandleBlocked(transform.forward);
            return 0f;
        }
        return moveSpeed;
    }

    void OnArrived()
    {
        failures = 0;
        headingHome = false;
        stuckDetector.Reset();
        if (rng.NextDouble() < pauseChance)
            pauseTimer = Mathf.Lerp(pauseMinSeconds, pauseMaxSeconds, (float)rng.NextDouble());
        else
            ChooseTarget();
    }

    void ChooseTarget()
    {
        for (int i = 0; i < TargetGroundTries; i++)
        {
            Vector3 candidate = NPCLogic.PickWanderTarget(home, radius, transform.position, MinTargetDistance * scale, rng);
            if (HasGroundAt(candidate))
            {
                target = candidate;
                return;
            }
        }
        target = home;
        headingHome = true;
    }

    void HandleBlocked(Vector3 blockedDirection)
    {
        failures++;
        stuckDetector.Reset();
        currentSpeed = 0f;

        if (failures >= MaxFailuresBeforeHome && !headingHome)
        {
            headingHome = true;
            target = home;
            return;
        }
        if (headingHome && failures >= MaxFailuresBeforeHome) failures = 0;

        for (int i = 0; i < TargetGroundTries; i++)
        {
            // Blocked on the way home: backing off straight away just leads back to the same obstacle, so go around it.
            float cone = headingHome || i >= NarrowRecoveryTries ? WideRecoveryCone : NPCLogic.DefaultRecoveryCone;
            Vector3 candidate = NPCLogic.PickRecoveryTarget(home, radius, transform.position, blockedDirection, MinTargetDistance * scale, cone, rng);
            Vector3 toCandidate = candidate - transform.position;
            toCandidate.y = 0f;
            if (HasGroundAt(candidate) && !IsDirectionBlocked(toCandidate.normalized))
            {
                target = candidate;
                return;
            }
        }
        target = home;
        headingHome = true;
    }

    bool IsBlockedAhead() => IsDirectionBlocked(transform.forward);

    bool IsDirectionBlocked(Vector3 forward)
    {
        if (!HasGroundAt(transform.position + forward * (EdgeLookAhead * scale), MaxDrop)) return true;

        // stepOffset is a world value (capped to the scale in Awake), so it is not scaled again here; the
        // sphere sits just above it so ground and steps the NPC can climb don't count as walls.
        Vector3 origin = transform.position + Vector3.up * (controller.stepOffset + (ProbeRadius + 0.05f) * scale);
        int count = Physics.SphereCastNonAlloc(origin, ProbeRadius * scale, forward, hitBuffer, ProbeDistance * scale,
            ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitBuffer[i];
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.normal.y > 0.7f) continue; // walkable slope, not a wall
            return true;
        }
        return false;
    }

    // True when solid ground lies within maxDrop below the point's height reference (the NPC's feet level).
    bool HasGroundAt(Vector3 point, float maxDrop = float.PositiveInfinity)
    {
        float reference = Mathf.Min(transform.position.y, home.y);
        float lift = 1f;
        float length = lift + Mathf.Min(maxDrop, 3f);
        var origin = new Vector3(point.x, reference + lift, point.z);
        return Physics.Raycast(origin, Vector3.down, length, ~0, QueryTriggerInteraction.Ignore);
    }

    void Move(float dt)
    {
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        else verticalVelocity += Physics.gravity.y * dt;

        // Only the walking part is scaled (currentSpeed stays nominal for the Animator); gravity is not.
        Vector3 motion = transform.forward * (currentSpeed * scale) + Vector3.up * verticalVelocity;
        controller.Move(motion * dt);
    }

    void UpdateAnimator()
    {
        if (animator == null)
        {
            if (!warnedNoAnimator)
            {
                warnedNoAnimator = true;
                Debug.LogWarning($"[NPC] {name} has no Animator in its children; it will move without animation.", this);
            }
            return;
        }
        animator.SetFloat(SpeedParam, currentSpeed);
        float mul = currentSpeed > 0.01f ? NPCLogic.AnimSpeedMultiplier(currentSpeed, walkClipNaturalSpeed) : 1f;
        animator.SetFloat(WalkSpeedMulParam, mul);
    }

    void ResetToHome()
    {
        Debug.LogWarning($"[NPC] {name} fell below the ground and was put back at its start position.", this);
        controller.enabled = false;
        transform.position = home;
        controller.enabled = true;
        verticalVelocity = 0f;
        currentSpeed = 0f;
        failures = 0;
        headingHome = false;
        stuckDetector.Reset();
        ChooseTarget();
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Vector3 center = Application.isPlaying ? home : transform.position;
        Gizmos.DrawWireSphere(center, radius);
    }
}
