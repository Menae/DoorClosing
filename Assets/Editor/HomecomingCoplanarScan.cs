using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GraduationProject.EditorTools
{
    public static class HomecomingCoplanarScan
    {
        public const string ScenePath = "Assets/Scenes/Homecoming.unity";
        public const float ExactGap = .0001f;
        public const float MinimumArea = .005f;
        private const float ScanGap = .003f;
        private const float MinimumTriangleOverlap = .00000001f;

        public enum Floor { First, Eighth, OtherHome, ShowcaseHome }

        public sealed class Overlap
        {
            public readonly MeshRenderer First, Second;
            public readonly Face[] Faces;
            public string FirstPath => PathOf(First.transform);
            public string SecondPath => PathOf(Second.transform);
            public float ExactArea => Faces.Where(face => face.Gap < ExactGap).Sum(face => face.Area);
            public float TotalArea => Faces.Sum(face => face.Area);

            internal Overlap(MeshRenderer first, MeshRenderer second, Face[] faces)
            {
                First = first;
                Second = second;
                Faces = faces;
            }

            public override string ToString() => FormattableString.Invariant(
                $"area={TotalArea:F6}m² exact={ExactArea:F6}m² | {FirstPath} <> {SecondPath}");
        }

        public readonly struct Face
        {
            public readonly Vector3 Normal;
            public readonly float FirstPlane, SecondPlane, Gap, Area;

            internal Face(Triangle first, Triangle second, float gap, float area)
            {
                Normal = first.Normal;
                FirstPlane = first.Plane;
                SecondPlane = Vector3.Dot(first.Normal, second.A);
                Gap = gap;
                Area = area;
            }
        }

        internal readonly struct Triangle
        {
            public readonly Vector3 A, B, C, Normal, Min, Max;
            public readonly float Plane;

            public Triangle(Vector3 a, Vector3 b, Vector3 c, float winding)
            {
                A = a;
                B = b;
                C = c;
                var cross = Vector3.Cross(b - a, c - a);
                var length = cross.magnitude;
                Normal = length > 0f ? cross * (winding / length) : Vector3.zero;
                Plane = Vector3.Dot(Normal, A);
                Min = Vector3.Min(a, Vector3.Min(b, c));
                Max = Vector3.Max(a, Vector3.Max(b, c));
            }
        }

        private sealed class Surface
        {
            public readonly MeshRenderer Renderer;
            public readonly Triangle[] Triangles;
            public readonly Vector3 Min, Max;

            public Surface(MeshRenderer renderer, Triangle[] triangles)
            {
                Renderer = renderer;
                Triangles = triangles;
                Min = triangles[0].Min;
                Max = triangles[0].Max;
                foreach (var triangle in triangles)
                {
                    Min = Vector3.Min(Min, triangle.Min);
                    Max = Vector3.Max(Max, triangle.Max);
                }
            }
        }

        [MenuItem("Tools/Unity Agent/Scan Homecoming Coplanar Faces")]
        private static void ScanMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Scan Homecoming in Edit Mode.");
            Debug.Log("Homecoming coplanar scan: " + WriteReport(SceneManager.GetActiveScene()));
        }

        public static string WriteReport(Scene scene)
        {
            var report = new StringBuilder();
            foreach (Floor floor in Enum.GetValues(typeof(Floor)))
            {
                var overlaps = Scan(scene, floor);
                report.AppendLine($"{floor}: {overlaps.Count} pairs within 3 mm, " +
                    $"{overlaps.Count(hit => hit.ExactArea >= MinimumArea)} pairs at or above 50 cm² below 0.1 mm");
                foreach (var hit in overlaps.OrderByDescending(x => x.ExactArea).ThenByDescending(x => x.TotalArea))
                {
                    report.AppendLine(hit.ToString());
                    var planes = hit.Faces.GroupBy(face => FormattableString.Invariant(
                        $"n=({face.Normal.x:F4},{face.Normal.y:F4},{face.Normal.z:F4}) d=({face.FirstPlane:F5},{face.SecondPlane:F5})"));
                    foreach (var plane in planes.OrderByDescending(group => group.Sum(face => face.Area)))
                        report.AppendLine(FormattableString.Invariant(
                            $"  {plane.Key} gap<={plane.Max(face => face.Gap):F6}m area={plane.Sum(face => face.Area):F6}m²"));
                }
                report.AppendLine();
            }

            var folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "artifacts", "scans", "PLAY-001");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".txt");
            File.WriteAllText(path, report.ToString());
            return path;
        }

        public static string[] FindRegressions(Scene scene, string state)
        {
            var overlaps = Scan(scene, (Floor)Enum.Parse(typeof(Floor), state));
            return overlaps.Where(hit => hit.ExactArea >= MinimumArea).Select(hit => hit.ToString()).ToArray();
        }

        public static List<Overlap> Scan(Scene scene, Floor floor)
        {
            if (scene.path != ScenePath)
                throw new InvalidOperationException("The Homecoming scene is required.");
            var roots = scene.GetRootGameObjects();
            var floorRoot = roots.Single(root => root.name == (floor == Floor.First ? "EntranceHall" : "HomeCorridor"));
            var building = roots.Single(root => root.name == "Building");
            var activity = new Dictionary<GameObject, bool> { [building] = true, [floorRoot] = true };
            if (floor != Floor.First)
            {
                var presentation = roots.SelectMany(root => root.GetComponentsInChildren<OtherHomePresentation>(true)).Single();
                using var serialized = new SerializedObject(presentation);
                var entrance = (GameObject)serialized.FindProperty("entrance").objectReferenceValue;
                activity.Add(entrance, floor == Floor.OtherHome);
                if (floor == Floor.OtherHome)
                {
                    // Prepare replaces the normal 805 facade with the other-home entrance.
                    var facade = serialized.FindProperty("closedFacade");
                    for (int i = 0; i < facade.arraySize; i++)
                        activity.Add((GameObject)facade.GetArrayElementAtIndex(i).objectReferenceValue, false);
                }
                if (floor == Floor.ShowcaseHome)
                {
                    var lure = roots.SelectMany(root => root.GetComponentsInChildren<LureCorridorPresentation>(true)).Single();
                    using var showcase = new SerializedObject(lure);
                    activity.Add((GameObject)showcase.FindProperty("showcaseHomeFacade").objectReferenceValue, true);
                    var facade = showcase.FindProperty("closedHomeFacade");
                    for (int i = 0; i < facade.arraySize; i++)
                        activity.Add((GameObject)facade.GetArrayElementAtIndex(i).objectReferenceValue, false);
                }
            }

            var surfaces = new[] { building, floorRoot }
                .SelectMany(root => Renderers(root.transform, activity))
                .Select(ReadSurface).Where(surface => surface != null)
                .OrderBy(surface => surface.Min.x).ToArray();
            var overlaps = new List<Overlap>();
            for (int i = 0; i < surfaces.Length; i++)
            {
                var first = surfaces[i];
                for (int j = i + 1; j < surfaces.Length && surfaces[j].Min.x <= first.Max.x + ScanGap; j++)
                {
                    var second = surfaces[j];
                    if (!BoundsOverlap(first.Min, first.Max, second.Min, second.Max))
                        continue;
                    var faces = new List<Face>();
                    foreach (var a in first.Triangles)
                    {
                        if (!BoundsOverlap(a.Min, a.Max, second.Min, second.Max))
                            continue;
                        foreach (var b in second.Triangles)
                            if (Vector3.Dot(a.Normal, b.Normal) >= .999999f &&
                                BoundsOverlap(a.Min, a.Max, b.Min, b.Max) && TryIntersect(a, b, out var face))
                                faces.Add(face);
                    }
                    if (faces.Count > 0)
                        overlaps.Add(new Overlap(first.Renderer, second.Renderer, faces.ToArray()));
                }
            }
            return overlaps;
        }

        private static IEnumerable<MeshRenderer> Renderers(Transform transform, Dictionary<GameObject, bool> activity)
        {
            var go = transform.gameObject;
            if (!(activity.TryGetValue(go, out bool active) ? active : go.activeSelf))
                yield break;
            if (go.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled &&
                !renderer.forceRenderingOff && renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly)
                yield return renderer;
            foreach (Transform child in transform)
                foreach (var descendant in Renderers(child, activity))
                    yield return descendant;
        }

        private static Surface ReadSurface(MeshRenderer renderer)
        {
            if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh ||
                filter.sharedMesh.vertexCount == 0)
                return null;
            using var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            var mesh = data[0];
            using var vertices = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
            mesh.GetVertices(vertices);
            var matrix = renderer.localToWorldMatrix;
            float winding = matrix.determinant < 0f ? -1f : 1f;
            var world = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                world[i] = matrix.MultiplyPoint3x4(vertices[i]);

            var triangles = new List<Triangle>();
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                var descriptor = mesh.GetSubMesh(submesh);
                if (descriptor.topology != MeshTopology.Triangles)
                    continue;
                using var indices = new NativeArray<int>(descriptor.indexCount, Allocator.Temp);
                mesh.GetIndices(indices, submesh);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    var triangle = new Triangle(world[indices[i]], world[indices[i + 1]], world[indices[i + 2]], winding);
                    if (triangle.Normal != Vector3.zero)
                        triangles.Add(triangle);
                }
            }
            return triangles.Count == 0 ? null : new Surface(renderer, triangles.ToArray());
        }

        private static bool BoundsOverlap(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax) =>
            aMin.x <= bMax.x + ScanGap && bMin.x <= aMax.x + ScanGap &&
            aMin.y <= bMax.y + ScanGap && bMin.y <= aMax.y + ScanGap &&
            aMin.z <= bMax.z + ScanGap && bMin.z <= aMax.z + ScanGap;

        // Clip the projections on the dominant plane, then measure separation over their shared area.
        private static bool TryIntersect(Triangle a, Triangle b, out Face face)
        {
            face = default;
            var normal = a.Normal;
            var abs = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            int axis = abs.x >= abs.y && abs.x >= abs.z ? 0 : abs.y >= abs.z ? 1 : 2;
            int u = (axis + 1) % 3, v = (axis + 2) % 3;
            Vector2 origin = new Vector2(a.A[u], a.A[v]);
            Vector2 Project(Vector3 point) => new Vector2(point[u], point[v]) - origin;
            Span<Vector2> polygon = stackalloc Vector2[8];
            Span<Vector2> clipped = stackalloc Vector2[8];
            polygon[0] = Vector2.zero;
            polygon[1] = Project(a.B);
            polygon[2] = Project(a.C);
            Span<Vector2> edges = stackalloc Vector2[3] { Project(b.A), Project(b.B), Project(b.C) };
            float side = Mathf.Sign(Cross(edges[1] - edges[0], edges[2] - edges[0]));
            int count = 3;
            for (int edge = 0; edge < 3; edge++)
            {
                var start = edges[edge];
                var direction = edges[(edge + 1) % 3] - start;
                int output = 0;
                var previous = polygon[count - 1];
                float previousSide = side * Cross(direction, previous - start);
                for (int i = 0; i < count; i++)
                {
                    var point = polygon[i];
                    float pointSide = side * Cross(direction, point - start);
                    if ((previousSide < 0f && pointSide > 0f) || (previousSide > 0f && pointSide < 0f))
                        clipped[output++] = Vector2.LerpUnclamped(previous, point, previousSide / (previousSide - pointSide));
                    if (pointSide >= 0f)
                        clipped[output++] = point;
                    previous = point;
                    previousSide = pointSide;
                }
                if (output < 3)
                    return false;
                clipped.Slice(0, output).CopyTo(polygon);
                count = output;
            }

            float doubledArea = 0f;
            for (int i = 1; i < count - 1; i++)
                doubledArea += Cross(polygon[i] - polygon[0], polygon[i + 1] - polygon[0]);
            float area = Mathf.Abs(doubledArea) / (2f * abs[axis]);
            if (area < MinimumTriangleOverlap)
                return false;

            float gap = 0f;
            for (int i = 0; i < count; i++)
            {
                var point = a.A;
                point[u] += polygon[i].x;
                point[v] += polygon[i].y;
                point[axis] -= (normal[u] * polygon[i].x + normal[v] * polygon[i].y) / normal[axis];
                gap = Mathf.Max(gap, Mathf.Abs(Vector3.Dot(b.Normal, point - b.A)));
            }
            if (gap > ScanGap)
                return false;
            face = new Face(a, b, gap, area);
            return true;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static string PathOf(Transform transform) =>
            transform.parent ? PathOf(transform.parent) + "/" + transform.name : transform.name;
    }
}
