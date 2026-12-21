#if UNITY_EDITOR
using NUnit.Framework;
using UnityEngine;

// EditMode tests for the pure NPC logic (decision D-006: tests live in the default editor assembly).
public class NPCLogicTests
{
    const float Eps = 0.0001f;

    static float Horizontal(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    [Test]
    public void DefaultRole_IsWalker()
    {
        Assert.AreEqual(NPCRole.Walker, default(NPCRole));
    }

    // ---- PickWanderTarget ----

    [Test]
    public void PickWanderTarget_StaysWithinRadiusAndKeepsHomeHeight()
    {
        var home = new Vector3(10f, 2f, -4f);
        var rng = new System.Random(1);
        Vector3 current = home;
        for (int i = 0; i < 500; i++)
        {
            Vector3 t = NPCLogic.PickWanderTarget(home, 6f, current, 1.5f, rng);
            Assert.LessOrEqual(Horizontal(t, home), 6f + Eps);
            Assert.AreEqual(home.y, t.y, Eps);
            current = t;
        }
    }

    [Test]
    public void PickWanderTarget_IsAtLeastMinDistanceFromCurrent()
    {
        var home = Vector3.zero;
        var rng = new System.Random(2);
        // Current position at the edge of the circle is the hardest case for the fallback.
        var current = new Vector3(6f, 0f, 0f);
        for (int i = 0; i < 500; i++)
        {
            Vector3 t = NPCLogic.PickWanderTarget(home, 6f, current, 2f, rng);
            Assert.GreaterOrEqual(Horizontal(t, current), 2f - Eps);
        }
    }

    [Test]
    public void PickWanderTarget_SameSeedGivesSameSequence()
    {
        var a = new System.Random(42);
        var b = new System.Random(42);
        for (int i = 0; i < 20; i++)
        {
            Vector3 ta = NPCLogic.PickWanderTarget(Vector3.zero, 5f, Vector3.zero, 1f, a);
            Vector3 tb = NPCLogic.PickWanderTarget(Vector3.zero, 5f, Vector3.zero, 1f, b);
            Assert.AreEqual(ta, tb);
        }
    }

    // ---- PickRecoveryTarget ----

    [Test]
    public void PickRecoveryTarget_PointsAwayFromBlockedDirectionAndStaysInRadius()
    {
        var home = Vector3.zero;
        var current = new Vector3(2f, 0f, 0f);
        var blocked = Vector3.right;
        var rng = new System.Random(3);
        for (int i = 0; i < 200; i++)
        {
            Vector3 t = NPCLogic.PickRecoveryTarget(home, 6f, current, blocked, 2f, rng);
            Assert.Less(Vector3.Dot((t - current).normalized, blocked), 0f);
            Assert.LessOrEqual(Horizontal(t, home), 6f + Eps);
        }
    }

    // ---- AnimSpeedMultiplier ----

    [Test]
    public void AnimSpeedMultiplier_IsRatioOfSpeedToClipSpeed()
    {
        Assert.AreEqual(0.5f, NPCLogic.AnimSpeedMultiplier(0.66f, 1.32f), Eps);
        Assert.AreEqual(2f, NPCLogic.AnimSpeedMultiplier(3f, 1.5f), Eps);
    }

    [Test]
    public void AnimSpeedMultiplier_ZeroClipSpeed_FallsBackToOne()
    {
        Assert.AreEqual(1f, NPCLogic.AnimSpeedMultiplier(1.2f, 0f), Eps);
        Assert.AreEqual(1f, NPCLogic.AnimSpeedMultiplier(1.2f, -3f), Eps);
    }
}

public class NPCStuckDetectorTests
{
    // window 1 s, must move at least 0.3 m per window
    static NPCStuckDetector Make() => new NPCStuckDetector(1f, 0.3f);

    [Test]
    public void ReportsStuck_AfterWindowWithNoProgress()
    {
        var d = Make();
        bool stuck = false;
        for (int i = 0; i < 12 && !stuck; i++) stuck = d.Tick(Vector3.zero, 0.1f, true);
        Assert.IsTrue(stuck);
    }

    [Test]
    public void NotStuck_BeforeWindowElapses()
    {
        var d = Make();
        for (int i = 0; i < 8; i++) Assert.IsFalse(d.Tick(Vector3.zero, 0.1f, true));
    }

    [Test]
    public void NotStuck_WhileMakingProgress()
    {
        var d = Make();
        Vector3 p = Vector3.zero;
        for (int i = 0; i < 100; i++)
        {
            p += Vector3.forward * 0.12f; // 1.2 m/s
            Assert.IsFalse(d.Tick(p, 0.1f, true));
        }
    }

    [Test]
    public void NotStuck_WhileNotTryingToMove()
    {
        var d = Make();
        for (int i = 0; i < 100; i++) Assert.IsFalse(d.Tick(Vector3.zero, 0.1f, false));
    }

    [Test]
    public void PausingDoesNotCountTowardsNextWindow()
    {
        var d = Make();
        for (int i = 0; i < 9; i++) d.Tick(Vector3.zero, 0.1f, true);
        for (int i = 0; i < 50; i++) d.Tick(Vector3.zero, 0.1f, false); // long pause resets the window
        for (int i = 0; i < 9; i++) Assert.IsFalse(d.Tick(Vector3.zero, 0.1f, true));
    }

    [Test]
    public void Reset_RestartsTheWindow()
    {
        var d = Make();
        for (int i = 0; i < 9; i++) d.Tick(Vector3.zero, 0.1f, true);
        d.Reset();
        for (int i = 0; i < 9; i++) Assert.IsFalse(d.Tick(Vector3.zero, 0.1f, true));
    }

    [Test]
    public void ReportsStuckAgain_AfterBeingReportedOnce()
    {
        var d = Make();
        int reports = 0;
        for (int i = 0; i < 40; i++) if (d.Tick(Vector3.zero, 0.1f, true)) reports++;
        Assert.GreaterOrEqual(reports, 3);
    }
}
#endif
