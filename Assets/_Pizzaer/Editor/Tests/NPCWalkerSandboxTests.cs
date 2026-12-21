#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Plays Sandbox_Viseth in the Editor and lets every Walker roam for two minutes of game time.
// Frames are forced to 1/30 s (Time.captureFramerate) so the run finishes in a fraction of the time
// without changing how physics or movement behave. Checks behaviour only; it cannot judge how the
// animation looks (foot sliding), which needs a person watching the Game view.
public class NPCWalkerSandboxTests
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Sandbox/Sandbox_Viseth.unity";
    const float SimulatedSeconds = 120f;
    const float FrameSeconds = 1f / 30f;
    const float MaxStuckSeconds = 3f;
    const float SpeedTolerance = 1.5f;
    // A seed that once pinned NPC_Beach between Box_B and the house 2 customer for 5 s (see the test below).
    const int PinnedSeed = -8422791;
    const float PinnedRunSeconds = 40f;

    class Tracker
    {
        public NPCWalker Walker;
        public string Name;
        public float RadiusLimit;
        public float SpeedLimit;
        public float HomeY;
        public Vector3 LastPosition;
        public Vector3 StuckAnchor;
        public float StuckTime;
        public float MaxStuckTime;
        public float MaxDistanceFromHome;
        public float MaxSpeed;
        public float MinY = float.MaxValue;
        public float Travelled;
        public int Seed;
        // Pauses that began after the walker first moved; the pause it starts with does not count.
        public int PauseStarts;
        public bool WasPausing;
    }

    [UnityTest]
    public IEnumerator Walkers_Roam_TwoMinutes_InSandboxViseth()
    {
        if (!System.IO.File.Exists(ScenePath)) Assert.Fail($"Scene not found: {ScenePath}");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var trackers = new List<Tracker>();
        bool completed = false;
        NPCPlayTestSupport.Begin();
        try
        {
            yield return new EnterPlayMode(false);
            Time.captureFramerate = Mathf.RoundToInt(1f / FrameSeconds);

            foreach (NPCWalker w in Object.FindObjectsByType<NPCWalker>(FindObjectsSortMode.None))
            {
                if (!w.enabled) continue;
                trackers.Add(new Tracker { Walker = w, Name = w.name, RadiusLimit = w.Radius * 1.5f, SpeedLimit = w.MoveSpeed * SpeedTolerance, LastPosition = w.transform.position, StuckAnchor = w.transform.position });
            }
            Assert.GreaterOrEqual(trackers.Count, 1, "No active NPCWalker found in Sandbox_Viseth. Run Pizzaer/Setup Viseth Walker Test.");

            // Let Start() run and the NPCs settle onto the ground before measuring.
            yield return null;
            yield return null;
            foreach (Tracker t in trackers)
            {
                t.HomeY = t.Walker.Home.y;
                t.Seed = t.Walker.Seed;
                t.LastPosition = t.Walker.transform.position;
                t.StuckAnchor = t.LastPosition;
            }

            float elapsed = 0f;
            while (elapsed < SimulatedSeconds)
            {
                yield return null;
                float dt = Time.deltaTime;
                elapsed += dt;
                foreach (Tracker t in trackers) Sample(t, dt);
            }
            completed = true;
        }
        finally
        {
            // A finally block cannot yield, so a failed run leaves play mode synchronously;
            // a finished run leaves it through ExitPlayMode below.
            Time.captureFramerate = 0;
            if (!completed && EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            if (!completed) NPCPlayTestSupport.End();
        }
        yield return new ExitPlayMode();
        NPCPlayTestSupport.End();

        foreach (Tracker t in trackers)
        {
            TestContext.Out.WriteLine($"{t.Name} (seed {t.Seed}): maxFromHome={t.MaxDistanceFromHome:F2} m, minY={t.MinY:F2}, maxSpeed={t.MaxSpeed:F2} m/s, " +
                                      $"travelled={t.Travelled:F1} m, pausesAfterMoving={t.PauseStarts}, longestStuck={t.MaxStuckTime:F2} s");
        }
        foreach (Tracker t in trackers)
        {
            Assert.LessOrEqual(t.MaxDistanceFromHome, t.RadiusLimit, $"{t.Name} (seed {t.Seed}) left its roaming area");
            Assert.Greater(t.MinY, t.HomeY - 0.5f, $"{t.Name} (seed {t.Seed}) fell through or off the ground");
            Assert.LessOrEqual(t.MaxSpeed, t.SpeedLimit, $"{t.Name} (seed {t.Seed}) moved faster than configured");
            Assert.Less(t.MaxStuckTime, MaxStuckSeconds, $"{t.Name} (seed {t.Seed}) stood still while trying to walk");
            Assert.Greater(t.Travelled, 20f, $"{t.Name} (seed {t.Seed}) barely moved in two minutes");
            Assert.GreaterOrEqual(t.PauseStarts, 1, $"{t.Name} (seed {t.Seed}) never paused after it started walking");
        }
        CollectionAssert.IsEmpty(NPCPlayTestSupport.Problems, "Errors or warnings were logged during the run");
    }

    // Regression for a walker pinned between Box_B and a standing customer: it used to flip between the two
    // blocked directions for 5 s. The seed is set after play mode starts (Awake already picked a random one),
    // with the walker put back on its start point first, so the walk is the one that was seen.
    [UnityTest]
    public IEnumerator Walker_PinnedBetweenBoxAndCustomer_StepsOut_WithinLimit()
    {
        if (!System.IO.File.Exists(ScenePath)) Assert.Fail($"Scene not found: {ScenePath}");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        Tracker beach = null;
        bool completed = false;
        NPCPlayTestSupport.Begin();
        try
        {
            yield return new EnterPlayMode(false);
            Time.captureFramerate = Mathf.RoundToInt(1f / FrameSeconds);

            NPCWalker walker = null;
            foreach (NPCWalker w in Object.FindObjectsByType<NPCWalker>(FindObjectsSortMode.None))
                if (w.enabled && w.name == "NPC_Beach") walker = w;
            Assert.IsNotNull(walker, "NPC_Beach not found in Sandbox_Viseth");

            yield return null;
            yield return null;
            var controller = walker.GetComponent<CharacterController>();
            controller.enabled = false;
            walker.transform.position = walker.Home;
            controller.enabled = true;
            walker.Reseed(PinnedSeed);
            yield return null;

            beach = new Tracker { Walker = walker, Name = walker.name, Seed = walker.Seed, LastPosition = walker.transform.position, StuckAnchor = walker.transform.position };
            float elapsed = 0f;
            while (elapsed < PinnedRunSeconds)
            {
                yield return null;
                float dt = Time.deltaTime;
                elapsed += dt;
                Sample(beach, dt);
            }
            completed = true;
        }
        finally
        {
            Time.captureFramerate = 0;
            if (!completed && EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            if (!completed) NPCPlayTestSupport.End();
        }
        yield return new ExitPlayMode();
        NPCPlayTestSupport.End();

        Assert.AreEqual(PinnedSeed, beach.Seed);
        Assert.Less(beach.MaxStuckTime, MaxStuckSeconds, $"{beach.Name} (seed {beach.Seed}) stood still while trying to walk");
        CollectionAssert.IsEmpty(NPCPlayTestSupport.Problems, "Errors or warnings were logged during the run");
    }

    static void Sample(Tracker t, float dt)
    {
        Vector3 p = t.Walker.transform.position;
        Vector3 step = p - t.LastPosition;
        step.y = 0f;
        t.Travelled += step.magnitude;
        t.MaxSpeed = Mathf.Max(t.MaxSpeed, step.magnitude / dt);
        t.LastPosition = p;

        t.MinY = Mathf.Min(t.MinY, p.y);
        Vector3 fromHome = p - t.Walker.Home;
        fromHome.y = 0f;
        t.MaxDistanceFromHome = Mathf.Max(t.MaxDistanceFromHome, fromHome.magnitude);

        bool pausing = t.Walker.IsPausing;
        if (pausing && !t.WasPausing && t.Travelled > 0f) t.PauseStarts++;
        t.WasPausing = pausing;

        // Standing still on purpose is fine; only time spent not pausing and not progressing counts.
        Vector3 sinceAnchor = p - t.StuckAnchor;
        sinceAnchor.y = 0f;
        if (pausing || sinceAnchor.magnitude > 0.2f)
        {
            t.StuckAnchor = p;
            t.StuckTime = 0f;
        }
        else
        {
            t.StuckTime += dt;
            t.MaxStuckTime = Mathf.Max(t.MaxStuckTime, t.StuckTime);
        }
    }
}

#endif
