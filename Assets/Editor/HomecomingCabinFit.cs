// VIS-003の初回移設用。再実行すると板が二重になり材質を上書きするため、再実行しないこと。
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    internal static class HomecomingCabinFit
    {
        private const string TextureRoot = "Assets/Texture/VIS003";
        internal static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HomecomingSceneBuilder.ScenePath || scene.isDirty || scene != SceneManager.GetSceneAt(0) ||
                SceneManager.sceneCount != 1 || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved Homecoming scene in Edit Mode.");
            var building = GameObject.Find("Building").transform;
            if (building.Find("CabinFittings") != null) throw new InvalidOperationException("Cabin already fitted.");
            foreach (var name in new[] { "Inspection", "Camera", "Emergency", "Notice", "Capacity" })
                ImportTexture(name, false, false);
            var wood = Finish("Wood");
            var steel = Finish("Panel");
            var door = Finish("Door");
            var floor = Finish("Floor");
            var reversed = new Material(door) {name = "VIS003DoorMirrored"};
            reversed.mainTextureScale = new Vector2(-1, 1);
            reversed.mainTextureOffset = Vector2.right;
            AssetDatabase.CreateAsset(reversed, "Assets/Material/VIS003DoorMirrored.mat");
            FitShell(building, wood, door, reversed, floor, steel);
            FitEquipment(building);
            CabinControlFascia.Apply(building, steel);
            var ceiling = CabinFittings.Apply(building);
            FitLight(building, ceiling);
            CabinSpatialFit.Apply(building, ceiling, wood);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Homecoming.");
        }

        private static Texture2D ImportTexture(string name, bool normal, bool metallic)
        {
            var path = TextureRoot + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !(normal || metallic);
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.ToNearest;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material Finish(string name)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "VIS003" + name };
            material.SetTexture("_BaseMap", ImportTexture(name + "Base", false, false));
            material.SetTexture("_BumpMap", ImportTexture(name + "Normal", true, false));
            material.SetTexture("_MetallicGlossMap", ImportTexture(name + "Metallic", false, true));
            bool brushed = name == "Door" || name == "Panel";
            material.SetFloat("_Smoothness", brushed ? .64f : 1);
            if (brushed) material.SetFloat("_BumpScale", .19f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            AssetDatabase.CreateAsset(material, "Assets/Material/" + material.name + ".mat");
            return material;
        }

        private static void FitShell(Transform b, Material wood, Material door, Material mirror, Material floor, Material steel)
        {
            // The exterior shell continues to the original hall walls on both overlapping floors.
            Resize(b, "CabFloor", new Vector3(0,-.1f,2.85f), new Vector3(2,.2f,1.9f));
            Resize(b, "CabCeiling", new Vector3(0,2.5f,2.95f), new Vector3(2,.2f,1.7f));
            Resize(b, "CabBack", new Vector3(0,1.2f,3.7f), new Vector3(2,2.4f,.2f));
            Face(b, "RearLaminate", new Vector3(0,1.2f,3.5997f), Vector3.zero, 1.6f,2.4f,wood);
            Face(b, "Vinyl", new Vector3(0,.0004f,2.85f), new Vector3(90,0,0),1.6f,1.5f,floor);
            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "Left" : "Right";
                Resize(b, "Cab" + suffix, new Vector3(side*.9f,1.2f,2.95f), new Vector3(.2f,2.4f,1.7f));
                Face(b, suffix+"Laminate",new Vector3(side*.7997f,1.2f,2.85f),new Vector3(0,side*90,0),1.5f,2.4f,wood);
                Resize(b, "Front" + suffix, new Vector3(side*1.075f,1.5f,2), new Vector3(1.25f,3,.2f));
                Face(b, suffix+"Return",new Vector3(side*.625f,1.2f,2.1004f),new Vector3(0,180,0),.35f,2.4f,steel);
                var leaf = Resize(b, "Door"+suffix,new Vector3(side*.225f,1.05f,2),new Vector3(.45f,2.1f,.12f));
                // Separate face UVs put the dark leading edge at the centre on both sides.
                var outside = Face(b, suffix+"LandingSkin",new Vector3(side*.225f,1.05f,1.9395f),Vector3.zero,.45f,2.1f,side<0?mirror:door);
                var inside = Face(b,suffix+"CabSkin",new Vector3(side*.225f,1.05f,2.0605f),new Vector3(0,180,0),.45f,2.1f,side<0?door:mirror);
                outside.SetParent(leaf,true);
                inside.SetParent(leaf,true);
                var jamb = b.Find("InteriorVisuals/Jamb"+side);
                jamb.localPosition = new Vector3(side*.481f,1.05f,1.918f);
                jamb.localScale = new Vector3(.062f,2.1f,.16f);
            }
            var header = GameObject.CreatePrimitive(PrimitiveType.Cube);
            header.name = "LandingHeader";
            header.transform.SetParent(b,false);
            header.transform.localPosition = new Vector3(0,2.55f,2);
            header.transform.localScale = new Vector3(.90f,.90f,.20f);
            header.GetComponent<Renderer>().sharedMaterial = b.Find("FrontRight").GetComponent<Renderer>().sharedMaterial;
            Face(b,"InnerHeader",new Vector3(0,2.25f,2.1004f),new Vector3(0,180,0),.90f,.30f,steel);
            var lintel = b.Find("InteriorVisuals/Lintel");
            lintel.localPosition = new Vector3(0,2.133f,1.918f);
            lintel.localScale = new Vector3(1.024f,.066f,.16f);
            foreach (Transform old in b.Find("InteriorVisuals"))
                if (old != lintel && !old.name.StartsWith("Jamb") && old.name != "CabinReflection")
                    old.gameObject.SetActive(false);
        }

        private static Transform Resize(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var t = parent.Find(name);
            var box = t.GetComponent<BoxCollider>();
            t.localPosition = position;
            t.localScale = new Vector3(size.x/box.size.x,size.y/box.size.y,size.z/box.size.z);
            return t;
        }

        private static Transform Face(Transform parent, string name, Vector3 position, Vector3 rotation,
            float width, float height, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.transform.SetLocalPositionAndRotation(position,Quaternion.Euler(rotation));
            go.transform.localScale = new Vector3(width,height,1);
            go.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        private static void FitEquipment(Transform building)
        {
            var detail = building.Find("RealismDetails");
            detail.Find("EntrancePanel").localPosition = new Vector3(.625f,0,2.116f);
            detail.Find("SideRightPanel").localPosition = new Vector3(.780f,0,2.85f);
            detail.Find("SideLeftPanel").localPosition = new Vector3(-.780f,0,2.85f);
            detail.Find("CabinInformation").SetLocalPositionAndRotation(new Vector3(-.782f,1.89f,2.60f),Quaternion.Euler(0,-90,0));
            detail.Find("DoorCaution").localPosition = new Vector3(-.625f,0,2.135f);
            foreach (var name in new[] {"Drive","Arrival","DoorDrive"})
                detail.Find(name).localPosition = new Vector3(0,2.28f,2.85f);
            var elevator = UnityEngine.Object.FindFirstObjectByType<ElevatorController>();
            var config = new SerializedObject(elevator);
            config.FindProperty("leftDoorOpenLocalOffset").vector3Value = Vector3.left*.46f;
            config.FindProperty("rightDoorOpenLocalOffset").vector3Value = Vector3.right*.46f;
            config.ApplyModifiedPropertiesWithoutUndo();
            var safety = elevator.transform.Find("DoorSafety").GetComponent<BoxCollider>();
            safety.transform.position = new Vector3(0,1.05f,2);
            safety.size = new Vector3(.90f,2.10f,.56f);
            var body = elevator.transform.Find("CabinBodyVolume").GetComponent<BoxCollider>();
            body.transform.position = new Vector3(0,1.2f,2.85f);
            body.size = new Vector3(1.6f,2.4f,1.5f);
            var tone = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<ApartmentRoomTone>());
            var zones = tone.FindProperty("zones");
            for (int i=0; i<zones.arraySize; i++)
            {
                var zone = zones.GetArrayElementAtIndex(i);
                if (zone.FindPropertyRelative("environment").objectReferenceValue != building) continue;
                zone.FindPropertyRelative("listeningArea").boundsValue = new Bounds(body.transform.position,body.size);
                ((AudioSource)zone.FindPropertyRelative("source").objectReferenceValue).transform.position = new Vector3(0,2.30f,2.85f);
            }
            tone.ApplyModifiedPropertiesWithoutUndo();
            foreach (string name in new[]{"hijack","provocation"})
            {
                var data = new SerializedObject(AssetDatabase.LoadAssetAtPath<BeatDefinition>("Assets/Data/"+name+".asset"));
                data.FindProperty("presentationLocalPosition").vector3Value = name=="hijack"
                    ? new Vector3(.65f,1.92f,3.46f) : new Vector3(-.42f,1.72f,3.46f);
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void FitLight(Transform building, Transform ceiling)
        {
            var main = building.Find("CeilingLight").GetComponent<Light>();
            main.transform.localPosition = new Vector3(0,2.28f,2.84f);
            main.intensity = 4.2f;
            main.range = 3.3f;
            var reflected = main.GetComponentsInChildren<Light>().Single(l=>l!=main);
            reflected.transform.position = new Vector3(0,1.14f,2.85f);
            reflected.intensity = .95f;
            reflected.range = 2.8f;
            var probe = building.Find("InteriorVisuals/CabinReflection").GetComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0,1.25f,2.85f);
            probe.size = new Vector3(1.85f,2.6f,1.85f);
            probe.center = new Vector3(0,-.05f,0);
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Baked;
            probe.importance = 100;
            probe.boxProjection = true;
            probe.blendDistance = .06f;
            // Bake a closed, normally lit cabin into the probe. Doors remain movable
            // and encounter lights keep their realtime output and independent blackout.
            foreach (var surface in building.GetComponentsInChildren<MeshRenderer>())
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(surface.gameObject);
                GameObjectUtility.SetStaticEditorFlags(surface.gameObject, flags | StaticEditorFlags.ReflectionProbeStatic);
            }
            var bounce = new SerializedObject(main.GetComponent<FixtureBounce>());
            bounce.FindProperty("reflection").objectReferenceValue = probe;
            var diffusers = bounce.FindProperty("diffusers");
            diffusers.arraySize = 2;
            diffusers.GetArrayElementAtIndex(0).objectReferenceValue = ceiling.Find("Opal01").GetComponent<Renderer>();
            diffusers.GetArrayElementAtIndex(1).objectReferenceValue = ceiling.Find("Opal02").GetComponent<Renderer>();
            bounce.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
