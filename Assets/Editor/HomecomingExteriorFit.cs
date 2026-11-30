// VIS-004の初回移設用。保存済みのVIS-003のHomecomingに一度だけ適用する。
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Surface = GraduationProject.EditorTools.ExteriorCorridorArt.Surface;

namespace GraduationProject.EditorTools
{
    internal static class HomecomingExteriorFit
    {
        private const string SceneAssets = "Assets/Scenes/Homecoming/";
        private static readonly float[] DoorStations = { -2.65f, -5.4f, -8.2f, -10.68f };

        [MenuItem("Tools/Unity Agent/Fit Homecoming Exterior Corridor (VIS-004)")]
        internal static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HomecomingSceneBuilder.ScenePath || scene.isDirty || SceneManager.sceneCount != 1 ||
                EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Open only the saved Homecoming scene in Edit Mode.");
            var roots = scene.GetRootGameObjects();
            var floor = roots.Single(g => g.name == "HomeCorridor").transform;
            var visual = floor.Find("InteriorVisuals");
            if (floor.Find("Landing") || !visual.Find("Residence806"))
                throw new InvalidOperationException("Requires the original indoor corridor.");
            var copy = roots.Single(g => g.name == "テキスト編集").transform.Find("14_住戸番号").GetComponent<GameTextCollection>();
            var home = floor.Find("HomeDoor");
            var authoring = roots.SelectMany(g => g.GetComponentsInChildren<GameTextCollection>(true))
                .Single(c => c.entries.Any(e => e.target == home.GetComponentInChildren<TextMeshPro>(true)));
            var landing = new GameObject("Landing").transform;
            landing.SetParent(floor, false);
            var exterior = new GameObject("ExteriorWalkway").transform;
            exterior.SetParent(floor, false);
            var entrance = roots.Single(g => g.name == "EntranceHall");
            bool originalEntrance = entrance.activeSelf, originalFloor = floor.gameObject.activeSelf;
            try
            {
                entrance.SetActive(false);
                floor.gameObject.SetActive(true);
                FitRoomNumbers(copy, authoring, home, exterior);
                foreach (var child in visual.Cast<Transform>().ToArray())
                    if (!child.name.StartsWith("FixtureLight") && !child.name.StartsWith("Lamp") && child.name != "FloorPlate")
                        Object.DestroyImmediate(child.gameObject);
                foreach (var name in new[] { "Floor", "Ceiling", "LeftWall", "RightWall", "EndWall" })
                    Object.DestroyImmediate(floor.Find(name).gameObject);
                FitShell(landing, exterior);
                FitLighting(floor, visual);
                ExteriorHallArt.Build(landing);
                ExteriorCorridorArt.Build(exterior, home);
                ExteriorNightViewArt.Build(floor);
                FitLure();
            }
            finally
            {
                floor.gameObject.SetActive(originalFloor);
                entrance.SetActive(originalEntrance);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Homecoming.");
        }

        private static void FitRoomNumbers(GameTextCollection copy, GameTextCollection oldHomeCopy,
            Transform home, Transform exterior)
        {
            // Keep the actual 805 interaction object and the four editable number targets.
            var homeText = home.GetComponentInChildren<TextMeshPro>();
            oldHomeCopy.entries.RemoveAll(e => e.target == homeText);
            EditorUtility.SetDirty(oldHomeCopy);
            homeText.transform.SetParent(exterior, true);
            var collider = home.GetComponent<BoxCollider>();
            home.localScale = new Vector3(.88f / collider.size.x, 2.04f / collider.size.y, .08f / collider.size.z);
            home.localPosition = new Vector3(0, 1.02f, -11.85f);
            home.GetComponent<Renderer>().sharedMaterial = ExteriorCorridorArt.MaterialFor(Surface.Door);
            var labels = new GameObject("RoomNumbers").transform;
            labels.SetParent(exterior, false);
            var template = copy.entries.Single(e => e.key == "residence.801").target;
            var plateTemplate = template.transform.parent.Find("室番号プレート");
            for (int i = 0; i < 5; ++i)
            {
                bool end = i == 4;
                var number = 801 + i;
                var label = end ? homeText : copy.entries.Single(e => e.key == "residence." + number).target;
                var plate = Object.Instantiate(plateTemplate, labels, false);
                plate.name = "NumberPlate" + number;
                plate.localScale = new Vector3(.181f, .068f, .007f);
                var rotation = Quaternion.Euler(0, end ? 180 : 90, 0);
                var position = end ? new Vector3(0,1.83f,-11.804f) : new Vector3(.664f,1.83f,DoorStations[i]);
                plate.SetLocalPositionAndRotation(position, rotation);
                label.transform.SetParent(labels, false);
                label.transform.SetLocalPositionAndRotation(position + rotation * Vector3.back * .0045f, rotation);
                label.transform.localScale = Vector3.one;
                label.fontSize = template.fontSize;
                label.rectTransform.sizeDelta = template.rectTransform.sizeDelta;
                label.alignment = TextAlignmentOptions.Center;
                label.color = template.color;
                if (end)
                {
                    label.name = "室番号_805";
                    copy.Add("residence.805", "805の室番号", "805", label);
                }
            }
            copy.entries.RemoveAll(e => e.key == "residence.806");
            copy.Apply();
            EditorUtility.SetDirty(copy);
        }

