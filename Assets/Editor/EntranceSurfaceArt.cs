// VIS-006 one-time scene authoring. The caller owns scene validation, saving and baking.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EntranceSurfaceArt
{
    private const string Textures = "Assets/Texture/VIS006Surfaces/";
    private const string Materials = "Assets/Material/VIS006Surfaces";
    private const string MeshPath = Materials + "/SurfaceMeshes.asset";

    private sealed class Finish
    {
        public readonly Material Material;
        public readonly Vector2 Metres;

        public Finish(Material material, Vector2 metres)
        {
            Material = material;
            Metres = metres;
        }

        public Finish(string name, float width, float height)
        {
            Metres = new Vector2(width, height);
            Material = LoadMaterial(name);
            Material.SetTexture("_BumpMap", Texture(name + "Normal"));
            Material.SetFloat("_BumpScale", 1);
            Material.SetFloat("_Metallic", 0);
            Material.SetFloat("_Smoothness", 1);
            Material.SetFloat("_SmoothnessTextureChannel", 1);
            Material.EnableKeyword("_NORMALMAP");
            Material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(Material);
        }
    }

    public static void Install(Transform hall, Transform entrance)
    {
        if (!hall || !entrance || hall.name != "EntranceHall" || entrance.parent != hall)
            throw new ArgumentException("Expected EntranceHall and its ground-floor vestibule.");
        if (!AssetDatabase.IsValidFolder(Materials))
            AssetDatabase.CreateFolder("Assets/Material", "VIS006Surfaces");
        var floor = new Finish("Terrazzo", .96f, .96f);
        var brick = new Finish("Brick", 1.125f, 1.08f);
        var ivory = new Finish("Ivory", 1f, 1f);
        var meshes = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath)
            ? AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>()
                .ToDictionary(mesh => mesh.name, StringComparer.Ordinal)
            : new Dictionary<string, Mesh>(StringComparer.Ordinal);
        var cache = new MeshLibrary(meshes);
        void Cover(Transform parent, string name, Finish finish) =>
            CoverBox(Require(parent, name), finish, Matrix4x4.identity, cache);

        Cover(hall, "Floor", floor);
        foreach (string wall in new[] { "LeftWall", "階段側壁_手前", "階段側壁_奥", "階段側壁_開口上" })
            Cover(hall, wall, ivory);
        Cover(entrance, "床", floor);
        foreach (string wall in new[] { "左壁", "右壁", "オートロック袖壁-1", "オートロック袖壁1", "上部欄間" })
            Cover(entrance, wall, brick);
        var opening = Require(entrance, "退出口");
        // The two returns intentionally have the same name in the original scene.
        foreach (Transform wall in opening)
            if (wall.name == "袖壁" || wall.name == "上壁")
                CoverBox(wall, brick, Matrix4x4.identity, cache);
        FinishPassage(Require(entrance, "退出通路_同じ入口へ"), floor, brick, cache);
        FinishPassage(Require(hall, "階段通路_同じホールへ"), floor, ivory, cache);
        foreach (Transform child in Require(hall, "InteriorVisuals"))
            if (child.name.StartsWith("FloorJoint", StringComparison.Ordinal) && child.gameObject.activeSelf)
                child.gameObject.SetActive(false);

        LandingFace(hall, ivory, cache);
        ExteriorStains(entrance, opening);
        FinishExitPassage(entrance);
        AssetDatabase.SaveAssets();
    }

    public static void FinishExitPassage(Transform entrance)
    {
        var passage = Require(entrance, "退出通路_同じ入口へ");
        var first = Require(passage, "対称通路_0");
        var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/WarmPlaster.mat");
        string path = Materials + "/PassagePlaster.mat";
        var plaster = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!plaster)
        {
            plaster = new Material(original) { name = "PassagePlaster" };
            plaster.SetFloat("_UseMetricUV", 1f);
            AssetDatabase.CreateAsset(plaster, path);
        }
        var finish = new Finish(plaster, Vector2.one);
        var cache = new MeshLibrary(AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>()
            .ToDictionary(mesh => mesh.name, StringComparer.Ordinal));
        foreach (var arm in new[] { first, Require(passage, "対称通路_1") })
        {
            var frame = first.localToWorldMatrix * arm.worldToLocalMatrix;
            CoverBox(Require(arm, "外壁_塗り壁"), finish, frame, cache, preserveLightmapUV: true);
            CoverBox(Require(arm, "突き当り_塗り壁"), finish, frame, cache, preserveLightmapUV: true);
        }

        // Keep the existing cone on the pavement and glazed entrance. The opaque return
        // passage and stairs receive their own paired lights on the default layer.
        const uint streetLayer = 1u << 1;
        var street = Require(entrance, "外灯と歩道");
        var light = Require(street, "門灯/街路への配光").GetComponent<Light>();
        var settings = light.GetUniversalAdditionalLightData();
        settings.renderingLayers = streetLayer;
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(light);
        foreach (string name in new[] { "外灯と歩道", "風除室の外扉", "退出口", "床", "右壁", "左壁", "天井" })
            foreach (var renderer in Require(entrance, name).GetComponentsInChildren<Renderer>(true))
            {
                renderer.renderingLayerMask |= streetLayer;
                EditorUtility.SetDirty(renderer);
            }
        // The two short curb runs end at the outside faces of the return wall.
        // Their former indoor ends protruded above the terrazzo on just one arm.
        var rear = Require(passage, "対称通路_1");
        float minX = street.InverseTransformPoint(Require(rear, "外壁").position).x;
        float maxX = street.InverseTransformPoint(Require(rear, "角の内壁").position).x;
        foreach (Transform curb in street)
        {
            if (curb.name != "縁石") continue;
            var pos = curb.localPosition;
            var size = curb.localScale;
            float from = pos.x - size.x / 2, to = pos.x + size.x / 2;
            if (from < minX && to > minX) to = minX;
            else if (from < maxX && to > maxX) from = maxX;
            else continue;
            pos.x = (from + to) / 2;
            size.x = to - from;
            curb.localPosition = pos;
            curb.localScale = size;
        }

        // The building's directional cubemap has an opening on just one side. In
        // these enclosed arms keep the fluorescent specular highlights on both sides.
        var localFinishes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>()
            .ToDictionary(m => m.name, StringComparer.Ordinal);
        foreach (var loop in new[] { passage, Require(entrance.parent, "階段通路_同じホールへ") })
            foreach (var arm in new[] { Require(loop, "対称通路_0"), Require(loop, "対称通路_1") })
                foreach (var renderer in arm.GetComponentsInChildren<MeshRenderer>())
                {
                    var source = renderer.sharedMaterial;
                    if (!renderer.enabled || !source || source.shader.name != "Universal Render Pipeline/Lit" ||
                        source.IsKeywordEnabled("_ENVIRONMENTREFLECTIONS_OFF")) continue;
                    string key = source.name + "_通路";
                    if (!localFinishes.TryGetValue(key, out var local))
                    {
                        local = new Material(source) { name = key };
                        local.SetFloat("_EnvironmentReflections", 0);
                        local.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                        AssetDatabase.AddObjectToAsset(local, path);
                        localFinishes.Add(key, local);
                    }
                    renderer.sharedMaterial = local;
                    EditorUtility.SetDirty(renderer);
                }
        EditorSceneManager.MarkSceneDirty(entrance.gameObject.scene);
    }

    // Run after the first-floor fixtures have been authored. Existing installations
    // can reapply the palette without rebuilding meshes or creating duplicate fixtures.
    public static void ApplyPalette(Transform hall, Transform entrance)
    {
        if (Application.isPlaying || Lightmapping.isRunning || !hall || !entrance ||
            hall.name != "EntranceHall" || hall.parent || hall.gameObject.scene.path != "Assets/Scenes/Homecoming.unity" ||
            entrance != hall.Find("入口_集合ポストとオートロック"))
            throw new ArgumentException("Expected the Homecoming entrance in Edit Mode.");
        var fixtures = Require(hall, "VIS006_ホールの共用設備");
        var renderers = new[] {
            Require(fixtures, "消火栓箱").GetComponent<MeshRenderer>(),
            Require(fixtures, "消火器と位置標識").GetComponent<MeshRenderer>()
        };
        var source = AssetDatabase.LoadAllAssetsAtPath("Assets/Material/VIS004HallFinishes.asset")
            .OfType<Material>().Single(m => m.name == "FireEnamel");
        const string path = Materials + "/FirstFloorFireEnamel.mat";
        var enamel = AssetDatabase.LoadAssetAtPath<Material>(path);
        foreach (var renderer in renderers)
            if (!renderer || !renderer.sharedMaterials.Any(m => m == source || (enamel && m == enamel)))
                throw new InvalidOperationException("First-floor fixture has no fire enamel slot.");
        if (!enamel)
        {
            enamel = new Material(source) { name = "FirstFloorFireEnamel" };
            AssetDatabase.CreateAsset(enamel, path);
        }
        var lacquer = new Color(.72f, .43f, .023f);
        enamel.SetColor("_BaseColor", lacquer);
        enamel.SetColor("_Color", lacquer);
        EditorUtility.SetDirty(enamel);
        AssetDatabase.SaveAssetIfDirty(enamel);
        foreach (var renderer in renderers)
        {
            var slots = renderer.sharedMaterials;
            if (Array.IndexOf(slots, source) < 0) continue;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] == source) slots[i] = enamel;
            renderer.sharedMaterials = slots;
            EditorUtility.SetDirty(renderer);
        }

        // Each fixture includes a realtime light and its baked distribution.
        for (int i = 0; i < 2; i++)
        {
            var fixture = Require(entrance, "入口照明" + i);
            foreach (var light in fixture.GetComponentsInChildren<Light>(true))
            {
                light.color = new Color(.94f, 1f, .90f);
                EditorUtility.SetDirty(light);
            }
        }
        // At the outer jamb the amber spill dominates the fluorescent contribution.
        var spill = Require(hall, "街灯の差し込み").GetComponent<Light>();
        spill.color = new Color(1f, .76f, .24f);
        EditorUtility.SetDirty(spill);
        EditorSceneManager.MarkSceneDirty(hall.gameObject.scene);
    }

    private static Transform Require(Transform parent, string name) =>
        parent.Find(name) ?? throw new InvalidOperationException(parent.name + " is missing " + name);

    private static Texture2D Texture(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + name + ".png") ??
        throw new InvalidOperationException("Missing VIS-006 surface texture " + name);

    private static Material LoadMaterial(string name)
    {
        string path = Materials + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", Texture(name));
        mat.SetColor("_BaseColor", Color.white);
        // The baked Meta pass and legacy texture extractors can read the main texture alias.
        mat.SetTexture("_MainTex", Texture(name));
        mat.SetColor("_Color", Color.white);
        return mat;
    }

    private static void FinishPassage(Transform passage, Finish floor, Finish wall, MeshLibrary cache)
    {
        var first = Require(passage, "対称通路_0");
        foreach (var arm in new[] { first, Require(passage, "対称通路_1") })
        {
            // The passage turns the player 180 degrees at its centre. Both halves must
            // expose identical wear and divider locations from the corresponding viewpoint.
            var symmetricFrame = first.localToWorldMatrix * arm.worldToLocalMatrix;
            foreach (string name in new[] { "縦床", "横床" })
                CoverBox(Require(arm, name), floor, symmetricFrame, cache);
            foreach (string name in new[] { "外壁", "角の内壁", "突き当り", "横内壁" })
                CoverBox(Require(arm, name), wall, symmetricFrame, cache);
        }
        CoverBox(Require(passage, "未使用端_保全壁"), wall, Matrix4x4.identity, cache);
    }

    private static Vector2 Project(Vector3 point, Vector3 normal, Vector2 metres)
    {
        Vector2 uv;
        if (Mathf.Abs(normal.y) > .707f)
            uv = new Vector2(point.x, point.z);
        else if (Mathf.Abs(normal.x) > .707f)
            uv = new Vector2(normal.x > 0 ? point.z : -point.z, point.y);
        else
            uv = new Vector2(normal.z < 0 ? point.x : -point.x, point.y);
        return new Vector2(uv.x / metres.x, uv.y / metres.y);
    }

    private static void CoverBox(Transform target, Finish finish, Matrix4x4 frame, MeshLibrary cache,
        bool preserveLightmapUV = false)
    {
        var projection = frame * target.localToWorldMatrix;
        var normalsMatrix = projection.inverse.transpose;
        var renderer = target.GetComponent<MeshRenderer>();
        var filter = target.GetComponent<MeshFilter>();
        if (target.TryGetComponent(out ProBuilderMesh pb))
        {
            var vertices = pb.positions;
            var uv = new Vector2[vertices.Count];
            foreach (var face in pb.faces)
            {
                var indices = face.indexes;
                Vector3 normal = Vector3.Cross(vertices[indices[1]] - vertices[indices[0]],
                    vertices[indices[2]] - vertices[indices[0]]);
                normal = normalsMatrix.MultiplyVector(normal).normalized;
                foreach (int index in face.distinctIndexes)
                    uv[index] = Project(projection.MultiplyPoint3x4(vertices[index]), normal, finish.Metres);
                face.manualUV = true;
            }
            if (filter.sharedMesh.vertexCount != vertices.Count) pb.ToMesh();
            pb.textures = uv;
            pb.Refresh(RefreshMask.UV | RefreshMask.Normals | RefreshMask.Tangents);
            EditorUtility.SetDirty(pb);
            EditorUtility.SetDirty(filter.sharedMesh);
        }
        else
        {
            // Duplicate the built-in cube's mesh once. Its original collider, renderer,
            // object identity, transform and active state all stay on the original object.
            string key = MeshKey(target);
            filter.sharedMesh = cache.Get(key, () =>
            {
                var mesh = Object.Instantiate(filter.sharedMesh);
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var uv = new Vector2[vertices.Length];
                for (int i = 0; i < uv.Length; i++)
                    uv[i] = Project(projection.MultiplyPoint3x4(vertices[i]),
                        normalsMatrix.MultiplyVector(normals[i]).normalized, finish.Metres);
                mesh.uv = uv;
                if (preserveLightmapUV)
                {
                    mesh.RecalculateTangents();
                    return mesh;
                }
                // Unwrap the physical proportions before restoring the mesh's local units.
                var scale = target.lossyScale;
                mesh.vertices = vertices.Select(p => Vector3.Scale(p, scale)).ToArray();
                Unwrapping.GenerateSecondaryUVSet(mesh);
                var inverseScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
                mesh.vertices = mesh.vertices.Select(p => Vector3.Scale(p, inverseScale)).ToArray();
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                return mesh;
            });
            EditorUtility.SetDirty(filter);
        }
        renderer.sharedMaterial = finish.Material;
        Bake(renderer);
    }

    private static string MeshKey(Transform target)
    {
        var names = new Stack<string>();
        for (var t = target; t != null && t.parent != null; t = t.parent)
        {
            int index = 0;
            foreach (Transform sibling in t.parent)
            {
                if (sibling == t) break;
                if (sibling.name == t.name) index++;
            }
            names.Push(index == 0 ? t.name : t.name + "_" + index);
        }
        return string.Join("-", names);
    }

    private sealed class MeshLibrary
    {
        private readonly Dictionary<string, Mesh> existing;
        public MeshLibrary(Dictionary<string, Mesh> existing) => this.existing = existing;

        public Mesh Get(string key, Func<Mesh> create)
        {
            if (existing.TryGetValue(key, out var mesh)) return mesh;
            mesh = create();
            mesh.name = key;
            if (existing.Count == 0) AssetDatabase.CreateAsset(mesh, MeshPath);
            else AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            existing.Add(key, mesh);
            return mesh;
        }
    }

    private static void Bake(MeshRenderer renderer)
    {
        renderer.receiveGI = ReceiveGI.Lightmaps;
        var go = renderer.gameObject;
        var flags = GameObjectUtility.GetStaticEditorFlags(go);
        GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.ContributeGI);
        EditorUtility.SetDirty(renderer);
    }

    private static void LandingFace(Transform hall, Finish finish, MeshLibrary cache)
    {
        // The Building walls are shared by all landings. Only this baked ceramic skin
        // follows EntranceHall activation. The other floors keep their original surfaces.
        var building = hall.gameObject.scene.GetRootGameObjects().Single(go => go.name == "Building").transform;
        var left = Require(building, "OuterFrontLeft").GetComponent<Renderer>().bounds;
        var right = Require(building, "OuterFrontRight").GetComponent<Renderer>().bounds;
        var head = Require(building, "LandingHeader").GetComponent<Renderer>().bounds;
        float top = Require(hall, "Ceiling").GetComponent<Renderer>().bounds.min.y;
        float bottom = Require(hall, "Floor").GetComponent<Renderer>().bounds.max.y;
        const string name = "FirstFloorLandingTile";
        var skin = hall.Find(name);
        if (!skin)
        {
            skin = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            skin.SetParent(hall, false);
        }
        skin.GetComponent<MeshFilter>().sharedMesh = cache.Get(name, () =>
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Face(float x1, float x2, float y1, float y2)
            {
                float z = head.min.z - .004f;
                int i = points.Count;
                foreach (var point in new[] { new Vector3(x1, y1, z), new Vector3(x1, y2, z),
                                               new Vector3(x2, y1, z), new Vector3(x2, y2, z) })
                {
                    points.Add(skin.InverseTransformPoint(point));
                    uv.Add(Project(point, Vector3.back, finish.Metres));
                }
                triangles.AddRange(new[] { i, i + 1, i + 2, i + 2, i + 1, i + 3 });
            }
            Face(left.min.x, head.min.x, bottom, top);
            Face(head.min.x, head.max.x, head.min.y, top);
            Face(head.max.x, right.max.x, bottom, top);
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            return mesh;
        });
        var renderer = skin.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = finish.Material;
        Bake(renderer);
    }

    private static void ExteriorStains(Transform entrance, Transform opening)
    {
        var mat = LoadMaterial("Runoff");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.SetFloat("_Surface", 1);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0);
        mat.SetFloat("_Smoothness", .15f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetShaderPassEnabled("ShadowCaster", false);
        EditorUtility.SetDirty(mat);
        foreach (Transform wall in opening)
        {
            if (wall.name != "袖壁" || wall.position.x >= 0) continue;
            var b = wall.GetComponent<MeshRenderer>().bounds;
            Stain(wall, "RainAtMasonryJoint", new Vector3(b.center.x - .56f, 1.53f, b.max.z + .002f),
                Quaternion.Euler(0, 180, 0), .91f, 1.40f, mat);
        }
        var east = Require(entrance, "右壁");
        var end = east.GetComponent<MeshRenderer>().bounds;
        Stain(east, "EfflorescenceNearOuterDoor", new Vector3(end.min.x - .002f, 1.11f, end.min.z + .54f),
            Quaternion.Euler(0, 90, 0), .56f, 1.09f, mat);
    }

    private static void Stain(Transform wall, string name, Vector3 point, Quaternion rotation,
        float width, float height, Material material)
    {
        if (wall.Find(name)) return;
        // Establish the plane in world units before parenting to the stretched wall.
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetPositionAndRotation(point, rotation);
        go.transform.localScale = new Vector3(width, height, 1);
        go.transform.SetParent(wall, true);
        go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }
}
