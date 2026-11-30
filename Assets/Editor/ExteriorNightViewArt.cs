using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GraduationProject.EditorTools
{
    // VIS-004 one-time scene authoring. The saved scene uses the baked mesh and material only.
    public static class ExteriorNightViewArt
    {
        private const string RootName = "NightView";
        private const string MeshPath = "Assets/Models/VIS004NightView.asset";
        private const string MaterialPath = "Assets/Material/VIS004NightView.mat";

        public static void Build(Transform corridor)
        {
            if (!corridor) throw new ArgumentNullException(nameof(corridor));
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (!material) throw new InvalidOperationException("Night view material is missing at " + MaterialPath);

            var data = GenerateGeometry();
            if (!AssetDatabase.IsValidFolder("Assets/Models"))
                AssetDatabase.CreateFolder("Assets", "Models");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (!mesh)
            {
                mesh = data;
                AssetDatabase.CreateAsset(mesh, MeshPath);
            }
            else
            {
                // Keep the GUID and all surviving references when reauthoring the vista.
                EditorUtility.CopySerialized(data, mesh);
                UnityEngine.Object.DestroyImmediate(data);
                EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssetIfDirty(mesh);

            var root = corridor.Find(RootName);
            if (!root)
            {
                root = new GameObject(RootName).transform;
                root.SetParent(corridor, false);
            }
            if (!root.TryGetComponent<MeshFilter>(out var filter)) filter = root.gameObject.AddComponent<MeshFilter>();
            if (!root.TryGetComponent<MeshRenderer>(out var renderer)) renderer = root.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = false;
        }

        private static Mesh GenerateGeometry()
        {
            string script = Path.GetFullPath(Path.Combine(Application.dataPath, "../tools/art/make_vis004_night_view.py"));
            var start = new ProcessStartInfo("python", "-B \"" + script + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var process = Process.Start(start);
            if (process == null) throw new InvalidOperationException("Unable to start the night view generator.");
            var errors = process.StandardError.ReadToEndAsync();
            using var payload = new MemoryStream();
            process.StandardOutput.BaseStream.CopyTo(payload);
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException(errors.GetAwaiter().GetResult());

            payload.Position = 0;
            using var input = new BinaryReader(payload);
            int vertexCount = input.ReadInt32(), indexCount = input.ReadInt32();
            if (vertexCount <= 0 || indexCount <= 0 || indexCount % 3 != 0 ||
                payload.Length != 8L + 24L * vertexCount + 4L * indexCount)
                throw new InvalidDataException("Night view geometry is incomplete.");
            var vertices = new Vector3[vertexCount];
            var colors = new Color32[vertexCount];
            var motion = new Vector2[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                vertices[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                colors[i] = new Color32(input.ReadByte(), input.ReadByte(), input.ReadByte(), input.ReadByte());
                motion[i] = new Vector2(input.ReadSingle(), input.ReadSingle());
            }
            var indices = new int[indexCount];
            for (int i = 0; i < indexCount; i++) indices[i] = input.ReadInt32();
            var mesh = new Mesh
            {
                name = "VIS004NightView",
                indexFormat = vertexCount <= ushort.MaxValue ? IndexFormat.UInt16 : IndexFormat.UInt32,
                vertices = vertices,
                colors32 = colors,
                uv = motion,
                triangles = indices
            };
            return mesh;
        }
    }
}
