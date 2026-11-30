using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GraduationProject.EditorTools
{
    internal static class CabinSpatialFit
    {
        // Keep the original encounter prefab available to other scenes. Homecoming uses this exact roof.
        internal static void Apply(Transform building, Transform fittings, Material wood)
        {
            const string path = "Assets/Scenes/Homecoming/SpatialCabin.prefab";
            var root = PrefabUtility.LoadPrefabContents(SpatialHijackBuilder.PrefabPath);
            try
            {
                var presentation = new SerializedObject(root.GetComponent<SpatialCabinPresentation>());
                var moving = (Transform)presentation.FindProperty("movingCeiling").objectReferenceValue;
                var walls = (Transform)presentation.FindProperty("upperWalls").objectReferenceValue;
                foreach (Transform child in moving.Cast<Transform>().ToArray())
                {
                    if (child.GetComponent<Light>())
                        child.localPosition = new Vector3(0,2.25f,2.85f);
                    else Object.DestroyImmediate(child.gameObject);
                }
                var shell = building.Find("CabCeiling").GetComponent<BoxCollider>().bounds;
                Box(moving,"CabCeiling",shell.center,shell.size,building.Find("CabCeiling").GetComponent<Renderer>().sharedMaterial);
                var copied = Object.Instantiate(fittings.gameObject, moving, false);
                copied.name = fittings.name;
                var sources = new[]{building.Find("CabCeiling")}.Concat(
                    fittings.GetComponentsInChildren<Renderer>().Select(r=>r.transform)).ToArray();
                var paths = presentation.FindProperty("sourceCeilingPaths");
                paths.arraySize = sources.Length;
                for(int i=0;i<sources.Length;i++)
                    paths.GetArrayElementAtIndex(i).stringValue = AnimationUtility.CalculateTransformPath(sources[i],building);
                foreach (var child in walls.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                walls.localPosition = new Vector3(0,2.398f,0);
                var seam = AssetDatabase.LoadAssetAtPath<Material>("Assets/ApartmentVisuals/Charcoal.mat");
                Box(walls,"Rear",new Vector3(0,.5f,3.65f),new Vector3(1.8f,1,.10f),wood);
                Box(walls,"Front",new Vector3(0,.5f,2.05f),new Vector3(1.8f,1,.10f),wood);
                for(int side=-1;side<=1;side+=2)
                {
                    Box(walls,"Side"+side,new Vector3(side*.85f,.5f,2.85f),new Vector3(.1f,1,1.5f),wood);
                    for(int joint=-1;joint<=1;joint+=2)
                        Box(walls,"SideJoint"+side+"_"+joint,new Vector3(side*.799f,.5f,2.85f+joint*.25f),
                            new Vector3(.003f,1,.004f),seam);
                    Box(walls,"RearJoint"+side,new Vector3(side*1.6f/6,.5f,3.599f),new Vector3(.004f,1,.003f),seam);
                }
                presentation.FindProperty("diagnosisRise").floatValue = 3.2f;
                presentation.FindProperty("revealedRise").floatValue = 4.8f;
                presentation.ApplyModifiedPropertiesWithoutUndo();
                var result = PrefabUtility.SaveAsPrefabAsset(root,path);
                if (!result) throw new System.InvalidOperationException("Could not save spatial roof.");
                var data = new SerializedObject(AssetDatabase.LoadAssetAtPath<BeatDefinition>(SpatialHijackBuilder.DefinitionPath));
                data.FindProperty("anomalyPrefab").objectReferenceValue = result;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Box(Transform parent,string name,Vector3 position,Vector3 size,Material material)
        {
            var part = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(parent,false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            part.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