        private static void FitShell(Transform hall, Transform corridor)
        {
            // ProBuilder boxes have metre-based UVs and an independently unwrapped lightmap channel.
            var floor = ExteriorCorridorArt.MaterialFor(Surface.Floor);
            var wall = ExteriorCorridorArt.MaterialFor(Surface.Wall);
            var concrete = ExteriorCorridorArt.MaterialFor(Surface.Parapet);
            var ceiling = ExteriorCorridorArt.MaterialFor(Surface.Ceiling);
            var plaster = AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/WarmPlaster.mat");
            Solid(hall, "Floor", new Vector3(0,-.10f,.25f), new Vector3(3.6f,.2f,3.5f), floor);
            Solid(hall, "Ceiling", new Vector3(0,2.55f,.25f), new Vector3(3.6f,.2f,3.5f), ceiling);
            for (int side=-1; side<=1; side+=2)
            {
                Solid(hall, "Side" + side, new Vector3(side*1.70f,1.225f,.25f),
                    new Vector3(.20f,2.45f,3.5f), plaster);
                Solid(hall, "Return" + side, new Vector3(side*1.2625f,1.225f,-1.56f),
                    new Vector3(1.075f,2.45f,.12f), plaster);
            }
            Solid(corridor, "Floor", new Vector3(0,-.10f,-6.80f), new Vector3(1.81f,.2f,10.60f), floor);
            Solid(corridor, "SlabAbove", new Vector3(0,2.50f,-6.80f), new Vector3(1.81f,.20f,10.60f), ceiling);
            Solid(corridor, "ApartmentWall", new Vector3(.815f,1.2f,-6.80f), new Vector3(.18f,2.4f,10.60f), wall);
            Solid(corridor, "Parapet", new Vector3(-.815f,.55f,-6.80f), new Vector3(.18f,1.1f,10.60f), concrete);
            Solid(corridor, "EndWall", new Vector3(0,1.2f,-12.0f), new Vector3(1.81f,2.4f,.20f), wall);
            var guard = new GameObject("FallGuard", typeof(BoxCollider)).GetComponent<BoxCollider>();
            guard.transform.SetParent(corridor, false);
            guard.center = new Vector3(-.815f,1.75f,-6.80f);
            guard.size = new Vector3(.18f,1.3f,10.60f);
        }

