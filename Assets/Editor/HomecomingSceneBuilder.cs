using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class HomecomingSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Homecoming.unity";
        private const float KeypadScale = .5f;
        private static void FinishMailboxSurface(Transform group)
        {
            const string path = "Assets/ApartmentVisuals/MailboxSteel.mat";
            var finish = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (finish == null)
            {
                finish = new Material(Mat("DoorSteel")) { name = "MailboxSteel" };
                finish.SetColor("_BaseColor", new Color(.84f, .85f, .82f));
                finish.SetFloat("_Metallic", .42f); finish.SetFloat("_Smoothness", .4f);
                finish.SetFloat("_Wear", .35f); finish.SetFloat("_WorldScale", 1.1f);
                AssetDatabase.CreateAsset(finish, path);
            }
            foreach (var renderer in group.GetComponentsInChildren<Renderer>())
                if (renderer.sharedMaterial == Mat("SatinSteel")) renderer.sharedMaterial = finish;
            if (group.Find("壁面固定レール-1") == null)
                foreach (int side in new[] { -1, 1 })
                    Box(group, "壁面固定レール" + side, new(-.18f + side * .67f, 1.30f, .01f), new(.06f, 1.08f, .06f), finish);
            if (group.Find("ポスト照明") == null)
            {
                var fixture = Group(group, "ポスト照明"); fixture.localPosition = new Vector3(0, 2.08f, -.19f);
                Box(fixture, "壁付け照明枠", Vector3.zero, new(1.80f, .065f, .30f), Mat("SatinSteel"));
                Box(fixture, "乳白カバー", new(0, -.035f, -.018f), new(1.65f, .01f, .22f), Mat("FluorescentDiffuser"));
                for (int i = 0; i < 2; i++)
                {
                    var light = Group(fixture, "下向き照明" + i).gameObject.AddComponent<Light>();
                    light.transform.localPosition = new Vector3(i == 0 ? -.55f : .55f, -.075f, -.18f);
                    light.transform.rotation = Quaternion.LookRotation(group.TransformDirection(new Vector3(0, -1, .10f)));
                    light.type = LightType.Spot; light.spotAngle = 120; light.innerSpotAngle = 80;
                    light.range = 2.3f; light.intensity = 2.0f; light.color = new Color(.95f, .96f, .88f);
                    light.shadows = LightShadows.None;
                }
            }
            var mountedFixture = group.Find("ポスト照明");
            if (mountedFixture.Find("壁面ブラケット-1") == null)
                foreach (int side in new[] { -1, 1 })
                    Box(mountedFixture, "壁面ブラケット" + side, new(side * .76f, 0, .19f), new(.04f, .055f, .10f), finish);
        }

        [MenuItem("Tools/Unity Agent/Polish Homecoming Mailbox Surface")]
        public static void PolishMailboxSurface()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Requires saved Homecoming in Edit Mode.");
            var bank = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>())
                .Single(t => t.name == "集合郵便受け_45戸_201-1005");
            FinishMailboxSurface(bank);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
        }

        private static void PlaceCompactKeypad(Transform group)
        {
            group.localScale = Vector3.one * KeypadScale;
            // The sleeve wall's entrance-facing surface is z=-5.08; keep the case flush after scaling.
            group.localPosition = new Vector3(1.48f, 1.36f, -5.08f - .0325f * KeypadScale);
        }
        [MenuItem("Tools/Unity Agent/Compact Homecoming Keypad")]
        public static void CompactKeypad()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Requires saved Homecoming in Edit Mode.");
            var group = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>())
                .Single(t => t.name == "オートロック操作盤");
            Undo.RecordObject(group, "Compact entrance keypad"); PlaceCompactKeypad(group);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }
        private static Transform Group(Transform parent, string name)
        {
            var result = new GameObject(name).transform; result.SetParent(parent, false); return result;
        }
        private static Transform Box(Transform parent, string name, Vector3 p, Vector3 size, Material material, bool collide = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
            go.transform.SetParent(parent, false); go.transform.localPosition = p; go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collide) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }
        private static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/" + name + ".mat");
    }
}
