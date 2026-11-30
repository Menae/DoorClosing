// One-time SYS-005 fix1 authoring. Do not rerun after saving.
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class HomecomingWireCreakRevealAuthoring
    {
        private const string HatchPath = "CabinFittings/Ceiling/InspectionHatch";
        private const string HatchPrefabPath = "Assets/Prefab/WireCreakInspectionHatch.prefab";
        private const string SpatialPath = "Assets/Scenes/Homecoming/SpatialCabin.prefab";
        private const string WirePath = "Assets/Prefab/WireCreak.prefab";

        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HomecomingSceneBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning || !EditorUtility.audioMasterMute)
                throw new InvalidOperationException("Open only the saved, muted Homecoming scene in Edit Mode.");
            var building = GameObject.Find("Building").transform;
            if (building.Find(HatchPath) != null || AssetDatabase.LoadMainAssetAtPath(HatchPrefabPath))
                throw new InvalidOperationException("The inspection hatch already exists.");
            var ceiling = building.Find("CabinFittings/Ceiling");
            var machine = UnityEngine.Object.FindFirstObjectByType<BeatStateMachine>();
            var steel = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VIS003PanelKeySteel.mat");
            var paint = ceiling.Find("PaintedDeck").GetComponent<Renderer>().sharedMaterial;
            var darkness = ceiling.Find("Recess").GetComponent<Renderer>().sharedMaterial;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ApartmentVisuals/Audio/WireCreakRoofDrag.wav");
            if (!steel || !paint || !darkness || !clip || !machine ||
                !AssetDatabase.LoadAssetAtPath<GameObject>(WirePath) || !AssetDatabase.LoadAssetAtPath<GameObject>(SpatialPath))
                throw new InvalidOperationException("Missing SYS-005 dependencies.");

            var hatch = Child(ceiling, "InspectionHatch", new Vector3(0, 0, -.65f));
            // A shallow recessed frame in the exposed strip ahead of the ceiling light.
            Box(hatch, "Recess", new Vector3(0, -.008f, 0), new Vector3(.57f, .004f, .147f), darkness);
            Box(hatch, "FrontTrim", new Vector3(0, -.025f, -.077f), new Vector3(.60f, .034f, .012f), steel);
            Box(hatch, "RearTrim", new Vector3(0, -.025f, .077f), new Vector3(.60f, .034f, .012f), steel);
            Box(hatch, "LeftTrim", new Vector3(-.294f, -.025f, 0), new Vector3(.012f, .034f, .144f), steel);
            Box(hatch, "RightTrim", new Vector3(.294f, -.025f, 0), new Vector3(.012f, .034f, .144f), steel);

            var hinge = Child(hatch, "Hinge", new Vector3(0, -.035f, -.069f));
            Box(hinge, "Cover", new Vector3(0, 0, .069f), new Vector3(.562f, .011f, .138f), paint);
            Box(hinge, "Latch", new Vector3(.17f, -.008f, .108f), new Vector3(.041f, .008f, .014f), steel);
            var dust = Dust(hatch, paint);
            var presentation = hatch.gameObject.AddComponent<WireCreakHatch>();
            using (var settings = new SerializedObject(presentation))
            {
                settings.FindProperty("cover").objectReferenceValue = hinge;
                settings.FindProperty("dust").objectReferenceValue = dust;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            using (var settings = new SerializedObject(machine))
            {
                settings.FindProperty("inspectionHatch").objectReferenceValue = hatch;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            EditPrefab(WirePath, root =>
            {
                using var settings = new SerializedObject(root.GetComponent<WireCreakAnomaly>());
                settings.FindProperty("dragLoop").objectReferenceValue = clip;
                settings.ApplyModifiedPropertiesWithoutUndo();
            });
            EditPrefab(SpatialPath, root =>
            {
                using var settings = new SerializedObject(root.GetComponent<SpatialCabinPresentation>());
                var paths = settings.FindProperty("sourceCeilingPaths");
                foreach (var piece in hatch.GetComponentsInChildren<MeshRenderer>())
                {
                    int index = paths.arraySize;
                    paths.InsertArrayElementAtIndex(index);
                    paths.GetArrayElementAtIndex(index).stringValue =
                        AnimationUtility.CalculateTransformPath(piece.transform, building);
                }
                settings.ApplyModifiedPropertiesWithoutUndo();
            });
            PrefabUtility.SaveAsPrefabAssetAndConnect(hatch.gameObject, HatchPrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void EditPrefab(string path, Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static ParticleSystem Dust(Transform hatch, Material material)
        {
            var source = Child(hatch, "Dust", new Vector3(0, -.047f, .075f));
            source.localRotation = Quaternion.Euler(90, 0, 0);
            var dust = source.gameObject.AddComponent<ParticleSystem>();
            var main = dust.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 48;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.14f, .32f);
            main.startSize = new ParticleSystem.MinMaxCurve(.003f, .009f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI);
            main.gravityModifier = .1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = dust.emission;
            emission.enabled = false;
            var shape = dust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(.49f, .025f, .007f);
            var renderer = dust.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return dust;
        }
    }
}
