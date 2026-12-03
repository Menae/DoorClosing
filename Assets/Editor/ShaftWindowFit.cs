// One-time VIS-005 authoring of the shared car and landing door visuals.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GraduationProject.EditorTools
{
    public static class ShaftWindowFit
    {
        private static Material Load(string path) => AssetDatabase.LoadAssetAtPath<Material>(path);

        private static Transform Group(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        private static MeshRenderer Surface(Transform parent, Mesh mesh, Material material)
        {
            var part = Group(parent, mesh.name, Vector3.zero);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        private static Material CreateMaterial(string name, Shader shader)
        {
            string path = "Assets/Material/VIS005" + name + ".mat";
            var mat = Load(path);
            if (mat) return mat;
            mat = new Material(shader) { name = "VIS005" + name };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != "Assets/Scenes/Homecoming.unity" || scene.isDirty)
                throw new InvalidOperationException("Requires saved Homecoming in Edit Mode.");
            var building = GameObject.Find("Building").transform;
            if (building.Find("WindowShaft")) throw new InvalidOperationException("Already fitted.");
            var parts = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/VIS005DoorLeaf.obj")
                .OfType<Mesh>().ToDictionary(m => m.name);
            var shaft = AssetDatabase.LoadAllAssetsAtPath("Assets/Models/VIS005ShaftModule.obj").OfType<Mesh>().Single();
            var glass = CreateMaterial("WiredGlass", Shader.Find("GraduationProject/VIS005WiredGlass"));
            var concrete = CreateMaterial("Shaft", Shader.Find("Universal Render Pipeline/Lit"));
            concrete.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture/VIS005ShaftAtlas.png"));
            concrete.SetColor("_BaseColor", new Color(.50f,.51f,.51f));
            concrete.SetFloat("_Smoothness", .24f);
            var back = CreateMaterial("DoorBack", concrete.shader);
            back.CopyPropertiesFromMaterial(concrete);
            back.SetTextureScale("_BaseMap", new Vector2(.2734375f,.6171875f));
            back.SetTextureOffset("_BaseMap", new Vector2(.72265625f,.37890625f));
            back.SetFloat("_Metallic", .31f);
            var trim = Load("Assets/Material/VIS003PanelKeySteel.mat");
            var seal = Load("Assets/ApartmentVisuals/Charcoal.mat");
            var landings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "Left" : "Right";
                Transform leaf = building.Find("Door" + side);
                leaf.GetComponent<MeshRenderer>().enabled = false; // Original solid BoxCollider stays on this transform.
                for (int face = 0; face < 2; face++)
                {
                    bool outside = face == 1;
                    var skin = leaf.Find(side + (outside ? "LandingSkin" : "CabSkin")).GetComponent<MeshRenderer>();
                    skin.enabled = false;
                    var assembly = Group(null, outside ? "LandingWindowLeaf" : "CarWindowLeaf", leaf.position);
                    assembly.position += Vector3.forward * (outside ? -.049f : .049f);
                    assembly.rotation = Quaternion.Euler(0, outside ? 180 : 0, 0);
                    assembly.SetParent(leaf, true);
                    Surface(assembly, parts["DoorSteel"], skin.sharedMaterial);
                    Surface(assembly, parts["WindowFrame"], trim);
                    Surface(assembly, parts["WindowGasket"], seal);
                    Surface(assembly, parts["WiredGlass"], glass);
                    if (outside) landings[i] = assembly;
                }
            }

            var root = Group(building, "WindowShaft", new Vector3(0, 0, 1.914f));
            var tiles = new Transform[3];
            var backs = new GameObject[tiles.Length];
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = tiles[i] = Group(root, "Storey" + i, Vector3.up * (i - 1) * 3f);
                Surface(tile, shaft, concrete);
                var pair = Group(tile, "BackOfLandingDoors", Vector3.zero);
                backs[i] = pair.gameObject;
                foreach (int side in new[] {-1,1})
                {
                    var slab = Surface(pair, cube, back).transform;
                    slab.localScale = new Vector3(.449f, 2.10f, .025f);
                    slab.localPosition = new Vector3(side * .225f, 1.05f, .023f);
                }
                tile.gameObject.SetActive(false);
            }
            var view = new SerializedObject(root.gameObject.AddComponent<ShaftWindowPresentation>());
            view.FindProperty("elevator").objectReferenceValue = Object.FindFirstObjectByType<ElevatorController>();
            view.FindProperty("journey").objectReferenceValue = Object.FindFirstObjectByType<NormalJourneyController>();
            view.FindProperty("indicator").objectReferenceValue = Object.FindFirstObjectByType<FloorIndicator>();
            Assign(view, "storeys", tiles);
            Assign(view, "doorBacks", backs);
            Assign(view, "landingLeaves", landings);
            view.ApplyModifiedPropertiesWithoutUndo();
            foreach (var mat in new[] {concrete, back, glass}) EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            CompleteViews();
        }

        internal static Texture2D CaptureEighthLanding(Scene scene, string path)
        {
            var home = scene.GetRootGameObjects().Single(o => o.name == "HomeCorridor");
            var hall = scene.GetRootGameObjects().Single(o => o.name == "EntranceHall");
            bool homeActive = home.activeSelf, hallActive = hall.activeSelf;
            var capture = new GameObject("Landing view capture", typeof(Camera));
            const int pixels = 512;
            var rt = RenderTexture.GetTemporary(pixels, pixels, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            var panorama = new Texture2D(pixels, pixels, TextureFormat.RGBAHalf, false, true);
            try
            {
                hall.SetActive(false);
                home.SetActive(true);
                var camera = capture.GetComponent<Camera>();
                camera.enabled = false;
                camera.transform.SetPositionAndRotation(new Vector3(0, 1.46f, 1.9f), Quaternion.Euler(0,180,0));
                camera.fieldOfView = 140;
                camera.aspect = 1;
                camera.nearClipPlane = .02f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                panorama.ReadPixels(new Rect(0,0,pixels,pixels), 0, 0);
                System.IO.File.WriteAllBytes(path, panorama.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
            }
            finally
            {
                home.SetActive(homeActive);
                hall.SetActive(hallActive);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(panorama);
                Object.DestroyImmediate(capture);
            }
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static void CompleteViews()
        {
            var scene = SceneManager.GetActiveScene();
            var view = new SerializedObject(Object.FindFirstObjectByType<ShaftWindowPresentation>());
            var home = scene.GetRootGameObjects().Single(o => o.name == "HomeCorridor");
            var mat = CreateMaterial("EighthLanding", Shader.Find("GraduationProject/VIS005 Landing View"));
            mat.mainTexture = CaptureEighthLanding(scene, "Assets/Texture/VIS005EighthLanding.exr");
            EditorUtility.SetDirty(mat);
            var tiles = view.FindProperty("storeys");
            var filters = new MeshFilter[tiles.arraySize];
            for (int i = 0; i < filters.Length; i++)
            {
                var tile = (Transform)tiles.GetArrayElementAtIndex(i).objectReferenceValue;
                filters[i] = tile.GetChild(0).GetComponent<MeshFilter>();
            }
            Assign(view, "walls", filters);
            view.FindProperty("landingWall").objectReferenceValue = filters[0].sharedMesh;
            view.FindProperty("blindWall").objectReferenceValue =
                AssetDatabase.LoadAllAssetsAtPath("Assets/Models/VIS005BlindShaft.obj").OfType<Mesh>().Single();
            view.FindProperty("eighthHall").objectReferenceValue = home;
            var leaves = view.FindProperty("landingLeaves");
            var views = new GameObject[leaves.arraySize];
            for (int i = 0; i < views.Length; i++)
            {
                var leaf = (Transform)leaves.GetArrayElementAtIndex(i).objectReferenceValue;
                var quad = leaf.Find("ArrivalView");
                if (!quad)
                {
                    quad = Surface(leaf, Resources.GetBuiltinResource<Mesh>("Quad.fbx"), mat).transform;
                    quad.name = "ArrivalView";
                }
                quad.localPosition = new Vector3(0,.41f,.016f);
                quad.localRotation = Quaternion.identity;
                quad.localScale = new Vector3(.145f,.79f,1);
                views[i] = quad.gameObject;
                views[i].SetActive(false);
            }
            Assign(view, "arrivalViews", views);
            view.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void Assign(SerializedObject owner, string field, Object[] values)
        {
            var array = owner.FindProperty(field);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
