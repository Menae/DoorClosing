using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GraduationProject.EditorTools
{
    public static class ExhibitionAuthoring
    {
        private const string AssetPath = "Assets/Data/HomecomingExhibition.asset";
        private const string PreviewKey = "GraduationProject.Exhibition.Preview";

        [InitializeOnLoadMethod]
        private static void ResetPreviewOnExit()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(PreviewKey);
            };
        }

        [MenuItem("Tools/Unity Agent/Preview Homecoming Exhibition")]
        private static void Preview()
        {
            RequireSavedScene();
            SessionState.SetBool(PreviewKey, true);
            EditorApplication.isPlaying = true;
        }

        public static HomecomingExhibition Validate()
        {
            RequireSavedScene();
            var campaign = UnityEngine.Object.FindFirstObjectByType<HomecomingCampaign>();
            var session = UnityEngine.Object.FindFirstObjectByType<DemoSession>();
            if (campaign == null || !campaign.FullStory || session == null)
                throw new InvalidOperationException("Homecoming's campaign and session are required.");
            using var campaignData = new SerializedObject(campaign);
            using var sessionData = new SerializedObject(session);
            var settings = campaignData.FindProperty("exhibition").objectReferenceValue as HomecomingExhibition;
            if (settings == null || sessionData.FindProperty("exhibitionNotice").objectReferenceValue == null)
                throw new InvalidOperationException("The exhibition settings and lobby notice must be linked.");
            foreach (var field in new[] { "exhibitionEntrance", "exhibitionMailboxLight", "exhibitionCallLight", "exhibitionHomeLight" })
                if (sessionData.FindProperty(field).objectReferenceValue == null)
                    throw new InvalidOperationException("Missing exhibition guidance reference: " + field);
            settings.Draw(new System.Random(0));
            return settings;
        }

        public static void Install()
        {
            RequireSavedScene();
            var scene = EditorSceneManager.GetActiveScene();
            var settings = AssetDatabase.LoadAssetAtPath<HomecomingExhibition>(AssetPath);
            bool created = settings == null;
            if (created)
            {
                settings = ScriptableObject.CreateInstance<HomecomingExhibition>();
                using var data = new SerializedObject(settings);
                var entries = data.FindProperty("candidates");
                var ids = new[] { "lure_blackout", "lure_daylight", "lure_snow", "hijack", "hijack_space",
                    "other_home_5", "other_home_3", "lure", "lure_wet" };
                entries.arraySize = ids.Length;
                for (int i = 0; i < ids.Length; i++)
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    var beat = AssetDatabase.LoadAssetAtPath<BeatDefinition>("Assets/Data/" + ids[i] + ".asset");
                    if (beat == null) throw new InvalidOperationException("Missing encounter " + ids[i]);
                    entry.FindPropertyRelative("encounter").objectReferenceValue = beat;
                    entry.FindPropertyRelative("weight").floatValue = i < 3 ? 5f : i < 7 ? 3f : 1f;
                    entry.FindPropertyRelative("subtle").boolValue = i >= 7;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(settings, AssetPath);
            }
            using (var data = new SerializedObject(settings))
            {
                SetDefault("nightTitleSeconds", 3.5f);
                SetDefault("introductionHintSeconds", 20f);
                SetDefault("titleIdleSeconds", 60f);
                data.ApplyModifiedPropertiesWithoutUndo();

                void SetDefault(string name, float value)
                {
                    var property = data.FindProperty(name);
                    if (created || property.floatValue <= 0) property.floatValue = value;
                }
            }

            Link(UnityEngine.Object.FindFirstObjectByType<HomecomingCampaign>(), "exhibition", settings);
            var notice = UnityEngine.Object.FindObjectsByType<EditableNotice>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(entry => entry.gameObject.scene == scene && entry.ContentId == "Inspection");
            var session = UnityEngine.Object.FindFirstObjectByType<DemoSession>();
            Link(session, "exhibitionNotice", notice);

            var sceneObjects = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
            var entrance = sceneObjects.Select(t => t.GetComponent<EntranceAccessController>()).Single(c => c != null);
            var mail = sceneObjects.Single(t => t.name == "805_郵便受け").parent;
            var call = sceneObjects.Single(t => t.name == "CallLegend");
            var home = sceneObjects.Single(t => t.name == "NumberPlate805");
            Link(session, "exhibitionEntrance", entrance);
            var mailboxTarget = mail.Find("投函口").position + new Vector3(0f, -.025f, -.015f);
            LinkHintLight(session, "exhibitionMailboxLight", mail, mailboxTarget + new Vector3(.26f, -.035f, -.035f),
                .58f, .42f, mailboxTarget, 38f);
            LinkHintLight(session, "exhibitionCallLight", call, call.position + Vector3.back * .105f, .19f, .4f);
            LinkHintLight(session, "exhibitionHomeLight", home, home.position + new Vector3(0f, .07f, .34f),
                .84f, .46f, home.position, 78f);

            var authoring = scene.GetRootGameObjects().Single(go => go.name == "テキスト編集" &&
                go.GetComponent<GameTextCollection>() != null);
            const string groupName = "09_展示版";
            var group = authoring.transform.Find(groupName);
            if (group == null)
            {
                group = new GameObject(groupName, typeof(GameTextCollection)).transform;
                group.SetParent(authoring.transform, false);
            }
            var copy = group.GetComponent<GameTextCollection>();
            copy.Add("exhibition.night.objective", "夜の区切りに表示する目的", "自宅がある8階に辿り着き、無事に帰宅してください。");
            copy.Add("exhibition.hint.keypad", "操作盤の手がかり", "部屋番号を入力");
            copy.Add("exhibition.owner.quitPrompt", "持ち主の終了確認", "本当に終了しますか？");
            copy.Add("exhibition.owner.quitConfirm", "持ち主の終了確認ボタン", "終了する");
            copy.Add("exhibition.clear.heading", "クリア画面の見出し", "クリア！");
            copy.Add("exhibition.clear.body", "クリア画面の本文", "感想をお願いします！");
            copy.Add("exhibition.idle.warning", "放置予告", "操作がないため、まもなくタイトルに戻ります");
            copy.Add("exhibition.notice.heading", "乗り場の掲示の見出し", "お降りの際のお願い");
            copy.Add("exhibition.notice.arrival", "乗り場の掲示：降りる条件",
                "表示が「8」で、廊下がいつもどおりのときだけ降りてください。\n\n" +
                "表示や廊下が違うときは、身体をかごの中に戻して「閉」を押してください。");
            copy.Add("exhibition.notice.runaway", "乗り場の掲示：暴走がある夜",
                "走行中に表示が8を越えたら「非常停止」を押してください。");
            EditorUtility.SetDirty(copy);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        private static void LinkHintLight(DemoSession session, string field, Transform fixture, Vector3 position,
            float range, float intensity, Vector3? target = null, float spotAngle = 0)
        {
            using var data = new SerializedObject(session);
            var property = data.FindProperty(field);
            var lamp = property.objectReferenceValue as Light;
            if (lamp == null) lamp = new GameObject("展示用の手がかり照明", typeof(Light)).GetComponent<Light>();
            lamp.enabled = false;
            lamp.transform.SetParent(fixture, false);
            lamp.transform.position = position;
            lamp.type = target.HasValue ? LightType.Spot : LightType.Point;
            if (target.HasValue)
            {
                lamp.transform.rotation = Quaternion.LookRotation(target.Value - position);
                lamp.spotAngle = spotAngle;
                lamp.innerSpotAngle = spotAngle * .2f;
            }
            lamp.lightmapBakeType = LightmapBakeType.Realtime;
            lamp.shadows = LightShadows.None;
            lamp.range = range;
            lamp.intensity = intensity;
            lamp.color = new Color(1f, .92f, .77f);
            property.objectReferenceValue = lamp;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void RequireSavedScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || scene.path != HomecomingSceneBuilder.ScenePath)
                throw new InvalidOperationException("Open saved Homecoming in Edit Mode first.");
        }

        private static void Link(Component owner, string field, UnityEngine.Object value)
        {
            using var data = new SerializedObject(owner);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
