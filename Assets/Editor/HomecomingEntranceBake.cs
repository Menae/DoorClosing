using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GraduationProject.EditorTools
{
    internal static class HomecomingEntranceBake
    {
        const string ScenePath = HomecomingSceneBuilder.ScenePath;
        const float Padding = 2f;

        sealed class Chart
        {
            public (ulong, ulong) id;
            public bool target;
            public int atlas;
            public Vector4 st;
            public Vector2[] uv;
            public int[] triangles;
        }

        sealed class Layout
        {
            public readonly int width, height;
            public readonly int[] owner;
            public readonly float[] distance;
            public readonly bool[] protectedTexels;
            public readonly bool[] protectedInterior;
            public readonly Vector2[] sampleUV;

            public Layout(Texture2D atlas)
            {
                width = atlas.width;
                height = atlas.height;
                int count = width * height;
                owner = Enumerable.Repeat(-1, count).ToArray();
                distance = Enumerable.Repeat(float.PositiveInfinity, count).ToArray();
                protectedTexels = new bool[count];
                protectedInterior = new bool[count];
                sampleUV = new Vector2[count];
            }
        }

        static (ulong, ulong) ID(Renderer r)
        {
            var id = GlobalObjectId.GetGlobalObjectIdSlow(r);
            return (id.targetObjectId, id.targetPrefabId);
        }

        static Scene SavedScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Open only the saved Homecoming scene in Edit Mode.");
            return scene;
        }

        static Texture2D[] Maps()
        {
            var maps = LightmapSettings.lightmaps;
            if (maps.Length == 0 || maps.Any(m => !m.lightmapColor || m.lightmapDir || m.shadowMask))
                throw new InvalidOperationException("Expected color-only Homecoming lightmaps.");
            return maps.Select(m => m.lightmapColor).ToArray();
        }

        static Chart[] ReadCharts(Scene scene, int atlasCount, bool secondArmsOnly = false)
        {
            var charts = new List<Chart>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.lightmapIndex < 0 || r.lightmapIndex >= atlasCount) continue;
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var uv = mesh.uv2;
                if (uv.Length == 0) uv = mesh.uv;
                if (uv.Length != mesh.vertexCount || r.lightmapScaleOffset.x <= 0 || r.lightmapScaleOffset.y <= 0)
                    throw new InvalidOperationException("Invalid baked UVs: " + r.name);
                charts.Add(new Chart { id = ID(r), target = root.name == "EntranceHall" && (!secondArmsOnly || BakeSource(r) != r),
                    atlas = r.lightmapIndex, st = r.lightmapScaleOffset, uv = uv, triangles = mesh.triangles });
            }
            if (!charts.Any(c => c.target) || !charts.Any(c => !c.target))
                throw new InvalidOperationException("Missing target or protected lightmap assignments.");
            return charts.ToArray();
        }

        static Vector2 ClosestOnEdge(Vector2 a, Vector2 b, Vector2 p)
        {
            var e = b - a;
            return a + e * Mathf.Clamp01(Vector2.Dot(p - a, e) / Mathf.Max(e.sqrMagnitude, 1e-15f));
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        // Rasterize the actual UV triangles. The enclosing ST rectangles interleave across floors.
        static void Rasterize(Chart chart, int index, Layout map)
        {
            var scale = new Vector2(chart.st.x * map.width, chart.st.y * map.height);
            var offset = new Vector2(chart.st.z * map.width, chart.st.w * map.height);
            var uv = chart.uv.Select(p => Vector2.Scale(p, scale) + offset).ToArray();
            for (int t = 0; t < chart.triangles.Length; t += 3)
            {
                var a = uv[chart.triangles[t]];
                var b = uv[chart.triangles[t + 1]];
                var c = uv[chart.triangles[t + 2]];
                float winding = Cross(b - a, c - a);
                if (Mathf.Abs(winding) < 1e-8f) continue;
                var min = Vector2.Min(a, Vector2.Min(b, c)) - Vector2.one * Padding;
                var max = Vector2.Max(a, Vector2.Max(b, c)) + Vector2.one * Padding;
                int xmax = Mathf.Min(map.width - 1, Mathf.FloorToInt(max.x));
                int ymax = Mathf.Min(map.height - 1, Mathf.FloorToInt(max.y));
                for (int y = Mathf.Max(0, Mathf.FloorToInt(min.y)); y <= ymax; y++)
                for (int x = Mathf.Max(0, Mathf.FloorToInt(min.x)); x <= xmax; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    bool inside = Cross(b-a, p-a) * winding >= 0 && Cross(c-b, p-b) * winding >= 0 &&
                        Cross(a-c, p-c) * winding >= 0;
                    var sample = p;
                    float d = 0;
                    if (!inside)
                    {
                        sample = ClosestOnEdge(a, b, p);
                        var bc = ClosestOnEdge(b, c, p);
                        var ca = ClosestOnEdge(c, a, p);
                        if ((bc - p).sqrMagnitude < (sample - p).sqrMagnitude) sample = bc;
                        if ((ca - p).sqrMagnitude < (sample - p).sqrMagnitude) sample = ca;
                        d = (p - sample).sqrMagnitude;
                    }
                    int pixel = y * map.width + x;
                    if (!chart.target)
                    {
                        // Radius covers every base-level texel accessed by bilinear filtering at an edge.
                        if (d <= 2.0001f) map.protectedTexels[pixel] = true;
                        if (inside) map.protectedInterior[pixel] = true;
                        continue;
                    }
                    if (inside && map.protectedInterior[pixel])
                        throw new InvalidOperationException($"Target and protected charts occupy atlas {chart.atlas} texel ({x}, {y}).");
                    if (map.protectedTexels[pixel] || d > Padding * Padding || d >= map.distance[pixel]) continue;
                    map.distance[pixel] = d;
                    map.owner[pixel] = index;
                    map.sampleUV[pixel] = new Vector2((sample.x - offset.x) / scale.x, (sample.y - offset.y) / scale.y);
                }
            }
        }

        static Layout[] Prepare(Chart[] charts, Texture2D[] maps)
        {
            var layouts = maps.Select(m => new Layout(m)).ToArray();
            foreach (int i in Enumerable.Range(0, charts.Length).OrderBy(i => charts[i].target))
                Rasterize(charts[i], i, layouts[charts[i].atlas]);
            var covered = layouts.SelectMany(l => l.owner).Where(i => i >= 0).ToHashSet();
            if (charts.Where((c, i) => c.target && !covered.Contains(i)).Any())
                throw new InvalidOperationException("A target chart has no transferable texels.");
            Debug.Log($"[VIS-006] UV layout: {charts.Count(c => c.target)} target renderers, " +
                $"{charts.Count(c => !c.target)} preserved; " +
                string.Join(", ", layouts.Select(l => $"{l.owner.Count(i => i >= 0)} writable / {l.protectedTexels.Count(v => v)} protected")));
            return layouts;
        }

        public static void CheckLayout()
        {
            var scene = SavedScene();
            var maps = Maps();
            Prepare(ReadCharts(scene, maps.Length), maps);
        }

        [MenuItem("Tools/Unity Agent/Bake Homecoming Lighting (Entrance Only)")]
        public static void RequestEntranceOnly()
        {
            EditorApplication.update -= Run;
            EditorApplication.update += Run;
        }

        static Texture2D Decode(byte[] bytes)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true);
            if (tex.LoadImage(bytes) && tex.format == TextureFormat.RGBAFloat)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                return tex;
            }
            Object.DestroyImmediate(tex);
            throw new InvalidOperationException("Cannot decode full-precision lightmap EXR.");
        }

        // The second arm shows the first arm after a half-turn; the material and lightmap UVs
        // correspond in local coordinates. Resolve repeated names by their sibling occurrence.
        static MeshRenderer BakeSource(MeshRenderer renderer)
        {
            var steps = new Stack<Transform>();
            var arm = renderer.transform;
            while (arm && arm.name != "対称通路_1")
            {
                steps.Push(arm);
                arm = arm.parent;
            }
            if (!arm) return renderer;
            var copy = arm.parent.Find("対称通路_0");
            foreach (var child in steps)
            {
                int ordinal = child.parent.Cast<Transform>().TakeWhile(t => t != child).Count(t => t.name == child.name);
                copy = copy.Cast<Transform>().Where(t => t.name == child.name).ElementAt(ordinal);
            }
            var source = copy.GetComponent<MeshRenderer>();
            if (!source || !source.enabled) throw new InvalidOperationException("Missing paired lightmap source: " + renderer.name);
            return source;
        }

        static byte[] Transfer(Layout layout, string original, (Texture2D map, Vector4 st)[] baked)
        {
            var result = Decode(File.ReadAllBytes(original));
            try
            {
                if (result.width != layout.width || result.height != layout.height)
                    throw new InvalidOperationException("Imported and source lightmap dimensions differ.");
                var pixels = result.GetPixelData<Color>(0);
                for (int i = 0; i < layout.owner.Length; i++)
                {
                    int owner = layout.owner[i];
                    if (owner < 0) continue;
                    var source = baked[owner];
                    var uv = layout.sampleUV[i];
                    pixels[i] = source.map.GetPixelBilinear(uv.x * source.st.x + source.st.z,
                        uv.y * source.st.y + source.st.w);
                }
                result.Apply(false);
                var bytes = result.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat | Texture2D.EXRFlags.CompressZIP);
                var check = Decode(bytes);
                try
                {
                    var expected = result.GetPixelData<uint>(0);
                    var actual = check.GetPixelData<uint>(0);
                    if (!expected.SequenceEqual(actual)) throw new IOException("EXR texel round trip was not lossless.");
                }
                finally { Object.DestroyImmediate(check); }
                return bytes;
            }
            finally { Object.DestroyImmediate(result); }
        }

        static byte[][] RenderTransfers(Scene bakedScene, string[] sources, string[] destinations, Chart[] charts,
            Layout[] layouts, bool isolated)
        {
            var textures = new List<Texture2D>();
            try
            {
                foreach (string path in sources) textures.Add(Decode(File.ReadAllBytes(path)));
                var entrance = bakedScene.GetRootGameObjects().Single(r => r.name == "EntranceHall");
                var renderers = entrance.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => r.lightmapIndex >= 0 && r.lightmapIndex < textures.Count).ToDictionary(ID);
                if (isolated && !renderers.Keys.ToHashSet().SetEquals(charts.Where(c => c.target).Select(c => c.id)))
                    throw new InvalidOperationException("The staged bake changed the set of lightmapped entrance renderers.");
                var samples = charts.Select(c =>
                {
                    if (!c.target) return default((Texture2D, Vector4));
                    var r = BakeSource(renderers[c.id]);
                    return (textures[r.lightmapIndex], r.lightmapScaleOffset);
                }).ToArray();
                return layouts.Select((l, i) => l.owner.Any(n => n >= 0) ? Transfer(l, destinations[i], samples) : null).ToArray();
            }
            finally { foreach (var texture in textures) Object.DestroyImmediate(texture); }
        }

        static void WriteTransfers(string[] paths, byte[][] output)
        {
            string backup = "Library/HomecomingBake_" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(backup);
            var changed = Enumerable.Range(0, paths.Length).Where(i => output[i] != null).ToArray();
            foreach (int i in changed) File.Copy(paths[i], Path.Combine(backup, Path.GetFileName(paths[i])));
            try
            {
                foreach (int i in changed)
                {
                    File.WriteAllBytes(paths[i], output[i]);
                    AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceSynchronousImport);
                }
            }
            catch
            {
                foreach (int i in changed)
                {
                    File.Copy(Path.Combine(backup, Path.GetFileName(paths[i])), paths[i], true);
                    AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceSynchronousImport);
                }
                throw;
            }
            foreach (int i in changed) File.Delete(Path.Combine(backup, Path.GetFileName(paths[i])));
            Directory.Delete(backup);
        }

        public static void MatchPassageArmsAfterBake(Scene scene)
        {
            var entrance = scene.GetRootGameObjects().Single(r => r.name == "EntranceHall");
            var wall = entrance.transform.Find("入口_集合ポストとオートロック/退出通路_同じ入口へ/対称通路_1/外壁_塗り壁");
            if (!wall || AssetDatabase.GetAssetPath(wall.GetComponent<MeshRenderer>().sharedMaterial) !=
                "Assets/Material/VIS006Surfaces/PassagePlaster.mat") return;
            var maps = Maps();
            var paths = maps.Select(AssetDatabase.GetAssetPath).ToArray();
            var charts = ReadCharts(scene, maps.Length, secondArmsOnly: true);
            WriteTransfers(paths, RenderTransfers(scene, paths, paths, charts, Prepare(charts, maps), false));
        }

        public static void Run()
        {
            EditorApplication.update -= Run;
            var scene = SavedScene();
            var maps = Maps();
            var paths = maps.Select(AssetDatabase.GetAssetPath).ToArray();
            var charts = ReadCharts(scene, maps.Length);
            var layouts = Prepare(charts, maps);
            string id = Guid.NewGuid().ToString("N");
            string stageParent = Path.ChangeExtension(ScenePath, null);
            string stage = stageParent + "/EntranceBake_" + id;
            try
            {
                AssetDatabase.CreateFolder(stageParent, Path.GetFileName(stage));
                string copy = stage + "/Entrance.unity";
                if (!AssetDatabase.CopyAsset(ScenePath, copy)) throw new IOException("Cannot stage entrance bake.");
                var staged = EditorSceneManager.OpenScene(copy);
                Lightmapping.SetLightingDataAssetForScene(staged, null);
                foreach (var root in staged.GetRootGameObjects())
                    root.SetActive(root.name == "EntranceHall");
                if (!EditorSceneManager.SaveScene(staged) || !Lightmapping.Bake())
                    throw new InvalidOperationException("Isolated entrance bake failed.");
                var sources = Maps().Select(AssetDatabase.GetAssetPath).ToArray();
                if (sources.Any(path => !path.StartsWith(stage + "/", StringComparison.Ordinal)))
                    throw new InvalidOperationException("Bake did not produce staged lightmaps.");
                var output = RenderTransfers(staged, sources, paths, charts, layouts, true);
                EditorSceneManager.OpenScene(ScenePath);
                WriteTransfers(paths, output);
                Debug.Log("[VIS-006] Baked the isolated entrance and transferred its texels to the existing lightmaps.");
            }
            finally
            {
                if (SceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
                if (AssetDatabase.IsValidFolder(stage)) AssetDatabase.DeleteAsset(stage);
            }
        }
    }
}
