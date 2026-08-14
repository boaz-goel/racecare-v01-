using UnityEditor;
using UnityEngine;

namespace RacingProject.EditorTools
{
    /// <summary>Launcher for the multiplayer self-test agent (LanLoopbackTest).</summary>
    public static class LanLoopbackTestMenu
    {
        [MenuItem(RacingProjectMenuOrder.Root + "70 Diagnostics/55 · LAN Self-Test (needs Play Mode)", priority = 505)]
        public static void Run()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[NETTEST] Enter Play Mode first, then run this menu — " +
                                 "the agent hosts a session and joins it with a simulated player.");
                return;
            }
            if (Object.FindAnyObjectByType<RacingProject.Network.LanLoopbackTest>() != null)
            {
                Debug.LogWarning("[NETTEST] already running.");
                return;
            }
            new GameObject("LanLoopbackTest")
                .AddComponent<RacingProject.Network.LanLoopbackTest>();
            Debug.Log("[NETTEST] agent launched — watch for [NETTEST] lines; " +
                      "final verdict arrives in ~30s.");
        }
    }
}
