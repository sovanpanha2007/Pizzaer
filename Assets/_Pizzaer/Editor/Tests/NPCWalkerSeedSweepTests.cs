#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

// Manual diagnosis tool, not part of the normal suite ([Explicit]): replays fixed seeds in Sandbox_Viseth
// (the seed that failed once, then a sweep of others) and reports every walker's longest stand-still while
// trying to walk, with where it happened and what the walker was doing. Frames are forced to 1/30 s like in
// NPCWalkerSandboxTests. Seeds are set with NPCWalker.Reseed after play mode starts (Awake has already run).
// Run it from the Test Runner (EditMode, "Explicit" tests) or with -runTests -testFilter NPCWalkerSeedSweepTests.
// The report is also written to Logs/NPCWalkerSeedSweep.txt.
public class NPCWalkerSeedSweepTests
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Sandbox/Sandbox_Viseth.unity";
    const string ReportPath = "Logs/NPCWalkerSeedSweep.txt";
    const int FailedSeed = -8422791;
    const int SweepSeedCount = 60;
    const float SimulatedSeconds = 120f;
    const float FrameSeconds = 1f / 30f;
    const float ReportStuckSeconds = 1.5f;

    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    class Run
    {
        public NPCWalker Walker;
        public string Name;
        public int Seed;
        public Vector3 LastAnchor;
        public float StuckTime;
        public float MaxStuck;
        public string Where = "";
        public List<string> Trace; // per-frame log, kept only for the replay runs
    }

    [UnityTest, Explicit("Slow diagnosis sweep; run on demand"), Timeout(3600000)]
    public IEnumerator Sweep_FixedSeeds_ReportLongestStandStill()
    {
        if (!File.Exists(ScenePath)) Assert.Fail($"Scene not found: {ScenePath}");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var report = new StringBuilder();
        var results = new List<(string label, Run run)>();
        bool completed = false;
        NPCPlayTestSupport.Begin();
        try
        {
            yield return new EnterPlayMode(false);
            Time.captureFramerate = Mathf.RoundToInt(1f / FrameSeconds);

            var walkers = new List<NPCWalker>();
            foreach (NPCWalker w in Object.FindObjectsByType<NPCWalker>(FindObjectsSortMode.None))
                if (w.enabled) walkers.Add(w);
            walkers.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            Assert.GreaterOrEqual(walkers.Count, 2, "Expected the two walkers of Sandbox_Viseth");
            yield return null;
            yield return null;

            // Phase 1: the failed seed on each walker in turn. Phase 2: other seeds on every walker.
            var seedRng = new System.Random(12345);
            var plan = new List<int[]>();
            foreach (NPCWalker w in walkers)
            {
                var seeds = new int[walkers.Count];
                for (int i = 0; i < seeds.Length; i++) seeds[i] = walkers[i] == w ? FailedSeed : seedRng.Next(int.MinValue, int.MaxValue);
                plan.Add(seeds);
            }
            for (int k = 0; k < SweepSeedCount; k++)
            {
                var seeds = new int[walkers.Count];
                for (int i = 0; i < seeds.Length; i++) seeds[i] = seedRng.Next(int.MinValue, int.MaxValue);
                plan.Add(seeds);
            }

            for (int p = 0; p < plan.Count; p++)
            {
                var runs = new List<Run>();
                for (int i = 0; i < walkers.Count; i++)
                {
                    TeleportHome(walkers[i]);
                    walkers[i].Reseed(plan[p][i]);
                    runs.Add(new Run { Trace = p < walkers.Count ? new List<string>() : null, Walker = walkers[i], Name = walkers[i].name, Seed = plan[p][i], LastAnchor = walkers[i].transform.position });
                }
                yield return null;
                float elapsed = 0f;
                while (elapsed < SimulatedSeconds)
                {
                    yield return null;
                    float dt = Time.deltaTime;
                    elapsed += dt;
                    foreach (Run r in runs) Sample(r, runs, dt);
                }
                foreach (Run r in runs) results.Add((p < walkers.Count ? "replay" : "sweep", r));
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

        report.AppendLine("phase\twalker\tseed\tlongestStuck_s\twhere");
        float worst = 0f;
        foreach (var (label, r) in results)
        {
            worst = Mathf.Max(worst, r.MaxStuck);
            report.AppendLine($"{label}\t{r.Name}\t{r.Seed}\t{r.MaxStuck:F2}\t{(r.MaxStuck >= ReportStuckSeconds ? r.Where : "")}");
        }
        foreach (var (label, r) in results)
            if (r.Trace != null && r.MaxStuck >= ReportStuckSeconds)
            {
                report.AppendLine($"--- trace {r.Name} seed {r.Seed} ---");
                foreach (string line in r.Trace) report.AppendLine(line);
            }
        report.AppendLine($"worst={worst:F2} s over {results.Count} walker runs");
        File.WriteAllText(ReportPath, report.ToString());
        TestContext.Out.WriteLine(report.ToString());
        Assert.Pass($"Worst stand-still {worst:F2} s; see {ReportPath}");
    }

    static void TeleportHome(NPCWalker w)
    {
        var cc = w.GetComponent<CharacterController>();
        cc.enabled = false;
        w.transform.position = w.Home;
        cc.enabled = true;
    }

    static void Sample(Run r, List<Run> all, float dt)
    {
        Vector3 p = r.Walker.transform.position;
        if (r.Trace != null && Time.time > 8f && Time.time < 30f)
            r.Trace.Add($"t={Time.time:F2} pos=({p.x:F2},{p.z:F2}) yaw={r.Walker.transform.eulerAngles.y:F0} target=({((Vector3)Field(r.Walker, "target")).x:F2},{((Vector3)Field(r.Walker, "target")).z:F2}) " +
                        $"pause={r.Walker.IsPausing} fail={Field(r.Walker, "failures")} home={Field(r.Walker, "headingHome")} speed={Field(r.Walker, "currentSpeed"):F2}");
        Vector3 d = p - r.LastAnchor;
        d.y = 0f;
        if (r.Walker.IsPausing || d.magnitude > 0.2f)
        {
            r.LastAnchor = p;
            r.StuckTime = 0f;
            return;
        }
        r.StuckTime += dt;
        if (r.StuckTime > r.MaxStuck)
        {
            r.MaxStuck = r.StuckTime;
            r.Where = Describe(r, all);
        }
    }

    static string Describe(Run r, List<Run> all)
    {
        NPCWalker w = r.Walker;
        Vector3 p = w.transform.position;
        var target = (Vector3)Field(w, "target");
        Vector3 toTarget = target - p;
        toTarget.y = 0f;
        float angle = toTarget.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(w.transform.forward, toTarget);

        string nearest = "none";
        float nearestDist = float.MaxValue;
        foreach (Collider c in Physics.OverlapSphere(p, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.bounds.max.y < 0.1f) continue; // the floor
            if (c.transform.IsChildOf(w.transform) || c.GetComponentInParent<CharacterController>() != null && c.GetComponentInParent<NPCWalker>() != null) continue;
            float dist = Vector3.Distance(c.ClosestPoint(p), p);
            if (dist < nearestDist) { nearestDist = dist; nearest = c.name; }
        }
        string otherWalker = "none";
        foreach (Run o in all)
        {
            if (o == r) continue;
            Vector3 dd = o.Walker.transform.position - p;
            dd.y = 0f;
            if (dd.magnitude < 3f) otherWalker = $"{o.Name}@{dd.magnitude:F2}m";
        }
        return $"pos=({p.x:F1},{p.z:F1}) homeDist={Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(w.Home.x, 0, w.Home.z)):F1} " +
               $"nearest={nearest}@{nearestDist:F2}m otherWalker={otherWalker} angleToTarget={angle:F0} targetDist={toTarget.magnitude:F1} " +
               $"failures={Field(w, "failures")} headingHome={Field(w, "headingHome")} t={Time.time:F0}";
    }

    static object Field(NPCWalker w, string name) => typeof(NPCWalker).GetField(name, Private).GetValue(w);
}
#endif
