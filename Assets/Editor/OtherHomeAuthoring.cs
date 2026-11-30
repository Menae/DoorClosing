// SYS-004 の保存済み Homecoming に一度だけ適用する。再適用しない。
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GraduationProject.EditorTools
{
    public static class OtherHomeAuthoring
    {
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Homecoming.unity" || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Requires saved Homecoming in Edit Mode.");
            var floor = scene.GetRootGameObjects().Single(g => g.name == "HomeCorridor").transform;
            var machine = Object.FindFirstObjectByType<BeatStateMachine>();
            if (machine.GetComponent<OtherHomePresentation>() || AssetDatabase.LoadMainAssetAtPath("Assets/Data/other_home_5.asset"))
                throw new InvalidOperationException("SYS-004 already authored.");
            PlaceLandingSign(floor);
            var cabin = GameObject.Find("Building/CabinFittings").transform;
            var story = Object.FindFirstObjectByType<HomecomingCampaign>();
            var tv = Clip("OtherHomeTV");
            var kitchen = Clip("OtherHomeKitchen");
            var hall = floor.Find("ExteriorWalkway");
            var originals = new[] {floor.Find("HomeDoor"), hall.Find("EndWall"), hall.Find("ExteriorCorridorArt/805"),
                hall.Find("RoomNumbers/NumberPlate805"), hall.Find("RoomNumbers/室番号_805")};
            if (originals.Any(t => !t)) throw new InvalidOperationException("Missing an 805 facade element.");
            var entry = OtherHomeEntranceArt.Build(floor);
            Transform Part(string name) => entry.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
            var presentation = machine.gameObject.AddComponent<OtherHomePresentation>();
            using (var so = new SerializedObject(presentation))
            {
                ArrayOf(so.FindProperty("closedFacade"), originals.Select(t => t.gameObject).ToArray());
                so.FindProperty("entrance").objectReferenceValue = entry.gameObject;
                so.FindProperty("hinge").objectReferenceValue = Part("Hinge");
                so.FindProperty("umbrella").objectReferenceValue = Part("Umbrella").gameObject;
                so.FindProperty("number").objectReferenceValue = Part("RoomNumber").GetComponent<TMP_Text>();
                so.FindProperty("landingSign").objectReferenceValue = floor.Find("Floor8Notice").GetComponent<TMP_Text>();
                so.FindProperty("lampDiffuser").objectReferenceValue = entry.Find("Genkan/HallLamp/Diffuser").GetComponent<Renderer>();
                so.FindProperty("warmLight").objectReferenceValue = Part("WarmLight").GetComponent<Light>();
                so.FindProperty("thresholdLight").objectReferenceValue = Part("ThresholdLight").GetComponent<Light>();
                so.FindProperty("domesticSound").objectReferenceValue = Part("DomesticSound").GetComponent<AudioSource>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            entry.gameObject.SetActive(false);
            Bind(machine, "otherHome", presentation);
            var tvBeat = MakeBeat(5, tv);
            var kitchenBeat = MakeBeat(3, kitchen);
            using (var so = new SerializedObject(story))
            {
                ArrayOf(so.FindProperty("otherHomes"), new[] { tvBeat, kitchenBeat });
                var nights = so.FindProperty("nights");
                for (int i = 2; i <= 4; i++)
                    nights.GetArrayElementAtIndex(i).FindPropertyRelative("otherHomeChance").floatValue = .35f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var board = Object.Instantiate(cabin.Find("OverloadNotice").gameObject, cabin);
            board.name = "ArrivalFloorNotice";
            board.transform.SetLocalPositionAndRotation(new Vector3(.786f, 1.66f, 2.92f), Quaternion.Euler(0, 90, 0));
            var text = story.GetComponent<GameTextCollection>();
            text.Add("cabin.floor_notice_title", "1夜からの降車案内・見出し", "ご利用の皆さまへ",
                board.transform.Find("Heading").GetComponent<TMP_Text>());
            text.Add("cabin.floor_notice_body", "1夜からの降車案内・本文", "お降りの際は、\n表示が『8』であることを\nお確かめください",
                board.transform.Find("Body").GetComponent<TMP_Text>());
            text.Apply();
            EditorUtility.SetDirty(text);
            Bind(Object.FindFirstObjectByType<OverloadPresentation>(), "floorNotice", board);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Failed to save Homecoming.");
        }

        private static AudioClip Clip(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ApartmentVisuals/Audio/" + name + ".wav") ??
            throw new InvalidOperationException("Missing generated clip " + name);

        // Keep the same physical sign on true and false arrivals, readable through the open car door.
        internal static void PlaceLandingSign(Transform floor)
        {
            var plate = floor.Find("InteriorVisuals/FloorPlate");
            var label = floor.Find("Floor8Notice").GetComponent<RectTransform>();
            plate.SetPositionAndRotation(new Vector3(-1.09f, 1.72f, -1.475f), Quaternion.Euler(0, 270, 0));
            label.rotation = Quaternion.Euler(0, 180, 0);
            label.anchoredPosition3D = floor.InverseTransformPoint(plate.position + Vector3.forward * .0306f);
            plate.localScale *= 1.8f;
            label.localScale *= 1.8f;
        }

        private static BeatDefinition MakeBeat(int floor, AudioClip clip)
        {
            var beat = Object.Instantiate(AssetDatabase.LoadAssetAtPath<BeatDefinition>("Assets/Data/lure.asset"));
            using var so = new SerializedObject(beat);
            so.FindProperty("debugLabel").stringValue = "Other home - " + floor;
            so.FindProperty("displayFloor").intValue = floor;
            so.FindProperty("graceSeconds").floatValue = 11f;
            so.FindProperty("anomalyPrefab").objectReferenceValue = null;
            var settings = so.FindProperty("otherHome");
            settings.FindPropertyRelative("umbrella").boolValue = floor == 3;
            settings.FindPropertyRelative("domesticLoop").objectReferenceValue = clip;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(beat, "Assets/Data/other_home_" + floor + ".asset");
            return beat;
        }

        private static void Bind(Object owner, string field, Object value)
        {
            using var so = new SerializedObject(owner);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ArrayOf(SerializedProperty list, Object[] items)
        {
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
