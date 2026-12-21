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

    [Test]
    public void PickRecoveryTarget_WideCone_CanPickSidewaysButNeverTowardsTheBlock()
    {
        var home = Vector3.zero;
        var blocked = Vector3.right;
        var rng = new System.Random(5);
        bool sawSideways = false;
        for (int i = 0; i < 300; i++)
        {
            Vector3 dir = (NPCLogic.PickRecoveryTarget(home, 6f, home, blocked, 2f, 150f, rng) - home).normalized;
            float alongAway = Vector3.Dot(dir, Vector3.left);
            Assert.GreaterOrEqual(alongAway, Mathf.Cos(150f * Mathf.Deg2Rad) - Eps);
            if (alongAway < Mathf.Cos(60f * Mathf.Deg2Rad)) sawSideways = true;
        }
        Assert.IsTrue(sawSideways, "a wide cone should sometimes leave the narrow 60 degree cone");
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

    // ---- ShouldTakePizza ----

    // A pizza lying free (not held, no parent) next to the drop spot, nobody holding it yet.
    static bool Take(bool exists = true, bool held = false, bool hasParent = false, float dist = 0.2f, float max = 1f, bool already = false)
        => NPCLogic.ShouldTakePizza(exists, held, hasParent, dist, max, already);

    [Test]
    public void ShouldTakePizza_FreePizzaAtDropSpot_Takes()
    {
        Assert.IsTrue(Take());
    }

    [Test]
    public void ShouldTakePizza_NoPizzaInScene_DoesNothing()
    {
        Assert.IsFalse(Take(exists: false));
    }

    [Test]
    public void ShouldTakePizza_WrongHouse_PlayerStillHolds_DoesNothing()
    {
        // The zone refused the drop, so the pizza is still on the player's hold point.
        Assert.IsFalse(Take(held: true, hasParent: true, dist: 12f));
        Assert.IsFalse(Take(held: true, hasParent: true, dist: 0f));
    }

    [Test]
    public void ShouldTakePizza_NoPizzaCarried_PizzaFarFromDropSpot_DoesNothing()
    {
        // E pressed without carrying: the pizza lies back at the shop or elsewhere.
        Assert.IsFalse(Take(dist: 15f));
    }

    [Test]
    public void ShouldTakePizza_AnotherCustomerHoldsIt_DoesNothing()
    {
        Assert.IsFalse(Take(hasParent: true));
    }

    [Test]
    public void ShouldTakePizza_AlreadyHoldingIt_DoesNotTakeTwice()
    {
        Assert.IsFalse(Take(hasParent: true, already: true));
        Assert.IsFalse(Take(already: true));
    }

    [Test]
    public void ShouldTakePizza_DistanceLimitIsInclusive()
    {
        Assert.IsTrue(Take(dist: 1f, max: 1f));
        Assert.IsFalse(Take(dist: 1.01f, max: 1f));
    }

    // ---- FindNearestIndex ----

    [Test]
    public void FindNearestIndex_PicksTheClosestCandidate()
    {
        var candidates = new[] { new Vector3(10f, 0f, 0f), new Vector3(3f, 0f, 0f), new Vector3(-6f, 0f, 0f) };
        Assert.AreEqual(1, NPCLogic.FindNearestIndex(Vector3.zero, candidates, 8f));
    }

    [Test]
    public void FindNearestIndex_NoCandidates_ReturnsMinusOne()
    {
        Assert.AreEqual(-1, NPCLogic.FindNearestIndex(Vector3.zero, new Vector3[0], 8f));
    }

    [Test]
    public void FindNearestIndex_AllBeyondMaxDistance_ReturnsMinusOne()
    {
        var candidates = new[] { new Vector3(9f, 0f, 0f), new Vector3(0f, 0f, -20f) };
        Assert.AreEqual(-1, NPCLogic.FindNearestIndex(Vector3.zero, candidates, 8f));
    }

    [Test]
    public void FindNearestIndex_ExactlyAtMaxDistance_Counts()
    {
        var candidates = new[] { new Vector3(0f, 0f, 8f) };
        Assert.AreEqual(0, NPCLogic.FindNearestIndex(Vector3.zero, candidates, 8f));
    }

    [Test]
    public void FindNearestIndex_IgnoresHeightDifference()
    {
        // A house on a raised floor is still "next to" a customer standing on the street.
        var candidates = new[] { new Vector3(2f, 5f, 0f), new Vector3(4f, 0f, 0f) };
        Assert.AreEqual(0, NPCLogic.FindNearestIndex(Vector3.zero, candidates, 8f));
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
