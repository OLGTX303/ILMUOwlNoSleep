using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Twin.EditorTools
{
    // Player builds never carry the locally licensed cupboard (Models/Local, "All rights reserved"):
    // its scene objects are removed before the scene is written, so the asset is not referenced or packed.
    class StripLocalModels : IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return; // play mode in the editor keeps it
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name.StartsWith("Cupboard")) Object.DestroyImmediate(t.gameObject);
        }
    }
}
