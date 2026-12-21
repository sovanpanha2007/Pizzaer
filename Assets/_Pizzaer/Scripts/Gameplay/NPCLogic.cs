using UnityEngine;

// Pure NPC maths with no scene access, so EditMode tests can cover it (decision D-006).
public static class NPCLogic
{
    const int MaxPickAttempts = 16;
    const float RecoveryConeDegrees = 60f;

    /// <summary>
    /// Random point inside the circle of <paramref name="radius"/> around <paramref name="home"/>
    /// (same height as home) that is at least <paramref name="minDistance"/> from <paramref name="current"/>.
    /// Falls back to a point on the far side of the circle if random picks keep landing too close.
    /// </summary>
    public static Vector3 PickWanderTarget(Vector3 home, float radius, Vector3 current, float minDistance, System.Random rng)
    {
        for (int i = 0; i < MaxPickAttempts; i++)
        {
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = radius * Mathf.Sqrt((float)rng.NextDouble()); // sqrt = uniform over the disc
            var candidate = new Vector3(home.x + Mathf.Cos(angle) * dist, home.y, home.z + Mathf.Sin(angle) * dist);
            if (Horizontal(candidate, current) >= minDistance) return candidate;
        }

        Vector3 away = new Vector3(home.x - current.x, 0f, home.z - current.z);
        if (away.sqrMagnitude < 0.0001f) away = Vector3.right;
        away.Normalize();
        return new Vector3(home.x + away.x * radius, home.y, home.z + away.z * radius);
    }

    /// <summary>
    /// Target to head for after being blocked while walking along <paramref name="blockedDirection"/>:
    /// roughly the opposite way (within a 60 degree cone), kept inside the home circle.
    /// </summary>
    public static Vector3 PickRecoveryTarget(Vector3 home, float radius, Vector3 current, Vector3 blockedDirection, float minDistance, System.Random rng)
    {
        Vector3 away = new Vector3(-blockedDirection.x, 0f, -blockedDirection.z);
        if (away.sqrMagnitude < 0.0001f) away = Vector3.back;
        away.Normalize();

        float tilt = ((float)rng.NextDouble() * 2f - 1f) * RecoveryConeDegrees;
        Vector3 dir = Quaternion.Euler(0f, tilt, 0f) * away;
        float dist = Mathf.Lerp(minDistance, Mathf.Max(minDistance, radius), (float)rng.NextDouble());

        var target = new Vector3(current.x + dir.x * dist, home.y, current.z + dir.z * dist);
        Vector3 fromHome = new Vector3(target.x - home.x, 0f, target.z - home.z);
        if (fromHome.magnitude > radius)
        {
            fromHome = fromHome.normalized * radius;
            target = new Vector3(home.x + fromHome.x, home.y, home.z + fromHome.z);
        }
        return target;
    }

    /// <summary>
    /// Walk-clip playback multiplier so the feet match the real ground speed (no sliding).
    /// A clip speed of zero or less would divide by zero, so it falls back to normal playback.
    /// </summary>
    public static float AnimSpeedMultiplier(float speed, float clipSpeed)
    {
        if (clipSpeed <= 0.0001f) return 1f;
        return speed / clipSpeed;
    }

    static float Horizontal(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
