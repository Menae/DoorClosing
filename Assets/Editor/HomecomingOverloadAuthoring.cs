// One-time SYS-002 scene and data authoring. ApplyReviewFixes is the one-time review-1 entry.
// Do not rerun either entry on an already-authored scene.
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class HomecomingOverloadAuthoring
    {
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Homecoming.unity" || scene.isDirty
                || EditorApplication.isPlayingOrWillChangePlaymode || Find<OverloadPresentation>() != null)
                throw new InvalidOperationException("Use the saved Homecoming scene once in Edit Mode.");

            var sole = CreateBeat("overload_single", "Overload - One Passenger", 4, 12, false);
            var wet = CreateBeat("overload_wet", "Overload - Wet Footprints", 7, 17, true);
            using (var lure = new SerializedObject(Asset<BeatDefinition>("Assets/Data/lure_wet.asset")))
            {
                lure.FindProperty("lureCueVisibleOnOpening").boolValue = true;
                lure.ApplyModifiedPropertiesWithoutUndo();
            }

            var story = Find<HomecomingCampaign>();
            using (var settings = new SerializedObject(story))
            {
                var nights = settings.FindProperty("nights");
                var third = nights.GetArrayElementAtIndex(3);
                third.FindPropertyRelative("firstDeparture").objectReferenceValue = sole;
                third.FindPropertyRelative("lureFollowUp").objectReferenceValue = wet;
                var fourth = nights.GetArrayElementAtIndex(4);
                fourth.FindPropertyRelative("lureFollowUp").objectReferenceValue = wet;
                UseNightDraw(third);
                UseNightDraw(fourth);
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            var cabin = GameObject.Find("Building/CabinFittings").transform;
            var panel = GameObject.Find("Building/RealismDetails/EntrancePanel").transform;
            var font = Asset<TMP_FontAsset>("Assets/Font/NotoSansJP-Regular SDF.asset");
            var fixtures = Make("Overload", cabin, Vector3.zero);
            var presentation = fixtures.gameObject.AddComponent<OverloadPresentation>();
            var buzzer = MakeAudio("OverloadBuzzer", panel, new Vector3(0, 1.91f, -.03f), .54f, .26f, true);
            var footsteps = MakeAudio("DepartingFootsteps", fixtures, new Vector3(0, .11f, 3.15f), .94f, .72f, false);
            var illuminated = MakeLamp(panel, font);
            var notice = MakeNotice(cabin, font, story.GetComponent<GameTextCollection>() ?? story.gameObject.AddComponent<GameTextCollection>());
            var prints = MakePrints(fixtures);

            using (var bindings = new SerializedObject(presentation))
            {
                Bind(bindings, "litLegend", illuminated);
                Bind(bindings, "buzzer", buzzer);
                Bind(bindings, "footsteps", footsteps);
                Bind(bindings, "shaft", Find<ShaftWindowPresentation>());
                Bind(bindings, "notice", notice);
                Bind(bindings, "campaign", story);
                BindArray(bindings, "wetPrints", prints);
                BindArray(bindings, "stepClips", Enumerable.Range(1, 4)
                    .Select(i => Asset<AudioClip>($"Assets/ApartmentVisuals/Audio/Footstep{i}.wav")).ToArray());
                bindings.ApplyModifiedPropertiesWithoutUndo();
            }
            using (var bindings = new SerializedObject(Find<BeatStateMachine>()))
            {
                Bind(bindings, "overloadPresentation", presentation);
                bindings.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        private static BeatDefinition CreateBeat(string name, string label, float hold, float grace, bool wet)
        {
            var beat = ScriptableObject.CreateInstance<BeatDefinition>();
            using (var settings = new SerializedObject(beat))
            {
                settings.FindProperty("debugLabel").stringValue = label;
                settings.FindProperty("category").enumValueIndex = (int)AnomalyCategory.Overload;
                settings.FindProperty("correctAction").enumValueIndex = (int)PlayerAction.PressOpen;
                settings.FindProperty("travelSeconds").floatValue = 0;
                settings.FindProperty("revealSeconds").floatValue = .55f;
                settings.FindProperty("graceSeconds").floatValue = grace;
                settings.FindProperty("overloadHoldSeconds").floatValue = hold;
                settings.FindProperty("overloadWetFootprints").boolValue = wet;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.CreateAsset(beat, $"Assets/Data/{name}.asset");
            return beat;
        }

        public static void ApplyReviewFixes()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Homecoming.unity" || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode || Find<OverloadPresentation>() == null)
                throw new InvalidOperationException("Open the saved SYS-002 Homecoming scene in Edit Mode.");

            var story = Find<HomecomingCampaign>();
            using (var settings = new SerializedObject(story))
            {
                var nights = settings.FindProperty("nights");
                UseNightDraw(nights.GetArrayElementAtIndex(3));
                UseNightDraw(nights.GetArrayElementAtIndex(4));
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            var notice = GameObject.Find("Building/CabinFittings").transform.Find("OverloadNotice");
            SetNoticeLayout(notice, story.GetComponent<GameTextCollection>());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void UseNightDraw(SerializedProperty night)
        {
            night.FindPropertyRelative("shortOrder").arraySize = 0;
            night.FindPropertyRelative("longOrder").arraySize = 0;
        }

        private static GameObject MakeLamp(Transform panel, TMP_FontAsset font)
        {
            var lamp = Make("OverloadIndicator", panel, new Vector3(0, 1.86f, -.025f));
            Part("Trim", lamp, Vector3.zero, new Vector3(.121f, .056f, .011f),
                Asset<Material>("Assets/Material/VIS003PanelKeySteel.mat"));
            Part("Lens", lamp, new Vector3(0, 0, -.006f), new Vector3(.109f, .045f, .005f),
                Asset<Material>("Assets/Material/VIS003PanelIndicatorLens.mat"));
            Label("UnlitLegend", lamp, new Vector3(0, 0, -.009f), new Vector2(.096f, .037f),
                font, "満員", .32f, new Color(.23f, .19f, .16f));
            var lit = Label("LitLegend", lamp, new Vector3(0, 0, -.0097f), new Vector2(.096f, .037f),
                font, "満員", .32f, new Color(1f, .45f, .082f)).gameObject;
            lit.SetActive(false);
            return lit;
        }

        private static GameObject MakeNotice(Transform cabin, TMP_FontAsset font, GameTextCollection text)
        {
            var notice = Make("OverloadNotice", cabin, new Vector3(-.786f, 1.56f, 2.63f));
            notice.localRotation = Quaternion.Euler(0, -90f, 0);
            Part("MetalBacking", notice, Vector3.zero, new Vector3(.355f, .185f, .008f),
                Asset<Material>("Assets/Material/VIS003PanelKeySteel.mat"));
            Part("Paper", notice, Vector3.back * .005f, new Vector3(.339f, .169f, .003f),
                Asset<Material>("Assets/ApartmentVisuals/IvoryLaminate.mat"));
            var title = Label("Heading", notice, new Vector3(0, .049f, -.008f), new Vector2(.306f, .034f),
                font, "", .32f, Color.black);
            var body = Label("Body", notice, new Vector3(0, -.018f, -.008f), new Vector2(.304f, .098f),
                font, "", .205f, Color.black);
            text.Add("cabin.buzzer_notice_title", "かごの掲示（3夜以降）・見出し", "ご利用の皆さまへ", title);
            text.Add("cabin.buzzer_notice_body", "かごの掲示（3夜以降）・本文",
                "ブザーが鳴ったときは\n「開」を押したまま、お降りに\nなる方をお待ちください。", body);
            SetNoticeLayout(notice, text);
            notice.gameObject.SetActive(false);
            return notice.gameObject;
        }

        internal static void SetNoticeLayout(Transform notice, GameTextCollection text)
        {
            FitNoticeLayout(notice);
            text.entries.Find(entry => entry.key == "cabin.buzzer_notice_body").value =
                "ブザーが鳴ったときは\n『開』を押したまま、\nお降りになる方を\nお待ちください";
            text.Apply();
            EditorUtility.SetDirty(text);
        }

        internal static void FitNoticeLayout(Transform notice)
        {
            notice.Find("MetalBacking").localScale = new Vector3(.438f, .262f, .008f);
            notice.Find("Paper").localScale = new Vector3(.422f, .246f, .003f);
            notice.Find("Paper").GetComponent<Renderer>().sharedMaterial =
                Asset<Material>("Assets/ApartmentVisuals/IvoryLaminate.mat");
            var ink = new Color(.012f, .015f, .019f);
            var title = notice.Find("Heading").GetComponent<TMP_Text>();
            title.rectTransform.anchoredPosition = new Vector2(0, .087f);
            title.rectTransform.sizeDelta = new Vector2(.392f, .035f);
            title.color = ink;
            title.fontStyle = FontStyles.Bold;
            var body = notice.Find("Body").GetComponent<TMP_Text>();
            body.rectTransform.anchoredPosition = new Vector2(0, -.029f);
            body.rectTransform.sizeDelta = new Vector2(.397f, .162f);
            body.color = ink;
            body.fontStyle = FontStyles.Bold;
            body.fontSize = .27f;
            body.lineSpacing = 0;
        }

        private static GameObject[] MakePrints(Transform parent)
        {
            var material = new Material(Asset<Shader>("Assets/Material/SYS002WetFootprint.shader"));
            AssetDatabase.CreateAsset(material, "Assets/Material/SYS002WetFootprint.mat");
            var root = Make("WetFootprints", parent, Vector3.zero);
            var marks = new (float x, float z, float yaw)[] {
                (-.37f, 3.07f, 18f), (-.23f, 2.76f, -13f), (.27f, 3.22f, -19f), (.40f, 2.96f, 7f),
                (.21f, 2.69f, -7f), (.29f, 2.41f, -28f), (-.28f, 2.44f, 15f), (-.12f, 2.20f, -8f),
                (.49f, 3.25f, -14f), (-.54f, 3.31f, 36f)
            };
            var prints = new GameObject[marks.Length];
            for (int i = 0; i < prints.Length; i++)
            {
                var mark = marks[i];
                var print = Make($"WetPrint{i + 1:00}", root, new Vector3(mark.x, .0018f, mark.z));
                print.localRotation = Quaternion.Euler(90, mark.yaw, 0);
                print.localScale = new Vector3(i % 2 == 0 ? .106f : -.098f, i % 3 == 0 ? .226f : .25f, 1f);
                print.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                print.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
                prints[i] = print.gameObject;
                prints[i].SetActive(false);
            }
            return prints;
        }

        private static Transform Make(string name, Transform parent, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static void Part(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var part = Make(name, parent, position);
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static TMP_Text Label(string name, Transform parent, Vector3 position, Vector2 size,
            TMP_FontAsset font, string copy, float fontSize, Color ink)
        {
            var label = Make(name, parent, position).gameObject.AddComponent<TextMeshPro>();
            label.font = font;
            label.rectTransform.sizeDelta = size;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.color = ink;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = copy;
            return label;
        }

        private static AudioSource MakeAudio(string name, Transform parent, Vector3 position, float spatialBlend, float volume, bool loop)
        {
            var audio = Make(name, parent, position).gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.loop = loop;
            audio.spatialBlend = spatialBlend;
            audio.volume = volume;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = .5f;
            audio.maxDistance = 5f;
            audio.dopplerLevel = 0f;
            return audio;
        }

        private static T Find<T>() where T : Component => UnityEngine.Object.FindFirstObjectByType<T>();
        private static T Asset<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path)
            ?? throw new InvalidOperationException("Missing authoring asset: " + path);
        private static void Bind(SerializedObject owner, string name, UnityEngine.Object value) =>
            owner.FindProperty(name).objectReferenceValue = value;
        private static void BindArray(SerializedObject owner, string name, UnityEngine.Object[] values)
        {
            var array = owner.FindProperty(name);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
