using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GraduationProject.EditorTools
{
    public static class HomecomingMidnightArt
    {
        private const string Visuals = "Assets/ApartmentVisuals/";
        private const string SourceVista = "Assets/Models/VIS004NightView.asset";
        private const string SourceStreet = "Assets/Models/VIS006Street.asset";

        public static void Apply()
        {
            var scene = RequireHomecoming();
            var roots = scene.GetRootGameObjects();
            var corridor = roots.Single(root => root.name == "HomeCorridor");
            var landing = roots.Single(root => root.name == "EntranceHall");
            var vista = corridor.transform.Find("NightView").GetComponent<MeshFilter>();
            var street = landing.GetComponentsInChildren<MeshFilter>(true)
                .Single(filter => filter.name == "外扉越しの住宅街");
            var lure = roots.SelectMany(root => root.GetComponentsInChildren<LureCorridorPresentation>(true)).Single();
            using var lureData = new SerializedObject(lure);
            lureData.FindProperty("showcaseVistaMesh").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Mesh>(SourceVista);
            lureData.ApplyModifiedPropertiesWithoutUndo();
            vista.sharedMesh = BuildMesh(SourceVista, "MidnightVista");
            street.sharedMesh = BuildMesh(SourceStreet, "MidnightEntranceStreet");

            // Only the street light entering these spaces is reduced. Ceiling fixtures
            // and their reflected fill keep the common areas readable.
            FindLight(corridor, "Streetlight spill").intensity = .85f;
            FindLight(landing, "街灯の差し込み").intensity = 2.2f;
            FindLight(landing, "街路への配光").intensity = 2.15f;
            Save(scene);
        }

        public static void RefreshCabinArrivalView()
        {
            var scene = RequireHomecoming();
            const string materialPath = Visuals + "MidnightLandingView.mat";
            var picture = ShaftWindowFit.CaptureEighthLanding(scene, Visuals + "MidnightLandingView.exr");
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VIS005EighthLanding.mat");
                material = new Material(source) { name = "MidnightLandingView" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.mainTexture = picture;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            var shaft = Object.FindFirstObjectByType<ShaftWindowPresentation>();
            using var view = new SerializedObject(shaft);
            var arrivals = view.FindProperty("arrivalViews");
            for (int i = 0; i < arrivals.arraySize; i++)
            {
                var surface = (GameObject)arrivals.GetArrayElementAtIndex(i).objectReferenceValue;
                surface.GetComponent<Renderer>().sharedMaterial = material;
            }
            Save(scene);
        }

        private static Scene RequireHomecoming()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HomecomingSceneBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Open only saved Homecoming in Edit Mode.");
            return scene;
        }

        private static Light FindLight(GameObject root, string name) =>
            root.GetComponentsInChildren<Light>(true).Single(light => light.name == name);

        private static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Unable to save Homecoming.");
        }

        private static Mesh BuildMesh(string sourcePath, string name)
        {
            var source = AssetDatabase.LoadAssetAtPath<Mesh>(sourcePath);
            var colors = source.colors32;
            var points = source.vertices;
            var motion = source.uv;
            var indices = source.triangles;
            // The vista authoring emits independent triangle fans. Treat a window as
            // a whole face so all its triangles take the same light level.
            for (int start = 0; start < indices.Length;)
            {
                int first = indices[start], last = indices[start + 2];
                int end = start + 3;
                while (end < indices.Length && indices[end] == first)
                {
                    last = indices[end + 2];
                    end += 3;
                }

                Vector3 center = Vector3.zero;
                for (int i = first; i <= last; i++) center += points[i];
                center /= last - first + 1;
                float distance = new Vector2(center.x, center.z + 7f).magnitude;
                byte emission = colors[first].a;
                bool isWindow = emission > 0 && emission <= 116;
                bool aboveGround = Mathf.Abs(center.y + 20.8f) > .15f;
                bool isSky = aboveGround && Mathf.Abs(distance - 1100f) < 1f;
                bool isRidge = aboveGround && Mathf.Abs(distance - 1001f) < 1f;
                bool keepWindow = !isWindow || KeepWindow(points[first], points[indices[start + 1]],
                    points[last], center, distance);
                for (int i = first; i <= last; i++)
                    colors[i] = Grade(colors[i], points[i], isSky, isRidge, motion[i].x != 0, keepWindow);
                start = end;
            }

            string path = Visuals + name + ".asset";
            var graded = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!graded)
            {
                graded = Object.Instantiate(source);
                graded.name = name;
                AssetDatabase.CreateAsset(graded, path);
            }
            graded.colors32 = colors;
            EditorUtility.SetDirty(graded);
            AssetDatabase.SaveAssetIfDirty(graded);
            return graded;
        }

        private static bool KeepWindow(Vector3 first, Vector3 second, Vector3 last, Vector3 center, float distance)
        {
            // Adjacent panes of a house window share exact sill and head heights.
            // The larger apartment bays also share those heights with other rooms.
            float width = Vector2.Distance(new Vector2(first.x, first.z), new Vector2(second.x, second.z));
            int key = Mathf.RoundToInt(first.y * 11317f) * 73 + Mathf.RoundToInt(last.y * 25219f);
            if (width > .8f)
                key += Mathf.RoundToInt(center.z * 814f) * 31 + Mathf.RoundToInt(center.x * 473f);
            uint hash = unchecked((uint)key * 2654435761u);
            return (hash >> 16) % 100 < (distance > 485f ? 24u : 39u);
        }

        private static Color32 Grade(Color32 color, Vector3 point, bool sky, bool ridge, bool traffic, bool keepWindow)
        {
            if (!keepWindow) return new Color32(12, 15, 19, 0);
            if (color.a > 0 && color.a < 255)
            {
                int reduction = color.a <= 116 ? 26 : traffic ? 24 : 39;
                return new Color32(color.r, color.g, color.b, (byte)(color.a - reduction));
            }

            float scale;
            if (sky)
                scale = Mathf.Lerp(.43f, .30f, Mathf.InverseLerp(8f, 340f, point.y));
            else if (ridge)
                scale = .38f;
            else
            {
                // Preserve the small pools already painted under the orange lamps.
                float warmth = Mathf.InverseLerp(10f, 65f, color.r - color.b);
                scale = Mathf.Lerp(.43f, .61f, warmth);
            }
            return new Color32((byte)Mathf.RoundToInt(color.r * scale),
                (byte)Mathf.RoundToInt(color.g * scale), (byte)Mathf.RoundToInt(color.b * scale), color.a);
        }
    }
}
