using UnityEngine;

// A glowing pillar that floats above the next place to go.
public class TargetMarker : MonoBehaviour
{
    public float height = 4f;       // how high above the target
    public float spinSpeed = 90f;   // degrees per second
    public float bobAmount = 0.3f;  // up/down movement
    public float bobSpeed = 2f;

    Vector3 basePosition;

    void Awake()
    {
        basePosition = transform.position;
    }

    // Move above a target and show the marker. Zones can carry their own
    // height, so tall buildings (the hospital) get the marker above the roof
    // while small houses keep it low.
    public void MoveTo(Transform target)
    {
        float h = height;

        InteractZone zone = target.GetComponent<InteractZone>();
        if (zone == null) zone = target.GetComponentInParent<InteractZone>();
        if (zone != null && zone.markerHeight > 0.01f) h = zone.markerHeight;

        basePosition = target.position + Vector3.up * h;
        transform.position = basePosition;
        gameObject.SetActive(true);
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
