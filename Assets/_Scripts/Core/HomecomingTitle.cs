using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The shot reuses the lit first-floor set. Only render-only copies of the leaves move.
public sealed class HomecomingTitle : MonoBehaviour
{
    [SerializeField] private Camera titleCamera;
    [SerializeField] private Canvas gameplayHud;
    [SerializeField] private Transform leftDoor;
    [SerializeField] private Transform rightDoor;
    [SerializeField, Min(0)] private float openSeconds = 1f;
    [SerializeField, Min(.1f)] private float closingSeconds = 3.4f;
    [SerializeField] private float doorTravel = .46f;

    private readonly List<(MeshRenderer renderer, bool hidden)> originals = new();
    private Transform leftVisual, rightVisual;
    private Vector3 leftClosed, rightClosed;
    private Camera gameplayCamera;
    private bool gameplayCameraEnabled, gameplayHudEnabled;
    private Volume grade;
    private VolumeProfile gradeProfile;
    private double shotStarted;
    private double sampledShotAge;
    private float shotElapsed;
    private float openingSeconds;
    internal float SecondsSinceClosingStarted => shotElapsed - openingSeconds - openSeconds;

    internal void BeginShot(Camera gameplayView)
    {
        if (leftVisual == null)
        {
            leftVisual = CopyDoor(leftDoor, transform);
            rightVisual = CopyDoor(rightDoor, transform);
            leftClosed = leftVisual.localPosition;
            rightClosed = rightVisual.localPosition;
            CreateGrade();
        }
        if (gameplayCamera == null)
        {
            gameplayCamera = gameplayView;
            gameplayCameraEnabled = gameplayView.enabled;
            gameplayView.enabled = false;
            if (gameplayHud != null)
            {
                gameplayHudEnabled = gameplayHud.enabled;
                gameplayHud.enabled = false;
            }
            HideDoor(leftDoor);
            HideDoor(rightDoor);
        }
        StartDoorAnimation(0f);
        leftVisual.gameObject.SetActive(true);
        rightVisual.gameObject.SetActive(true);
        grade.enabled = true;
        titleCamera.enabled = true;
    }

    internal void StartDoorAnimation(float opening)
    {
        shotStarted = Time.unscaledTimeAsDouble;
        sampledShotAge = 0;
        shotElapsed = 0f;
        openingSeconds = opening;
        PositionDoors(opening > 0 ? 1f : 0f);
    }

    internal bool AdvanceShot()
    {
        // A load or a stalled render can leave several seconds between updates.
        // Advance only a visible step of the shot on that frame.
        double age = Time.unscaledTimeAsDouble - shotStarted;
        shotElapsed += Mathf.Clamp((float)(age - sampledShotAge), 0f, .1f);
        sampledShotAge = age;
        if (shotElapsed < openingSeconds)
        {
            PositionDoors(Mathf.SmoothStep(1f, 0f, shotElapsed / openingSeconds));
            return false;
        }
        float progress = Mathf.Clamp01(SecondsSinceClosingStarted / closingSeconds);
        PositionDoors(Mathf.SmoothStep(0f, 1f, progress));
        return progress >= 1f;
    }

    internal void FinishShot() => PositionDoors(1f);

    internal void EndShot()
    {
        if (gameplayCamera == null) return;
        titleCamera.enabled = false;
        grade.enabled = false;
        leftVisual.gameObject.SetActive(false);
        rightVisual.gameObject.SetActive(false);
        foreach (var (renderer, hidden) in originals)
            if (renderer != null) renderer.forceRenderingOff = hidden;
        originals.Clear();
        gameplayCamera.enabled = gameplayCameraEnabled;
        if (gameplayHud != null) gameplayHud.enabled = gameplayHudEnabled;
        gameplayCamera = null;
    }

    private void OnDisable() => EndShot();

    private void OnDestroy()
    {
        if (gradeProfile == null) return;
        foreach (var component in gradeProfile.components) Destroy(component);
        Destroy(gradeProfile);
    }

    private void CreateGrade()
    {
        // Shape the falloff around the lit car. The underlying baked light and exposure are shared.
        grade = gameObject.AddComponent<Volume>();
        grade.isGlobal = true;
        grade.priority = 10f;
        gradeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        grade.sharedProfile = gradeProfile;
        var vignette = gradeProfile.Add<Vignette>();
        vignette.intensity.Override(.36f);
        vignette.center.Override(new Vector2(.64f, .50f));
        vignette.smoothness.Override(.65f);
        var levels = gradeProfile.Add<LiftGammaGain>();
        levels.gamma.Override(new Vector4(1f, 1f, 1f, -.11f));
    }

    private void PositionDoors(float closed)
    {
        float travel = doorTravel * (1f - closed);
        leftVisual.localPosition = leftClosed + Vector3.left * travel;
        rightVisual.localPosition = rightClosed + Vector3.right * travel;
    }

    private void HideDoor(Transform door)
    {
        foreach (var renderer in door.GetComponentsInChildren<MeshRenderer>(true))
        {
            originals.Add((renderer, renderer.forceRenderingOff));
            renderer.forceRenderingOff = true;
        }
    }

    private static Transform CopyDoor(Transform source, Transform parent)
    {
        var copy = new GameObject(source.name + " (タイトル)");
        copy.layer = source.gameObject.layer;
        var transform = copy.transform;
        transform.SetParent(parent, false);
        transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
        transform.localScale = source.localScale;
        if (source.TryGetComponent<MeshRenderer>(out var renderer) &&
            source.TryGetComponent<MeshFilter>(out var filter))
        {
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var visual = copy.AddComponent<MeshRenderer>();
            visual.sharedMaterials = renderer.sharedMaterials;
            visual.enabled = renderer.enabled;
            visual.forceRenderingOff = renderer.forceRenderingOff;
            visual.shadowCastingMode = renderer.shadowCastingMode;
            visual.receiveShadows = renderer.receiveShadows;
            visual.renderingLayerMask = renderer.renderingLayerMask;
        }
        foreach (Transform child in source) CopyDoor(child, transform);
        copy.SetActive(source.gameObject.activeSelf);
        return transform;
    }
}
