using UnityEngine;

// A glowing pillar that floats above the next place to go.
public class TargetMarker : MonoBehaviour
{
    public float height = 4f;       // how high above the target
    public float spinSpeed = 90f;   // degrees per second
    public float bobAmount = 0.3f;  // up/down movement
    public float bobSpeed = 2f;

    [Tooltip("0 = off (use height / the zone's markerHeight). Above 0 = pin sits this many player heights " +
             "above the ground at the target, so it stays low for a small player.")]
    public float heightInPlayerHeights = 0f;

    const float FallbackPlayerHeight = 1.8f; // used when no player is found
    const float GroundRayLength = 5f;

    Vector3 basePosition;
    PlayerMovement player;

    void Awake()
    {
        basePosition = transform.position;
    }

    // Move above a target and show the marker. Zones can carry their own
    // height, so tall buildings (the hospital) get the marker above the roof
    // while small houses keep it low. With heightInPlayerHeights set, the pin
    // is placed from the ground and the player's size instead (small scaled levels).
    public void MoveTo(Transform target)
    {
        if (heightInPlayerHeights > 0f)
        {
            basePosition = new Vector3(target.position.x,
                                       GroundY(target.position) + heightInPlayerHeights * PlayerHeight(),
                                       target.position.z);
            transform.position = basePosition;
            gameObject.SetActive(true);
            return;
        }

        float h = height;

        InteractZone zone = target.GetComponent<InteractZone>();
        if (zone == null) zone = target.GetComponentInParent<InteractZone>();
        if (zone != null && zone.markerHeight > 0.01f) h = zone.markerHeight;

        basePosition = target.position + Vector3.up * h;
        transform.position = basePosition;
        gameObject.SetActive(true);
    }

    // Ground below a point: nearest solid hit, ignoring triggers and the player.
    // No hit -> the point's own height.
    static float GroundY(Vector3 point)
    {
        RaycastHit[] hits = Physics.RaycastAll(point, Vector3.down, GroundRayLength,
                                               Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        float y = point.y;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider is CharacterController) continue;
            if (hit.distance < bestDistance) { bestDistance = hit.distance; y = hit.point.y; }
        }
        return y;
    }

    // World height of the player's capsule (scale included).
    float PlayerHeight()
    {
        if (player == null) player = FindFirstObjectByType<PlayerMovement>();
        if (player == null) return FallbackPlayerHeight;

        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller == null) return FallbackPlayerHeight;
        return controller.height * Mathf.Abs(player.transform.lossyScale.y);
    }

    // Hide the marker (game finished).
    public void Hide()
    {
        gameObject.SetActive(false);
    }

    void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f);
        transform.position = basePosition + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobAmount;
    }
}
