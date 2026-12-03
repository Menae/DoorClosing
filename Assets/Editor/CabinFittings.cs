using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GraduationProject.EditorTools
{
    // Authoring coordinates are metres in Building space. Only the ceiling subtree moves during the spatial encounter.
    internal static class CabinFittings
    {
        private const string MaterialFolder = "Assets/Material/";
        private const string SurfaceFolder = "Assets/ApartmentVisuals/";
        private const float CeilingHeight = 2.4f;

        internal static Transform Apply(Transform building)
        {
            var materials = new FinishMaterials();
            var root = Group(building, "CabinFittings", Vector3.zero);
            var back = Group(root, "RearWall", new Vector3(0, 0, 3.6f));
            var left = Group(root, "LeftWall", new Vector3(-.8f, 0, 2.85f), -90);
            var right = Group(root, "RightWall", new Vector3(.8f, 0, 2.85f), 90);
            Wall(back, 1.6f, materials);
            Wall(left, 1.5f, materials);
            Wall(right, 1.5f, materials);
            MountNotices(back, right, materials);
            Sill(Group(root, "DoorSill", new Vector3(0, 0, 2f)), materials);

            var ceiling = Group(root, "Ceiling", new Vector3(0, CeilingHeight, 2.85f));
            Overhead(ceiling, materials);
            return ceiling;
        }

        private sealed class FinishMaterials
        {
            internal readonly Material Steel = Asset<Material>(SurfaceFolder + "SatinSteel.mat");
            internal readonly Material Gasket = Asset<Material>(SurfaceFolder + "Charcoal.mat");
            internal readonly Material Glazing = Asset<Material>(SurfaceFolder + "EntranceGlass.mat");
            internal readonly Material CeilingPaint = Asset<Material>(MaterialFolder + "CommonCeilingPaint.mat");
            internal readonly Material Opal = Asset<Material>(MaterialFolder + "CabinLightPanel.mat");
            internal readonly Material Inspection = Printed("Inspection");
            internal readonly Material CameraSticker = Printed("Camera");
            internal readonly Material Emergency = Printed("Emergency");
            internal readonly Material Notice = Printed("Notice");

            private static Material Printed(string name)
            {
                string id = "VIS003" + name;
                var texture = Asset<Texture2D>("Assets/Texture/" + id + ".png");
                string path = MaterialFolder + id + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = id };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", name == "Notice" ? new Color(.80f, .80f, .80f) : Color.white);
                material.SetFloat("_Metallic", 0);
                material.SetFloat("_Smoothness", name == "Notice" ? .17f : .32f);
                EditorUtility.SetDirty(material);
                return material;
            }
        }

        private static T Asset<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidOperationException("Missing cabin finish asset: " + path);
            return asset;
        }

        // In each wall's local system, negative Z points into the car and positive Y points up.
        private static void Wall(Transform wall, float width, FinishMaterials m)
        {
            Box(wall, "ToePlate", new Vector3(0, .054f, -.003f), new Vector3(width - .004f, .108f, .006f), m.Steel);
            Box(wall, "ToePlateFold", new Vector3(0, .109f, -.004f), new Vector3(width - .006f, .004f, .008f), m.Steel);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(wall, "LaminateJoint" + side, new Vector3(side * width / 6, 1.242f, -.0008f),
                    new Vector3(.004f, 2.26f, .0018f), m.Gasket);
            }
            var rail = Group(wall, "Handrail", new Vector3(0, .84f, 0));
            float halfSpan = (width - .29f) * .5f;
            const float wallOffset = .071f;
            Cylinder(rail, "Grip", new Vector3(0, 0, -wallOffset), Vector3.right, .034f, halfSpan * 2, m.Steel);
            for (int side = -1; side <= 1; side += 2)
            {
                var cap = new Vector3(side * halfSpan, 0, -wallOffset);
                Shape(rail, "EndCap" + side, "Sphere", cap, new Vector3(.011f, .0341f, .0341f),
                    Quaternion.identity, m.Steel, true);
                float x = side * (halfSpan - .086f);
                Cylinder(rail, "MountingRosette" + side, new Vector3(x, 0, -.004f), Vector3.back, .055f, .008f, m.Steel);
                Cylinder(rail, "Bracket" + side, new Vector3(x, 0, -.037f), Vector3.back, .022f, .062f, m.Steel);
            }
        }

        private static void MountNotices(Transform back, Transform right, FinishMaterials m)
        {
            // A4 sheet on four standoffs. Only the polished acrylic edges cross the printed sheet's plane.
            var holder = Group(back, "ManagementNotice", new Vector3(-.105f, 1.625f, 0));
            const float width = .249f;
            const float height = .335f;
            foreach (int x in new[] { -1, 1 })
            foreach (int y in new[] { -1, 1 })
            {
                var center = new Vector3(x * .114f, y * .157f, -.0035f);
                Cylinder(holder, "Spacer" + x + "_" + y, center, Vector3.back, .010f, .007f, m.Steel);
                center.z = -.0122f;
                Cylinder(holder, "SleeveCap" + x + "_" + y, center, Vector3.back, .011f, .003f, m.Steel);
            }
            Box(holder, "AcrylicBack", new Vector3(0, 0, -.0083f), new Vector3(width, height, .0026f), m.Glazing);
            Print(holder, "Notice", new Vector3(0, 0, -.0104f), .210f, .297f, m.Notice);
            for (int end = -1; end <= 1; end += 2)
            {
                Box(holder, "RetainingLip" + end, new Vector3(0, end * .151f, -.0117f),
                    new Vector3(.218f, .009f, .004f), m.Glazing);
            }
            Print(back, "InspectionCertificate", new Vector3(.455f, 1.617f, -.0018f), .21f, .14f, m.Inspection);
            Print(back, "CameraInUse", new Vector3(.455f, 1.784f, -.0018f), .24f, .08f, m.CameraSticker);
            Print(right, "EmergencyInstructions", new Vector3(.475f, 1.65f, -.0018f), .28f, .14f, m.Emergency);
        }

        private static void Sill(Transform sill, FinishMaterials m)
        {
            // Each extrusion has two real recessed slots. The split between the car and landing stays visible.
            for (int side = -1; side <= 1; side += 2)
            {
                var half = Group(sill, side < 0 ? "LandingTrack" : "CarTrack", new Vector3(0, 0, side * .055f));
                Box(half, "GrooveBed", new Vector3(0, .001f, 0), new Vector3(.925f, .002f, .098f), m.Gasket);
                for (int rib = -1; rib <= 1; rib++)
                {
                    Box(half, "ExtrudedLand" + rib, new Vector3(0, .0042f, rib * .0355f),
                        new Vector3(.924f, .0052f, rib == 0 ? .030f : .026f), m.Steel);
                }
            }
        }

        private static void Overhead(Transform ceiling, FinishMaterials m)
        {
            Box(ceiling, "PaintedDeck", new Vector3(0, -.003f, 0), new Vector3(1.596f, .006f, 1.496f), m.CeilingPaint);
            Box(ceiling, "Cassette", new Vector3(0, -.014f, -.045f), new Vector3(1.185f, .021f, 1.025f), m.Steel);
            Box(ceiling, "Recess", new Vector3(0, -.025f, -.045f), new Vector3(1.155f, .004f, .995f), m.Gasket);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(ceiling, side < 0 ? "Opal01" : "Opal02", new Vector3(side * .287f, -.028f, -.045f),
                    new Vector3(.553f, .014f, .974f), m.Opal);
            }
            Box(ceiling, "DiffuserRetainer", new Vector3(0, -.030f, -.045f),
                new Vector3(.013f, .009f, .988f), m.Steel);
            var vent = Group(ceiling, "ReturnAirGrille", new Vector3(0, -.007f, .587f));
            Box(vent, "Flange", new Vector3(0, -.004f, 0), new Vector3(.429f, .009f, .152f), m.Steel);
            Box(vent, "Throat", new Vector3(0, -.0095f, 0), new Vector3(.404f, .003f, .129f), m.Gasket);
            for (int i = 0; i < 7; i++)
            {
                Shape(vent, "Blade" + i, "Cube", new Vector3(0, -.014f, (i - 3) * .0172f),
                    new Vector3(.397f, .004f, .013f), Quaternion.Euler(-24, 0, 0), m.Steel, false);
            }
            DomeCamera(Group(ceiling, "SecurityCamera", new Vector3(.658f, -.005f, .61f)), m);
        }

        private static void DomeCamera(Transform camera, FinishMaterials m)
        {
            camera.localScale = Vector3.one * .45f;
            Cylinder(camera, "MountingBase", new Vector3(0, -.010f, 0), Vector3.up, .148f, .021f, m.CeilingPaint);
            Cylinder(camera, "LockRing", new Vector3(0, -.023f, 0), Vector3.up, .139f, .010f, m.Gasket);
            Vector3 center = new Vector3(0, -.024f, 0);
            Shape(camera, "BlackDome", "Sphere", center, new Vector3(.117f, .101f, .117f), Quaternion.identity, m.Gasket, true);
            Vector3 aim = new Vector3(-.31f, -.66f, -.69f).normalized;
            Cylinder(camera, "LensBarrel", center + aim * .0525f, aim, .028f, .008f, m.Steel);
            Cylinder(camera, "Iris", center + aim * .057f, aim, .024f, .003f, m.Gasket);
            Shape(camera, "TintedShell", "Sphere", center, new Vector3(.126f, .112f, .126f), Quaternion.identity, m.Glazing, false);
        }

        private static void Print(Transform parent, string name, Vector3 position, float width, float height, Material material)
        {
            Shape(parent, name, "Quad", position, new Vector3(width, height, 1), Quaternion.identity, material, false);
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            Shape(parent, name, "Cube", position, size, Quaternion.identity, material, false);
        }

        private static void Cylinder(Transform parent, string name, Vector3 center, Vector3 axis,
            float diameter, float length, Material material)
        {
            Shape(parent, name, "Cylinder", center, new Vector3(diameter, length * .5f, diameter),
                Quaternion.FromToRotation(Vector3.up, axis), material, true);
        }

        private static Transform Group(Transform parent, string name, Vector3 position, float yaw = 0)
        {
            var child = ApartmentVisualPass.Group(parent, name);
            child.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            child.localScale = Vector3.one;
            return child;
        }

        private static void Shape(Transform parent, string name, string meshName, Vector3 position,
            Vector3 size, Quaternion rotation, Material material, bool castsShadow)
        {
            // Use Unity's shared meshes directly. Decorative geometry never enters the physics or input raycasts.
            var child = ApartmentVisualPass.Group(parent, name);
            child.SetLocalPositionAndRotation(position, rotation);
            child.localScale = size;
            var filter = child.GetComponent<MeshFilter>();
            if (!filter) filter = child.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>(meshName + ".fbx");
            if (!filter.sharedMesh) throw new InvalidOperationException("Missing built-in mesh: " + meshName);
            var renderer = child.GetComponent<MeshRenderer>();
            if (!renderer) renderer = child.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castsShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
