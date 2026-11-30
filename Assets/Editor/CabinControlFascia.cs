using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace GraduationProject.EditorTools
{
    public static class CabinControlFascia
    {
        private const string SceneAssets = "Assets/Scenes/Homecoming";
        private const string ShapePrefix = SceneAssets + "/VIS003Panel";
        private const string MaterialPrefix = "Assets/Material/VIS003Panel";
        private const string CapacityImage = "Assets/Texture/VIS003Capacity.png";

        public static void Apply(Transform building, Material panelSteel)
        {
            var frame = building.Find("RealismDetails");
            var main = frame.Find("EntrancePanel");
            var capacity = AssetDatabase.LoadAssetAtPath<Texture2D>(CapacityImage);
            if (capacity == null) throw new InvalidOperationException("Missing capacity plate artwork: " + CapacityImage);
            if (!AssetDatabase.IsValidFolder(SceneAssets)) AssetDatabase.CreateFolder("Assets/Scenes", "Homecoming");
            var font = SegmentFont();
            var dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/Charcoal.mat");
            var red = AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/WarningRed.mat");
            var capSteel = Surface("KeySteel", new Color(.72f, .73f, .71f), .52f, .42f);
            var glass = Surface("IndicatorLens", new Color(.063f, .042f, .039f), .12f, .63f);
            var placard = Surface("Capacity", Color.white, .12f, .30f);
            placard.SetTexture("_BaseMap", capacity);
            EditorUtility.SetDirty(placard);

            var cap = Shape("PushCap", () => TurnedPart(new[] {
                new Vector2(.45f,.50f), new Vector2(.50f,.18f), new Vector2(.50f,-.14f),
                new Vector2(.475f,-.40f), new Vector2(.425f,-.50f), new Vector2(.32f,-.46f)
            }, true));
            var rim = Shape("Sleeve", () => TurnedPart(new[] {
                new Vector2(.47f,.50f), new Vector2(.50f,.24f), new Vector2(.47f,-.29f),
                new Vector2(.435f,-.50f), new Vector2(.405f,-.50f), new Vector2(.39f,.40f)
            }, false));
            var open = Shape("OpenSymbol", () => DoorSymbol(true));
            var close = Shape("CloseSymbol", () => DoorSymbol(false));

            foreach (var panel in new[] { main, frame.Find("SideLeftPanel"), frame.Find("SideRightPanel") })
            {
                var plate = panel.Find("SteelFace");
                var size = plate.localScale;
                plate.GetComponent<MeshFilter>().sharedMesh = Shape(panel == main ? "MainPlate" : "SidePlate",
                    () => PlateMesh(size.x, size.y));
                plate.GetComponent<Renderer>().sharedMaterial = panelSteel;
                var window = panel.Find("IndicatorGlass");
                window.GetComponent<Renderer>().sharedMaterial = glass;
                var display = panel.Find("Display").GetComponent<TMP_Text>();
                display.font = font;
                display.fontSharedMaterial = font.material;
                display.color = new Color(1f, .62f, .045f);
                display.alignment = TextAlignmentOptions.CenterGeoAligned;
                display.enableAutoSizing = true;
                display.fontSizeMin = .10f;
                display.fontSizeMax = panel == main ? 1.12f : .80f;
                display.textWrappingMode = TextWrappingModes.NoWrap;
                display.ForceMeshUpdate(true);

                foreach (var button in panel.GetComponentsInChildren<Interactable>(true))
                {
                    if (button.ActionType == PlayerAction.PressCall) continue;
                    var bezel = panel.Find(button.name + "Rim");
                    if (bezel == null) continue;
                    var key = button.transform.localPosition;
                    var outer = Mathf.Min(bezel.localScale.x, bezel.localScale.y);
                    var diameter = outer * .817f;
                    bezel.localScale = new Vector3(outer, outer, .013f);
                    bezel.GetComponent<MeshFilter>().sharedMesh = rim;
                    bezel.GetComponent<Renderer>().sharedMaterial = panelSteel;
                    // Leave the original ProBuilder mesh, BoxCollider, transform, lamp and click target together.
                    button.GetComponent<Renderer>().enabled = false;
                    bool emergency = button.ActionType == PlayerAction.PressEmergencyStop;
                    var press = Part(panel, button.name + "PressFace", cap, key,
                        new Vector3(diameter, diameter, .018f), emergency ? red : capSteel);
                    using (var settings = new SerializedObject(button))
                    {
                        var targets = settings.FindProperty("targetRenderers");
                        targets.arraySize = 1;
                        targets.GetArrayElementAtIndex(0).objectReferenceValue = press;
                        settings.FindProperty("hoverColor").colorValue = emergency
                            ? new Color(.82f, .26f, .18f) : new Color(.83f, .86f, .80f);
                        settings.ApplyModifiedPropertiesWithoutUndo();
                    }
                    var legend = panel.Find(button.name + "Legend").GetComponent<TMP_Text>();
                    if (button.ActionType == PlayerAction.PressOpen || button.ActionType == PlayerAction.PressClose)
                    {
                        legend.gameObject.SetActive(false);
                        Part(panel, button.name + "DoorMark", button.ActionType == PlayerAction.PressOpen ? open : close,
                            key + Vector3.back * .0104f, new Vector3(diameter * .63f, diameter * .46f, 1f), dark);
                    }
                    else
                    {
                        legend.color = emergency ? new Color(.98f, .96f, .88f) : new Color(.045f, .052f, .052f);
                        legend.fontStyle = FontStyles.Bold;
                        legend.rectTransform.sizeDelta = new Vector2(diameter * .90f, diameter * .87f);
                        legend.enableAutoSizing = true;
                        legend.fontSizeMin = .10f;
                        legend.fontSizeMax = emergency ? .245f : .48f;
                    }
                }
            }

            var oldCapacity = main.Find("Capacity");
            var plateCenter = oldCapacity.localPosition;
            oldCapacity.gameObject.SetActive(false);
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Part(main, "CapacityArtwork", quad, plateCenter - Vector3.forward * .001f,
                new Vector3(.246f, .082f, 1f), placard);

            // Each speaker aperture has a circular dark throat and sloped lip. The existing grille spacing is retained.
            var hole = Shape("GrilleHole", () => TurnedPart(new[] {
                new Vector2(.50f,.45f), new Vector2(.50f,-.20f), new Vector2(.39f,-.50f)
            }, true));
            foreach (Transform part in main)
                if (part.name.StartsWith("Speaker", StringComparison.Ordinal))
                {
                    part.GetComponent<MeshFilter>().sharedMesh = hole;
                    part.localScale = new Vector3(.007f, .007f, .002f);
                }
            main.Find("ServiceHatch").GetComponent<Renderer>().sharedMaterial = panelSteel;
            var lockSlot = main.Find("Keyhole");
            var lockCenter = lockSlot.localPosition;
            Part(main, "ServiceLockBarrel", cap, lockCenter + Vector3.forward * .0018f,
                new Vector3(.027f, .027f, .004f), capSteel);
            lockSlot.localScale = new Vector3(.0038f, .012f, .003f);
            lockSlot.localRotation = Quaternion.Euler(0, 0, -12);
        }

        private static MeshRenderer Part(Transform parent, string name, Mesh mesh, Vector3 position,
            Vector3 scale, Material material)
        {
            var t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                t.SetParent(parent, false);
            }
            t.SetLocalPositionAndRotation(position, Quaternion.identity);
            t.localScale = scale;
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = t.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private static Material Surface(string name, Color color, float metal, float smooth)
        {
            var path = MaterialPrefix + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metal);
            material.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh Shape(string name, Func<Mesh> make)
        {
            var path = ShapePrefix + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = make();
            mesh.name = "Cabin " + name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh TurnedPart(Vector2[] profile, bool front)
        {
            const int steps = 40;
            var points = new List<Vector3>();
            foreach (var band in profile)
                for (int i = 0; i < steps; ++i)
                {
                    float a = i * Mathf.PI * 2 / steps;
                    points.Add(new Vector3(Mathf.Cos(a) * band.x, Mathf.Sin(a) * band.x, band.y));
                }
            return Loft(points, steps, front);
        }

        private static Mesh PlateMesh(float width, float height)
        {
            // Keep the 5 mm corner radius and 1.5 mm rolled edge independent of the plate's aspect ratio.
            var points = new List<Vector3>();
            for (int layer = 0; layer < 3; layer++)
            {
                float inset = layer == 2 ? .0015f : 0;
                float z = layer == 0 ? .5f : layer == 1 ? -.43f : -.5f;
                for (int corner = 0; corner < 4; corner++)
                {
                    float x = (corner == 0 || corner == 3 ? 1 : -1) * (width * .5f - .005f);
                    float y = (corner < 2 ? 1 : -1) * (height * .5f - .005f);
                    for (int i = 0; i <= 4; i++)
                    {
                        float a = (corner + i / 4f) * Mathf.PI * .5f;
                        points.Add(new Vector3((x + Mathf.Cos(a) * (.005f - inset)) / width,
                            (y + Mathf.Sin(a) * (.005f - inset)) / height, z));
                    }
                }
            }
            return Loft(points, 20, true);
        }

        private static Mesh Loft(List<Vector3> points, int count, bool closeFront)
        {
            var triangles = new List<int>();
            int last = points.Count - count;
            for (int start = 0; start < last; start += count)
                for (int i = 0; i < count; i++)
                {
                    int a = start + i, b = start + (i + 1) % count;
                    triangles.AddRange(new[] { a, a + count, b, b, a + count, b + count });
                }
            if (closeFront)
            {
                // Separate vertices provide a flat face normal across the brushed sheet and printed button face.
                int face = points.Count;
                points.AddRange(points.GetRange(last, count));
                for (int i = 1; i < count - 1; i++)
                    triangles.AddRange(new[] { face, face + i + 1, face + i });
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            var uv = new List<Vector2>(points.Count);
            foreach (var p in points) uv.Add(new Vector2(.5f + p.x, .5f + p.y));
            mesh.SetUVs(0, uv);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Mesh DoorSymbol(bool opening)
        {
            var points = new List<Vector3>();
            var triangles = new List<int>();
            for (int side = -1; side <= 1; side += 2)
            {
                int n = points.Count;
                float inside = side * .06f, outside = side * .38f;
                float baseX = opening ? inside : outside;
                float tipX = opening ? outside : inside;
                points.Add(new Vector3(baseX, -.43f));
                points.Add(new Vector3(baseX, .43f));
                points.Add(new Vector3(tipX, 0));
                if (tipX > baseX) triangles.AddRange(new[] { n, n + 1, n + 2 });
                else triangles.AddRange(new[] { n, n + 2, n + 1 });
                points.Add(new Vector3(side * .47f - .027f, -.46f));
                points.Add(new Vector3(side * .47f - .027f, .46f));
                points.Add(new Vector3(side * .47f + .027f, .46f));
                points.Add(new Vector3(side * .47f + .027f, -.46f));
                triangles.AddRange(new[] { n + 3, n + 4, n + 5, n + 3, n + 5, n + 6 });
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        // A native, static TMP font keeps FloorIndicator's actual text, formatting and flicker on all three panels.
        // Build the original numeric outlines as a distance field. Other characters use the established Japanese font.
        private static TMP_FontAsset SegmentFont()
        {
            string path = ShapePrefix + "Digits.asset";
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font != null) return font;
            var metricsSource = AssetDatabase.LoadAssetAtPath<Font>("Assets/Font/NotoSansJP-Regular.ttf");
            const int size = 256, pad = 4, width = 44, height = 76;
            font = TMP_FontAsset.CreateFontAsset(metricsSource, 90, pad, GlyphRenderMode.SDFAA, size, size,
                AtlasPopulationMode.Static, false);
            font.name = "Cabin seven segment";
            var metrics = font.faceInfo;
            metrics.familyName = "Cabin seven segment";
            metrics.styleName = "Regular";
            metrics.ascentLine = 76;
            metrics.descentLine = 0;
            metrics.capLine = 76;
            metrics.lineHeight = 86;
            font.faceInfo = metrics;
            font.fallbackFontAssetTable = new List<TMP_FontAsset> {
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/NotoSansJP-Regular SDF.asset")
            };
            byte[] masks = { 0x3f, 0x06, 0x5b, 0x4f, 0x66, 0x6d, 0x7d, 0x07, 0x7f, 0x6f, 0x40 };
            Vector2[] centers = {
                new Vector2(22,70), new Vector2(38,54), new Vector2(38,22), new Vector2(22,6),
                new Vector2(6,22), new Vector2(6,54), new Vector2(22,38)
            };
            var pixels = new byte[size * size];
            for (int digit = 0; digit < masks.Length; digit++)
            {
                int x0 = digit % 4 * (width + 2 * pad) + pad;
                int y0 = digit / 4 * (height + 2 * pad) + pad;
                for (int y = -pad; y < height + pad; y++)
                    for (int x = -pad; x < width + pad; x++)
                    {
                        float distance = 100f;
                        for (int s = 0; s < centers.Length; s++)
                        {
                            if ((masks[digit] & (1 << s)) == 0) continue;
                            float dx = Mathf.Abs(x + .5f - centers[s].x);
                            float dy = Mathf.Abs(y + .5f - centers[s].y);
                            float across = s == 0 || s == 3 || s == 6 ? dy : dx;
                            distance = Mathf.Min(distance, Mathf.Max(across - 3.5f, (dx + dy - 14.6f) * .7071f));
                        }
                        pixels[(y0 + y) * size + x0 + x] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(.5f - distance / (2 * pad)));
                    }
                uint code = digit == 10 ? '-' : (uint)('0' + digit);
                var glyph = new Glyph((uint)digit + 1, new GlyphMetrics(width, height, 0, height, 52),
                    new GlyphRect(x0, y0, width, height), 1, 0);
                font.glyphTable.Add(glyph);
                font.characterTable.Add(new TMP_Character(code, font, glyph));
            }
            var atlas = font.atlasTextures[0];
            atlas.name = "Cabin seven segment atlas";
            atlas.Reinitialize(size, size);
            atlas.LoadRawTextureData(pixels);
            atlas.Apply();
            font.material.name = "Cabin seven segment display";
            font.ReadFontAssetDefinition();
            AssetDatabase.CreateAsset(font, path);
            AssetDatabase.AddObjectToAsset(atlas, font);
            AssetDatabase.AddObjectToAsset(font.material, font);
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssetIfDirty(font);
            return font;
        }
    }
}
