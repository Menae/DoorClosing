using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace GraduationProject.EditorTools
{
    // Model import and scene placement both run in the Editor. The player uses ordinary shared meshes.
    [ScriptedImporter(2, "vis004")]
    public sealed class ExteriorCorridorArt : ScriptedImporter
    {
        public enum Surface { Floor, Wall, Parapet, Ceiling, Door, Metal }
        private const string AssetsPath = "Assets/Material/";
        private const string ModelPath = AssetsPath + "VIS004Exterior.vis004";
        private static readonly float[] Stations = { -2.65f, -5.4f, -8.2f, -10.68f };

        public static Material MaterialFor(Surface kind) =>
            kind == Surface.Metal ? Required<Material>("Assets/ApartmentVisuals/SatinSteel.mat")
                                  : Required<Material>(AssetsPath + "VIS004" + kind + ".mat");

        private static T Required<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: " + path);

        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnSourceAsset("Assets/Editor/ExteriorCorridorArt.cs");
            // Unity assigns the filename to the main asset. Keep every named mesh as a sub-asset.
            var catalog = new TextAsset(File.ReadAllText(ctx.assetPath)) { name = "VIS004Exterior" };
            ctx.AddObjectToAsset("catalog", catalog);
            ctx.SetMainObject(catalog);
            foreach (string part in File.ReadAllLines(ctx.assetPath))
            {
                var geometry = new Geometry();
                if (part == "Common") Common(geometry);
                else Apartment(geometry, int.Parse(part) - 801);
                foreach (Mesh mesh in geometry.Meshes(part)) ctx.AddObjectToAsset(mesh.name, mesh);
            }
        }

        public static void Build(Transform parent, Transform homeDoor)
        {
            var homeLeaf = homeDoor.GetComponent<Renderer>();
            if (!homeLeaf) throw new InvalidOperationException("HomeDoor needs its existing leaf Renderer.");
            var root = Group(parent, "ExteriorCorridorArt");
            var materials = new Dictionary<string, Material>
            {
                { "Fittings", Required<Material>(AssetsPath + "VIS004Fittings.mat") },
                { "Door", MaterialFor(Surface.Door) },
                { "Glass", Required<Material>(AssetsPath + "VIS004Glass.mat") }
            };
            var meshes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToArray();
            if (!meshes.Any(m => m.name == "805_Fittings"))
                throw new InvalidOperationException("Reimport " + ModelPath + " before building.");
            foreach (Mesh mesh in meshes)
            {
                string[] name = mesh.name.Split('_');
                var bay = Group(root, name[0]);
                if (name[0] == "805")
                {
                    Vector3 face = root.InverseTransformPoint(new Vector3(homeLeaf.bounds.center.x,
                        homeLeaf.bounds.min.y, homeLeaf.bounds.max.z));
                    bay.SetLocalPositionAndRotation(face, Quaternion.Euler(0, 180, 0));
                }
                else if (name[0] != "Common")
                {
                    bay.SetLocalPositionAndRotation(new Vector3(.725f, 0, Stations[int.Parse(name[0]) - 801]),
                        Quaternion.Euler(0, 90, 0));
                }
                var shape = Group(bay, name[1]);
                if (!shape.TryGetComponent<MeshFilter>(out var filter)) filter = shape.gameObject.AddComponent<MeshFilter>();
                if (!shape.TryGetComponent<MeshRenderer>(out var renderer)) renderer = shape.gameObject.AddComponent<MeshRenderer>();
                filter.sharedMesh = mesh;
                renderer.sharedMaterial = materials[name[1]];
                GameObjectUtility.SetStaticEditorFlags(shape.gameObject, StaticEditorFlags.ContributeGI |
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                renderer.scaleInLightmap = name[1] == "Fittings" ? .55f : .8f;
            }
        }

        private static Transform Group(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private const int Steel = 0, Rubber = 1, Ivory = 2, Gray = 3, Clay = 4;
        private const int Teal = 5, Leaf = 6, Red = 7, Mat = 8, WarmGlass = 9, DarkGlass = 10;
        private const int Enamel = -1;
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Bay-local coordinates put the wall at z=0; its exposed face points along negative z.
        private static void Apartment(Geometry g, int unit)
        {
            bool home = unit == 4;
            float face = home ? 0 : -.054f;
            if (!home) g.Box(0, 1.023f, -.030f, .858f, 2.00f, .048f, Enamel);
            for (int i = -1; i <= 1; i += 2)
            {
                g.Box(i * .455f, 1.037f, face + (home ? .045f : .019f), .044f, 2.062f,
                    home ? .137f : .085f, Ivory);
                g.Box(i * .432f, 1.035f, face + .001f, .010f, 2.018f, .020f, Rubber);
            }
            g.Box(0, 2.06f, face + (home ? .045f : .018f), .954f, .048f, home ? .137f : .084f, Ivory);
            g.Box(0, .013f, face - .012f, .947f, .022f, .13f, Steel);
            // Weather strip, barrel hinges, lever and cylinder, glass peephole and sprung letter flap.
            foreach (float hinge in new[] { .31f, 1.69f })
                g.Tube(V(-.424f, hinge, face - .006f), V(-.424f, hinge + .12f, face - .006f), .009f, Steel);
            g.Box(.346f, .989f, face - .006f, .050f, .150f, .010f, Steel);
            g.Disc(.346f, 1.047f, face - .013f, .0145f, Steel);
            g.Box(.346f, 1.047f, face - .018f, .0035f, .012f, .002f, Rubber);
            g.Tube(V(.346f, .965f, face), V(.346f, .965f, face - .065f), .0135f, Steel);
            g.Tube(V(.346f, .965f, face - .065f), V(.243f, .961f, face - .060f), .011f, Steel);
            g.Disc(0, 1.505f, face - .003f, .020f, Steel);
            g.Disc(0, 1.505f, face - .008f, .0105f, Rubber);
            g.Box(-.012f, .768f, face - .009f, .287f, .071f, .017f, Gray);
            g.Box(-.012f, .774f, face - .018f, .260f, .047f, .010f, Steel);
            g.Box(-.012f, .749f, face - .027f, .259f, .010f, .019f, Steel);
            foreach (float u in new[] { -.144f, .120f })
                g.Disc(u, .77f, face - .018f, .0038f, Rubber);
            g.Box(-.224f, 1.631f, face - .009f, .157f, .063f, .015f, Gray);
            g.Panel(-.224f, 1.631f, face - .017f, .145f, .053f, 11 + unit, .54f);

            // The end leaf projects 90 mm in front of the rendered end wall.
            float equipmentZ = home ? .087f : -.018f;
            Intercom(g, home ? -.57f : -.545f, equipmentZ);
            Meter(g, home ? .596f : -.864f, equipmentZ, home ? .180f : .395f);
            if (home) Window(g, 0, 2.222f, equipmentZ, .73f, .192f, false);
            else Window(g, .866f, 1.55f, -.015f, .585f, .628f, unit == 0 || unit == 2);

            if (unit == 0 || unit == 4)
            {
                g.Box(.003f, .005f, face - .23f, .625f, .010f, .348f, Rubber);
                g.Top(.003f, .011f, face - .23f, .603f, .325f, Mat);
            }
            if (unit == 1) Umbrella(g, .83f);
            if (unit == 2) Tricycle(g);
            if (unit == 3) Plant(g, .83f, -.142f);
        }

        private static void Intercom(Geometry g, float x, float z)
        {
            g.Box(x, 1.372f, z, .090f, .188f, .041f, Gray);
            g.Box(x, 1.375f, z - .023f, .081f, .178f, .013f, Ivory);
            for (int i = 0; i < 6; i++)
                g.Box(x, 1.437f - i * .011f, z - .031f, .051f, .0033f, .002f, Gray);
            g.Disc(x, 1.331f, z - .032f, .017f, Gray);
            g.Disc(x, 1.331f, z - .037f, .012f, Ivory);
        }

        private static void Meter(Geometry g, float x, float z, float w)
        {
            g.Box(x, .989f, z, w + .024f, 1.84f, .043f, Gray);
            g.Box(x, .990f, z - .022f, w, 1.813f, .018f, Ivory);
            foreach (float center in new[] { .289f, 1.708f })
            {
                g.Box(x, center, z - .032f, w * .74f, .151f, .004f, Gray);
                for (int i = -3; i <= 3; i++)
                    g.Box(x, center + i * .020f, z - .039f, w * .77f, .0135f, .015f, Ivory);
            }
            g.Disc(x + w * .31f, 1.010f, z - .034f, .012f, Steel);
            g.Box(x + w * .31f, .992f, z - .041f, .009f, .038f, .012f, Steel);
        }

        private static void Window(Geometry g, float x, float y, float z, float w, float h, bool lit)
        {
            g.Box(x, y, z, w + .054f, h + .052f, .042f, Gray);
            g.Panel(x, y, z - .023f, w, h, lit ? WarmGlass : DarkGlass);
            g.Box(x, y, z - .033f, .021f, h, .019f, Steel);
            g.Box(x, y - h / 2 - .012f, z - .023f, w + .077f, .022f, .076f, Ivory);
            foreach (float side in new[] { -1f, 1f })
                g.Box(x, y + side * (h * .43f), z - .067f, w + .018f, .019f, .024f, Gray);
            for (int i = -2; i <= 2; i++)
                g.Box(x + i * w * .184f, y, z - .077f, .012f, h + .036f, .020f, Steel);
        }

        private static void Common(Geometry g)
        {
            // Exterior parapet cap and aluminium guard, with clamped joints and cast base shoes.
            g.Box(-.797f, 1.109f, -6.75f, .171f, .018f, 10.50f, Gray);
            g.Tube(V(-.787f, 1.248f, -1.51f), V(-.787f, 1.248f, -11.99f), .024f, Steel);
            for (int i = 0; i <= 8; i++)
            {
                float z = -1.60f - i * 1.282f;
                g.Box(-.787f, 1.123f, z, .082f, .014f, .080f, Gray);
                g.Tube(V(-.787f, 1.127f, z), V(-.787f, 1.24f, z), .016f, Steel);
                if (i == 3 || i == 6)
                    g.Tube(V(-.787f, 1.248f, z - .021f), V(-.787f, 1.248f, z + .021f), .026f, Gray);
            }
            g.Box(-.661f, .0017f, -6.75f, .110f, .0029f, 10.5f, Gray);
            g.Box(-.603f, .0045f, -6.75f, .015f, .009f, 10.5f, Steel);
            foreach (float z in new[] { -2.22f, -6.62f, -10.79f })
            {
                g.Box(-.662f, .004f, z, .096f, .004f, .238f, Rubber);
                for (int i = -5; i <= 5; i++)
                    g.Box(-.662f, .0071f, z + i * .02f, .096f, .005f, .009f, Steel);
            }
            // Welded floor seams terminate at the edge of the drainage channel.
            foreach (float z in new[] { -3.94f, -7.08f, -10.17f })
                g.Box(.059f, .0012f, z, 1.323f, .002f, .007f, Gray);
            g.Tube(V(.650f, 2.302f, -1.51f), V(.650f, 2.302f, -11.95f), .027f, Ivory);
            for (int i = 0; i < 10; i++)
            {
                float z = -1.76f - i * 1.09f;
                g.Tube(V(.65f, 2.302f, z - .011f), V(.65f, 2.302f, z + .011f), .031f, Gray);
                g.Box(.693f, 2.302f, z, .066f, .018f, .018f, Steel);
            }
            foreach (float z in new[] { -4.02f, -9.52f })
            {
                g.Tube(V(.674f, .041f, z), V(.674f, 2.30f, z), .025f, Ivory);
                foreach (float height in new[] { .32f, 1.51f, 2.282f })
                    g.Tube(V(.674f, height, z), V(.674f, height + .038f, z), .030f, Gray);
            }
        }

        private static void Umbrella(Geometry g, float x)
        {
            Vector3 toe = V(x, .017f, -.176f), crown = V(x + .09f, .665f, -.058f);
            g.Tube(toe, crown + V(.008f, .113f, .012f), .006f, Steel);
            // Gathered, closed fabric forms pointed gores, each folded back against its neighbour.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4, b = (i + .5f) * Mathf.PI / 4;
                float c = (i + 1) * Mathf.PI / 4;
                Vector3 tip = Vector3.Lerp(toe, crown, .074f), ring = Vector3.Lerp(toe, crown, .78f);
                Vector3 p = ring + V(Mathf.Cos(a) * .047f, .021f, Mathf.Sin(a) * .047f);
                Vector3 q = ring + V(Mathf.Cos(b) * .033f, -.019f, Mathf.Sin(b) * .033f);
                Vector3 r = ring + V(Mathf.Cos(c) * .047f, .021f, Mathf.Sin(c) * .047f);
                g.Tri(tip, p, q, Teal); g.Tri(tip, q, r, Teal);
                g.Tri(p, crown, q, Teal); g.Tri(q, crown, r, Teal);
            }
            Vector3 strap = Vector3.Lerp(toe, crown, .45f);
            g.Frustum(strap, strap + V(.002f, .018f, .003f), .026f, .027f, Gray);
            Vector3 last = crown + V(.008f, .113f, .012f);
            for (int i = 1; i <= 8; i++)
            {
                float a = i * Mathf.PI / 8;
                Vector3 next = crown + V(.008f + .027f * (1 - Mathf.Cos(a)), .113f + .027f * Mathf.Sin(a), .012f);
                g.Tube(last, next, .0068f, Rubber, 8);
                last = next;
            }
        }

        private static void Wheel(Geometry g, Vector3 hub, float radius)
        {
            g.Frustum(hub - Vector3.forward * .012f, hub + Vector3.forward * .012f, .021f, .021f, Steel);
            const int segments = 20;
            for (int i = 0; i < segments; i++)
            {
                float a = 2 * Mathf.PI * i / segments, b = 2 * Mathf.PI * (i + 1) / segments;
                Vector3 rim = V(Mathf.Cos(a), Mathf.Sin(a), 0), next = V(Mathf.Cos(b), Mathf.Sin(b), 0);
                g.Tube(hub + rim * radius, hub + next * radius, .016f, Rubber, 7);
                g.Tube(hub + rim * (radius - .013f), hub + next * (radius - .013f), .007f, Ivory, 5);
                if (i % 2 == 0) g.Tube(hub, hub + rim * (radius - .018f), .0046f, Steel, 5);
            }
        }

        private static void Tricycle(Geometry g)
        {
            Vector3 rear = V(.976f, .091f, -.222f), front = V(.626f, .138f, -.222f);
            foreach (float side in new[] { -.105f, .105f })
                Wheel(g, rear + V(0, 0, side), .075f);
            Wheel(g, front, .122f);
            g.Tube(rear - Vector3.forward * .115f, rear + Vector3.forward * .115f, .009f, Steel);
            Vector3 foot = V(.823f, .125f, -.222f), head = V(.674f, .335f, -.222f);
            g.Tube(rear, foot, .018f, Red);
            g.Tube(foot, head, .018f, Red);
            g.Tube(foot, V(.876f, .274f, -.222f), .013f, Steel);
            g.Box(.877f, .274f, -.222f, .123f, .030f, .131f, Rubber);
            g.Box(.92f, .299f, -.222f, .029f, .046f, .124f, Rubber);
            foreach (float side in new[] { -1f, 1f })
            {
                g.Tube(head, front + V(0, 0, side * .035f), .009f, Ivory);
                Vector3 crank = front + V(.037f * side, 0, side * .040f);
                g.Tube(front + V(0, 0, side * .040f), crank, .005f, Steel);
                g.Box(crank.x, crank.y, crank.z + side * .012f, .029f, .015f, .032f, Rubber);
            }
            Vector3 stem = head + V(.018f, .084f, 0);
            g.Tube(head, stem, .010f, Steel);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 bend = stem + V(.011f, .018f, .077f * side);
                g.Tube(stem, bend, .007f, Steel);
                g.Tube(bend, bend + V(.025f, .002f, .026f * side), .010f, Rubber);
            }
        }

        private static void Plant(Geometry g, float x, float z)
        {
            g.Frustum(V(x, .009f, z), V(x, .031f, z), .106f, .112f, Clay, 20);
            g.Frustum(V(x, .027f, z), V(x, .184f, z), .068f, .103f, Clay, 20);
            g.Frustum(V(x, .162f, z), V(x, .185f, z), .107f, .108f, Clay, 20);
            g.Frustum(V(x, .185f, z), V(x, .187f, z), .094f, .094f, Rubber, 18);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.40f;
                Vector3 radial = V(Mathf.Cos(a), 0, Mathf.Sin(a));
                Vector3 across = V(-radial.z, 0, radial.x);
                Vector3 stem = V(x, .186f, z) + radial * .01f;
                Vector3 joint = stem + radial * .048f + Vector3.up * (.10f + .03f * (i % 3));
                g.Tube(stem, joint, .0028f, Leaf, 5);
                for (int j = 0; j < 2; j++)
                {
                    Vector3 direction = (radial + across * (j == 0 ? -.5f : .52f)).normalized;
                    Vector3 basePoint = joint - Vector3.up * j * .037f;
                    Vector3 middle = basePoint + direction * .056f + Vector3.up * .043f;
                    Vector3 point = basePoint + direction * (.119f - j * .017f) + Vector3.up * .053f;
                    Vector3 left = middle - across * .017f, right = middle + across * .017f;
                    Vector3 rib = middle + Vector3.up * .009f;
                    g.Blade(basePoint, left, rib, point, right, Leaf);
                }
            }
        }

        private sealed class Geometry
        {
            // A bay has at most three draw materials: the fittings atlas, the painted leaf and lit glass.
            private sealed class Batch
            {
                internal readonly List<Vector3> Vertices = new List<Vector3>();
                internal readonly List<Vector3> Normals = new List<Vector3>();
                internal readonly List<Vector2> UV = new List<Vector2>();
                internal readonly List<int> Indices = new List<int>();
            }

            private readonly SortedDictionary<string, Batch> batches = new SortedDictionary<string, Batch>(StringComparer.Ordinal);

            private Batch Select(int tile)
            {
                string key = tile == Enamel ? "Door" : tile == WarmGlass ? "Glass" : "Fittings";
                if (!batches.TryGetValue(key, out Batch batch))
                    batches.Add(key, batch = new Batch());
                return batch;
            }

            internal IEnumerable<Mesh> Meshes(string part)
            {
                foreach (var entry in batches)
                {
                    var mesh = new Mesh { name = part + "_" + entry.Key };
                    Batch b = entry.Value;
                    mesh.SetVertices(b.Vertices);
                    mesh.SetNormals(b.Normals);
                    mesh.SetUVs(0, b.UV);
                    mesh.SetTriangles(b.Indices, 0);
                    mesh.RecalculateTangents();
                    Unwrapping.GenerateSecondaryUVSet(mesh);
                    yield return mesh;
                }
            }

            private static Vector2 UV(int tile, float u, float v, float crop = 1f)
            {
                if (tile == Enamel) return new Vector2(u, v);
                // Leave two texels of gutter at full resolution. Lettering uses a tighter vertical crop.
                return new Vector2((tile % 4 + .012f + u * .976f) / 4f,
                    (3 - tile / 4 + .50f + (v - .5f) * crop * .976f) / 4f);
            }

            internal void Tri(Vector3 a, Vector3 b, Vector3 c, int tile)
            {
                Batch batch = Select(tile);
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                int start = batch.Vertices.Count;
                batch.Vertices.Add(a); batch.Vertices.Add(b); batch.Vertices.Add(c);
                for (int i = 0; i < 3; i++) { batch.Normals.Add(normal); batch.Indices.Add(start + i); }
                batch.UV.Add(UV(tile, 0, 0)); batch.UV.Add(UV(tile, .5f, 1)); batch.UV.Add(UV(tile, 1, 0));
            }

            internal void Blade(Vector3 basePoint, Vector3 left, Vector3 rib, Vector3 point, Vector3 right, int tile)
            {
                // A thin leaf is visible from below and above.
                foreach (var edge in new[] { (basePoint, left), (left, point), (point, right), (right, basePoint) })
                {
                    Tri(edge.Item1, edge.Item2, rib, tile);
                    Tri(edge.Item2, edge.Item1, rib, tile);
                }
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int tile, float crop = 1)
            {
                Batch batch = Select(tile);
                int start = batch.Vertices.Count;
                batch.Vertices.Add(a); batch.Vertices.Add(b); batch.Vertices.Add(c); batch.Vertices.Add(d);
                for (int i = 0; i < 4; i++) batch.Normals.Add(outward);
                batch.UV.Add(UV(tile, 0, 0, crop)); batch.UV.Add(UV(tile, 1, 0, crop));
                batch.UV.Add(UV(tile, 1, 1, crop)); batch.UV.Add(UV(tile, 0, 1, crop));
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0;
                batch.Indices.Add(start); batch.Indices.Add(start + (flip ? 2 : 1)); batch.Indices.Add(start + (flip ? 1 : 2));
                batch.Indices.Add(start); batch.Indices.Add(start + (flip ? 3 : 2)); batch.Indices.Add(start + (flip ? 2 : 3));
            }

            internal void Panel(float x, float y, float z, float width, float height, int tile, float crop = 1)
            {
                float a = x - width * .5f, b = x + width * .5f, c = y - height * .5f, d = y + height * .5f;
                Quad(V(a,c,z), V(b,c,z), V(b,d,z), V(a,d,z), Vector3.back, tile, crop);
            }

            internal void Top(float x, float y, float z, float width, float depth, int tile)
            {
                float a = x - width * .5f, b = x + width * .5f, c = z - depth * .5f, d = z + depth * .5f;
                Quad(V(a,y,c), V(b,y,c), V(b,y,d), V(a,y,d), Vector3.up, tile);
            }

            internal void Box(float x, float y, float z, float w, float h, float t, int tile)
            {
                float l = x - w/2, r = x + w/2, b = y - h/2, a = y + h/2, f = z - t/2, k = z + t/2;
                Quad(V(l,b,f), V(r,b,f), V(r,a,f), V(l,a,f), Vector3.back, tile);
                Quad(V(r,b,k), V(l,b,k), V(l,a,k), V(r,a,k), Vector3.forward, tile);
                Quad(V(l,b,k), V(l,b,f), V(l,a,f), V(l,a,k), Vector3.left, tile);
                Quad(V(r,b,f), V(r,b,k), V(r,a,k), V(r,a,f), Vector3.right, tile);
                Quad(V(l,a,f), V(r,a,f), V(r,a,k), V(l,a,k), Vector3.up, tile);
                Quad(V(l,b,k), V(r,b,k), V(r,b,f), V(l,b,f), Vector3.down, tile);
            }

            internal void Disc(float x, float y, float z, float r, int tile) =>
                Tube(V(x, y, z + .003f), V(x, y, z - .003f), r, tile, 16);

            internal void Tube(Vector3 a, Vector3 b, float r, int tile, int sides = 12) =>
                Frustum(a, b, r, r, tile, sides);

            internal void Frustum(Vector3 a, Vector3 b, float r0, float r1, int tile, int sides = 12)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 right = Vector3.Cross(axis, Mathf.Abs(axis.y) < .9f ? Vector3.up : Vector3.right).normalized;
                Vector3 forward = Vector3.Cross(axis, right);
                for (int i = 0; i < sides; i++)
                {
                    float s = i * (2f * Mathf.PI / sides), t = (i + 1) * (2f * Mathf.PI / sides);
                    Vector3 u = right * Mathf.Cos(s) + forward * Mathf.Sin(s);
                    Vector3 v = right * Mathf.Cos(t) + forward * Mathf.Sin(t);
                    Vector3 a0 = a + r0 * u, a1 = a + r0 * v, b0 = b + r1 * u, b1 = b + r1 * v;
                    Quad(a0, a1, b1, b0, Vector3.Cross(a1 - a0, b0 - a0).normalized, tile);
                    Tri(a, a1, a0, tile);
                    Tri(b, b0, b1, tile);
                }
            }
        }
    }
}
