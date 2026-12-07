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
            if (Application.isBatchMode) Application.targetFrameRate = 15; // ponytail: no screen, cameras publish ~2 fps
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-twinScene");
            if (i >= 0 && i + 1 < args.Length && SceneManager.GetActiveScene().name != args[i + 1])
                SceneManager.LoadScene(args[i + 1]);
        }
    }
}
