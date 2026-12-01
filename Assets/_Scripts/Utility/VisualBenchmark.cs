#if VIS_BENCHMARK || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class VisualBenchmark : MonoBehaviour
{
    private static readonly string[] Arguments = Environment.GetCommandLineArgs();
    public static bool Requested => Array.IndexOf(Arguments, "-vis-benchmark") >= 0;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void MuteMeasurement()
    {
        if (Requested) AudioListener.volume = 0f;
    }
#if UNITY_EDITOR
    public const string PreviewKey = "Homecoming.VisualPreview";
#endif
    public static bool Active
    {
        get
        {
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool(PreviewKey, false)) return true;
#endif
            return Requested;
        }
    }

    private struct View
    {
        public string name;
        public Vector3 eye, target;
        public int night;
        public bool upstairs, open, shaft;
        public ShowcaseWorld world;
        public float progression;
        public View(string name, int night, Vector3 eye, Vector3 target, bool upstairs = false, bool open = false, bool shaft = false,
            ShowcaseWorld world = ShowcaseWorld.None, float progression = 0)
        {
            this.name = name; this.night = night; this.eye = eye; this.target = target; this.upstairs = upstairs;
            this.open = open; this.shaft = shaft; this.world = world; this.progression = progression;
        }
    }

    // Positions are camera eye points in the two mutually exclusive floor layouts.
    private static readonly View[] Views = {
        new View("entrance", 0, new Vector3(-.85f,1.6f,-9.05f), new Vector3(-.45f,1.5f,-5f)),
        new View("first-hall", 0, new Vector3(-2.1f,1.6f,-3.6f), new Vector3(.15f,1.55f,1.95f)),
        new View("cabin-open", 0, new Vector3(-.32f,1.6f,3.30f), new Vector3(.13f,1.65f,1.85f), false, true),
        new View("eighth-hall", 4, new Vector3(-.32f,1.6f,-1.16f), new Vector3(.35f,1.55f,1.92f), true),
        new View("corridor-805", 0, new Vector3(0,1.6f,-1.65f), new Vector3(0,1.5f,-11.85f), true),
        new View("cabin-windows", 0, new Vector3(.035f,1.58f,2.86f), new Vector3(0,1.51f,1.95f)),
        new View("cabin-moving-shaft", 0, new Vector3(.035f,1.58f,2.86f), new Vector3(0,1.51f,1.95f), shaft: true),
        new View("open-805", 0, new Vector3(-.25f,1.58f,-11.16f), new Vector3(-.09f,1.04f,-13.1f), true, true),
        new View("blackout-opening", 0, new Vector3(0,1.58f,2.89f), new Vector3(-.18f,1.48f,-5), true, true, world: ShowcaseWorld.Blackout),
        new View("daylight-exterior", 0, new Vector3(.24f,1.58f,-4.1f), new Vector3(-5f,1.24f,-9f), true, true, world: ShowcaseWorld.Daylight),
        new View("snow-exterior", 0, new Vector3(.24f,1.58f,-4.1f), new Vector3(-5f,1.24f,-9f), true, true, world: ShowcaseWorld.Snow),
        new View("snow-squall", 0, new Vector3(0,1.58f,-6.9f), new Vector3(-.2f,1.44f,-11.8f), true, true,
            world: ShowcaseWorld.Snow, progression: .65f),
        new View("mailbox-night4", 4, new Vector3(-1.23f,1.46f,-7.65f), new Vector3(-3.05f,1.03f,-7.55f)),
        new View("outer-glass", 0, new Vector3(1.45f,1.58f,-7.75f), new Vector3(0,1.45f,-10.25f))
    };

    [Serializable] private class Measurement
    {
        public string view;
        public int night, frames, renderedFrames;
        public double seconds, averageFps, p95Milliseconds;
    }

    [Serializable] private class Report
    {
        public string utc, gpu, graphicsApi, quality, unity, scene;
        public int width, height;
        public float listenerVolume;
        public List<Measurement> views = new List<Measurement>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartIfRequested()
    {
        if (Requested && SceneManager.GetActiveScene().name == "Homecoming")
            new GameObject("VIS benchmark").AddComponent<VisualBenchmark>();
    }

    private static string Argument(string key, string fallback)
    {
        int index = Array.IndexOf(Arguments, key);
        if (index < 0) return fallback;
        if (index + 1 >= Arguments.Length || Arguments[index + 1].StartsWith("-"))
            throw new ArgumentException("Missing value for " + key);
        return Arguments[index + 1];
    }

    private IEnumerator Start()
    {
        // Propagate invalid configurations and I/O errors as a failing process, even in windowed runs.
        var run = Measure();
        while (true)
        {
            object instruction;
            try
            {
                if (!run.MoveNext()) break;
                instruction = run.Current;
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogException(ex);
                Application.Quit(1);
                yield break;
            }
            yield return instruction;
        }
        Application.Quit(0);
    }

    private IEnumerator Measure()
    {
        Application.runInBackground = true;
        string quality = Argument("-vis-quality", "High");
        int index = Array.FindIndex(QualitySettings.names, n => string.Equals(n, quality, StringComparison.OrdinalIgnoreCase));
        if (index < 0) throw new ArgumentException("Unknown quality: " + quality);
        QualitySettings.SetQualityLevel(index, true);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        int width = int.Parse(Argument("-screen-width", "1920"));
        int height = int.Parse(Argument("-screen-height", "1080"));
        Screen.SetResolution(width, height, FullScreenMode.Windowed);
        yield return null;
        var report = new Report { utc = DateTime.UtcNow.ToString("o"), gpu = SystemInfo.graphicsDeviceName,
            graphicsApi = SystemInfo.graphicsDeviceType.ToString(), unity = Application.unityVersion,
            quality = QualitySettings.names[index], scene = SceneManager.GetActiveScene().path,
            listenerVolume = AudioListener.volume };
        var samples = new List<double>(8192);
        var timer = new Stopwatch();
        var gameCamera = Camera.main;
        int renderedFrames = 0;
        void CountRender(ScriptableRenderContext context, Camera camera)
        {
            if (camera == gameCamera) renderedFrames++;
        }
        RenderPipelineManager.endCameraRendering += CountRender;
        try
        {
            foreach (var view in Views)
            {
                SetView(view);
                if (view.open)
                {
                    var doors = FindFirstObjectByType<ElevatorController>();
                    double deadline = Time.realtimeSinceStartupAsDouble + 8;
                    while (!doors.IsDoorOpen && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                    if (!doors.IsDoorOpen) throw new InvalidOperationException("Cabin door did not open before sampling.");
                }
                yield return new WaitForSecondsRealtime(2f);
                if (Screen.width != width || Screen.height != height)
                    throw new InvalidOperationException($"Requested {width}x{height}, drawable is {Screen.width}x{Screen.height}");
                samples.Clear();
                int firstRender = renderedFrames;
                timer.Restart();
                double previous = 0;
                while (previous < 3)
                {
                    yield return null;
                    double now = timer.Elapsed.TotalSeconds;
                    samples.Add((now - previous) * 1000);
                    previous = now;
                }
                timer.Stop();
                int drawn = renderedFrames - firstRender;
                if (Math.Abs(drawn - samples.Count) > Math.Max(2, samples.Count / 100))
                    throw new InvalidOperationException($"Camera rendered {drawn} of {samples.Count} updates at {view.name}.");
                samples.Sort();
                report.views.Add(new Measurement { view = view.name, night = view.night, frames = samples.Count, renderedFrames = drawn, seconds = previous,
                    averageFps = samples.Count / previous, p95Milliseconds = samples[(int)Math.Ceiling(samples.Count * .95) - 1] });
            }
        }
        finally { RenderPipelineManager.endCameraRendering -= CountRender; }
        report.width = Screen.width;
        report.height = Screen.height;
        string path = Path.GetFullPath(Argument("-vis-output", "vis-benchmark.json"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, JsonUtility.ToJson(report, true));
    }

    private static void SetView(View view)
    {
        var roots = SceneManager.GetActiveScene().GetRootGameObjects();
        roots.Single(root => root.name == "EntranceHall").SetActive(!view.upstairs);
        roots.Single(root => root.name == "HomeCorridor").SetActive(view.upstairs);
        var home = FindFirstObjectByType<OtherHomePresentation>();
        home.Restore();
        var campaign = FindFirstObjectByType<HomecomingCampaign>();
        if (campaign.CurrentNight != view.night) campaign.RestoreNight(view.night);
        var lure = FindFirstObjectByType<LureCorridorPresentation>();
        lure.PreviewWorld(view.world == ShowcaseWorld.None ? null : campaign.BenchmarkShowcase(view.world), view.progression);
        if (view.name == "open-805" && campaign.BenchmarkOtherHome is { } otherHome)
            home.PreviewOpen(otherHome);
        var doors = FindFirstObjectByType<ElevatorController>();
        doors.SetTravelling(view.shaft);
        if (view.open) doors.OpenDoors(); else doors.ResetDoorsClosed();
        FloorIndicator.Instance.SetFloor(view.upstairs ? 8 : 1);
        if (view.shaft) FloorIndicator.Instance.StartContinuousRise(1f);
        var cam = Camera.main;
        cam.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.target - view.eye));
    }

#if UNITY_EDITOR
    public static void Preview(int index)
    {
        if (!Application.isPlaying || !Active) throw new InvalidOperationException("Requires a visual preview in Play Mode.");
        SetView(Views[index]);
    }
#endif
}
#endif
