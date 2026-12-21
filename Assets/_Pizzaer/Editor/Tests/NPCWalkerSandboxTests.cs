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
        public int PauseStarts;
        public bool WasPausing;
    }

    // Static, not captured: the iterator is rebuilt when the Editor reloads scripts on entering play mode.
    static readonly List<string> Problems = new List<string>();

    // Warnings from other scripts (e.g. the player's animator) are not this test's business;
    // anything the NPC code logs is tagged [NPC].
    static void OnLog(string message, string stack, LogType type)
    {
        bool isError = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
        if (isError || message.Contains("[NPC]")) Problems.Add($"{type}: {message}");
    }

    [UnityTest]
    public IEnumerator Walkers_Roam_TwoMinutes_InSandboxViseth()
    {
        if (!System.IO.File.Exists(ScenePath)) Assert.Ignore("Sandbox_Viseth scene not found.");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        yield return new EnterPlayMode(true);
        Problems.Clear();
        Application.logMessageReceived += OnLog;
        Time.captureFramerate = Mathf.RoundToInt(1f / FrameSeconds);

        var trackers = new List<Tracker>();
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

        Application.logMessageReceived -= OnLog;
        Time.captureFramerate = 0;
        yield return new ExitPlayMode();

        foreach (Tracker t in trackers)
        {
            TestContext.Out.WriteLine($"{t.Name}: maxFromHome={t.MaxDistanceFromHome:F2} m, minY={t.MinY:F2}, maxSpeed={t.MaxSpeed:F2} m/s, " +
                                      $"travelled={t.Travelled:F1} m, pauses={t.PauseStarts}, longestStuck={t.MaxStuckTime:F2} s");
        }
        foreach (Tracker t in trackers)
        {
            Assert.LessOrEqual(t.MaxDistanceFromHome, t.RadiusLimit, "left its roaming area");
            Assert.Greater(t.MinY, t.HomeY - 0.5f, "fell through or off the ground");
            Assert.LessOrEqual(t.MaxSpeed, t.SpeedLimit, "moved faster than configured");
            Assert.Less(t.MaxStuckTime, MaxStuckSeconds, "stood still while trying to walk");
            Assert.Greater(t.Travelled, 20f, "barely moved in two minutes");
            Assert.GreaterOrEqual(t.PauseStarts, 1, "never paused");
        }
        CollectionAssert.IsEmpty(Problems, "Errors or warnings were logged during the run");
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
        if (pausing && !t.WasPausing) t.PauseStarts++;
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
