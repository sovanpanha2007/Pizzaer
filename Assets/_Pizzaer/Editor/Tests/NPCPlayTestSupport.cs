#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Shared set-up and clean-up for the NPC tests that enter play mode in Sandbox_Viseth.
// Call Begin() before EnterPlayMode and End() in a finally block.
public static class NPCPlayTestSupport
{
    // Static: it must survive entering play mode, which is why domain reload is switched off in Begin.
    public static readonly List<string> Problems = new List<string>();

    static bool savedOptionsEnabled;
    static EnterPlayModeOptions savedOptions;
    static bool active;

    // Warnings from other scripts (e.g. the player's animator) are not these tests' business;
    // anything the NPC code logs is tagged [NPC].
    static void OnLog(string message, string stack, LogType type)
    {
        bool isError = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
        if (isError || message.Contains("[NPC]")) Problems.Add($"{type}: {message}");
    }

    public static void Begin()
    {
        Problems.Clear();
        // Hooked before entering play mode so errors thrown while the scene starts are caught too.
        // A domain reload on entering play mode would drop this hook, so it is switched off for the run
        // (and put back in End).
        Application.logMessageReceived += OnLog;
        savedOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        savedOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        active = true;
    }

    public static void End()
    {
        Application.logMessageReceived -= OnLog;
        Time.captureFramerate = 0;
        if (!active) return;
        active = false;
        EditorSettings.enterPlayModeOptions = savedOptions;
        EditorSettings.enterPlayModeOptionsEnabled = savedOptionsEnabled;
    }
}
#endif
