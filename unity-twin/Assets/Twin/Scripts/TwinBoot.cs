using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Twin
{
    // Server player: "ilmu-twin.x86_64 -batchmode -twinScene Traffic" opens that scenario instead of the first scene.
    // The broker comes from UserSettings/TwinBroker.txt next to the player (see TwinBridge).
    static class TwinBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (Application.isEditor) return;
            Application.runInBackground = true;
            var args = Environment.GetCommandLineArgs();
            // Server players render on the CPU (no DRI3 under Xvfb for the GPU), so cap them: -twinFps 10.
            var f = Array.IndexOf(args, "-twinFps");
            if (f >= 0 && f + 1 < args.Length && int.TryParse(args[f + 1], out var fps)) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = fps; }
            var i = Array.IndexOf(args, "-twinScene");
            if (i >= 0 && i + 1 < args.Length && SceneManager.GetActiveScene().name != args[i + 1])
                SceneManager.LoadScene(args[i + 1]);
        }
    }
}
