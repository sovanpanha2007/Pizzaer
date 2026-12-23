using UnityEngine;


public class PizzaPickUp : MonoBehaviour
{
    Collider col;
    Rigidbody rb;
    Transform holdPoint;
    Vector3 baseScale;   // the pizza's own size, restored on every pick up / hand over / drop

    // True while the pizza is attached to the player's hold point.
    public bool IsHeld { get { return holdPoint != null && transform.parent == holdPoint; } }

    void Awake()
    {
        col = GetComponent<Collider>();
        rb = GetComponent<Rigidbody>();
        // The pizza starts at the scene root, so its local scale is its real size. Parents (e.g. a 0.3-scale
        // player) change the scale it ends up with, so we put it back each time instead of letting it shrink.
        baseScale = transform.localScale;
    }

    // Attach to the player's hold point (empty child of the player).
    public void PickUp(Transform holdPoint)
    {
        this.holdPoint = holdPoint;
        if (rb != null) rb.isKinematic = true;
        if (col != null) col.enabled = false;
        transform.SetParent(holdPoint, false);
        transform.localScale = baseScale;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }

    // While held, follow the hold point every frame. This keeps the pizza
    // glued to the player even if something else moves it.
    void LateUpdate()
    {
        if (holdPoint == null) return;
        if (rb != null && !rb.isKinematic) rb.isKinematic = true;
        transform.position = holdPoint.position;
        transform.rotation = holdPoint.rotation;
    }

    // Used by a customer NPC: attach to its hand point without becoming "held by the player".
    // holdPoint stays null on purpose, so IsHeld is false and the shop's PickUp can take the pizza back.
    public void HandTo(Transform target)
    {
        if (rb != null) rb.isKinematic = true;
        if (col != null) col.enabled = false;
        transform.SetParent(target, false);
        transform.localScale = baseScale;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }

    // Put it back in the world at a position (used at the house later).
    public void Drop(Vector3 position)
    {
        transform.SetParent(null);
        transform.localScale = baseScale;
        transform.position = position;
        if (rb != null) rb.isKinematic = false;
        if (col != null) col.enabled = true;
        holdPoint = null;
    }
}
