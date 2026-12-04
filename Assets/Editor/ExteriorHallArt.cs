// One-time VIS-004 scene authoring. All dimensions are in metres.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GraduationProject.EditorTools
{
    internal static class ExteriorHallArt
    {
        internal static void Build(Transform hall)
        {
            var m = new Finishes();
            var art = Group(hall, "LandingFittings", Vector3.zero);
            var west = Group(art, "WestWall", new Vector3(-1.6f, 0, .25f), -90);
            var east = Group(art, "EastWall", new Vector3(1.6f, 0, .25f), 90);
            TileDado(west, 3.50f, m.Tiles, m);
            TileDado(east, 3.50f, m.Tiles, m);
            for (int side = -1; side <= 1; side += 2)
            {
                var pier = Group(art, side < 0 ? "WestReturn" : "EastReturn",
                    new Vector3(side * 1.1625f, 0, -1.5f), 180);
                TileDado(pier, .875f, m["TileReturn"], m);
            }
            StairDoor(Group(west, "StairDoor", new Vector3(.21f, 0, -.012f)), m);
            BulletinBoard(Group(east, "BulletinBoard", new Vector3(-.42f, 1.48f, -.007f)), m);
            FirePoint(Group(east, "FirePoint", new Vector3(.98f, 0, -.012f)), m);
        }

        private sealed class Finishes
        {
            private readonly Dictionary<string, Material> detail = AssetDatabase
                .LoadAllAssetsAtPath("Assets/Material/VIS004HallFinishes.asset").OfType<Material>()
                .ToDictionary(material => material.name, StringComparer.Ordinal);
            internal Material this[string name] => detail[name];
            internal readonly Material Tiles = Load("Assets/Material/VIS004HallFinishes.asset");
            internal readonly Material Steel = Load("Assets/ApartmentVisuals/SatinSteel.mat");
            internal readonly Material Rubber = Load("Assets/ApartmentVisuals/Charcoal.mat");
            internal readonly Material Pin = Load("Assets/Material/IntercomYellow.mat");
            internal readonly Material Notice = Load("Assets/Material/VIS003Notice.mat");

            private static Material Load(string path)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) throw new InvalidOperationException("Missing landing material: " + path);
                return material;
            }
        }

        // Local -Z points from the supporting wall towards the player.
        private static void TileDado(Transform wall, float width, Material tile, Finishes m)
        {
            Face(wall, "GlazedCeramic", new Vector3(0, .45f, -.003f), width, .8f, tile, true);
            Box(wall, "CovedBase", new Vector3(0, .03f, -.006f),
                new Vector3(width, .06f, .012f), m.Rubber);
            Box(wall, "EdgeCap", new Vector3(0, .853f, -.0045f),
                new Vector3(width, .006f, .009f), m["DoorEnamel"]);
        }

        private static void StairDoor(Transform door, Finishes m)
        {
            var paint = m["DoorEnamel"];
            Box(door, "RebatedStop", new Vector3(0, 1.025f, -.01f),
                new Vector3(.94f, 2.05f, .035f), m.Rubber);
            Box(door, "SteelLeaf", new Vector3(0, 1.016f, -.035f),
                new Vector3(.872f, 2.002f, .034f), paint);
            Face(door, "WeatheredPaint", new Vector3(0, 1.016f, -.0528f), .872f, 2.002f, m["DoorFace"], true);
            for (int side = -1; side <= 1; side += 2)
                Box(door, "FoldedJamb" + side, new Vector3(side * .458f, 1.025f, -.031f),
                    new Vector3(.035f, 2.05f, .062f), paint);
            Box(door, "Head", new Vector3(0, 2.044f, -.031f), new Vector3(.951f, .040f, .062f), paint);
            Box(door, "Threshold", new Vector3(0, .008f, -.035f),
                new Vector3(.89f, .016f, .075f), m.Steel);
            foreach (float height in new[] { .225f, 1.025f, 1.805f })
                Rod(door, "Hinge" + Mathf.RoundToInt(height * 1000),
                    new Vector3(-.439f, height - .035f, -.065f),
                    new Vector3(-.439f, height + .035f, -.065f), .013f, m.Steel);

            var lockPlate = new Vector3(.355f, .965f, -.057f);
            Box(door, "LockBackplate", lockPlate, new Vector3(.042f, .135f, .008f), m.Steel);
            Rod(door, "LeverBoss", lockPlate + new Vector3(0, .03f, -.002f),
                lockPlate + new Vector3(0, .03f, -.052f), .021f, m.Steel);
            Rod(door, "Lever", lockPlate + new Vector3(0, .03f, -.052f),
                lockPlate + new Vector3(-.105f, .024f, -.052f), .017f, m.Steel);
            Rod(door, "LeverReturn", lockPlate + new Vector3(-.105f, .024f, -.052f),
                lockPlate + new Vector3(-.105f, .024f, -.036f), .017f, m.Steel);
            Box(door, "KeySlot", lockPlate + new Vector3(0, -.037f, -.0046f),
                new Vector3(.004f, .012f, .001f), m.Rubber);
            Box(door, "CloserBody", new Vector3(-.210f, 1.923f, -.080f),
                new Vector3(.193f, .052f, .047f), paint);
            Rod(door, "CloserArm", new Vector3(-.260f, 1.957f, -.087f),
                new Vector3(-.102f, 1.985f, -.150f), .012f, m.Steel);
            Rod(door, "CloserLink", new Vector3(-.102f, 1.985f, -.150f),
                new Vector3(.006f, 2.035f, -.064f), .010f, m.Steel);
            Box(door, "ExitSignCasing", new Vector3(0, 2.207f, -.027f),
                new Vector3(.374f, .108f, .058f), paint);
            Face(door, "ExitSign", new Vector3(0, 2.207f, -.0568f), .362f, .089f, m["ExitSign"]);
        }

        private static void BulletinBoard(Transform board, Finishes m)
        {
            const float width = .858f, height = .574f;
            Box(board, "Case", new Vector3(0, 0, -.017f),
                new Vector3(width, height, .034f), m["DoorEnamel"]);
            Face(board, "Pinboard", new Vector3(0, 0, -.035f), width - .024f, height - .024f, m["BoardFace"], true);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(board, "FrameUpright" + side, new Vector3(side * (width / 2 - .006f), 0, -.033f),
                    new Vector3(.012f, height, .020f), m.Steel);
                Box(board, "FrameRail" + side, new Vector3(0, side * (height / 2 - .006f), -.033f),
                    new Vector3(width - .024f, .012f, .020f), m.Steel);
            }
            var sheet = Group(board, "ManagementSheet", new Vector3(-.134f, -.023f, -.037f));
            sheet.localRotation = Quaternion.AngleAxis(-1.15f, Vector3.forward);
            Face(sheet, "CleaningNotice", Vector3.zero, .210f, .297f, m.Notice);
            for (int side = -1; side <= 1; side += 2)
            {
                var p = new Vector3(side * .094f, .138f, -.002f);
                Rod(sheet, "Thumbtack" + side, p, p + Vector3.back * .004f, .009f, m.Steel);
            }
        }

        private static void FirePoint(Transform mount, Finishes m)
        {
            var red = m["FireEnamel"];
            Box(mount, "LocatorPlate", new Vector3(0, 1.19f, -.008f),
                new Vector3(.270f, .079f, .01f), m["DoorEnamel"]);
            Face(mount, "Locator", new Vector3(0, 1.19f, -.014f), .263f, .071f, m["FireSign"]);
            var tank = Group(mount, "DryPowderExtinguisher", new Vector3(0, 0, -.118f));
            float cylinderWidth = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx").bounds.size.x;
            float sphereWidth = Resources.GetBuiltinResource<Mesh>("Sphere.fbx").bounds.size.x;
            void Tube(string name, Vector3 bottom, Vector3 top, float diameter, Material finish) =>
                Rod(tank, name, bottom, top, diameter / cylinderWidth, finish);
            Box(tank, "Cradle", new Vector3(0, .02f, 0), new Vector3(.205f, .040f, .195f), red);
            Tube("Boot", new Vector3(0, .033f, 0), new Vector3(0, .066f, 0), .145f, m.Rubber);
            Tube("Cylinder", new Vector3(0, .055f, 0), new Vector3(0, .335f, 0), .151f, red);
            Shape(tank, "DrawnShoulder", "Sphere", new Vector3(0, .329f, 0),
                new Vector3(.150f, .097f, .150f) / sphereWidth, Quaternion.identity, red);
            Tube("Neck", new Vector3(0, .360f, 0), new Vector3(0, .389f, 0), .056f, red);
            Tube("Valve", new Vector3(0, .382f, 0), new Vector3(0, .414f, 0), .041f, m.Steel);
            // The paper label is narrow enough to follow the front of the painted shell.
            Face(tank, "EquipmentLabel", new Vector3(0, .242f, -.0762f), .073f, .070f, m["TankLabel"]);
            Tube("GaugeBezel", new Vector3(-.014f, .398f, -.010f),
                new Vector3(-.014f, .398f, -.047f), .034f, m.Steel);
            Face(tank, "GaugeDial", new Vector3(-.014f, .398f, -.0479f), .024f, .024f, m["PressureDial"]);
            var lever = Group(tank, "PressedHandles", new Vector3(0, .426f, 0));
            Shape(lever, "Grip", "Cube", new Vector3(.039f, -.002f, 0),
                new Vector3(.118f, .012f, .025f), Quaternion.Euler(0, 0, -8), m.Steel);
            Shape(lever, "Trigger", "Cube", new Vector3(.035f, .017f, 0),
                new Vector3(.108f, .009f, .023f), Quaternion.Euler(0, 0, 9), red);
            Tube("SafetyPin", new Vector3(0, .428f, -.021f), new Vector3(0, .428f, .021f), .006f, m.Pin);
            Shape(tank, "PinTab", "Sphere", new Vector3(0, .429f, -.025f),
                new Vector3(.021f, .016f, .007f) / sphereWidth, Quaternion.identity, m.Pin);
            var hose = new[] { new Vector3(-.016f,.402f,0), new Vector3(-.051f,.409f,.001f),
                new Vector3(-.076f,.402f,0), new Vector3(-.091f,.380f,0),
                new Vector3(-.096f,.329f,.001f), new Vector3(-.092f,.252f,.006f),
                new Vector3(-.084f,.207f,.009f) };
            for (int i = 1; i < hose.Length; i++)
                Tube("Hose" + i, hose[i - 1], hose[i], .012f, m.Rubber);
            Tube("Nozzle", hose[hose.Length - 1], new Vector3(-.081f, .149f, .010f), .019f, m.Rubber);
        }

        private static Transform Group(Transform parent, string name, Vector3 at, float yaw = 0)
        {
            var item = ApartmentVisualPass.Group(parent, name);
            item.SetLocalPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            item.localScale = Vector3.one;
            return item;
        }

        private static void Face(Transform parent, string name, Vector3 at, float width, float height,
            Material material, bool bake = false)
        {
            Shape(parent, name, "Quad", at, new Vector3(width, height, 1), Quaternion.identity, material, bake);
        }

        private static void Box(Transform parent, string name, Vector3 at, Vector3 size, Material material)
        {
            Shape(parent, name, "Cube", at, size, Quaternion.identity, material);
        }

        private static void Rod(Transform parent, string name, Vector3 a, Vector3 b, float diameter, Material material)
        {
            Vector3 axis = b - a;
            Shape(parent, name, "Cylinder", (a + b) * .5f, new Vector3(diameter, axis.magnitude * .5f, diameter),
                Quaternion.FromToRotation(Vector3.up, axis), material);
        }

        private static void Shape(Transform parent, string name, string mesh, Vector3 at, Vector3 size,
            Quaternion rotation, Material material, bool bake = false)
        {
            // Shared meshes only. The hall structure owns collision and the route for input raycasts.
            var item = ApartmentVisualPass.Group(parent, name);
            item.SetLocalPositionAndRotation(at, rotation);
            item.localScale = size;
            var filter = item.GetComponent<MeshFilter>();
            if (!filter) filter = item.gameObject.AddComponent<MeshFilter>();
            filter.sharedMesh = Resources.GetBuiltinResource<Mesh>(mesh + ".fbx");
            var renderer = item.GetComponent<MeshRenderer>();
            if (!renderer) renderer = item.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = mesh == "Quad" ? ShadowCastingMode.Off : ShadowCastingMode.On;
            if (bake)
                GameObjectUtility.SetStaticEditorFlags(item.gameObject,
                    GameObjectUtility.GetStaticEditorFlags(item.gameObject) | StaticEditorFlags.ContributeGI);
        }
    }
}