        private static void Solid(Transform parent, string name, Vector3 position, Vector3 size, Material finish)
        {
            if (!finish) throw new InvalidOperationException("No finish for " + name);
            var mesh = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            mesh.name = name;
            mesh.transform.SetParent(parent, false);
            mesh.transform.localPosition = position;
            mesh.GetComponent<MeshRenderer>().sharedMaterial = finish;
            var box = mesh.gameObject.AddComponent<BoxCollider>();
            box.size = size;
            GameObjectUtility.SetStaticEditorFlags(mesh.gameObject, StaticEditorFlags.ContributeGI |
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
        }

        private static void FitLighting(Transform floor, Transform visual)
        {
            for (int i = 0; i < 3; ++i)
            {
                float z = i == 0 ? .10f : i == 1 ? -5.50f : -10f;
                float height = i == 0 ? 2.45f : 2.40f;
                var housing = visual.Find("LampHousing" + i);
                var diffuser = visual.Find("LampDiffuser" + i);
                housing.localPosition = new Vector3(0,height-.035f,z);
                housing.localScale = new Vector3(.165f,.065f,1.26f);
                diffuser.localPosition = new Vector3(0,height-.084f,z);
                diffuser.localScale = new Vector3(.061f,.037f,1.17f);
                var lamp = visual.Find("FixtureLight" + i);
                lamp.localPosition = new Vector3(0,height-(i==0?.14f:.31f),z-(i==0?0:.37f));
            }
            FitAgingTube(visual);
            // The indicator faces arriving residents as they turn back towards the lift.
            // Historical VIS-004 position. The saved Homecoming scene now places
            // FloorPlate on the wall facing the corridor entrance (SYS-004).
            visual.Find("FloorPlate").SetPositionAndRotation(new Vector3(-.88f,1.72f,1.883f), Quaternion.Euler(0,90,0));
            var notice = floor.Find("Floor8Notice");
            notice.SetPositionAndRotation(new Vector3(-.88f,1.72f,1.866f),Quaternion.identity);
            var street = new GameObject("Streetlight spill", typeof(Light)).GetComponent<Light>();
            street.transform.SetParent(floor, false);
            street.transform.localPosition = new Vector3(-3.2f,1.54f,-7.4f);
            street.lightmapBakeType = LightmapBakeType.Baked;
            street.type = LightType.Point;
            street.color = new Color(1f,.46f,.21f);
            street.intensity = 2.4f;
            street.range = 7.5f;
            street.shadows = LightShadows.Soft;
        }

        private static void FitAgingTube(Transform visual)
        {
            var lamp = visual.Find("FixtureLight1");
            lamp.GetComponent<Light>().intensity = .67f;
            lamp.GetComponentInChildren<FixtureBounce>().transform.GetChild(0).GetComponent<Light>().intensity = .52f;
            // Sputtered material is visible on the glass just inside each electrode.
            var face = visual.Find("LampDiffuser1");
            var patina = AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/Charcoal.mat");
            foreach (int end in new[] {-1, 1})
            {
                var collar = new GameObject("DarkenedGlass" + end, typeof(MeshFilter), typeof(MeshRenderer));
                collar.transform.SetParent(visual, false);
                collar.transform.localPosition = face.localPosition + Vector3.forward * (end * .541f);
                collar.transform.localScale = new Vector3(.062f,.038f,.083f);
                collar.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                collar.GetComponent<MeshRenderer>().sharedMaterial = patina;
            }
        }

        private static void FitLure()
        {
            // Keep the solid false-floor obstacle at its original station. Its inner edge now sits
            // beside the apartments, leaving the original capsule enough room to run around it.
            var definition = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/Data/lure.asset"));
            definition.FindProperty("presentationLocalPosition").vector3Value = new Vector3(.63f,1.2f,-6);
            definition.FindProperty("presentationLocalScale").vector3Value = new Vector3(.65f,2.4f,.65f);
            definition.ApplyModifiedPropertiesWithoutUndo();
            const string path = "Assets/Prefab/Anomalies/Lure_WetCorridor.prefab";
            var wet = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var mesh = new Mesh { name = "WetExteriorWalkway" };
                mesh.vertices = new[] { new Vector3(-1.54f,0,1.15f),new Vector3(1.54f,0,1.15f),
                    new Vector3(-1.54f,0,-1.5f),new Vector3(1.54f,0,-1.5f),
                    new Vector3(-.715f,0,-1.5f),new Vector3(.715f,0,-1.5f),
                    new Vector3(-.715f,0,-11.74f),new Vector3(.715f,0,-11.74f) };
                mesh.triangles = new[] {0,1,2,2,1,3,4,5,6,6,5,7};
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, SceneAssets + "WetExteriorWalkway.asset");
                wet.GetComponentInChildren<MeshFilter>(true).sharedMesh = mesh;
                var renderer = wet.GetComponentInChildren<Renderer>(true);
                var finish = new Material(renderer.sharedMaterial) { name = "WetExteriorVinyl" };
                var dry = ExteriorCorridorArt.MaterialFor(Surface.Floor);
                finish.SetTexture("_BaseMap",dry.GetTexture("_BaseMap"));
                finish.SetColor("_BaseColor",dry.GetColor("_BaseColor"));
                finish.SetFloat("_WorldScale",1f);
                AssetDatabase.CreateAsset(finish, SceneAssets + "WetExteriorVinyl.mat");
                renderer.sharedMaterial = finish;
                var probe = wet.GetComponentInChildren<ReflectionProbe>(true);
                probe.size = new Vector3(3.5f,2.65f,14);
                probe.center = new Vector3(0,-.17f,0);
                PrefabUtility.SaveAsPrefabAsset(wet,path);
            }
            finally { PrefabUtility.UnloadPrefabContents(wet); }
        }
    }
}
