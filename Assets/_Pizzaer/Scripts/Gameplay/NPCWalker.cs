using System.Collections.Generic;
using UnityEngine;

// Walker behaviour of the NPC_* prefabs: strolls to random points around where it was placed,
// pauses now and then, and avoids obstacles and edges with raycasts (decision D-004, no NavMesh).
// With a Patrol Path set (2+ waypoints) it walks the waypoints in order and loops instead of wandering, with no
// home leash; when blocked it steps aside to a recovery point, and after repeated blocks gives up the leg and
// goes back to the last waypoint reached.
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

    [Header("Patrol (optional)")]
    [Tooltip("Optional. An object whose children are waypoints (world positions), walked in order and looped. " +
             "While set (with 2 or more children) the walker follows the path instead of wandering and has no home leash. " +
             "For a back-and-forth walk list the points back again. Empty = random wandering.")]
    [SerializeField] private Transform patrolPath;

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
    // Patrol recovery: after a block the NPC steps to a point within this many MinTargetDistances of where it stands.
    const float PatrolRecoveryRadiusFactor = 2f;
    const float Acceleration = 6f;
    const float LeashMultiplier = 1.5f;
    const float FallResetDepth = 5f;
    const float AlignedAngle = 35f;
    // Blocks in a row before giving up: roaming heads home; patrolling goes back to the last waypoint reached.
    // Kept across recovery-point arrivals; reset only on a real target / waypoint arrival.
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

    // Patrol state (only used when patrolling is true).
    readonly List<Vector3> waypoints = new List<Vector3>();
    bool patrolling;
    int patrolIndex;          // waypoint being walked to
    int lastReachedIndex = -1; // last waypoint actually reached, -1 = none yet
    bool recovering;          // target is a recovery point, not a waypoint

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
        ReadPatrolPath();
        BeginRoaming();
    }

    // Reads the waypoint positions once. A path with fewer than 2 children is ignored (random wandering).
    void ReadPatrolPath()
    {
        waypoints.Clear();
        patrolling = false;
        if (patrolPath == null) return;
        for (int i = 0; i < patrolPath.childCount; i++) waypoints.Add(patrolPath.GetChild(i).position);
        if (waypoints.Count < 2)
        {
            Debug.LogWarning($"[NPC] {name}: patrol path '{patrolPath.name}' needs at least 2 child waypoints; wandering randomly instead.", this);
            waypoints.Clear();
            return;
        }
        patrolling = true;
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
        recovering = false;
        lastReachedIndex = -1;
        currentSpeed = 0f;
        stuckDetector.Reset();
        BeginRoaming();
    }

    void BeginRoaming()
    {
        target = home;
        if (patrolling)
        {
            patrolIndex = NPCLogic.FindNearestIndex(transform.position, waypoints, float.PositiveInfinity);
            target = waypoints[patrolIndex];
        }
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
        if (!patrolling && !headingHome && HorizontalDistance(transform.position, home) > radius * LeashMultiplier)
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
        headingHome = false;
        stuckDetector.Reset();
        if (patrolling)
        {
            OnArrivedPatrol();
            return;
        }
        failures = 0;
        if (rng.NextDouble() < pauseChance)
            pauseTimer = Mathf.Lerp(pauseMinSeconds, pauseMaxSeconds, (float)rng.NextDouble());
        else
            ChooseTarget();
    }

    void OnArrivedPatrol()
    {
        if (recovering)
        {
            // A recovery point is not a waypoint: carry on to the waypoint that was being walked to.
            recovering = false;
            target = waypoints[patrolIndex];
            return;
        }
        failures = 0;
        lastReachedIndex = patrolIndex;
        patrolIndex = (patrolIndex + 1) % waypoints.Count;
        if (rng.NextDouble() < pauseChance)
            pauseTimer = Mathf.Lerp(pauseMinSeconds, pauseMaxSeconds, (float)rng.NextDouble());
        else
            target = waypoints[patrolIndex];
    }

    void HandleBlockedPatrol(Vector3 blockedDirection)
    {
        failures++;
        stuckDetector.Reset();
        currentSpeed = 0f;

        if (failures >= MaxFailuresBeforeHome)
        {
            // Give up on this leg: go back to the last waypoint reached (or the one aimed at if none yet).
            int blockedIndex = patrolIndex;
            failures = 0;
            recovering = false;
            if (lastReachedIndex >= 0) patrolIndex = lastReachedIndex;
            Debug.LogWarning($"[NPC] {name} patrol leg blocked (waypoint {blockedIndex}); going back to waypoint {patrolIndex}.", this);
            target = waypoints[patrolIndex];
            return;
        }

        float minDistance = MinTargetDistance * scale;
        if (TryPickRecoveryTarget(transform.position, PatrolRecoveryRadiusFactor * minDistance, minDistance, blockedDirection, false, out Vector3 recovery))
        {
            target = recovery;
            recovering = true;
            return;
        }
        recovering = false;
        target = waypoints[patrolIndex];
    }

    // Tries up to TargetGroundTries recovery points around centre that have ground and a clear first step.
    // The first tries use the narrow cone (unless alwaysWide); the later ones the wide cone.
    bool TryPickRecoveryTarget(Vector3 centre, float pickRadius, float minDistance, Vector3 blockedDirection, bool alwaysWide, out Vector3 picked)
    {
        for (int i = 0; i < TargetGroundTries; i++)
        {
            float cone = alwaysWide || i >= NarrowRecoveryTries ? WideRecoveryCone : NPCLogic.DefaultRecoveryCone;
            Vector3 candidate = NPCLogic.PickRecoveryTarget(centre, pickRadius, transform.position, blockedDirection, minDistance, cone, rng);
            Vector3 toCandidate = candidate - transform.position;
            toCandidate.y = 0f;
            if (HasGroundAt(candidate) && !IsDirectionBlocked(toCandidate.normalized))
            {
                picked = candidate;
                return true;
            }
        }
        picked = default;
        return false;
    }

    void ChooseTarget()
    {
        if (patrolling)
        {
            recovering = false;
            target = waypoints[patrolIndex];
            return;
        }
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
        if (patrolling)
        {
            HandleBlockedPatrol(blockedDirection);
            return;
        }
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

        // Blocked on the way home: backing off straight away just leads back to the same obstacle, so go around it.
        if (TryPickRecoveryTarget(home, radius, MinTargetDistance * scale, blockedDirection, headingHome, out Vector3 recovery))
        {
            target = recovery;
            return;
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
        recovering = false;
        lastReachedIndex = -1;
        stuckDetector.Reset();
        if (patrolling) patrolIndex = NPCLogic.FindNearestIndex(transform.position, waypoints, float.PositiveInfinity);
        ChooseTarget();
    }

    static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    void OnDrawGizmosSelected()
    {
        if (patrolPath != null && patrolPath.childCount >= 2)
        {
            DrawPatrolGizmos();
            return;
        }
        Gizmos.color = Color.cyan;
        Vector3 center = Application.isPlaying ? home : transform.position;
        Gizmos.DrawWireSphere(center, radius);
    }

    // The path as a closed loop: spheres at the waypoints (first one bigger), lines between them.
    void DrawPatrolGizmos()
    {
        Gizmos.color = Color.yellow;
        int n = patrolPath.childCount;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = patrolPath.GetChild(i).position;
            Vector3 b = patrolPath.GetChild((i + 1) % n).position;
            Gizmos.DrawSphere(a, i == 0 ? 0.15f : 0.08f);
            Gizmos.DrawLine(a, b);
        }
    }
}
