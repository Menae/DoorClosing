using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class DemoSession
{
    private sealed class ExhibitionSettings
    {
        public float sensitivity, fov, brightness, volume;
        public bool inverted;
    }

    private static ExhibitionSettings exhibitionSettings;
    [SerializeField] private EditableNotice exhibitionNotice;
    private HomecomingExhibition exhibition;
    private GameObject idleWarning;
    private double lastActivity, clearStarted;

#if UNITY_EDITOR
    internal static void ResetExhibitionSettingsForTests() => exhibitionSettings = null;
#endif

#if HOMECOMING_EXHIBITION && !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyExhibitionLaunchSettings()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mute") >= 0)
            AudioListener.volume = 0;
#if UNITY_STANDALONE_OSX
        int medium = System.Array.IndexOf(QualitySettings.names, "Medium");
        if (medium >= 0 && QualitySettings.GetQualityLevel() != medium)
            QualitySettings.SetQualityLevel(medium, true);
        Screen.SetResolution(HomecomingExhibition.MacWidth, HomecomingExhibition.MacHeight, FullScreenMode.FullScreenWindow);
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline)
        {
            // Keep the scene pixel count close to the former 1280×720 at 0.78 scale.
            pipeline.renderScale = .74f;
        }
#endif
    }
#endif

    private void ApplyExhibitionSettings()
    {
        var settings = exhibitionSettings;
        if (settings == null) return;
        sensitivity = settings.sensitivity;
        inverted = settings.inverted;
        player.SetLookSettings(sensitivity, inverted);
        view.fieldOfView = fov = settings.fov;
        colorAdjustments.postExposure.value = brightness = settings.brightness;
        AudioListener.volume = settings.volume;
    }

    private void RememberExhibitionSettings()
    {
        exhibitionSettings = new ExhibitionSettings
        {
            sensitivity = sensitivity, inverted = inverted, fov = fov,
            brightness = brightness, volume = AudioListener.volume
        };
    }

    private void ShowExhibitionNotice()
    {
        if (exhibitionNotice == null) return;
        var copy = W("exhibition.notice.arrival", "表示が「8」で、廊下がいつもどおりのときだけ降りてください。\n\n" +
            "表示や廊下が違うときは、身体をかごの中に戻して「閉」を押してください。");
        foreach (var encounter in campaign.ExhibitionEncounters)
        {
            if (encounter.Category != AnomalyCategory.Hijack) continue;
            copy += "\n\n" + W("exhibition.notice.runaway", "走行中に表示が8を越えたら「非常停止」を押してください。");
            break;
        }
        exhibitionNotice.ShowOverride(W("exhibition.notice.heading", "お降りの際のお願い"), copy);
    }

    private void ShowExhibitionClear()
    {
        completed = true;
        run.HideClearMessage();
        SetIdleWarning(false);
        SetMenu(true);
        Clear("ExhibitionClear");
        Heading(W("exhibition.clear.heading", "クリア！"));
        Copy(W("exhibition.clear.body", "感想をお願いします！"));
        clearStarted = Time.unscaledTimeAsDouble;
    }

    private bool TickExhibition()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        bool mousePress = mouse != null && (mouse.leftButton.wasPressedThisFrame ||
            mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame ||
            mouse.forwardButton.wasPressedThisFrame || mouse.backButton.wasPressedThisFrame);
        double now = Time.unscaledTimeAsDouble;
        if (page == "ExhibitionClear")
        {
            double elapsed = now - clearStarted;
            if (elapsed >= exhibition.ClearSeconds ||
                (elapsed >= exhibition.ClearInputDelay && (mousePress || AnyKeyPressed(keyboard))))
                Restart();
            return true;
        }
        if (page == "Title" || (page == "Settings" && settingsFromTitle)) return false;

        if ((keyboard != null && (keyboard.anyKey.isPressed || keyboard.anyKey.wasPressedThisFrame)) ||
            mousePress || (mouse != null && (mouse.delta.ReadValue() != Vector2.zero ||
                mouse.scroll.ReadValue() != Vector2.zero)))
            lastActivity = now;

        double idle = now - lastActivity;
        if (idle >= exhibition.IdleSeconds) { Restart(); return true; }
        SetIdleWarning(exhibition.IdleWarningSeconds > 0 && idle >= exhibition.IdleSeconds - exhibition.IdleWarningSeconds);
        return false;
    }

    private static bool AnyKeyPressed(Keyboard keyboard)
    {
        if (keyboard == null) return false;
        foreach (var key in keyboard.allKeys)
            if (key.wasPressedThisFrame) return true;
        return false;
    }

    private void SetIdleWarning(bool visible)
    {
        if (idleWarning == null)
        {
            if (!visible) return;
            idleWarning = new GameObject("展示の放置予告", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            idleWarning.transform.SetParent(transform, false);
            var canvas = idleWarning.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 510;
            var scaler = idleWarning.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var background = new GameObject("予告の背景", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            background.transform.SetParent(idleWarning.transform, false);
            background.color = new Color(.018f, .025f, .022f, .96f);
            background.raycastTarget = false;
            background.rectTransform.anchorMin = background.rectTransform.anchorMax = new Vector2(.5f, 0f);
            background.rectTransform.sizeDelta = new Vector2(970, 76);
            background.rectTransform.anchoredPosition = new Vector2(0, 100);
            var text = Text(background.transform, W("exhibition.idle.warning", "操作がないため、まもなくタイトルに戻ります"), 29);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.sizeDelta = Vector2.zero;
        }
        if (idleWarning.activeSelf != visible) idleWarning.SetActive(visible);
    }
}
