using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class DemoSession
{
    private const int ResolutionsPerPage = 6;
    private const string ResolutionFormat = "解像度：{0} × {1}";
    private const string NextResolutionPageFormat = "次の候補（{0}/{1}）";
    private const string FpsFormat = "{0:F0} fps · 最大 {1:F1} ms";
    private static readonly string[] QualityNames = { "Low", "Medium", "High" };
    private bool settingsFromTitle, resolutionsFromOwner, displayFullscreen;
    private float configuredVolume = 1f;
    private float SettingsVolume => BoothMode || ExhibitionMuted ? configuredVolume : AudioListener.volume;
    private Vector2Int displaySize, defaultDisplaySize;
    private Vector2Int startupFullscreenSize, fullscreenSize, windowSize;
    private bool CurrentFullscreen
    {
        get
        {
#if !UNITY_EDITOR
            if (!BoothMode) return Screen.fullScreen;
#endif
            return displayFullscreen;
        }
    }
    private TMP_Text fpsText;
    private string fpsFormat;
    private float fpsElapsed, fpsWorstFrame;
    private int fpsFrames;

    private void InitializeDisplaySettings()
    {
        displayFullscreen = Screen.fullScreen;
        defaultDisplaySize = displaySize = new Vector2Int(Screen.width, Screen.height);
        startupFullscreenSize = displayFullscreen ? displaySize : MonitorSize();
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        if (BoothMode)
            defaultDisplaySize = startupFullscreenSize = new Vector2Int(HomecomingExhibition.MacWidth, HomecomingExhibition.MacHeight);
#endif
        fullscreenSize = startupFullscreenSize;
        if (!displayFullscreen) windowSize = displaySize;
    }

    private void ApplyVisitorSettings(CampaignSaveStore.ProfileData profile)
    {
        sensitivity = profile.sensitivity;
        inverted = profile.inverted;
        player.SetLookSettings(sensitivity, inverted);
        view.fieldOfView = fov = profile.fov;
        colorAdjustments.postExposure.value = brightness = profile.brightness;
        SetVolume(profile.volume);
    }

    private void ApplyDisplaySettings(CampaignSaveStore.ProfileData profile)
    {
        if (!string.IsNullOrEmpty(profile.quality)) SetQuality(profile.quality);
        if (profile.displaySet)
        {
            // Version 1 profiles without the extra fields still describe the active display mode.
            fullscreenSize = profile.fullscreenWidth > 0 && profile.fullscreenHeight > 0
                ? new Vector2Int(profile.fullscreenWidth, profile.fullscreenHeight) : startupFullscreenSize;
            windowSize = profile.windowWidth > 0 && profile.windowHeight > 0
                ? new Vector2Int(profile.windowWidth, profile.windowHeight) : Vector2Int.zero;
            SetDisplay(profile.fullscreen, new Vector2Int(profile.width, profile.height));
        }
        SetFpsVisible(profile.showFps);
    }

    private void ShowSettings()
    {
        settingsFromTitle = page == "Title";
        if (settingsFromTitle) lastActivity = Time.unscaledTimeAsDouble;
        DrawSettings();
    }

    private void DrawSettings()
    {
        Clear("Settings");
        Heading(W("menu.ShowSettings.1", "設定"));
        AddSensitivity(false);
        ToggleSetting(W("menu.ShowSettings.3", "上下反転："), inverted, value =>
        {
            inverted = value;
            player.SetLookSettings(sensitivity, inverted);
            visitorSettingsChanged = exhibition != null;
        });
        Slider(W("menu.ShowSettings.4", "視野角"), 50, 85, fov, value =>
        {
            view.fieldOfView = fov = value;
            visitorSettingsChanged = exhibition != null;
        });
        AddBrightnessAndVolume(false);
        if (!BoothMode) AddDisplayControls(false);
        Copy(SettingsStore == null ? W("menu.ShowSettings.10", "設定は今回のプレイ中に適用されます。") : S("settings"), 21);
#if HOMECOMING_SHARE
        if (SettingsStore?.Error != null) Copy(S("error"), 23);
#endif
        Button(W("menu.ShowSettings.11", "戻る"), ShowPrevious);
    }

    private void ShowPrevious()
    {
        PersistSession();
        if (settingsFromTitle)
        {
            if (exhibition != null) SetIdleWarning(false);
            ShowTitle();
        }
        else ShowPause();
    }

    private void AddSensitivity(bool owner)
    {
        Slider(W("menu.ShowSettings.2", "視点感度"), .04f, .24f, sensitivity, value =>
        {
            sensitivity = value;
            player.SetLookSettings(value, inverted);
            if (owner) { ownerProfile.sensitivity = value; QueueOwnerSave(); }
            else visitorSettingsChanged = exhibition != null;
        });
    }

    private void AddBrightnessAndVolume(bool owner)
    {
        Slider(W("menu.ShowSettings.5", "明るさ"), -1, 1, brightness, value =>
        {
            colorAdjustments.postExposure.value = brightness = value;
            if (owner) { ownerProfile.brightness = value; QueueOwnerSave(); }
            else visitorSettingsChanged = exhibition != null;
        });
        Slider(W("menu.ShowSettings.6", "音量"), 0, 1, SettingsVolume, value =>
        {
            SetVolume(value);
            if (owner) { ownerProfile.volume = value; QueueOwnerSave(); }
            else visitorSettingsChanged = exhibition != null;
        });
    }

    private void SetVolume(float value)
    {
        configuredVolume = value;
        AudioListener.volume = ExhibitionMuted ? 0f : value;
    }

    private string ToggleLabel(string prefix, bool value) => prefix +
        (value ? W("settings.on", "オン") : W("settings.off", "オフ"));

    private void ToggleSetting(string prefix, bool value, Action<bool> changed)
    {
        TMP_Text label = null;
        label = Button(ToggleLabel(prefix, value), () =>
        {
            value = !value;
            changed(value);
            label.text = ToggleLabel(prefix, value);
            label.transform.parent.name = label.text;
        });
    }

    private void AddDisplayControls(bool owner)
    {
        var profile = owner ? ownerProfile : SettingsStore?.Profile;
        Button(W("menu.ShowSettings.7", "全画面／ウィンドウを切り替える"), () =>
        {
            bool fullscreen = !CurrentFullscreen;
            var size = fullscreen ? fullscreenSize : windowSize != Vector2Int.zero ? windowSize : fullscreenSize;
            ChangeDisplay(profile, owner, fullscreen, size);
            DrawDisplaySettingsPage(owner);
        });
        Button(ResolutionLabel(displaySize), () =>
        {
            resolutionsFromOwner = owner;
            ShowResolutions(0);
        });

        TMP_Text qualityLabel = null;
        qualityLabel = Button(QualityLabel(), () =>
        {
            int current = Array.IndexOf(QualityNames, QualitySettings.names[QualitySettings.GetQualityLevel()]);
            string next = QualityNames[(current + 1) % QualityNames.Length];
            SetQuality(next);
            if (profile != null) profile.quality = next;
            SaveDisplaySettings(owner);
            qualityLabel.text = QualityLabel();
            qualityLabel.transform.parent.name = qualityLabel.text;
        });
        ToggleSetting(W("settings.fps.toggle", "fps表示："), fpsText != null && fpsText.gameObject.activeSelf, value =>
        {
            SetFpsVisible(value);
            if (profile != null) profile.showFps = value;
            SaveDisplaySettings(owner);
        });
    }

    private string QualityLabel()
    {
        string quality = QualitySettings.names[QualitySettings.GetQualityLevel()];
        string label = quality switch
        {
            "Low" => W("settings.quality.low", "低"),
            "Medium" => W("settings.quality.medium", "中"),
            "High" => W("settings.quality.high", "高"),
            _ => quality
        };
        return W("settings.quality.prefix", "画質：") + label;
    }

    private static void SetQuality(string quality)
    {
        int index = Array.IndexOf(QualitySettings.names, quality);
        if (index >= 0 && index != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(index, true);
    }

    private string ResolutionLabel(Vector2Int size) =>
        FormatSettingsText(W("settings.resolution.format", ResolutionFormat), ResolutionFormat, size.x, size.y);

    private static string FormatSettingsText(string format, string fallback, object first, object second)
    {
        try { return string.Format(format, first, second); }
        catch (FormatException) { return string.Format(fallback, first, second); }
    }

    private void ShowResolutions(int first)
    {
        Clear("Resolutions");
        Heading(W("settings.resolution.heading", "解像度"));
        Button(W("menu.ShowSettings.11", "戻る"), BackFromResolutions);
        var modes = DisplayModes();
        var sizes = resolutionsFromOwner ? ExhibitionResolutionChoices(modes, MonitorSize(), defaultDisplaySize) : modes.ToArray();
        if (sizes.Length == 0) sizes = new[] { new Vector2Int(Screen.width, Screen.height) };
        if (first >= sizes.Length) first = 0;
        bool owner = resolutionsFromOwner;
        var profile = owner ? ownerProfile : SettingsStore?.Profile;
        foreach (var size in sizes.Skip(first).Take(ResolutionsPerPage))
        {
            Button(ResolutionLabel(size), () =>
            {
                ChangeDisplay(profile, owner, CurrentFullscreen, size);
                BackFromResolutions();
            });
        }
        if (sizes.Length > ResolutionsPerPage)
        {
            string label = FormatSettingsText(W("settings.resolution.next", NextResolutionPageFormat), NextResolutionPageFormat,
                first / ResolutionsPerPage + 1, (sizes.Length + ResolutionsPerPage - 1) / ResolutionsPerPage);
            Button(label, () => ShowResolutions(first + ResolutionsPerPage));
        }
    }

    private static IEnumerable<Vector2Int> DisplayModes() =>
        Screen.resolutions.Select(mode => new Vector2Int(mode.width, mode.height)).Distinct();

    private static Vector2Int MonitorSize()
    {
        var mode = Screen.currentResolution;
        return mode.width > 0 && mode.height > 0 ? new Vector2Int(mode.width, mode.height) :
            new Vector2Int(Screen.width, Screen.height);
    }

    private static Vector2Int[] ExhibitionResolutionChoices(IEnumerable<Vector2Int> modes,
        Vector2Int monitor, Vector2Int preferredDefault) =>
        new[] { preferredDefault }.Concat(modes
            .Where(size => size.x <= monitor.x && size.y <= monitor.y)).Distinct().ToArray();

    private static Vector2Int WindowSize(Vector2Int size, Vector2Int monitor, IEnumerable<Vector2Int> modes)
    {
        var limit = new Vector2Int((int)((long)monitor.x * 9 / 10), (int)((long)monitor.y * 9 / 10));
        if (size.x <= limit.x && size.y <= limit.y) return size;
        var maximum = Vector2Int.Min(size, limit);
        var smaller = modes.Where(candidate => candidate.x > 0 && candidate.y > 0 &&
                candidate.x <= maximum.x && candidate.y <= maximum.y)
            .OrderByDescending(candidate => (long)candidate.x * monitor.y == (long)candidate.y * monitor.x)
            .ThenByDescending(candidate => (long)candidate.x * candidate.y).FirstOrDefault();
        if (smaller != Vector2Int.zero) return smaller;
        float scale = .85f * Mathf.Min((float)monitor.x / size.x, (float)monitor.y / size.y, 1f);
        return new Vector2Int(Mathf.Max(1, (int)(size.x * scale)), Mathf.Max(1, (int)(size.y * scale)));
    }

    private void BackFromResolutions() => DrawDisplaySettingsPage(resolutionsFromOwner);

    private void DrawDisplaySettingsPage(bool owner)
    {
#if !HOMECOMING_SHARE
        if (owner) { DrawOwnerSettings(); return; }
#endif
        DrawSettings();
    }

    private void ChangeDisplay(CampaignSaveStore.ProfileData profile, bool owner, bool fullscreen, Vector2Int size)
    {
        SetDisplay(fullscreen, size);
        if (profile != null)
        {
            profile.displaySet = true;
            profile.fullscreen = fullscreen;
            profile.width = displaySize.x;
            profile.height = displaySize.y;
            profile.fullscreenWidth = fullscreenSize.x;
            profile.fullscreenHeight = fullscreenSize.y;
            profile.windowWidth = windowSize.x;
            profile.windowHeight = windowSize.y;
        }
        SaveDisplaySettings(owner);
    }

    private void SetDisplay(bool fullscreen, Vector2Int size)
    {
        displayFullscreen = fullscreen;
        if (fullscreen) fullscreenSize = size;
        else
        {
            size = WindowSize(size, MonitorSize(), DisplayModes());
            windowSize = size;
        }
        displaySize = size;
#if !UNITY_EDITOR
        if (BoothMode)
            Screen.SetResolution(size.x, size.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        else
            Screen.SetResolution(size.x, size.y, fullscreen);
#endif
    }

    private void SaveDisplaySettings(bool owner)
    {
        if (owner) { QueueOwnerSave(); FlushOwnerSettings(); }
        else PersistSession();
    }

    private void SetFpsVisible(bool visible)
    {
        if (fpsText == null)
        {
            if (!visible) return;
            var canvas = new GameObject("fps", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 520;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            var background = new GameObject("fps background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            background.transform.SetParent(canvas.transform, false);
            background.color = new Color(0, 0, 0, .62f);
            background.raycastTarget = false;
            var rect = background.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-16, -12);
            rect.sizeDelta = new Vector2(236, 30);
            fpsText = Text(rect, "", 19);
            fpsText.alignment = TextAlignmentOptions.Center;
            fpsText.rectTransform.anchorMin = Vector2.zero;
            fpsText.rectTransform.anchorMax = Vector2.one;
            fpsText.rectTransform.sizeDelta = Vector2.zero;
            fpsFormat = W("settings.fps.format", FpsFormat);
        }
        fpsText.transform.parent.gameObject.SetActive(visible);
        fpsText.gameObject.SetActive(visible);
        fpsText.text = W("settings.fps.wait", "fps 計測中");
        fpsElapsed = fpsWorstFrame = 0;
        fpsFrames = 0;
    }

    private void TickFps()
    {
        if (fpsText == null || !fpsText.isActiveAndEnabled) return;
        float frameDuration = Time.unscaledDeltaTime;
        fpsElapsed += frameDuration;
        fpsWorstFrame = Mathf.Max(fpsWorstFrame, frameDuration);
        fpsFrames++;
        if (fpsElapsed < 1f) return;
        fpsText.text = FormatSettingsText(fpsFormat, FpsFormat, fpsFrames / fpsElapsed, fpsWorstFrame * 1000);
        fpsElapsed = fpsWorstFrame = 0;
        fpsFrames = 0;
    }
}
