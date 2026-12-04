using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GraduationProject.EditorTools
{
    public static class WetDoorHallBaker
    {
        private const string ImagePath = "Assets/Texture/WetDoorHall.exr";
        private const string MailPath = "Assets/Texture/WetDoorHallMail.exr";
        private const string MaterialPath = "Assets/Material/WetDoorHallView.mat";

        [MenuItem("Tools/Unity Agent/濡れた805から見えるホールを更新")]
        public static void Bake()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty || scene.path != "Assets/Scenes/Homecoming.unity")
                throw new InvalidOperationException("保存済みのHomecomingをEdit Modeで開いてください。");
            var set = UnityEngine.Object.FindFirstObjectByType<OtherHomePresentation>();
            using var home = new SerializedObject(set);
            using var route = new SerializedObject(set.GetComponent<DoorwayReturn>());
            var source = ((GameObject)home.FindProperty("entrance").objectReferenceValue).transform;
            var door = (Transform)route.FindProperty("hallDoor").objectReferenceValue;
            var leaf = (Transform)route.FindProperty("hinge").objectReferenceValue;
            var hall = door.parent;
            if (!hall.gameObject.activeInHierarchy || source.root.gameObject.activeInHierarchy)
                throw new InvalidOperationException("1階ホールだけが表示された保存状態で撮影してください。");
            var main = Camera.main;
            (Quaternion rotation, float zoom, int tiers) mailbox;
            float eyeY = main.transform.position.y - door.position.y;
            bool leafVisible = leaf.gameObject.activeSelf;
            bool asyncShaders = ShaderUtil.allowAsyncCompilation;
            var capture = new GameObject("ホールの敷居の撮影用カメラ") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                // The real leaf swings behind the crossing camera. 805 supplies the moving leaf.
                leaf.gameObject.SetActive(false);
                var camera = capture.AddComponent<Camera>();
                camera.CopyFrom(main);
                camera.enabled = false;
                camera.useOcclusionCulling = false;
                capture.transform.position = door.TransformPoint(Vector3.up * eyeY);
                WetLureBuilder.CaptureCubeFaces(camera, ImagePath, 1024, door.rotation);
                mailbox = CaptureMailboxNights(camera);
            }
            finally
            {
                leaf.gameObject.SetActive(leafVisible);
                UnityEngine.Object.DestroyImmediate(capture);
                ShaderUtil.allowAsyncCompilation = asyncShaders;
            }

            var faces = ImportLinearImage(ImagePath);
            var mailTiles = ImportLinearImage(MailPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("GraduationProject/Wet Door Hall View"));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            var floor = hall.Find("Floor").GetComponent<Renderer>().bounds;
            var ceiling = hall.Find("Ceiling").GetComponent<Renderer>().bounds;
            var opposite = hall.Find("LeftWall").GetComponent<Renderer>().bounds;
            var farA = door.InverseTransformPoint(new Vector3(opposite.max.x,floor.max.y,floor.min.z+.1f));
            var farB = door.InverseTransformPoint(new Vector3(opposite.max.x,ceiling.min.y,floor.max.z-.1f));
            var bounds = new Bounds(new Vector3(0,eyeY,0),Vector3.zero);
            bounds.Encapsulate(farA);
            bounds.Encapsulate(farB);
            mat.SetVector("_RoomMin",bounds.min);
            mat.SetVector("_RoomMax",bounds.max);
            mat.SetVector("_CaptureEye",Vector3.up*eyeY);
            Quaternion mailLocal = Quaternion.Inverse(door.rotation) * mailbox.rotation;
            mat.SetVector("_MailForward", mailLocal * Vector3.forward);
            mat.SetVector("_MailRight", mailLocal * Vector3.right * mailbox.zoom);
            mat.SetVector("_MailUp", mailLocal * Vector3.up * mailbox.zoom);
            mat.SetFloat("_MailCount", mailbox.tiers);
            mat.SetTexture("_HallFaces", faces);
            mat.SetTexture("_HallMail", mailTiles);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);

            var surface = (Renderer)home.FindProperty("hallView").objectReferenceValue;
            if (!surface)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "805の敷居から見た1階ホール";
                UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(source,false);
                quad.transform.localPosition = new Vector3(0,1,-1.04f);
                quad.transform.localScale = new Vector3(32,16,1);
                surface = quad.GetComponent<Renderer>();
            }
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.lightProbeUsage = LightProbeUsage.Off;
            surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
            surface.allowOcclusionWhenDynamic = false;
            surface.sharedMaterial = mat;
            surface.gameObject.SetActive(false);
            home.FindProperty("hallView").objectReferenceValue = surface;
            home.FindProperty("genkan").objectReferenceValue = source.Find("Genkan").gameObject;
            home.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // Only the post changes with the night. Capture that small field of view once per tier.
        private static (Quaternion, float, int) CaptureMailboxNights(Camera camera)
        {
            var mail = UnityEngine.Object.FindFirstObjectByType<MailOverflowPresentation>(FindObjectsInactive.Include);
            using var so = new SerializedObject(mail);
            var additions = so.FindProperty("additions");
            var tiers = Enumerable.Range(0, additions.arraySize)
                .Select(i => (GameObject)additions.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            var active = tiers.Select(t => t.activeSelf).ToArray();
            var renderers = tiers.SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).ToArray();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            var toward = bounds.center - camera.transform.position;
            Quaternion rotation = Quaternion.LookRotation(toward, Vector3.up);
            camera.transform.rotation = rotation;
            float halfAngle = Mathf.Asin(Mathf.Clamp01(bounds.extents.magnitude / toward.magnitude)) + .018f;
            camera.fieldOfView = 2 * halfAngle * Mathf.Rad2Deg;
            try
            {
                WetLureBuilder.CaptureHdrAtlas(camera, MailPath, 384, 1, tiers.Length, night =>
                {
                    for (int i = 0; i < tiers.Length; ++i) tiers[i].SetActive(i <= night);
                });
            }
            finally
            {
                for (int i = 0; i < tiers.Length; ++i) tiers[i].SetActive(active[i]);
            }
            return (rotation, 1 / Mathf.Tan(halfAngle), tiers.Length);
        }

        private static Texture2D ImportLinearImage(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.maxTextureSize = 8192;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
