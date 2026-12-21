#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Builds the NPC_* prefabs from the NPC outfit models.
// Idempotent: every run writes to the same asset paths (stable GUIDs) and only
// rewrites the controller when it is missing or out of date, so a second run
// produces no file changes.
public static class NPCPrefabBuilder
{
    const string ModelFolder = "Assets/_Pizzaer/Models/Player/NPC";
    const string PrefabFolder = "Assets/_Pizzaer/Prefabs/Gameplay";
    const string ControllerPath = ModelFolder + "/NPC_Base.controller";

    // The Quaternius rigs share one skeleton, so one controller (built from the
    // first model's clips) is used for all of them.
    static readonly string[] Outfits = { "Beach", "Casual_2", "Punk", "Suit", "Worker" };

    const string IdleClip = "CharacterArmature|Idle_Neutral";
    const string WalkClip = "CharacterArmature|Walk";
    const string WaveClip = "CharacterArmature|Wave";

    const float Rounding = 1000f;

    // Bones NPCHoldPose bends, plus the wrists used to place the pizza between the hands.
    static readonly string[] HoldBones = { "UpperArm.L", "LowerArm.L", "UpperArm.R", "LowerArm.R", "Wrist.L", "Wrist.R" };

    [MenuItem("Pizzaer/Build NPC Prefabs")]
    public static void Build()
    {
        if (!InputsAreComplete()) return;

        foreach (string outfit in Outfits) SetLoopFlags(FbxPath(outfit));
        AssetDatabase.Refresh();

        AnimatorController controller = BuildController();
        foreach (string outfit in Outfits) BuildPrefab(outfit, controller);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    // Stops before writing anything: a missing clip or model would otherwise produce a controller
    // with empty motions and prefabs that look fine until someone presses Play.
    static bool InputsAreComplete()
    {
        bool ok = true;
        foreach (string outfit in Outfits)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath(outfit));
            if (fbx == null)
            {
                Debug.LogError($"[NPC] Model not found: {FbxPath(outfit)}. Nothing was built.");
                ok = false;
            }
            else if (fbx.GetComponentInChildren<Renderer>() == null)
            {
                Debug.LogError($"[NPC] Model has no renderers: {FbxPath(outfit)}. Nothing was built.");
                ok = false;
            }
        }
        if (!ok) return false;

