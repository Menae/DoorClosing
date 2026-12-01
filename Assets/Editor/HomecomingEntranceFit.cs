// VIS-006 one-time Homecoming scene migration. Never regenerate over the authored scene.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GraduationProject.EditorTools
{
    public static class HomecomingEntranceFit
    {
        private const float CeilingDrop = .45f;
        private static Material Finish(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/" + name + ".mat");

        public static void Install()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/Homecoming.unity" || scene.isDirty || Application.isPlaying ||
                SceneManager.sceneCount != 1 || !EditorUtility.audioMasterMute)
                throw new InvalidOperationException("Requires saved, muted Homecoming in Edit Mode.");
            var hall = scene.GetRootGameObjects().Single(x => x.name == "EntranceHall").transform;
            var entrance = hall.Find("入口_集合ポストとオートロック");
            if (entrance.Find("風除室の外扉")) throw new InvalidOperationException("Entrance already fitted.");

            LowerCeilings(hall, entrance);
            InstallOuterDoors(entrance);
            InstallStreet(entrance);
            FinishStreetLighting(entrance);
            ApplyExitAndMoths(entrance);
            EntranceSurfaceArt.Install(hall, entrance);
            EntranceFixtureArt.Install(hall, entrance);
            global::EntranceSurfaceArt.ApplyPalette(hall, entrance);
            EntranceMailArt.Install(hall, entrance);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Homecoming.");
        }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            return t;
        }

        private static Transform Shape(Transform parent, string name, Vector3 pos, Vector3 size,
            Material material, bool solid = false, PrimitiveType primitive = PrimitiveType.Cube)
        {
            var go = GameObject.CreatePrimitive(primitive);
            go.name = name;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return t;
        }

        private static void LowerCeilings(Transform hall, Transform entrance)
        {
            var interior = hall.Find("InteriorVisuals");
            foreach (var t in new[] { hall.Find("Ceiling"), hall.Find("CeilingLight"), entrance.Find("天井"),
                interior.Find("CeilingEdge-1"), interior.Find("CeilingEdge1") })
                t.localPosition -= Vector3.up * CeilingDrop;
            var transom = entrance.Find("上部欄間");
            transom.localScale = new Vector3(2.20f, .10f, .14f);
            transom.localPosition = new Vector3(0, 2.55f, -5);
            // Exposed fluorescent tubes with two end sockets. Keep the existing light distribution.
            var diffuse = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/CommonFluorescent.mat");
            for (int i = 0; i < 2; i++)
            {
                FitFixture(interior, "LampHousing" + i, "LampDiffuser" + i, "FixtureLight" + i, diffuse);
                FitFixture(entrance, "照明枠" + i, "乳白カバー" + i, "入口照明" + i, diffuse);
            }
            foreach (var loop in hall.GetComponentsInChildren<HallwayLoop>(true))
                foreach (Transform child in loop.transform)
                    if (child.name.StartsWith("案内", StringComparison.Ordinal)) child.localPosition -= Vector3.up * .15f;
        }

        private static void FitFixture(Transform parent, string bodyName, string diffuserName, string lightName,
            Material diffuse)
        {
            var body = parent.Find(bodyName);
            body.localPosition -= Vector3.up * CeilingDrop;
            body.localScale = new Vector3(.22f, .06f, 1.23f);
            var oldCover = parent.Find(diffuserName);
            oldCover.gameObject.SetActive(false);
            parent.Find(lightName).localPosition -= Vector3.up * CeilingDrop;
            var basePos = body.localPosition - Vector3.up * .05f;
            var metal = Finish("IvoryLaminate");
            for (int side = -1; side <= 1; side += 2)
            {
                var center = basePos + Vector3.right * (.065f * side);
                var tube = Shape(parent, bodyName + "_蛍光管", center, new Vector3(.029f, .565f, .029f),
                    diffuse, primitive: PrimitiveType.Cylinder);
                tube.localRotation = Quaternion.Euler(90, 0, 0);
                foreach (int end in new[] { -1, 1 })
                    Shape(parent, "ソケット", center + Vector3.forward * (.574f * end),
                        new Vector3(.046f, .053f, .026f), metal);
            }
        }

        private static void InstallOuterDoors(Transform entrance)
        {
            var opening = entrance.Find("退出口");
            var root = Group(entrance, "風除室の外扉", new Vector3(0, 0, -10.02f));
            var metal = Finish("SatinSteel");
            var rubber = Finish("Charcoal");
            var glass = Finish("EntranceGlass");
            foreach (Transform cheek in opening)
            {
                if (cheek.name != "袖壁") continue;
                float sign = Mathf.Sign(cheek.localPosition.x);
                cheek.localScale = new Vector3(1.42f, 2.70f, .20f);
                cheek.localPosition = new Vector3(sign * 2.79f, 1.35f, 0f);
            }
            Shape(root, "上枠", new Vector3(0, 2.31f, 0), new Vector3(4.19f, .13f, .12f), metal, true);
            Shape(root, "欄間", new Vector3(0, 2.46f, 0), new Vector3(4.13f, .17f, .018f), glass, true);
            Shape(root, "水切り", new Vector3(0, .006f, 0), new Vector3(4.18f, .012f, .16f), metal);
            foreach (int sign in new[] { -1, 1 })
            {
                foreach (float x in new[] { 1.02f, 2.06f })
                    Shape(root, "方立", new Vector3(sign * x, 1.12f, 0), new Vector3(.052f, 2.25f, .09f), metal, true);
                // Fixed side lights frame the street. Two glass leaves stand open in the return reveals.
                Shape(root, "袖ガラス", new Vector3(sign * 1.54f, 1.14f, 0), new Vector3(1.01f, 2.18f, .018f), glass, true);
                Shape(root, "袖の腰框", new Vector3(sign * 1.54f, .13f, 0), new Vector3(1.01f, .20f, .045f), metal, true);
                var leaf = Group(root, "開き戸_" + (sign < 0 ? "左" : "右"), new Vector3(sign * 1.0f, 0, .068f));
                // These inward-opening leaves fold back into the vestibule.
                leaf.localRotation = Quaternion.Euler(0, sign * 163, 0);
                float middle = -sign * .486f;
                Shape(leaf, "ガラス", new Vector3(middle, 1.17f, 0), new Vector3(.918f, 2.06f, .018f), glass, true);
                foreach (float edge in new[] { 0f, -.973f * sign })
                    Shape(leaf, "縦框", new Vector3(edge, 1.14f, 0), new Vector3(.042f, 2.23f, .053f), metal, true);
                Shape(leaf, "上框", new Vector3(middle, 2.23f, 0), new Vector3(.98f, .05f, .053f), metal, true);
                Shape(leaf, "蹴板", new Vector3(middle, .125f, 0), new Vector3(.98f, .205f, .053f), metal, true);
                Shape(leaf, "押し棒", new Vector3(middle, 1.03f, -.072f), new Vector3(.75f, .028f, .032f), metal);
                foreach (float end in new[] { -.34f, .34f })
                    Shape(leaf, "ブラケット", new Vector3(middle + end, 1.03f, -.041f), new Vector3(.024f, .024f, .06f), metal);
                Shape(root, "気密ゴム", new Vector3(sign * 1.54f, .241f, 0), new Vector3(1.01f, .008f, .03f), rubber);
            }
        }

        private static void InstallStreet(Transform entrance)
        {
            var root = Group(entrance, "外扉越しの住宅街", new Vector3(0, 20.74f, -19f));
            root.localRotation = Quaternion.Euler(0, -90, 0);
            // Reuse the authored VIS-004 neighbourhood at street level. Retain only the visible block
            // and its sky instead of rendering the entire eighth-floor panorama a second time.
            var source = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/VIS004NightView.asset");
            var positions = source.vertices;
            var colors = source.colors32;
            var uvs = source.uv;
            var triangles = source.triangles;
            var verts = new List<Vector3>();
            var tint = new List<Color32>();
            var motion = new List<Vector2>();
            var indices = new List<int>();
            var remap = new Dictionary<int, int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var c = (positions[triangles[i]] + positions[triangles[i+1]] + positions[triangles[i+2]]) / 3f;
                bool street = c.x < 0 && c.x > -94f && Mathf.Abs(c.z) < 95f && c.y < 50f;
                bool sky = new Vector2(c.x, c.z).sqrMagnitude > 850 * 850 && c.x < 150f;
                if (!street && !sky || uvs[triangles[i]].x != 0) continue;
                for (int j = i; j < i + 3; j++)
                {
                    int old = triangles[j];
                    if (!remap.TryGetValue(old, out int index))
                    {
                        index = verts.Count;
                        remap.Add(old, index);
                        verts.Add(positions[old]); tint.Add(colors[old]); motion.Add(uvs[old]);
                    }
                    indices.Add(index);
                }
            }
            var mesh = new Mesh { name = "風除室から見える街区" };
            mesh.SetVertices(verts); mesh.SetColors(tint); mesh.SetUVs(0, motion); mesh.SetTriangles(indices, 0);
            AssetDatabase.CreateAsset(mesh, "Assets/Models/VIS006Street.asset");
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VIS004NightView.mat");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // Retain the fitted sill and upper collision profiles through the symmetric return.
            var loop = entrance.Find("退出通路_同じ入口へ");
            foreach (Transform arm in loop)
            {
                if (!arm.name.StartsWith("対称通路_", StringComparison.Ordinal)) continue;
                foreach (string name in new[] { "外壁", "突き当り" })
                {
                    var wall = arm.Find(name);
                    Vector3 size = wall.localScale, pos = wall.localPosition;
                    float sill = .91f;
                    wall.localScale = new Vector3(size.x, sill, size.z);
                    wall.localPosition = new Vector3(pos.x, sill / 2, pos.z);
                    bool alongZ = size.z > size.x;
                    var glazing = new Vector3(alongZ ? .025f : size.x, 2.8f - sill, alongZ ? size.z : .025f);
                    Shape(arm, "防風ガラス", new Vector3(pos.x, (2.8f + sill) / 2, pos.z), glazing, Finish("EntranceGlass"), true);
                    Shape(arm, "笠木", new Vector3(pos.x, sill, pos.z), new Vector3(size.x + .015f, .05f, size.z + .015f), Finish("SatinSteel"));
                }
                var lamp = arm.Find("通路照明").GetComponent<Light>();
                lamp.color = new Color(1f, .85f, .48f);
                lamp.intensity = 1.05f;
            }
        }

        // Also applies to an already-fitted scene. The caller saves and bakes the scene.
        public static void ApplyExitAndMoths(Transform entrance)
        {
            if (!entrance || entrance.gameObject.scene.path != "Assets/Scenes/Homecoming.unity" ||
                entrance.gameObject.scene != SceneManager.GetActiveScene() ||
                !entrance.parent || entrance.parent.name != "EntranceHall" ||
                entrance.name != "入口_集合ポストとオートロック" || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Requires the fitted Homecoming vestibule in Edit Mode.");

            var loop = entrance.Find("退出通路_同じ入口へ");
            var door = entrance.Find("風除室の外扉");
            var metal = Finish("SatinSteel");
            var plaster = Finish("WarmPlaster");
            if (!loop || !door || !metal || !plaster)
                throw new InvalidOperationException("Missing the fitted exit or its materials.");

            // Its nearest facades must lie beyond both arms of the return passage.
            entrance.Find("外扉越しの住宅街").localPosition = new Vector3(0, 20.74f, -19f);

            foreach (string armName in new[] { "対称通路_0", "対称通路_1" })
            {
                var arm = loop.Find(armName);
                arm.Find("通路照明").GetComponent<Light>().color = new Color(1f, .85f, .48f);
                var ceiling = arm.Find("縦天井");
                float top = ceiling.localPosition.y + ceiling.localScale.y * .5f;
                foreach (string wallName in new[] { "外壁", "突き当り" })
                {
                    var sill = arm.Find(wallName);
                    float bottom = sill.localPosition.y + sill.localScale.y * .5f;
                    var center = sill.localPosition;
                    center.y = (top + bottom) * .5f;
                    var size = sill.localScale;
                    size.y = top - bottom;
                    var panel = FitShape(arm, wallName + "_塗り壁", center, size, plaster);
                    BakeWall(panel);
                }
                // The rectangular floor/ceiling slabs leave the 10 cm return at the inner
                // corner open. A continuous corner guard overlaps both wall ends by 4 mm.
                var corner = FitShape(arm, "曲がり角の見切り", new Vector3(.95f, 1.4f, 2.05f),
                    new Vector3(.108f, 3.2f, .108f), metal);
                BakeWall(corner);
                // The old panes carry BoxColliders. Only turn off their geometry and the mullions.
                foreach (Transform part in arm)
                    if (part.name == "防風ガラス" || part.name == "支柱")
                        part.GetComponent<MeshRenderer>().enabled = false;
            }

            // Close the junction of the two different ceiling heights directly above the transom.
            var fascia = FitShape(door, "欄間上の塞ぎ板", new Vector3(0, 2.77f, -.027f),
                new Vector3(4.195f, .46f, .172f), metal);
            BakeWall(fascia);

            // The loop's local -Z faces the vestibule. The sign sits flush on the near face of the header.
            loop.Find("案内金属枠").localPosition = new Vector3(0, 2.31f, -.160f);
            loop.Find("案内面").localPosition = new Vector3(0, 2.31f, -.185f);
            var label = loop.Find("案内文_出口").GetComponent<TextMeshPro>();
            label.rectTransform.anchoredPosition3D = new Vector3(0, 2.31f, -.195f);
            label.fontSize = 1.24f;

            foreach (int side in new[] { -1, 1 })
            {
                var leaf = door.Find(side < 0 ? "開き戸_左" : "開き戸_右");
                foreach (Transform fitting in leaf)
                {
                    if (fitting.name != "押し棒" && fitting.name != "ブラケット") continue;
                    var p = fitting.localPosition;
                    // Door coordinates are for the closed position. The passage is on its -Z side.
                    p.z = fitting.name == "押し棒" ? -.072f : -.041f;
                    fitting.localPosition = p;
                }
                float latch = -side * .83f;
                FitShape(leaf, "引き手", new Vector3(latch, 1.025f, .077f),
                    new Vector3(.029f, .139f, .029f), metal, PrimitiveType.Cylinder);
                foreach (int end in new[] { -1, 1 })
                {
                    var mount = FitShape(leaf, end < 0 ? "引き手受け_下" : "引き手受け_上",
                        new Vector3(latch, 1.025f + end * .123f, .042f),
                        new Vector3(.023f, .034f, .023f), metal, PrimitiveType.Cylinder);
                    mount.localRotation = Quaternion.Euler(90, 0, 0);
                }
            }

            InstallMoths(entrance);
            EditorSceneManager.MarkSceneDirty(entrance.gameObject.scene);
        }

        private static Transform FitShape(Transform parent, string name, Vector3 pos, Vector3 size,
            Material material, PrimitiveType primitive = PrimitiveType.Cube)
        {
            var part = parent.Find(name);
            if (!part) return Shape(parent, name, pos, size, material, primitive: primitive);
            part.localPosition = pos;
            part.localScale = size;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        private static void BakeWall(Transform wall)
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(wall.gameObject);
            GameObjectUtility.SetStaticEditorFlags(wall.gameObject, flags | StaticEditorFlags.ContributeGI);
            wall.GetComponent<MeshRenderer>().receiveGI = ReceiveGI.Lightmaps;
        }

        private static void InstallMoths(Transform entrance)
        {
            const string oldName = "零夜_蛍光管に集まる虫";
            var roots = new Transform[2];
            for (int lamp = 0; lamp < roots.Length; lamp++)
            {
                string name = oldName + "_照明枠" + lamp;
                var root = entrance.Find(name);
                if (!root && lamp == 1) root = entrance.Find(oldName);
                if (!root) root = Group(entrance, name, Vector3.zero);
                root.name = name;
                root.localPosition = entrance.Find("照明枠" + lamp).localPosition - Vector3.up * .055f;
                roots[lamp] = root;
            }
            var existing = roots.SelectMany(root => root.Cast<Transform>()).Where(t => t.name == "羽虫").ToArray();
            if (existing.Length > 4) throw new InvalidOperationException("Unexpected moth count on the two fittings.");
            var campaign = entrance.gameObject.scene.GetRootGameObjects()
                .SelectMany(go => go.GetComponentsInChildren<HomecomingCampaign>(true)).Single();
            var size = new Vector3(.026f, .009f, .015f);
            var body = Finish("Charcoal");
            for (int lamp = 0; lamp < roots.Length; lamp++)
            {
                var root = roots[lamp];
                var display = root.GetComponent<EntranceLampMoths>() ?? root.gameObject.AddComponent<EntranceLampMoths>();
                var so = new SerializedObject(display);
                so.FindProperty("campaign").objectReferenceValue = campaign;
                var list = so.FindProperty("moths");
                list.arraySize = 2;
                for (int i = 0; i < list.arraySize; i++)
                {
                    int index = lamp * 2 + i;
                    var pos = new Vector3(0, -.04f, .19f * (i - .5f));
                    var moth = index < existing.Length ? existing[index] :
                        Shape(root, "羽虫", pos, size, body, primitive: PrimitiveType.Sphere);
                    if (moth.parent != root) moth.SetParent(root, false);
                    moth.localPosition = pos;
                    moth.localScale = size;
                    GameObjectUtility.SetStaticEditorFlags(moth.gameObject, 0);
                    list.GetArrayElementAtIndex(i).objectReferenceValue = moth;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Fixed local lighting. The second existing fitting lights the counter and the outer doorway.
        public static void FinishStreetLighting(Transform entrance)
        {
            if (entrance.Find("外灯と歩道")) throw new InvalidOperationException("Street already fitted.");
            var shift = new Vector3(1.27f, 0, .42f);
            foreach (Transform t in entrance)
                if (t.name == "照明枠1" || t.name == "入口照明1" ||
                    t.name == "照明枠1_蛍光管" || t.name == "ソケット" && t.localPosition.z < -7.8f)
                    t.localPosition += shift;
            entrance.Find("入口照明1").GetComponent<Light>().intensity = 1.19f;
            var street = Group(entrance, "外灯と歩道", new Vector3(0, 0, -10.16f));
            var pavement = AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/VIS004Floor.mat");
            var steel = Finish("SatinSteel");
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++)
                {
                    // Outside the solid glazed returns. The walkable passage owns its own floor.
                    float x = side * (1.71f + i * 1.42f);
                    Shape(street, "舗装平板", new Vector3(x, -.091f, -2.15f),
                        new Vector3(1.416f, .14f, 4.3f), pavement);
                    Shape(street, "縁石", new Vector3(x, -.045f, -4.29f),
                        new Vector3(1.415f, .17f, .14f), steel);
                }
            var post = Group(street, "門灯", new Vector3(2.28f, 0, -2.2f));
            Shape(post, "根巻", new Vector3(0, .13f, 0), new Vector3(.22f, .13f, .22f), pavement,
                primitive: PrimitiveType.Cylinder);
            Shape(post, "鋼管", new Vector3(0, 1.48f, 0), new Vector3(.073f, 1.43f, .073f), steel,
                primitive: PrimitiveType.Cylinder);
            Shape(post, "笠", new Vector3(0, 2.91f, .15f), new Vector3(.23f, .065f, .52f), steel);
            var lens = new Material(Finish("FluorescentDiffuser")) { name = "門灯の乳白ガラス" };
            lens.SetColor("_BaseColor", new Color(1f, .81f, .49f));
            lens.EnableKeyword("_EMISSION");
            lens.SetColor("_EmissionColor", new Color(2.25f, 1.19f, .42f));
            AssetDatabase.CreateAsset(lens, "Assets/Material/VIS006StreetLamp.mat");
            Shape(post, "乳白ガラス", new Vector3(0, 2.864f, .19f), new Vector3(.18f, .037f, .38f), lens);
            var lamp = Group(post, "街路への配光", new Vector3(0, 2.78f, .17f)).gameObject.AddComponent<Light>();
            lamp.type = LightType.Spot;
            lamp.transform.localRotation = Quaternion.Euler(73, 0, 0);
            lamp.range = 7; lamp.spotAngle = 116; lamp.innerSpotAngle = 74;
            lamp.color = new Color(1f, .74f, .43f); lamp.intensity = 3.6f;
            lamp.shadows = LightShadows.None;
        }
    }
}
