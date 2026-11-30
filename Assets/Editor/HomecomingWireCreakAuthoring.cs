// One-time SYS-005 scene and asset authoring. Do not rerun after saving.
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class HomecomingWireCreakAuthoring
    {
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HomecomingSceneBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Open only the saved Homecoming scene in Edit Mode.");

            const string beatPath = "Assets/Data/provocation_wire.asset";
            const string prefabPath = "Assets/Prefab/WireCreak.prefab";
            if (AssetDatabase.LoadMainAssetAtPath(beatPath) || AssetDatabase.LoadMainAssetAtPath(prefabPath))
                throw new InvalidOperationException("SYS-005 assets already exist.");

            var campaign = UnityEngine.Object.FindFirstObjectByType<HomecomingCampaign>();
            var text = campaign.GetComponent<GameTextCollection>();
            using var composition = new SerializedObject(campaign);
            var pairs = composition.FindProperty("nights").GetArrayElementAtIndex(4).FindPropertyRelative("confusablePairs");
            if (pairs.arraySize != 1) throw new InvalidOperationException("Expected the existing SYS-003 pair.");
            var strain = Load<AudioClip>("Assets/ApartmentVisuals/Audio/WireCreakStrain.wav");
            var snap = Load<AudioClip>("Assets/ApartmentVisuals/Audio/WireCreakSnap.wav");
            var voice = Load<BeatDefinition>("Assets/Data/provocation_voice.asset");
            var hijack = Load<BeatDefinition>("Assets/Data/hijack_space.asset");
            var prefab = CreatePrefab(prefabPath, strain, snap);

            var wire = UnityEngine.Object.Instantiate(voice);
            wire.name = "provocation_wire";
            using (var beat = new SerializedObject(wire))
            {
                beat.FindProperty("debugLabel").stringValue = "Provocation - Wire Creak";
                beat.FindProperty("passiveSuccessSeconds").floatValue = 0;
                beat.FindProperty("anomalyPrefab").objectReferenceValue = prefab;
                beat.FindProperty("presentationLocalPosition").vector3Value = new Vector3(0, 2.85f, 2.85f);
                beat.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.CreateAsset(wire, beatPath);

            pairs.arraySize = 2;
            for (int i = 0; i < pairs.arraySize; i++)
                pairs.GetArrayElementAtIndex(i).FindPropertyRelative("weight").floatValue = 1f;
            var variants = pairs.GetArrayElementAtIndex(1).FindPropertyRelative("requiredVariants");
            variants.arraySize = 2;
            variants.GetArrayElementAtIndex(0).objectReferenceValue = wire;
            variants.GetArrayElementAtIndex(1).objectReferenceValue = hijack;
            composition.ApplyModifiedPropertiesWithoutUndo();
            text.Add("other_home.reveal_floor", "別階の自宅・正体の階表示（{0} は全角の階数）", "{0}階");
            EditorUtility.SetDirty(text);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject CreatePrefab(string path, AudioClip strain, AudioClip snap)
        {
            var root = new GameObject("Wire Creak");
            try
            {
                using var settings = new SerializedObject(root.AddComponent<WireCreakAnomaly>());
                settings.FindProperty("speaker").objectReferenceValue = AddSpeaker(root);
                settings.FindProperty("transientSpeaker").objectReferenceValue = AddSpeaker(root);
                settings.FindProperty("strainLoop").objectReferenceValue = strain;
                settings.FindProperty("snap").objectReferenceValue = snap;
                settings.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static AudioSource AddSpeaker(GameObject root)
        {
            var speaker = root.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
            speaker.dopplerLevel = 0f;
            speaker.minDistance = 1.3f;
            speaker.maxDistance = 5f;
            speaker.rolloffMode = AudioRolloffMode.Linear;
            return speaker;
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidOperationException("Missing asset: " + path);
            return asset;
        }
    }
}
