#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One-off helper that gives the player in Sandbox_Viseth the same carrying-the-pizza arm pose as the customers:
// adds NPCHoldPose to the player's model and wires the hold point and the four arm bones.
// Scene-only on purpose (Player-with-Cam.prefab, Town and Town 2 are not touched).
// Run it again and it changes nothing: the component is only added when missing and fields are only written when they differ.
public static class VisethPlayerHoldPoseSetup
{
    const string ScenePath = "Assets/_Pizzaer/Scenes/Sandbox/Sandbox_Viseth.unity";
    const string HoldPointName = "PizaHoldPoint";

    // The player's controller idles in Idle_Gun_Pointing (right arm raised) and walks/runs with swinging arms, so the
    // pose is absolute local rotations rather than offsets. Solved numerically on Casual_Hoodie.fbx: wrists end up
    // about 0.28 m apart, 0.37 m in front of the body at chest height, in Idle, Idle_Gun_Pointing and Walk.
    // The arms are only 0.4 m long, so the hands reach the near edge of the pizza at the hold point (z 0.5), not its centre.
    static readonly Vector3 UpperArmLeft = new Vector3(-15f, 82f, -116f);
    static readonly Vector3 LowerArmLeft = new Vector3(-20f, -33f, 16f);
    static readonly Vector3 UpperArmRight = new Vector3(-14f, -81f, 116f);
    static readonly Vector3 LowerArmRight = new Vector3(-20f, 33f, -16f);

    [MenuItem("Pizzaer/Setup Viseth Player Hold Pose")]
    public static void Setup()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var movement = Object.FindFirstObjectByType<PlayerMovement>();
        if (movement == null)
        {
            Debug.LogError($"[NPC] No player (PlayerMovement) in {ScenePath}. Nothing was changed.");
            return;
        }
        GameObject player = movement.gameObject;
        Transform holdPoint = player.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == HoldPointName);
        Transform[] bones = { Bone(player, "UpperArm.L"), Bone(player, "LowerArm.L"), Bone(player, "UpperArm.R"), Bone(player, "LowerArm.R") };
        if (holdPoint == null || bones.Any(b => b == null))
        {
            Debug.LogError($"[NPC] The player needs a '{HoldPointName}' child and UpperArm/LowerArm .L/.R bones. Nothing was changed.");
            return;
        }

        bool changed = false;
        var pose = player.GetComponent<NPCHoldPose>();
        if (pose == null)
        {
            pose = ObjectFactory.AddComponent<NPCHoldPose>(player);
            changed = true;
        }

        var so = new SerializedObject(pose);
        changed |= SetObject(so, "holdPoint", holdPoint);
        changed |= SetObject(so, "upperArmLeft", bones[0]);
        changed |= SetObject(so, "lowerArmLeft", bones[1]);
        changed |= SetObject(so, "upperArmRight", bones[2]);
        changed |= SetObject(so, "lowerArmRight", bones[3]);
        changed |= SetVector(so, "upperArmLeftOffset", UpperArmLeft);
        changed |= SetVector(so, "lowerArmLeftOffset", LowerArmLeft);
        changed |= SetVector(so, "upperArmRightOffset", UpperArmRight);
        changed |= SetVector(so, "lowerArmRightOffset", LowerArmRight);
        SerializedProperty absolute = so.FindProperty("offsetsAreAbsolute");
        if (!absolute.boolValue)
        {
            absolute.boolValue = true;
            changed = true;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!changed)
        {
            Debug.Log($"[NPC] Player hold pose already set up in {ScenePath}; nothing changed.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[NPC] Player hold pose set up in {ScenePath}");
    }

    static Transform Bone(GameObject player, string boneName) =>
        player.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == boneName);

    static bool SetObject(SerializedObject so, string field, Object value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p.objectReferenceValue == value) return false;
        p.objectReferenceValue = value;
        return true;
    }

    static bool SetVector(SerializedObject so, string field, Vector3 value)
    {
        SerializedProperty p = so.FindProperty(field);
        if ((p.vector3Value - value).sqrMagnitude < 1e-8f) return false;
        p.vector3Value = value;
        return true;
    }
}
#endif
