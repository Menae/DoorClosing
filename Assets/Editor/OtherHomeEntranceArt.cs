// SYS-004 の玄関Prefabを作る一度きりのシーン構築用スクリプト。
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GraduationProject.EditorTools
{
    public static class OtherHomeEntranceArt
    {
        private const string PrefabPath = "Assets/Prefab/OtherHomeEntrance.prefab";
        private const string ModelFolder = "Assets/Models/SYS004";
        private const string RootName = "OtherHomeEntrance";
        private static readonly Quaternion FaceOutward = Quaternion.Euler(0, 180, 0);

        public static Transform Build(Transform floor)
        {
            if (floor.Find(RootName))
                throw new InvalidOperationException("The alternate entrance is already installed.");

            var walkway = floor.Find("ExteriorWalkway");
            var originalDoor = floor.Find("HomeDoor");
            var originalBay = walkway.Find("ExteriorCorridorArt/805");
            var originalFittings = originalBay.Find("Fittings").GetComponent<MeshFilter>();
            var umbrellaSource = walkway.Find("ExteriorCorridorArt/802/Fittings").GetComponent<MeshFilter>();
            var fittings = originalFittings.GetComponent<Renderer>().sharedMaterial;
            if (!AssetDatabase.IsValidFolder(ModelFolder))
                AssetDatabase.CreateFolder("Assets/Models", "SYS004");

            var root = Group(floor, RootName, floor.InverseTransformPoint(originalBay.position));
            var hinge = Group(root, "Hinge", new Vector3(.424f, 0, .006f));
            CopyDoor(originalDoor, hinge);
            var numbers = walkway.Find("RoomNumbers");
            CloneAtSource(numbers.Find("NumberPlate805"), hinge, "NumberPlate");
            CloneAtSource(numbers.Find("室番号_805"), hinge, "RoomNumber");

            // The VIS-004 meshes face local -Z. Their UVs include the original painted nameplate.
            bool OnLeaf(Vector3 p) => Mathf.Abs(p.x) < .40f && p.y > .68f && p.y < 1.72f;
            var moving = SelectedMesh(originalFittings.sharedMesh, "LeafFittings", OnLeaf);
            var fixedParts = SelectedMesh(originalFittings.sharedMesh, "FrameFittingsAndMat", p => !OnLeaf(p));
            var umbrella = SelectedMesh(umbrellaSource.sharedMesh, "Umbrella", p => p.x > .74f && p.y < .85f);
            var leafHardware = Shape(hinge, "LeafFittings", moving, fittings);
            leafHardware.SetPositionAndRotation(root.position, originalBay.rotation);
            Shape(root, "FrameFittingsAndMat", fixedParts, fittings).localRotation = FaceOutward;
            Shape(root, "Umbrella", umbrella, fittings).SetLocalPositionAndRotation(
                new Vector3(1.48f, 0, -.055f), FaceOutward);

            var facade = Group(root, "Facade", Vector3.zero);
            var wall = walkway.Find("EndWall").GetComponent<Renderer>().sharedMaterial;
            // Opening passes through all 200 mm of the end wall, behind the existing 805 frame.
            foreach (float side in new[] { -1f, 1f })
                Box(facade, side < 0 ? "WestPier" : "EastPier", new Vector3(side * .6775f, 1.2f, -.19f),
                    new Vector3(.455f, 2.4f, .20f), wall, true);
            Box(facade, "Lintel", new Vector3(0, 2.228f, -.19f), new Vector3(.90f, .344f, .20f), wall, true);
            BuildInterior(root);

            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PrefabPath, InteractionMode.AutomatedAction,
                out bool saved);
            if (!saved) throw new InvalidOperationException("Could not save " + PrefabPath);
            return root;
        }

        private static void CopyDoor(Transform source, Transform hinge)
        {
            var originalMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var leaf = Shape(hinge, "MovingHomeDoor", StoreMesh(Object.Instantiate(originalMesh), "PaintedLeaf"),
                source.GetComponent<Renderer>().sharedMaterial);
            leaf.SetPositionAndRotation(source.position, source.rotation);
            leaf.localScale = source.localScale;
            leaf.gameObject.layer = source.gameObject.layer;
            EditorUtility.CopySerialized(source.GetComponent<BoxCollider>(), leaf.gameObject.AddComponent<BoxCollider>());
            var target = leaf.gameObject.AddComponent<Interactable>();
            EditorUtility.CopySerialized(source.GetComponent<Interactable>(), target);
            var fields = new SerializedObject(target);
            var renderers = fields.FindProperty("targetRenderers");
            renderers.arraySize = 1;
            renderers.GetArrayElementAtIndex(0).objectReferenceValue = leaf.GetComponent<Renderer>();
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CloneAtSource(Transform source, Transform parent, string name)
        {
            var clone = Object.Instantiate(source, source.parent, false);
            clone.name = name;
            clone.SetParent(parent, true);
            clone.gameObject.SetActive(true);
        }

        private static Mesh SelectedMesh(Mesh source, string name, Func<Vector3, bool> include)
        {
            var triangles = source.triangles;
            var vertices = source.vertices;
            var indices = new List<int>();
            var used = new List<int>();
            var remap = new Dictionary<int, int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var center = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                if (!include(center)) continue;
                for (int j = i; j < i + 3; ++j)
                {
                    int index = triangles[j];
                    if (!remap.TryGetValue(index, out int mapped))
                    {
                        mapped = used.Count;
                        remap.Add(index, mapped);
                        used.Add(index);
                    }
                    indices.Add(mapped);
                }
            }
            if (indices.Count == 0) throw new InvalidOperationException("No triangles selected for " + name);
            var normals = source.normals;
            var uv = source.uv;
            var tangents = source.tangents;
            var mesh = new Mesh
            {
                vertices = used.Select(i => vertices[i]).ToArray(),
                normals = used.Select(i => normals[i]).ToArray(),
                uv = used.Select(i => uv[i]).ToArray(),
                tangents = used.Select(i => tangents[i]).ToArray()
            };
            mesh.SetTriangles(indices, 0);
            RepairSmallFaceNormals(mesh);
            return StoreMesh(mesh, name);
        }

        // The static VIS-004 atlas contains millimetre-scale metalwork. Its zero-length
        // normals are visible as blown-out pixels when the door is lit as a moving mesh.
        internal static void RepairSmallFaceNormals(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                float length = normal.magnitude;
                if (length == 0) continue;
                normal /= length;
                for (int j = i; j < i + 3; j++)
                    if (normals[indices[j]].sqrMagnitude < .01f) normals[indices[j]] = normal;
            }
            mesh.normals = normals;
            mesh.RecalculateTangents();
        }

        private static Mesh StoreMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            mesh.hideFlags = HideFlags.None;
            string path = ModelFolder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static void BuildInterior(Transform root)
        {
            var interior = Group(root, "Genkan", Vector3.zero);
            var plaster = Finish("WarmPlaster");
            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VIS003Wood.mat");
            var dark = Finish("Charcoal");
            var metal = Finish("SatinSteel");
            var cream = Finish("IvoryLaminate");
            var lampGlass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/CabinLightPanel.mat");

            // The exterior slab ends at z=-.29 here. The raised timber floor begins 1.38 m inside.
            Box(interior, "Doma", new Vector3(0, -.075f, -.835f), new Vector3(1.78f, .15f, 1.09f), Finish("StoneFloor"), true);
            Box(interior, "AgariKamachi", new Vector3(0, .078f, -1.427f), new Vector3(1.78f, .156f, .095f), wood, true);
            Box(interior, "HallFloorboards", new Vector3(0, .069f, -2.79f), new Vector3(1.78f, .15f, 2.64f), wood, true);
            Box(interior, "Ceiling", new Vector3(0, 2.4f, -2.19f), new Vector3(1.80f, .12f, 3.84f), plaster);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(interior, "HallWall" + side, new Vector3(.8725f * side, 1.18f, -2.19f),
                    new Vector3(.065f, 2.36f, 3.84f), plaster, true);
                Box(interior, "Skirting" + side, new Vector3(.83f * side, .192f, -2.79f),
                    new Vector3(.023f, .099f, 2.64f), wood);
            }
            Box(interior, "FarWall", new Vector3(0, 1.18f, -4.12f), new Vector3(1.8f, 2.36f, .08f), plaster, true);

            var cabinet = Group(interior, "Getabako", new Vector3(-.64f, 0, -1.27f));
            Box(cabinet, "Plinth", new Vector3(-.039f, .080f, 0), new Vector3(.31f, .16f, .91f), dark);
            Box(cabinet, "Carcass", new Vector3(0, .500f, 0), new Vector3(.38f, .72f, 1.00f), wood, true);
            Box(cabinet, "Top", new Vector3(.008f, .87f, 0), new Vector3(.41f, .034f, 1.025f), wood);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(cabinet, "SlidingLeaf" + side, new Vector3(.193f, .505f, side * .239f),
                    new Vector3(.016f, .658f, .474f), cream);
                Box(cabinet, "RecessedPull" + side, new Vector3(.203f, .591f, side * .399f),
                    new Vector3(.007f, .077f, .019f), dark);
            }

            var shoe = SlipOnMesh();
            var shoes = Group(interior, "Shoes", new Vector3(-.29f, .002f, -.91f));
            for (int side = -1; side <= 1; side += 2)
            {
                var foot = Shape(shoes, side == -1 ? "LeftShoe" : "RightShoe", shoe, dark);
                foot.GetComponent<Renderer>().sharedMaterials = new[] { cream, dark, Finish("ResidencePaint") };
                foot.SetLocalPositionAndRotation(new Vector3(side * .083f, 0, side * -.048f),
                    Quaternion.Euler(0, side == -1 ? -9f : 5f, 0));
            }

            // A glazed timber door and an overhead utility light mark the far end of the hall.
            var farDoor = Group(interior, "InnerDoor", new Vector3(-.27f, .14f, -4.055f));
            Box(farDoor, "Leaf", new Vector3(0, .99f, 0), new Vector3(.79f, 1.98f, .035f), wood);
            Box(farDoor, "FrostedPane", new Vector3(0, 1.36f, .020f), new Vector3(.55f, .89f, .009f), cream);
            Box(farDoor, "GlazingBar", new Vector3(0, 1.36f, .029f), new Vector3(.018f, .89f, .014f), wood);
            Box(farDoor, "Latch", new Vector3(.31f, .92f, .049f), new Vector3(.10f, .016f, .049f), metal);
            var fixture = Group(interior, "HallLamp", new Vector3(-.80f, 1.83f, -2.24f));
            Box(fixture, "Base", Vector3.zero, new Vector3(.063f, .207f, .134f), cream);
            Box(fixture, "Diffuser", new Vector3(.043f, .006f, 0), new Vector3(.071f, .177f, .11f), lampGlass);
            var light = Group(interior, "WarmLight", new Vector3(-.48f, 1.69f, -1.82f)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.range = 4.6f;
            light.color = new Color(1f, .70f, .39f);
            light.intensity = 0;
            light.shadows = LightShadows.None;
            AddThresholdLight(interior);
            var sound = Group(interior, "DomesticSound", new Vector3(-.36f, 1.15f, -1.61f)).gameObject.AddComponent<AudioSource>();
            sound.loop = true;
            sound.playOnAwake = false;
            sound.spatialBlend = 1;
            sound.dopplerLevel = 0;
            sound.minDistance = 1.5f;
            sound.maxDistance = 9f;
        }

        internal static Light AddThresholdLight(Transform interior)
        {
            var spill = Group(interior, "ThresholdLight", new Vector3(-.31f, .48f, -.33f)).gameObject.AddComponent<Light>();
            spill.type = LightType.Point;
            spill.lightmapBakeType = LightmapBakeType.Realtime;
            spill.shadows = LightShadows.None;
            spill.color = new Color(1f, .64f, .28f);
            spill.range = 1.65f;
            spill.intensity = 0;
            return spill;
        }

        // Each ring follows the footprint, then rises over the vamp and folds into the open heel collar.
        private static Mesh SlipOnMesh()
        {
            const int count = 24;
            var verts = new List<Vector3>();
            var uv = new List<Vector2>();
            var parts = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int ring = 0; ring <= 5; ++ring)
            {
                for (int i = 0; i < count; ++i)
                {
                    float angle = Mathf.PI * 2 * i / count;
                    float forward = Mathf.Cos(angle);
                    float cos01 = (forward + 1f) * .5f;
                    float halfWidth = .047f + .011f * Mathf.Sin(Mathf.PI * cos01);
                    float x = Mathf.Sin(angle) * halfWidth;
                    float z = forward * .138f;
                    float y = .002f;
                    if (ring == 1) y = .018f;
                    if (ring == 2) { x *= .96f; z *= .98f; y = .040f + .022f * (1f - cos01); }
                    if (ring >= 3)
                    {
                        float inset = ring == 3 ? 1f : .84f;
                        x = Mathf.Sin(angle) * .034f * inset;
                        z = -.055f + forward * .066f * inset;
                        y = ring == 5 ? .022f : .077f + .022f * Mathf.Pow(cos01, 3);
                    }
                    verts.Add(new Vector3(x, y, z));
                    uv.Add(new Vector2(.5f + x / .13f, .5f + z / .29f));
                }
            }
            for (int ring = 0; ring < 5; ++ring)
            {
                var triangles = parts[ring == 0 ? 0 : ring >= 4 ? 2 : 1];
                for (int i = 0; i < count; ++i)
                {
                    int a = ring * count + i, b = ring * count + (i + 1) % count;
                    triangles.AddRange(new[] { a, b, b + count, a, b + count, a + count });
                }
            }
            for (int i = 1; i < count - 1; ++i)
                parts[2].AddRange(new[] { 5 * count, 5 * count + i, 5 * count + i + 1 });
            var mesh = new Mesh { subMeshCount = 3 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            for (int i = 0; i < parts.Length; ++i) mesh.SetTriangles(parts[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return StoreMesh(mesh, "SlipOnShoe");
        }

        private static Material Finish(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/" + name + ".mat");

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        private static Transform Shape(Transform parent, string name, Mesh mesh, Material material)
        {
            var child = Group(parent, name, Vector3.zero);
            child.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return child;
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material,
            bool collision = false)
        {
            var child = Shape(parent, name, Resources.GetBuiltinResource<Mesh>("Cube.fbx"), material);
            child.localPosition = position;
            child.localScale = size;
            if (collision) child.gameObject.AddComponent<BoxCollider>();
        }
    }
}
