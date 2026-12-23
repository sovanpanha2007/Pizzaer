using UnityEngine;

/// <summary>
/// Reports "stuck" when an NPC that is trying to move gains less than <c>minProgress</c> metres
/// over <c>window</c> seconds. Time spent not trying to move (pausing, turning) never counts,
/// so idling can't produce a false positive.
/// </summary>
public class NPCStuckDetector
{
    readonly float window;
    readonly float minProgress;

    Vector3 anchor;
    float elapsed;
    bool hasAnchor;

    public NPCStuckDetector(float windowSeconds, float minProgressMeters)
    {
        window = windowSeconds;
        minProgress = minProgressMeters;
    }

    /// <returns>True once per window in which the NPC wanted to move but barely did.</returns>
    public bool Tick(Vector3 position, float deltaTime, bool isTryingToMove)
    {
        if (!isTryingToMove)
        {
            Reset();
            return false;
        }

        if (!hasAnchor)
        {
            anchor = position;
            elapsed = 0f;
            hasAnchor = true;
            return false;
        }

        elapsed += deltaTime;
        if (elapsed < window) return false;

        float dx = position.x - anchor.x, dz = position.z - anchor.z;
        bool stuck = dx * dx + dz * dz < minProgress * minProgress;
        anchor = position;
        elapsed = 0f;
        return stuck;
    }

    public void Reset()
    {
        hasAnchor = false;
        elapsed = 0f;
    }
}
