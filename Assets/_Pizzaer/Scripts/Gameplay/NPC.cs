using UnityEngine;

public enum NPCRole { Walker, Customer }

// Root component of the NPC_* prefabs. Only holds the role chosen per instance;
// the Walker / Customer behaviours read it and live in their own components.
public class NPC : MonoBehaviour
{
    [Tooltip("Walker: strolls around its start point. Customer: stands still and receives the pizza.")]
    [SerializeField] private NPCRole role = NPCRole.Walker;

    public NPCRole Role => role;
}
