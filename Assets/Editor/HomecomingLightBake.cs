using System;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class HomecomingLightBake
    {
        [MenuItem("Tools/Unity Agent/Bake Homecoming Lighting")]
        public static void RequestBake()
        {
            EditorApplication.update -= Bake;
            EditorApplication.update += Bake;
        }

        private static void Bake()
        {
            EditorApplication.update -= Bake;
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HomecomingSceneBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Open only the saved Homecoming scene in Edit Mode before baking.");
            var corridor = scene.GetRootGameObjects().Single(g => g.name == "HomeCorridor");
            var position = corridor.transform.position;
            bool active = corridor.activeSelf;
            var timer = Stopwatch.StartNew();
            try
            {
                // Both floors occupy the same coordinates in play. Pack both into the same atlas
                // while keeping their transport solutions independent. No light probes span floors.
                corridor.transform.position = position + Vector3.right * 100;
                corridor.SetActive(true);
                foreach (var mesh in scene.GetRootGameObjects().SelectMany(
                    root => root.GetComponentsInChildren<UnityEngine.ProBuilder.ProBuilderMesh>()))
                {
                    if (GameObjectUtility.AreStaticEditorFlagsSet(mesh.gameObject, StaticEditorFlags.ContributeGI) &&
                        !mesh.HasArrays(UnityEngine.ProBuilder.MeshArrays.Lightmap))
                        UnityEditor.ProBuilder.EditorMeshUtility.Optimize(mesh, true);
                }
                if (!Lightmapping.Bake()) throw new InvalidOperationException("Homecoming bake failed.");
                HomecomingEntranceBake.MatchPassageArmsAfterBake(scene);
            }
            finally
            {
                corridor.SetActive(active);
                corridor.transform.position = position;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            UnityEngine.Debug.Log($"[VIS-002] Baked {LightmapSettings.lightmaps.Length} atlas(es) in {timer.Elapsed.TotalSeconds:F1} s.");
        }
    }
}
