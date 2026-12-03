using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GraduationProject.EditorTools
{
    public static class HomecomingCampaignBuilder
    {
        [MenuItem("Tools/Unity Agent/本編の全5夜を設定")]
        private static void SelectCampaign()
        {
            var campaign = UnityEngine.Object.FindFirstObjectByType<HomecomingCampaign>();
            if (campaign != null) Selection.activeObject = campaign;
        }

        [MenuItem("Tools/Unity Agent/Apply Homecoming Night Setup")]
        public static void ApplyNightSetup()
        {
            var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (s.path != HomecomingSceneBuilder.ScenePath || s.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Requires saved Homecoming Edit Mode.");
            var run = UnityEngine.Object.FindFirstObjectByType<RunManager>();
            var campaign = run.GetComponent<HomecomingCampaign>();
            var machine = run.GetComponent<BeatStateMachine>();
            var feedback = run.GetComponent<CabinPowerPresentation>();
            var journey = UnityEngine.Object.FindFirstObjectByType<NormalJourneyController>();
            var presentation = UnityEngine.Object.FindFirstObjectByType<HomecomingPresentation>();
            var panel = s.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => t.name == "EntrancePanel");
            var home = s.GetRootGameObjects().Single(g => g.name == "HomeCorridor");
            var room802 = home.GetComponentsInChildren<TMP_Text>(true).Single(t => t.text == "802");
            var homeDoor = home.GetComponentsInChildren<Interactable>(true).Single(t => t.ActionType == PlayerAction.TouchHomeDoor);
            var copy = UnityEngine.Object.FindFirstObjectByType<DemoSession>().GetComponent<GameTextCollection>();
            if (copy == null) copy = UnityEngine.Object.FindObjectsByType<GameTextCollection>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(c => c.entries.Exists(e => e.key == "menu.ShowTitle.1"));

            var intercom = panel.Find("Intercom");
            if (intercom == null)
            {
                intercom = new GameObject("Intercom").transform;
                intercom.SetParent(panel, false);
                intercom.localPosition = new Vector3(0, 1.66f, -.036f);
                intercom.gameObject.layer = LayerMask.NameToLayer("Interactable");
                intercom.gameObject.AddComponent<BoxCollider>().size = new Vector3(.056f, .052f, .017f);
                var button = intercom.gameObject.AddComponent<Interactable>();
                var yellow = IntercomMaterial();
                var dark = panel.Find("Floor1").GetComponent<Renderer>().sharedMaterial;
                var cap = Part(intercom, "Yellow cap", Vector3.zero, new Vector3(.056f, .052f, .017f), 0, yellow);
                Part(intercom, "Handset spine", new Vector3(-.004f, 0, -.009f), new Vector3(.006f, .023f, .001f), -28, dark);
                Part(intercom, "Handset earpiece", new Vector3(.006f, .010f, -.009f), new Vector3(.012f, .008f, .001f), -28, dark);
                Part(intercom, "Handset mouthpiece", new Vector3(-.004f, -.011f, -.009f), new Vector3(.012f, .008f, .001f), -28, dark);
                using (var properties = new SerializedObject(button))
                {
                    properties.FindProperty("actionType").intValue = (int)PlayerAction.PressCall;
                    var renderers = properties.FindProperty("targetRenderers");
                    renderers.arraySize = 1;
                    renderers.GetArrayElementAtIndex(0).objectReferenceValue = cap;
                    properties.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach (var label in new[] { "Call audio", "Penalty audio" })
                {
                    var sourceObject = new GameObject(label, typeof(AudioSource));
                    sourceObject.transform.SetParent(intercom, false);
                    var source = sourceObject.GetComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = .8f;
                    source.minDistance = .7f;
                    source.maxDistance = 8f;
                }
            }

            var boundary = home.transform.Find("Lure boundary at 802") ?? home.transform.Find("Lure boundary at 803");
            if (boundary == null)
            {
                boundary = new GameObject("Lure boundary at 802").transform;
                boundary.SetParent(home.transform, false);
            }
            boundary.name = "Lure boundary at 802";
            Vector3 towardHome = Vector3.ProjectOnPlane(homeDoor.transform.position - panel.position, Vector3.up);
            towardHome.x = 0; // Homecoming's straight corridor runs along the world Z axis.
            boundary.SetPositionAndRotation(room802.transform.position, Quaternion.LookRotation(towardHome));

            Reference(machine, "lureSafetyBoundary", boundary);
            Reference(journey, "panelFeedback", feedback);
            Reference(feedback, "callAudio", intercom.Find("Call audio").GetComponent<AudioSource>());
            Reference(feedback, "penaltyAudio", intercom.Find("Penalty audio").GetComponent<AudioSource>());
            using (var properties = new SerializedObject(presentation))
            {
                properties.FindProperty("nightBlackSeconds").floatValue = 2f;
                properties.ApplyModifiedPropertiesWithoutUndo();
            }
            copy.AddNightNames();
            EditorUtility.SetDirty(copy);
            EditorUtility.SetDirty(campaign);
            EditorSceneManager.MarkSceneDirty(s);
            if (!EditorSceneManager.SaveScene(s)) throw new InvalidOperationException("Saving Homecoming failed.");
        }

        private static void Reference(Component owner, string property, UnityEngine.Object value)
        {
            using (var properties = new SerializedObject(owner))
            {
                properties.FindProperty(property).objectReferenceValue = value;
                properties.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static Material IntercomMaterial()
        {
            const string path = "Assets/Material/IntercomYellow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                // The warm cabin lighting renders this non-emissive paint yellow.
                color = new Color(.69f, .85f, .05f)
            };
            material.SetFloat("_Smoothness", .24f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Renderer Part(Transform parent, string name, Vector3 position, Vector3 scale, float rotation, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, 0, rotation));
            part.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
