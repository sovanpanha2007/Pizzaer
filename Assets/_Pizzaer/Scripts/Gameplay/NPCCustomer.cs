using UnityEngine;

// Customer behaviour of the NPC_* prefabs: stands near a house and, when the player delivers the pizza
// there, takes it, turns to the player, waves once and keeps holding it (decision D-005).
// Only active when NPC.Role is Customer; the Walker role has its own component.
//
// No Core code is touched: InteractZone drops the pizza at the drop spot only for a correct delivery and
// then fires onInteracted, so "a free pizza at my drop spot right after onInteracted" means "delivered to me".
[RequireComponent(typeof(NPC))]
public class NPCCustomer : MonoBehaviour
{
    [Header("House")]
    [Tooltip("Leave empty to use the nearest House zone within Max Zone Distance. Set it by hand when the house is " +
             "further away, the zone starts inactive, or two houses are close together.")]
    [SerializeField] private InteractZone zoneOverride;
    [Tooltip("How far (metres) the nearest House zone may be when no zone is set by hand.")]
    [SerializeField] private float maxZoneDistance = 8f;

    [Header("Receiving the pizza")]
    [Tooltip("Where the pizza is parented. The prefab builder fills this in (child 'PizzaHoldPoint').")]
    [SerializeField] private Transform holdPoint;
    [Tooltip("The pizza counts as delivered here when it lies within this many metres of the zone's drop spot.")]
    [SerializeField] private float takeDistance = 1f;
    [Tooltip("Turn speed towards the player in degrees per second.")]
    [SerializeField] private float turnSpeed = 240f;

    const float FacingToleranceDegrees = 5f;
    const float MaxTurnSeconds = 2f;

    static readonly int WaveTriggerParam = Animator.StringToHash("WaveTrigger");

    Animator animator;
    InteractZone zone;
    Transform player;
    bool turning;
    float turnTimer;
    bool warnedMissingPizza;

    /// <summary>The house zone this customer listens to, or null when none was found (the NPC then just idles).</summary>
    public InteractZone Zone => zone;

    void Awake()
    {
        // Cache before the role check so re-enabling a role-disabled component can't hit null references.
        animator = GetComponentInChildren<Animator>();
        if (holdPoint == null) holdPoint = transform.Find("PizzaHoldPoint");

        if (GetComponent<NPC>().Role != NPCRole.Customer) enabled = false;
    }

    void Start()
    {
        if (holdPoint == null)
        {
            Debug.LogWarning($"[NPC] {name} has no PizzaHoldPoint; it cannot take a pizza.", this);
            enabled = false;
            return;
        }

        zone = zoneOverride != null ? zoneOverride : FindNearestHouseZone();
        if (zone == null)
        {
            Debug.LogWarning($"[NPC] {name} found no active House zone within {maxZoneDistance} m. " +
                             "Place it closer to a house or set Zone Override. It will just stand there.", this);
            enabled = false;
            return;
        }
        zone.onInteracted.AddListener(OnZoneInteracted);
    }

    void OnDestroy()
    {
        if (zone != null) zone.onInteracted.RemoveListener(OnZoneInteracted);
    }

    // Only runs once (Start), so the lookup and list are fine; FindObjectsByType skips inactive zones.
    InteractZone FindNearestHouseZone()
    {
        var houses = new System.Collections.Generic.List<InteractZone>();
        var anchors = new System.Collections.Generic.List<Vector3>();
        foreach (InteractZone z in FindObjectsByType<InteractZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (z.zoneType != ZoneType.House) continue;
            houses.Add(z);
            anchors.Add(Anchor(z));
        }
        int index = NPCLogic.FindNearestIndex(transform.position, anchors, maxZoneDistance);
        return index < 0 ? null : houses[index];
    }

    // Where a delivered pizza lands: the zone's drop spot, or the zone itself (as InteractZone.TryDrop does).
    static Vector3 Anchor(InteractZone z) => z.dropSpot != null ? z.dropSpot.position : z.transform.position;

    void OnZoneInteracted()
    {
        PizzaPickUp pizza = zone.pizza;
        if (pizza == null)
        {
            if (!warnedMissingPizza)
            {
                warnedMissingPizza = true;
                Debug.LogWarning($"[NPC] {name}: zone {zone.name} has no Pizza set, so the delivery can't be detected.", this);
            }
            return;
        }

        Transform pizzaTransform = pizza.transform;
        float distance = Vector3.Distance(pizzaTransform.position, Anchor(zone));
        bool take = NPCLogic.ShouldTakePizza(true, pizza.IsHeld, pizzaTransform.parent != null,
            distance, takeDistance, pizzaTransform.parent == holdPoint);
        if (!take) return;

        pizza.HandTo(holdPoint);
        BeginGreeting();
    }

    void BeginGreeting()
    {
        // Looked up once per delivery, not per frame.
        PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
        player = movement != null ? movement.transform : null;
        turning = true;
        turnTimer = 0f;
    }

    void Update()
    {
        if (!turning) return;

        float dt = Time.deltaTime;
        turnTimer += dt;
        bool facing = TurnTowardsPlayer(dt);
        if (!facing && turnTimer < MaxTurnSeconds) return;

        turning = false;
        Wave();
    }

    // Returns true once the NPC looks at the player (or there is no player to look at).
    bool TurnTowardsPlayer(float dt)
    {
        if (player == null) return true;
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.0001f) return true;

        Quaternion wanted = Quaternion.LookRotation(toPlayer, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, wanted, turnSpeed * dt);
        return Quaternion.Angle(transform.rotation, wanted) <= FacingToleranceDegrees;
    }

    void Wave()
    {
        if (animator == null)
        {
            Debug.LogWarning($"[NPC] {name} has no Animator in its children; it takes the pizza without waving.", this);
            return;
        }
        // The controller plays the Wave clip once and returns to Idle by itself.
        animator.SetTrigger(WaveTriggerParam);
    }
}