        foreach (string outfit in Outfits)
        {
            Transform model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath(outfit)).transform;
            foreach (string bone in HoldBones)
            {
                if (FindDeep(model, bone) != null) continue;
                Debug.LogError($"[NPC] Bone '{bone}' not found in {FbxPath(outfit)}. Nothing was built.");
                ok = false;
            }
        }
        if (!ok) return false;

        // Clips are only checked in the first outfit: the shared controller takes all its clips from that FBX
        // (see BuildController), and the other outfits are only used for their meshes and the bones above.
        string first = FbxPath(Outfits[0]);
        foreach (string clip in new[] { IdleClip, WalkClip, WaveClip })
        {
            if (!HasClip(first, clip))
            {
                Debug.LogError($"[NPC] Clip '{clip}' not found in {first}. Nothing was built.");
                ok = false;
            }
        }
        return ok;
    }

    static bool HasClip(string fbxPath, string clipName) =>
        AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().Any(c => c.name == clipName);

    static string FbxPath(string outfit) => $"{ModelFolder}/{outfit}.fbx";

    // Idle and Walk must loop; Wave is a one-shot. Other clip settings keep the importer defaults.
    static void SetLoopFlags(string fbxPath)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;

        bool changed = importer.clipAnimations == null || importer.clipAnimations.Length == 0;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            bool shouldLoop = clip.name == IdleClip || clip.name == WalkClip;
            bool isWave = clip.name == WaveClip;
            if (!shouldLoop && !isWave) continue;
            if (clip.loopTime != shouldLoop)
            {
                clip.loopTime = shouldLoop;
                changed = true;
            }
        }
        if (!changed) return;

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    static AnimationClip LoadClip(string fbxPath, string clipName)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>().FirstOrDefault(c => c.name == clipName);
        if (clip == null) Debug.LogError($"[NPC] Clip '{clipName}' not found in {fbxPath}");
        return clip;
    }

    static AnimatorController BuildController()
    {
        string fbx = FbxPath(Outfits[0]);
        AnimationClip idle = LoadClip(fbx, IdleClip);
        AnimationClip walk = LoadClip(fbx, WalkClip);
        AnimationClip wave = LoadClip(fbx, WaveClip);

        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null && ControllerIsCurrent(existing, idle, walk, wave)) return existing;

        AnimatorController controller = existing != null
            ? existing
            : AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        foreach (AnimatorControllerParameter p in controller.parameters) controller.RemoveParameter(p);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("WaveTrigger", AnimatorControllerParameterType.Trigger);
        controller.AddParameter(new AnimatorControllerParameter
        {
            name = "WalkSpeedMul",
            type = AnimatorControllerParameterType.Float,
            defaultFloat = 1f
        });

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState s in sm.states) sm.RemoveState(s.state);
        foreach (AnimatorStateTransition t in sm.anyStateTransitions) sm.RemoveAnyStateTransition(t);

        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idle;
        AnimatorState walkState = sm.AddState("Walk");
        walkState.motion = walk;
        // Lets the walker scale playback so feet match its real movement speed.
        walkState.speedParameterActive = true;
        walkState.speedParameter = "WalkSpeedMul";
        AnimatorState waveState = sm.AddState("Wave");
        waveState.motion = wave;
        sm.defaultState = idleState;

        AddTransition(idleState, walkState, AnimatorConditionMode.Greater, 0.1f);
        AddTransition(walkState, idleState, AnimatorConditionMode.Less, 0.1f);

        AnimatorStateTransition toWave = sm.AddAnyStateTransition(waveState);
        toWave.AddCondition(AnimatorConditionMode.If, 0f, "WaveTrigger");
        toWave.hasExitTime = false;
        toWave.duration = 0.15f;
        toWave.canTransitionToSelf = false;

        // One-shot: returns to Idle when the wave clip finishes.
        AnimatorStateTransition back = waveState.AddTransition(idleState);
        back.hasExitTime = true;
        back.exitTime = 1f;
        back.duration = 0.15f;

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false;
        t.duration = 0.2f;
        t.AddCondition(mode, threshold, "Speed");
    }

    static bool ControllerIsCurrent(AnimatorController c, AnimationClip idle, AnimationClip walk, AnimationClip wave)
    {
        string[] wantedParams = { "Speed", "WaveTrigger", "WalkSpeedMul" };
        if (c.parameters.Length != wantedParams.Length) return false;
        if (!wantedParams.All(n => c.parameters.Any(p => p.name == n))) return false;

        AnimatorStateMachine sm = c.layers[0].stateMachine;
        AnimatorState Find(string n) => sm.states.Select(s => s.state).FirstOrDefault(s => s.name == n);
        AnimatorState i = Find("Idle"), w = Find("Walk"), v = Find("Wave");
        return sm.states.Length == 3
            && i != null && w != null && v != null
            && i.motion == idle && w.motion == walk && v.motion == wave
            && sm.defaultState == i
            && w.speedParameterActive && w.speedParameter == "WalkSpeedMul";
    }

    static void BuildPrefab(string outfit, AnimatorController controller)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath(outfit));
        string prefabPath = $"{PrefabFolder}/NPC_{outfit}.prefab";

        var root = new GameObject($"NPC_{outfit}");
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            model.name = "Model";

            // Feet at Y=0: lift the model by the lowest renderer point.
            Bounds b = RendererBounds(model);
            float height = Round(b.size.y);
            model.transform.localPosition = new Vector3(0f, Round(-b.min.y), 0f);

            // Fixed radius: the T-pose width would make the capsule far too fat to pass doorways.
            var cc = root.AddComponent<CharacterController>();
            cc.height = height;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, Round(height * 0.5f), 0f);
            cc.stepOffset = 0.3f;

            // The import creates no avatar (same as the player model); the generic rig binds clips by bone path.
            var animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            root.AddComponent<NPC>();
            // The role switch lives on NPC; each behaviour turns itself off when the role is not its own.
            root.AddComponent<NPCWalker>();
            var customer = root.AddComponent<NPCCustomer>();
            var pose = root.AddComponent<NPCHoldPose>();

            var hold = new GameObject("PizzaHoldPoint");
            hold.transform.SetParent(root.transform, false);
            hold.transform.localPosition = model.transform.localPosition + HoldPointInModel(fbx);

            SetReference(customer, "holdPoint", hold.transform);
            SetReference(pose, "holdPoint", hold.transform);
            SetReference(pose, "upperArmLeft", FindDeep(model.transform, "UpperArm.L"));
            SetReference(pose, "lowerArmLeft", FindDeep(model.transform, "LowerArm.L"));
            SetReference(pose, "upperArmRight", FindDeep(model.transform, "UpperArm.R"));
            SetReference(pose, "lowerArmRight", FindDeep(model.transform, "LowerArm.R"));

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log($"[NPC] Built {prefabPath} height={height}");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // Where the hands meet while holding the pizza, in the model's own space: the idle pose with the hold
    // pose on top, measured on a throw-away copy so the prefab's bones stay untouched.
    static Vector3 HoldPointInModel(GameObject fbx)
    {
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        try
        {
            AnimationClip idle = LoadClip(FbxPath(Outfits[0]), IdleClip);
            idle.SampleAnimation(copy, 0f);

            var pose = copy.AddComponent<NPCHoldPose>();
            SetReference(pose, "upperArmLeft", FindDeep(copy.transform, "UpperArm.L"));
            SetReference(pose, "lowerArmLeft", FindDeep(copy.transform, "LowerArm.L"));
            SetReference(pose, "upperArmRight", FindDeep(copy.transform, "UpperArm.R"));
            SetReference(pose, "lowerArmRight", FindDeep(copy.transform, "LowerArm.R"));
            pose.Apply(1f, 1f);

            Vector3 left = copy.transform.InverseTransformPoint(FindDeep(copy.transform, "Wrist.L").position);
            Vector3 right = copy.transform.InverseTransformPoint(FindDeep(copy.transform, "Wrist.R").position);
            Vector3 middle = (left + right) * 0.5f;
            return new Vector3(Round(middle.x), Round(middle.y), Round(middle.z));
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }
    }

    static Transform FindDeep(Transform root, string boneName) =>
        root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == boneName);

    static void SetReference(Component target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static Bounds RendererBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b;
    }

    static float Round(float v) => Mathf.Round(v * Rounding) / Rounding;

    // Dev aid, not part of the build: prints a rough natural walk speed for tuning NPCWalker.walkClipNaturalSpeed.
    // Estimate only: the rig has no root motion, so we sample how far a foot travels
    // relative to the body during one Walk cycle. The stance foot slides back at walking
    // speed for roughly half the cycle, so speed ~ stride range / (cycle length / 2).
    [MenuItem("Pizzaer/Log NPC Walk Speed Estimate")]
    public static void LogWalkSpeedEstimate()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath(Outfits[0]));
        AnimationClip walk = LoadClip(FbxPath(Outfits[0]), WalkClip);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        try
        {
            Transform foot = go.GetComponentsInChildren<Transform>()
                .FirstOrDefault(t => t.name.ToLowerInvariant().Contains("foot"));
            if (foot == null || walk == null)
            {
                Debug.Log("[NPC] Walk speed estimate not available (no foot bone or clip found).");
                return;
            }

            float min = float.MaxValue, max = float.MinValue;
            const int samples = 30;
            for (int i = 0; i <= samples; i++)
            {
                walk.SampleAnimation(go, walk.length * i / samples);
                float z = go.transform.InverseTransformPoint(foot.position).z;
                min = Mathf.Min(min, z);
                max = Mathf.Max(max, z);
            }
            float speed = (max - min) / (walk.length * 0.5f);
            Debug.Log($"[NPC] Walk clip length={walk.length:F2}s, foot stride={(max - min):F2}m, " +
                      $"natural walk speed estimate ~{speed:F2} m/s (rough)");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
#endif
