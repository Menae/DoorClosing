// One-time SYS-003 authoring and review-1 migration for the saved Homecoming scene.
// Use ApplyReviewFixes only on the originally authored scene. Do not rerun either entry.
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class HomecomingEntrapmentAuthoring
    {
        private const string ConcreteMaterialPath = "Assets/Material/SYS003ShaftConcrete.mat";

        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Homecoming.unity" || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                UnityEngine.Object.FindFirstObjectByType<EntrapmentPresentation>() != null)
                throw new InvalidOperationException("Use the saved pre-SYS-003 Homecoming scene in Edit Mode.");

            var campaign = Find<HomecomingCampaign>();
            var machine = Find<BeatStateMachine>();
            var elevator = Find<ElevatorController>();
            var shaft = Find<ShaftWindowPresentation>();
            var roomTone = Find<ApartmentRoomTone>();
            var credits = Find<HomecomingCredits>();
            var text = campaign.GetComponent<GameTextCollection>();
            var cabin = GameObject.Find("Building/CabinFittings").transform;
            var thirdNotice = cabin.Find("OverloadNotice");
            var answers = new AudioClip[3];
            for (int i = 0; i < answers.Length; i++)
                answers[i] = Asset<AudioClip>($"Assets/ApartmentVisuals/Audio/IntercomAnswer{i + 1}.wav");
            var blackout = Asset<BeatDefinition>("Assets/Data/hijack.asset");
            if (AssetDatabase.LoadMainAssetAtPath(ConcreteMaterialPath) != null)
                throw new InvalidOperationException("SYS-003 wall material already exists.");
            var steel = Asset<Material>("Assets/Material/VIS003PanelKeySteel.mat");
            var diffuser = Asset<Material>("Assets/Material/CabinLightPanel.mat");
            using var panel = new SerializedObject(Find<CabinPowerPresentation>());
            var cabinLight = (Light)panel.FindProperty("cabinLight").objectReferenceValue;
            var intercom = (AudioSource)panel.FindProperty("callAudio").objectReferenceValue;
            if (text == null || thirdNotice == null || cabinLight == null || intercom == null)
                throw new InvalidOperationException("Homecoming is missing required SYS-003 scene bindings.");
            if (AssetDatabase.LoadMainAssetAtPath("Assets/Data/entrapment_abrupt.asset") != null ||
                AssetDatabase.LoadMainAssetAtPath("Assets/Data/entrapment_slow.asset") != null)
                throw new InvalidOperationException("SYS-003 beat assets already exist.");

            var abrupt = CreateBeat("entrapment_abrupt", "Entrapment - Abrupt Stop", 0f, 12f, 13f, false);
            var slow = CreateBeat("entrapment_slow", "Entrapment - Slow Stop", 1.55f, 12f, 12f, true);
            using (var settings = new SerializedObject(campaign))
            {
                var night = settings.FindProperty("nights").GetArrayElementAtIndex(4);
                night.FindPropertyRelative("firstEntrapment").objectReferenceValue = abrupt;
                night.FindPropertyRelative("laterEntrapment").objectReferenceValue = slow;
                var pairs = night.FindPropertyRelative("confusablePairs");
                pairs.arraySize = 1;
                var required = pairs.GetArrayElementAtIndex(0).FindPropertyRelative("requiredVariants");
                required.arraySize = 2;
                required.GetArrayElementAtIndex(0).objectReferenceValue = abrupt;
                required.GetArrayElementAtIndex(1).objectReferenceValue = blackout;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }

            HomecomingOverloadAuthoring.SetNoticeLayout(thirdNotice, text);
            var notice = UnityEngine.Object.Instantiate(thirdNotice.gameObject, cabin);
            notice.name = "EntrapmentNotice";
            notice.transform.localPosition = thirdNotice.localPosition + Vector3.forward * .498f;
            notice.transform.localRotation = thirdNotice.localRotation;
            PlaceNotices(thirdNotice, notice.transform);
            text.Add("cabin.intercom_notice_title", "かごの掲示（4夜）・見出し", "ご利用の皆さまへ",
                notice.transform.Find("Heading").GetComponent<TMP_Text>());
            text.Add("cabin.intercom_notice_body", "かごの掲示（4夜）・本文",
                "かごが止まって表示が\n消えたときは、『通話』\nボタンで管理室を\n呼び出してください",
                notice.transform.Find("Body").GetComponent<TMP_Text>());
            text.Add("intercom.answer.1", "管理室の応答 1（仮音声）",
                "はい、管理室です。確認しております。そのままお待ちください。");
            text.Add("intercom.answer.2", "管理室の応答 2（仮音声）",
                "はい、管理室です。そちらは、そのままの状態で合っています。");
            text.Add("intercom.answer.3", "管理室の応答 3（仮音声）",
                "伊藤様ですね。確認しております。そのままで結構です。");
            text.Apply();
            EditorUtility.SetDirty(text);
            notice.SetActive(false);

            var root = Make("Entrapment", cabin, Vector3.zero);
            var presentation = root.gameObject.AddComponent<EntrapmentPresentation>();
            var fixture = Make("EmergencyLight", root, new Vector3(.55f, 2.344f, 2.095f));
            var emergencyLight = fixture.gameObject.AddComponent<Light>();
            emergencyLight.type = LightType.Point;
            emergencyLight.lightmapBakeType = LightmapBakeType.Realtime;
            emergencyLight.range = 2.35f;
            emergencyLight.intensity = .96f;
            emergencyLight.color = new Color(1f, .87f, .68f);
            Part("Housing", fixture, Vector3.up * .022f, new Vector3(.14f, .038f, .074f), steel);
            var lens = Part("Diffuser", fixture, Vector3.zero, new Vector3(.105f, .012f, .053f), diffuser);
            var reflector = fixture.gameObject.AddComponent<FixtureBounce>();
            using (var bounce = new SerializedObject(reflector))
            {
                var emitters = bounce.FindProperty("diffusers");
                emitters.arraySize = 1;
                emitters.GetArrayElementAtIndex(0).objectReferenceValue = lens;
                bounce.ApplyModifiedPropertiesWithoutUndo();
            }
            AddWallLight(fixture, reflector);
            fixture.gameObject.SetActive(false);

            var wall = Part("EntrapmentGapWall", root, new Vector3(0, 1.12f, 1.83f),
                new Vector3(1.1f, 2.35f, .05f), CreateWallMaterial()).gameObject;
            wall.SetActive(false);
            var stop = Audio("DriveImpact", root, new Vector3(0, .12f, 2.75f), .55f, .45f);
            var hatch = Audio("HatchKnocks", root, new Vector3(0, 2.31f, 2.92f), .9f, .48f);
            var approach = Audio("ApproachingInShaft", root, new Vector3(0, 1.65f, 1.77f), .82f, .52f);
            var reply = Audio("IntercomReply", root, root.InverseTransformPoint(intercom.transform.position), .4f, .55f);
            reply.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3100f;

            using (var bindings = new SerializedObject(presentation))
            {
                Bind(bindings, "campaign", campaign);
                Bind(bindings, "notice", notice);
                Bind(bindings, "cabinLight", cabinLight);
                Bind(bindings, "emergencyLight", emergencyLight);
                Bind(bindings, "elevator", elevator);
                Bind(bindings, "shaft", shaft);
                Bind(bindings, "roomTone", roomTone);
                Bind(bindings, "gapWall", wall);
                Bind(bindings, "stopAudio", stop);
                Bind(bindings, "hatchAudio", hatch);
                Bind(bindings, "shaftAudio", approach);
                Bind(bindings, "intercomAudio", reply);
                var clips = bindings.FindProperty("answers");
                clips.arraySize = answers.Length;
                for (int i = 0; i < answers.Length; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = answers[i];
                bindings.ApplyModifiedPropertiesWithoutUndo();
            }
            using (var bindings = new SerializedObject(machine))
            {
                Bind(bindings, "entrapmentPresentation", presentation);
                bindings.ApplyModifiedPropertiesWithoutUndo();
            }
            var credit = Array.Find(credits.pages, page => page.body.Contains("VOICEVOX:白上虎太郎"));
            credit.body = credit.body.Replace("VOICEVOX:白上虎太郎", "VOICEVOX:白上虎太郎（外の声・管理室）");
            EditorUtility.SetDirty(credits);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void ApplyReviewFixes()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Homecoming.unity" || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Use the saved SYS-003 Homecoming scene in Edit Mode.");
            var cabin = GameObject.Find("Building/CabinFittings").transform;
            var third = cabin.Find("OverloadNotice");
            var fourth = cabin.Find("EntrapmentNotice");
            var fixture = cabin.Find("Entrapment/EmergencyLight");
            var wall = cabin.Find("Entrapment/EntrapmentGapWall")?.GetComponent<Renderer>();
            if (third == null || fourth == null || fixture == null || wall == null ||
                AssetDatabase.LoadMainAssetAtPath(ConcreteMaterialPath) != null)
                throw new InvalidOperationException("Use the original SYS-003 authoring once.");

            var abrupt = Asset<BeatDefinition>("Assets/Data/entrapment_abrupt.asset");
            var slow = Asset<BeatDefinition>("Assets/Data/entrapment_slow.asset");
            ConfigureVariant(abrupt, false);
            ConfigureVariant(slow, true);
            HomecomingOverloadAuthoring.FitNoticeLayout(third);
            HomecomingOverloadAuthoring.FitNoticeLayout(fourth);
            PlaceNotices(third, fourth);
            AddWallLight(fixture, fixture.GetComponent<FixtureBounce>());
            wall.sharedMaterial = CreateWallMaterial();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Homecoming.");
            AssetDatabase.SaveAssets();
        }

        private static void PlaceNotices(Transform third, Transform fourth)
        {
            third.localPosition = new Vector3(third.localPosition.x, 1.54f, third.localPosition.z);
            fourth.localPosition = new Vector3(fourth.localPosition.x, 1.54f, fourth.localPosition.z);
        }

        private static void AddWallLight(Transform fixture, FixtureBounce reflector)
        {
            // A dim spill from the emergency supply in the gap behind the doors.
            var mount = fixture.Find("ShaftWallLight") ?? Make("ShaftWallLight", fixture, Vector3.zero);
            mount.localPosition = fixture.InverseTransformPoint(new Vector3(0, 1.66f, 2.015f));
            var spill = mount.GetComponent<Light>() ?? mount.gameObject.AddComponent<Light>();
            spill.type = LightType.Point;
            spill.lightmapBakeType = LightmapBakeType.Realtime;
            spill.range = .85f;
            spill.intensity = .31f;
            spill.color = fixture.GetComponent<Light>().color;
            using var bounce = new SerializedObject(reflector);
            Bind(bounce, "reflectedLight", spill);
            bounce.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material CreateWallMaterial()
        {
            // Map the slab and its joints onto the whole panel using just the concrete in the atlas.
            var material = new Material(Asset<Material>("Assets/Material/VIS005Shaft.mat"));
            material.SetTextureScale("_BaseMap", new Vector2(.54f, .83f));
            material.SetTextureOffset("_BaseMap", new Vector2(.12f, .10f));
            material.SetColor("_BaseColor", new Color(.78f, .83f, .86f));
            material.SetFloat("_Smoothness", .04f);
            AssetDatabase.CreateAsset(material, ConcreteMaterialPath);
            return material;
        }

        private static void ConfigureVariant(BeatDefinition beat, bool gradual)
        {
            using var settings = new SerializedObject(beat);
            var data = settings.FindProperty("entrapment");
            var stop = data.FindPropertyRelative("stopStyle");
            var ringback = data.FindPropertyRelative("ringbackEvent");
            stop.enumValueIndex = Array.IndexOf(stop.enumNames, gradual ? "Gradual" : "Abrupt");
            ringback.enumValueIndex = Array.IndexOf(ringback.enumNames, gradual ? "DoorGap" : "HatchKnocks");
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static BeatDefinition CreateBeat(string assetName, string label, float braking, float grace, float timeout, bool gradual)
        {
            var beat = ScriptableObject.CreateInstance<BeatDefinition>();
            using var settings = new SerializedObject(beat);
            settings.FindProperty("debugLabel").stringValue = label;
            settings.FindProperty("category").enumValueIndex = (int)AnomalyCategory.Entrapment;
            settings.FindProperty("correctAction").enumValueIndex = (int)PlayerAction.PressCall;
            settings.FindProperty("travelSeconds").floatValue = 8;
            settings.FindProperty("graceSeconds").floatValue = grace;
            settings.FindProperty("doorsStayClosed").boolValue = true;
            var data = settings.FindProperty("entrapment");
            data.FindPropertyRelative("brakingSeconds").floatValue = braking;
            data.FindPropertyRelative("callDeadlineSeconds").floatValue = timeout;
            settings.ApplyModifiedPropertiesWithoutUndo();
            ConfigureVariant(beat, gradual);
            AssetDatabase.CreateAsset(beat, $"Assets/Data/{assetName}.asset");
            return beat;
        }

        private static T Find<T>() where T : Component => UnityEngine.Object.FindFirstObjectByType<T>()
            ?? throw new InvalidOperationException("Missing scene component: " + typeof(T).Name);
        private static T Asset<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path)
            ?? throw new InvalidOperationException("Missing authoring asset: " + path);
        private static void Bind(SerializedObject owner, string name, UnityEngine.Object value) =>
            owner.FindProperty(name).objectReferenceValue = value;

        private static Transform Make(string name, Transform parent, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static MeshRenderer Part(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var part = Make(name, parent, position);
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        private static AudioSource Audio(string name, Transform parent, Vector3 position, float spatial, float volume)
        {
            var source = Make(name, parent, position).gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatial;
            source.volume = volume;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = .5f;
            source.maxDistance = 4.5f;
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
