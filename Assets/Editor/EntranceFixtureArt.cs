// VIS-006 one-time scene authoring for the shared ground-floor fixtures.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GraduationProject.EditorTools
{
    // Scene authoring only. Wall fixtures use local -Z towards the room, and dimensions in metres.
    public static class EntranceFixtureArt
    {
        private const string MeshPath = "Assets/Models/VIS006FixtureMeshes.asset";
        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static void Install(Transform hall, Transform entrance)
        {
            var upstairs = hall.gameObject.scene.GetRootGameObjects().Single(g => g.name == "HomeCorridor");
            var firePoint = upstairs.transform.Find("Landing/LandingFittings/EastWall/FirePoint");
            var keypad = entrance.Find("オートロック操作盤");
            if (!firePoint || !keypad) throw new InvalidOperationException("Missing authored extinguisher or keypad.");
            var finish = new Finishes();
            var lobby = Group(hall, "VIS006_ホールの共用設備", Vector3.zero);
            var vestibule = Group(entrance, "VIS006_風除室の共用設備", Vector3.zero);
            var hydrant = Group(lobby, "消火栓箱", V(-3.38f, 0, -1.35f), -90);
            Hydrant(hydrant, finish);
            var extinguisher = Group(lobby, "消火器と位置標識", V(-3.38f, 0, -.54f), -90);
            CopyExtinguisher(extinguisher, firePoint);
            var sign = Group(lobby, "階段の非常口標識", V(3.38f, 2.12f, -1.60f), 90);
            ExitSign(sign, finish);
            var plate = Group(lobby, "一階の階数板", V(-1.23f, 1.68f, 1.876f));
            FloorPlate(plate, finish);
            var board = Group(lobby, "掲示板の金物と日焼け跡", V(-2.48f, 1.57f, 1.8115f));
            BoardTrim(board, finish);
            var reception = Group(vestibule, "管理人室の受付窓", V(3.378f, 1.51f, -7.18f), 90);
            Reception(reception, finish);
            var slip = Group(reception, "宅配の不在票", V(.364f, -.095f, -.054f));
            slip.localRotation = Quaternion.Euler(0, 0, -4);
            DeliverySlip(slip, finish);
            var rack = Group(vestibule, "傘立て", V(3.16f, 0, -8.55f), 90);
            UmbrellaRack(rack, finish);
            KeypadTrim(Group(keypad, "VIS006_後付けの金枠", Vector3.zero), finish);
            var catalog = AssetDatabase.LoadMainAssetAtPath(MeshPath);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        private sealed class Finishes
        {
            private readonly Dictionary<string, Material> hall = AssetDatabase
                .LoadAllAssetsAtPath("Assets/Material/VIS004HallFinishes.asset").OfType<Material>()
                .ToDictionary(m => m.name, StringComparer.Ordinal);
            public Material this[string key] => hall[key];
            public readonly Material Steel = Required<Material>("Assets/ApartmentVisuals/SatinSteel.mat");
            public readonly Material Dark = Required<Material>("Assets/ApartmentVisuals/Charcoal.mat");
            public readonly Material Paper = Required<Material>("Assets/ApartmentVisuals/NoticePaper.mat");
            public readonly Material Lens = Required<Material>("Assets/ApartmentVisuals/WarningRed.mat");
            public readonly Material Atlas = Required<Material>("Assets/Material/VIS004Fittings.mat");
            public readonly TMP_FontAsset Font = Required<TMP_FontAsset>("Assets/Font/NotoSansJP-Regular SDF.asset");
        }

        private static T Required<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing fixture asset: " + path);

        private static void Hydrant(Transform mount, Finishes m)
        {
            var g = new Model();
            var red = m["FireEnamel"];
            g.Box(m.Dark, V(0, 1.02f, -.054f), V(.756f, 1.144f, .112f));
            g.Box(red, V(0, 1.02f, -.096f), V(.780f, 1.17f, .064f));
            g.Box(m.Dark, V(0, 1.005f, -.131f), V(.724f, 1.070f, .008f));
            g.Box(red, V(0, .884f, -.137f), V(.713f, .825f, .014f));
            g.Box(red, V(0, 1.421f, -.137f), V(.713f, .233f, .014f));
            // Separate stamped alarm plate, bell grille, concentric push-button guard and pilot lens.
            g.Box(m.Steel, V(-.105f, 1.423f, -.146f), V(.430f, .184f, .006f));
            g.Box(red, V(-.105f, 1.423f, -.150f), V(.421f, .177f, .006f));
            for (int row = -2; row <= 2; row++)
                for (int col = -3; col <= 3; col++)
                    if (row * row + col * col < 13)
                        g.Disc(m.Dark, -.209f + col * .014f, 1.42f + row * .014f, -.1545f, .0065f);
            g.Disc(m.Steel, .016f, 1.423f, -.158f, .087f);
            g.Disc(m.Paper, .016f, 1.423f, -.163f, .069f);
            g.Disc(m.Lens, .016f, 1.423f, -.168f, .049f);
            g.Disc(m.Dark, .245f, 1.423f, -.150f, .107f);
            g.Disc(m.Steel, .245f, 1.423f, -.156f, .097f);
            g.Shape(m.Lens, "Sphere", V(.245f, 1.423f, -.168f), V(.082f, .082f, .055f));
            // Recessed handle cup, folding pull and three barrel hinges.
            g.Box(m.Steel, V(.272f, .926f, -.146f), V(.068f, .104f, .007f));
            g.Box(m.Dark, V(.272f, .926f, -.151f), V(.056f, .088f, .005f));
            foreach (float y in new[] {.900f, .952f})
                g.Rod(m.Steel, V(.272f, y, -.151f), V(.272f, y, -.169f), .012f);
            g.Rod(m.Steel, V(.272f, .899f, -.169f), V(.272f, .953f, -.169f), .012f);
            foreach (float y in new[] {.57f, .88f, 1.195f})
                g.Rod(red, V(-.358f, y-.036f, -.146f), V(-.358f, y+.036f, -.146f), .016f);
            foreach (float x in new[] {-.361f,.361f})
                foreach (float y in new[] {.453f,1.59f}) g.Disc(m.Steel, x, y, -.130f, .009f);
            g.Finish(mount, "VIS006FixtureMeshes", bake: true);
            Label(mount, "扉の焼付け文字", "消火栓", V(0, 1.040f, -.1455f), .387f, .086f, m.Font,
                new Color(.87f, .83f, .72f));
            Collision(mount, "箱体の衝突", V(0, 1.02f, -.073f), V(.780f, 1.17f, .151f));
        }

        private static void CopyExtinguisher(Transform mount, Transform source)
        {
            var g = new Model();
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                g.Add(renderer.sharedMaterial, filter.sharedMesh,
                    source.worldToLocalMatrix * filter.transform.localToWorldMatrix);
            }
            g.Finish(mount, "Extinguisher");
            Collision(mount, "受け台の衝突", V(0, .245f, -.118f), V(.20f, .47f, .195f));
        }

        private static void ExitSign(Transform mount, Finishes m)
        {
            var g = new Model();
            g.Box(m["DoorEnamel"], V(0, 0, -.035f), V(.47f, .141f, .073f));
            g.Box(m.Dark, V(0, 0, -.074f), V(.450f, .121f, .009f));
            g.Face(m["ExitSign"], V(0, 0, -.080f), .438f, .107f);
            g.Finish(mount, "ExitSign");
        }

        private static void FloorPlate(Transform mount, Finishes m)
        {
            var g = new Model();
            g.Box(m.Steel, Vector3.zero, V(.272f, .218f, .018f));
            g.Box(m.Dark, V(0, 0, -.010f), V(.260f, .206f, .005f));
            foreach (float x in new[] {-.115f,.115f}) g.Disc(m.Steel, x, 0, -.014f, .007f);
            g.Finish(mount, "FloorPlate");
            Label(mount, "階表示", "1F", V(0, 0, -.015f), .205f, .127f, m.Font, new Color(.88f,.85f,.75f));
        }

        private static void BoardTrim(Transform mount, Finishes m)
        {
            var g = new Model();
            // Existing dynamic papers sit 9.5 mm in front of this face. Their bindings and raycasts stay intact.
            g.Face(m["BoardFace"], Vector3.zero, .759f, .640f);
            foreach (float side in new[] {-1f,1f})
            {
                g.Box(m.Steel, V(side*.389f, 0, -.003f), V(.016f,.679f,.021f));
                g.Box(m.Steel, V(0,side*.331f,-.003f), V(.768f,.015f,.021f));
                g.Disc(m.Steel, side*.350f, .275f, -.002f, .008f);
                g.Disc(m.Dark, side*.298f, -.283f, -.0009f, .003f);
            }
            g.Box(m["DoorEnamel"], V(0,-.339f,-.016f), V(.776f,.010f,.047f));
            g.Finish(mount, "BoardTrim");
        }

        private static void Reception(Transform mount, Finishes m)
        {
            var g = new Model();
            var enamel = m["DoorEnamel"];
            g.Box(m.Dark, V(0, 0, -.014f), V(1.388f,.856f,.032f));
            // Two sliding lights in separate tracks, closed with a crescent latch.
            foreach (int side in new[] {-1,1})
            {
                float x = side*.320f, z = side < 0 ? -.029f : -.042f;
                g.Box(m.Steel, V(x, 0, z), V(.652f,.776f,.023f));
                g.Box(m.Dark, V(x, .002f, z-.014f), V(.613f,.730f,.007f));
                g.AtlasFace(m.Atlas, V(x,.002f,z-.019f), .602f,.718f,10);
                g.Box(enamel, V(side*.672f, 0, -.056f), V(.040f,.831f,.079f));
                g.Box(enamel, V(0,side*.402f,-.054f), V(1.315f,.045f,.078f));
            }
            g.Box(m.Steel, V(.006f,0,-.064f), V(.029f,.740f,.030f));
            g.Box(m.Dark, V(.014f,-.105f,-.085f), V(.032f,.060f,.020f));
            g.Rod(m.Steel, V(.015f,-.103f,-.098f), V(-.022f,-.078f,-.098f), .011f);
            g.Box(m.Steel, V(0,-.432f,-.089f), V(1.431f,.036f,.185f));
            g.Box(enamel, V(0,-.447f,-.178f), V(1.432f,.031f,.015f));
            g.Box(m.Steel, V(0,.538f,-.023f), V(.366f,.097f,.034f));
            g.Box(m.Paper, V(0,.538f,-.042f), V(.350f,.084f,.005f));
            g.Finish(mount, "Reception", bake: true);
            Label(mount, "窓口の室名札", "管理人室", V(0,.538f,-.046f), .278f,.050f,m.Font,
                new Color(.18f,.17f,.14f));
            Collision(mount, "受付カウンターの衝突", V(0,-.435f,-.091f), V(1.431f,.05f,.185f));
            Collision(mount, "窓枠の衝突", V(0,0,-.047f), V(1.388f,.854f,.10f));
        }

        private static void DeliverySlip(Transform mount, Finishes m)
        {
            var g = new Model();
            // Carbonless delivery form taped to the glass. Lift the loose lower edge towards the viewer.
            g.Box(m.Paper, V(0,0,-.010f), V(.115f,.164f,.0015f));
            g.Box(m["DoorEnamel"], V(-.021f,.081f,-.012f), V(.051f,.014f,.0015f), -8);
            g.Box(m["FireEnamel"], V(0,.030f,-.0114f), V(.100f,.002f,.0005f));
            foreach (float y in new[]{.017f,-.003f,-.023f,-.043f,-.062f})
                g.Box(m["DoorEnamel"], V(0,y,-.0115f), V(.098f,.0011f,.0005f));
            g.Box(m["DoorEnamel"], V(-.022f,-.0225f,-.0115f), V(.0011f,.080f,.0005f));
            g.Shape(m.Paper,"Cube",V(0,-.088f,-.0124f),V(.115f,.014f,.0015f),Quaternion.Euler(16,0,0));
            g.Finish(mount, "DeliverySlip");
            Label(mount,"伝票見出し","ご不在連絡票",V(0,.048f,-.012f),.100f,.017f,m.Font,new Color(.42f,.13f,.10f));
        }

        private static void UmbrellaRack(Transform mount, Finishes m)
        {
            var g = new Model();
            g.Box(m.Dark, V(0,.058f,0), V(.556f,.023f,.268f));
            foreach (float z in new[]{-.141f,.141f})
            {
                g.Box(m.Steel,V(0,.077f,z),V(.580f,.046f,.012f));
                g.Rod(m.Steel,V(-.283f,.490f,z),V(.283f,.490f,z),.018f);
                foreach (float x in new[]{-.283f,.283f})
                {
                    g.Rod(m.Steel,V(x,.021f,z),V(x,.494f,z),.020f);
                    g.Rod(m.Dark,V(x,0,z),V(x,.025f,z),.025f);
                }
            }
            foreach (float x in new[]{-.283f,.283f})
                g.Box(m.Steel,V(x,.077f,0),V(.012f,.046f,.273f));
            foreach (float x in new[]{-.283f,-.095f,.095f,.283f})
                g.Rod(m.Steel,V(x,.490f,-.142f),V(x,.490f,.142f),.012f);
            g.Rod(m.Steel,V(-.283f,.490f,0),V(.283f,.490f,0),.012f);
            // VIS-004's folded fabric, webbing and hooked grip. The source origin is the apartment bay.
            Mesh umbrella = Required<Mesh>("Assets/Models/SYS004/Umbrella.asset");
            Vector3 tip = V(.83f,.017f,-.176f);
            foreach (var placement in new[]{(-.208f,-.117f,12f,1.02f),(-.042f,.065f,45f,.91f),(.146f,-.023f,125f,1.06f)})
            {
                var pose = Matrix4x4.TRS(V(placement.Item1,.071f,placement.Item2),
                    Quaternion.Euler(0,placement.Item3,0),Vector3.one*placement.Item4);
                g.Add(m.Atlas,umbrella,pose*Matrix4x4.Translate(-tip));
            }
            g.Finish(mount,"UmbrellaRack", bake: true);
            Collision(mount,"傘立ての衝突", V(0,.249f,0),V(.590f,.498f,.299f));
        }

        private static void KeypadTrim(Transform mount, Finishes m)
        {
            // Dimensions here are keypad-local. Its original group is half scale.
            var g = new Model();
            foreach (float side in new[] {-1f,1f})
            {
                g.Box(m.Steel,V(side*.207f,0,-.014f),V(.020f,.892f,.054f));
                g.Box(m.Steel,V(0,side*.441f,-.014f),V(.402f,.016f,.054f));
                foreach (float y in new[]{-.399f,.402f})
                    g.Disc(m.Steel,side*.185f,y,-.0345f,.013f);
            }
            g.Box(m.Dark,V(0,-.449f,-.007f),V(.358f,.009f,.033f));
            g.Finish(mount,"KeypadRim");
        }

        private static Transform Group(Transform parent, string name, Vector3 at, float yaw = 0)
        {
            var item = parent.Find(name);
            if (!item) { item = new GameObject(name).transform; item.SetParent(parent,false); }
            item.SetLocalPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            item.localScale = Vector3.one;
            return item;
        }

        private static T GetOrAdd<T>(Transform owner) where T : Component =>
            owner.TryGetComponent(out T found) ? found : owner.gameObject.AddComponent<T>();

        private static void Collision(Transform parent,string name, Vector3 center,Vector3 size)
        {
            var collider = GetOrAdd<BoxCollider>(Group(parent,name,center));
            collider.size = size;
        }

        private static void Label(Transform parent,string name,string value,Vector3 at,float width,float height,
            TMP_FontAsset font,Color ink)
        {
            var label = parent.Find(name)?.GetComponent<TextMeshPro>();
            if (!label)
            {
                label = new GameObject(name,typeof(TextMeshPro)).GetComponent<TextMeshPro>();
                label.transform.SetParent(parent,false);
            }
            label.transform.localPosition = at;
            label.font = font;
            label.color = ink;
            label.text = value;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(width,height);
            label.fontSize = 1f;
            label.ForceMeshUpdate(true);
            var bounds = label.textBounds;
            float scale = Mathf.Min(width / Mathf.Max(.001f,bounds.size.x), height / Mathf.Max(.001f,bounds.size.y));
            label.fontSize = scale;
            label.ForceMeshUpdate(true);
            // Centre the ink, including characters whose baseline differs from the Latin numerals.
            var offset = label.textBounds.center;
            label.transform.localPosition = at - new Vector3(offset.x,offset.y,0);
        }

        private sealed class Model
        {
            private readonly Dictionary<Material,List<CombineInstance>> parts = new Dictionary<Material,List<CombineInstance>>();
            private readonly List<Mesh> temporary = new List<Mesh>();

            public void Add(Material material,Mesh mesh,Matrix4x4 matrix)
            {
                if (!parts.TryGetValue(material,out var group)) parts.Add(material,group = new List<CombineInstance>());
                group.Add(new CombineInstance {mesh = mesh, transform = matrix});
            }

            public void Shape(Material material,string mesh,Vector3 center,Vector3 size,Quaternion? angle = null) =>
                Add(material,Resources.GetBuiltinResource<Mesh>(mesh+".fbx"),
                    Matrix4x4.TRS(center,angle ?? Quaternion.identity,size));
            public void Box(Material material,Vector3 center,Vector3 size,float tilt = 0) =>
                Shape(material,"Cube",center,size,Quaternion.Euler(0,0,tilt));
            public void Face(Material material,Vector3 center,float width,float height) =>
                Shape(material,"Quad",center,V(width,height,1));
            public void Rod(Material material,Vector3 a,Vector3 b,float diameter) =>
                Shape(material,"Cylinder",(a+b)*.5f,V(diameter,(b-a).magnitude*.5f,diameter),
                    Quaternion.FromToRotation(Vector3.up,b-a));
            public void Disc(Material material,float x,float y,float z,float diameter) =>
                Rod(material,V(x,y,z+.001f),V(x,y,z-.001f),diameter);

            public void AtlasFace(Material material,Vector3 center,float w,float h,int tile)
            {
                // Match the 4 × 4 VIS-004 fittings atlas layout and its two-texel gutter.
                var face = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Quad.fbx"));
                face.uv = face.uv.Select(uv => new Vector2((tile%4 + .012f + uv.x*.976f)*.25f,
                    (3-tile/4 + .012f + uv.y*.976f)*.25f)).ToArray();
                temporary.Add(face);
                Add(material,face,Matrix4x4.TRS(center,Quaternion.identity,V(w,h,1)));
            }

            public void Finish(Transform mount,string name,bool bake = false)
            {
                var groups = parts.OrderBy(pair => pair.Key.name,StringComparer.Ordinal).ToArray();
                var combined = new CombineInstance[groups.Length];
                try
                {
                    for (int i=0; i<groups.Length; i++)
                    {
                        var part = new Mesh();
                        temporary.Add(part);
                        part.CombineMeshes(groups[i].Value.ToArray(),true,true);
                        combined[i] = new CombineInstance {mesh = part};
                    }
                    var mesh = new Mesh {name = name};
                    mesh.CombineMeshes(combined,false,false);
                    mesh.RecalculateBounds();
                    if (bake) Unwrapping.GenerateSecondaryUVSet(mesh);
                    var main = AssetDatabase.LoadMainAssetAtPath(MeshPath);
                    var existing = main ? AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>()
                        .FirstOrDefault(m => m.name == name) : null;
                    if (existing)
                    {
                        EditorUtility.CopySerialized(mesh,existing);
                        Object.DestroyImmediate(mesh);
                        mesh = existing;
                        EditorUtility.SetDirty(mesh);
                    }
                    else if (!main) AssetDatabase.CreateAsset(mesh,MeshPath);
                    else AssetDatabase.AddObjectToAsset(mesh,MeshPath);
                    GetOrAdd<MeshFilter>(mount).sharedMesh = mesh;
                    var renderer = GetOrAdd<MeshRenderer>(mount);
                    renderer.sharedMaterials = groups.Select(p => p.Key).ToArray();
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    if (bake)
                    {
                        GameObjectUtility.SetStaticEditorFlags(mount.gameObject,
                            GameObjectUtility.GetStaticEditorFlags(mount.gameObject) | StaticEditorFlags.ContributeGI);
                        renderer.scaleInLightmap = .35f;
                    }
                }
                finally { foreach (var part in temporary) Object.DestroyImmediate(part); }
            }
        }
    }
}
