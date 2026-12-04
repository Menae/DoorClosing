// VIS-005 の一度きりのシーン仕上げ。Homecoming の8階に適用し、保存は呼び出し側で行う。
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class ShaftLandingFinish
    {
        public static void Apply()
        {
            var floor = ActiveFloor();
            var hall = floor.Find("Landing");
            if (hall.Find("LiftSurround"))
                throw new InvalidOperationException("The VIS-005 landing finish is already present.");
            var plate = floor.Find("InteriorVisuals/FloorPlate").GetComponent<MeshRenderer>();
            var label = floor.Find("Floor8Notice").GetComponent<TextMeshPro>();
            var art = floor.Find("ExteriorWalkway/ExteriorCorridorArt");
            var umbrella = art.Find("802/Fittings").GetComponent<MeshRenderer>();
            var tricycle = art.Find("803/Fittings").GetComponent<MeshRenderer>();
            var pot = art.Find("804/Fittings").GetComponent<MeshRenderer>();
            var extinguisher = hall.Find("LandingFittings/EastWall/FirePoint/DryPowderExtinguisher");
            var cylinder = extinguisher.Find("Cylinder").GetComponent<MeshRenderer>();
            var cradle = extinguisher.Find("Cradle").GetComponent<MeshRenderer>();
            var materials = new Finishes();

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Finish the eighth-floor landing");
            try
            {
                var surround = NewGroup(hall, "LiftSurround");
                Undo.RegisterCreatedObjectUndo(surround.gameObject, "Add landing surround");
                BuildSurround(surround, materials);
                BuildSign(plate, label, materials);
                plate.gameObject.SetActive(false);
                label.gameObject.SetActive(false);
                FitPropColliders(umbrella, tricycle, pot, cylinder, cradle);
                EditorSceneManager.MarkSceneDirty(floor.gameObject.scene);
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        public static void RepairSurfaces()
        {
            var floor = ActiveFloor();
            var wall = floor.Find("Landing/LiftSurround");
            foreach (int side in new[] { -1, 1 })
            {
                var tile = wall.Find((side < 0 ? "LeftPier" : "RightPier") + "/GlazedCeramic").GetComponent<ProBuilderMesh>();
                Undo.RecordObject(tile, "Correct landing tile spacing");
                SetTileUV(tile, side);
                EditorUtility.SetDirty(tile);
            }
            EditorSceneManager.MarkSceneDirty(floor.gameObject.scene);
        }

        private static Transform ActiveFloor()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HomecomingSceneBuilder.ScenePath || SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Open Homecoming alone in Edit Mode.");
            return scene.GetRootGameObjects().Single(root => root.name == "HomeCorridor").transform;
        }

        private sealed class Finishes
        {
            internal readonly Material Plaster = Load("Assets/ApartmentVisuals/WarmPlaster.mat");
            internal readonly Material Steel = Load("Assets/ApartmentVisuals/SatinSteel.mat");
            internal readonly Material Graphite = Load("Assets/ApartmentVisuals/Charcoal.mat");
            internal readonly Material Ivory = Load("Assets/ApartmentVisuals/IvoryLaminate.mat");
            internal readonly Material Tiles = Load("Assets/Material/VIS004HallFinishes.asset");
            internal readonly Material Satin = Load("Assets/Material/VIS003PanelKeySteel.mat");
            internal readonly Material Enamel = AssetDatabase.LoadAllAssetsAtPath("Assets/Material/VIS004HallFinishes.asset")
                .OfType<Material>().Single(m => m.name == "DoorEnamel");

            private static Material Load(string path) => AssetDatabase.LoadAssetAtPath<Material>(path)
                ?? throw new InvalidOperationException("Missing landing finish " + path);
        }

        private static void BuildSurround(Transform root, Finishes m)
        {
            // The original wall starts at z=1.90 and belongs to both floors. All new faces
            // follow HomeCorridor activation. The shared moving leaves occupy |x| <= .45.
            for (int side = -1; side <= 1; side += 2)
            {
                var pier = NewGroup(root, side < 0 ? "LeftPier" : "RightPier");
                pier.localPosition = new Vector3(side * 1.0275f, 0, 1.893f);
                Box(pier, "Plaster", new Vector3(0, 1.225f, .004f), new Vector3(1.155f, 2.45f, .008f), m.Plaster);
                TileFace(pier, side, m.Tiles);
                Box(pier, "CovedBase", new Vector3(0, .030f, -.006f), new Vector3(1.155f, .060f, .012f), m.Graphite);
                Box(pier, "EdgeCap", new Vector3(0, .853f, -.0045f), new Vector3(1.155f, .006f, .009f), m.Enamel);
                Box(root, "Jamb" + side, new Vector3(side * .491f, 1.05f, 1.864f), new Vector3(.081f, 2.10f, .058f), m.Steel);
                Box(root, "Fold" + side, new Vector3(side * .525f, 1.05f, 1.835f), new Vector3(.011f, 2.1f, .005f), m.Satin);
            }
            Box(root, "HeadPlaster", new Vector3(0, 2.275f, 1.897f), new Vector3(.90f, .35f, .008f), m.Plaster);
            Box(root, "Header", new Vector3(0, 2.139f, 1.864f), new Vector3(1.063f, .078f, .058f), m.Steel);
            Box(root, "HeaderFold", new Vector3(0, 2.171f, 1.835f), new Vector3(1.063f, .011f, .005f), m.Satin);

            // The shared call button, legend and input collider remain in front of this face.
            var station = NewGroup(root, "HallCallStation");
            station.localPosition = new Vector3(.72f, 1.15f, 1.833f);
            Box(station, "FlushBox", new Vector3(0, 0, .032f), new Vector3(.161f, .353f, .062f), m.Enamel);
            Box(station, "Gasket", new Vector3(0, 0, .0018f), new Vector3(.169f, .361f, .0025f), m.Graphite);
            Box(station, "Faceplate", Vector3.zero, new Vector3(.164f, .356f, .0023f), m.Satin);
            Screw(station, "Top", new Vector3(0, .162f, -.0012f), m);
            Screw(station, "Bottom", new Vector3(0, -.162f, -.0012f), m);
        }

        private static void TileFace(Transform pier, int side, Material tiles)
        {
            // The VIS-004 atlas covers 3.50 m horizontally and eight 100 mm courses vertically.
            const float half = .5775f;
            var vertices = new[] {
                new Vector3(-half, .05f, -.003f), new Vector3(-half, .85f, -.003f),
                new Vector3(half, .05f, -.003f), new Vector3(half, .85f, -.003f)
            };
            var mesh = ProBuilderMesh.Create(vertices, new[] { new Face(new[] { 0, 1, 2, 2, 1, 3 }) });
            mesh.name = "GlazedCeramic";
            mesh.transform.SetParent(pier, false);
            mesh.GetComponent<MeshRenderer>().sharedMaterial = tiles;
            SetTileUV(mesh, side);
            GameObjectUtility.SetStaticEditorFlags(mesh.gameObject, StaticEditorFlags.ContributeGI);
        }

        private static void SetTileUV(ProBuilderMesh mesh, int side)
        {
            // Create() initializes UV0 with auto projection. Set the final face to manual
            // after that first refresh, so ProBuilder preserves the atlas crop on reload.
            float u = side < 0 ? 0 : .6f;
            float end = u + 1.155f / 3.50f;
            mesh.textures = new[] { new Vector2(u, 0), new Vector2(u, 1), new Vector2(end, 0), new Vector2(end, 1) };
            mesh.faces[0].manualUV = true;
            mesh.Refresh(RefreshMask.UV | RefreshMask.Tangents);
        }

        private static void BuildSign(MeshRenderer plate, TextMeshPro label, Finishes m)
        {
            Undo.RecordObjects(new UnityEngine.Object[] { plate.transform, plate, label, label.rectTransform }, "Finish floor sign");
            // Retain the two named targets, their positions, the editable text and the font.
            var size = new Vector3(.026f, .204f, .376f);
            plate.transform.localScale = size;
            plate.sharedMaterial = m.Steel;
            var mount = NewGroup(plate.transform, "SignFittings");
            Undo.RegisterCreatedObjectUndo(mount.gameObject, "Fit floor sign hardware");
            mount.localScale = new Vector3(1 / size.x, 1 / size.y, 1 / size.z);
            var face = NewGroup(mount, "EnamelFace");
            face.localRotation = Quaternion.Euler(0, -90, 0);
            Box(face, "IvoryPanel", new Vector3(0, 0, -.0145f), new Vector3(.365f, .193f, .0043f), m.Ivory);
            for (int side = -1; side <= 1; side += 2)
                Screw(face, "Mount" + side, new Vector3(side * .165f, 0, -.0167f), m);
            label.fontSize = 1.12f;
            label.rectTransform.sizeDelta = new Vector2(.295f, .155f);
            label.color = new Color32(45, 49, 46, 255);
        }

        private static void Screw(Transform parent, string name, Vector3 point, Finishes m)
        {
            Shape(parent, name + "Head", "Cylinder", point + Vector3.back * .0008f,
                new Vector3(.0095f, .0008f, .0095f), Quaternion.Euler(90, 0, 0), m.Steel);
            Shape(parent, name + "Slot", "Cube", point + Vector3.back * .00165f,
                new Vector3(.0057f, .0011f, .0002f), Quaternion.Euler(0, 0, 27), m.Graphite);
        }

        private static void FitPropColliders(MeshRenderer umbrella, MeshRenderer tricycle, MeshRenderer pot,
            MeshRenderer cylinder, MeshRenderer cradle)
        {
            // Each imported Fittings renderer has multiple objects in the same bay-local mesh.
            // Only the solid parts of the props receive collision, in those same coordinates.
            Capsule(umbrella, new Vector3(.851f, .188f, -.148f), .026f, .35f);
            Capsule(umbrella, new Vector3(.897f, .509f, -.087f), .042f, .34f);
            Capsule(umbrella, new Vector3(.948f, .727f, -.046f), .030f, .158f);

            CollisionBox(tricycle, new Vector3(.976f, .092f, -.222f), new Vector3(.180f, .178f, .242f));
            CollisionBox(tricycle, new Vector3(.626f, .139f, -.222f), new Vector3(.262f, .270f, .056f));
            CollisionBox(tricycle, new Vector3(.809f, .215f, -.222f), new Vector3(.243f, .180f, .130f));
            CollisionBox(tricycle, new Vector3(.691f, .353f, -.222f), new Vector3(.078f, .178f, .076f));
            CollisionBox(tricycle, new Vector3(.716f, .431f, -.222f), new Vector3(.051f, .035f, .210f));

            Capsule(pot, new Vector3(.830f, .103f, -.142f), .101f, .201f);
            // The primitive cylinder is .151 m wide and .28 m tall. Its local Y scale is .14.
            Capsule(cylinder, Vector3.zero, cylinder.GetComponent<MeshFilter>().sharedMesh.bounds.extents.x, 2.52f);
            CollisionBox(cradle, Vector3.zero, Vector3.one);
        }

        private static void CollisionBox(MeshRenderer renderer, Vector3 center, Vector3 size)
        {
            var collider = Undo.AddComponent<BoxCollider>(renderer.gameObject);
            collider.center = center;
            collider.size = size;
        }

        private static void Capsule(MeshRenderer renderer, Vector3 center, float radius, float height)
        {
            var collider = Undo.AddComponent<CapsuleCollider>(renderer.gameObject);
            collider.center = center;
            collider.radius = radius;
            collider.height = height;
        }

        private static Transform NewGroup(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material) =>
            Shape(parent, name, "Cube", position, size, Quaternion.identity, material);

        private static void Shape(Transform parent, string name, string primitive, Vector3 position,
            Vector3 size, Quaternion rotation, Material material)
        {
            var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(parent, false);
            child.transform.SetLocalPositionAndRotation(position, rotation);
            child.transform.localScale = size;
            child.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(primitive + ".fbx");
            child.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (material.name == "WarmPlaster")
                GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.ContributeGI);
        }
    }
}
