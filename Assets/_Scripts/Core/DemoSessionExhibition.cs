using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class DemoSession
{
    [SerializeField] private EditableNotice exhibitionNotice;
    [SerializeField] private EntranceAccessController exhibitionEntrance;
    [SerializeField] private Light exhibitionCallLight, exhibitionHomeLight;
    private HomecomingExhibition exhibition;
    private bool BoothMode =>
#if HOMECOMING_SHARE
        false;
#else
        exhibition != null;
#endif
    private CampaignSaveStore exhibitionStore;
    private CampaignSaveStore.ProfileData ownerProfile;
    private double ownerSaveAt = -1;
#if !HOMECOMING_SHARE
    private double ownerHoldStarted = -1;
    private static bool ownerQuitRequested;
#endif
    private TMP_Text ownerSaveWarning;
    private bool visitorSettingsChanged;
#if !HOMECOMING_SHARE
    private GameObject idleWarning;
#endif
    private double lastActivity, clearStarted;
    private enum IntroductionHint { None, Call, Home }
    private IntroductionHint pendingHint, visibleHint;
    private float hintElapsed;
    private Light hintLight;
    private float hintLightIntensity;
    private const float OwnerIdleSeconds = 60f;
    private bool IsOwnerPage => page is "ExhibitionOwner" or "ExhibitionQuit" ||
        (page == "Resolutions" && resolutionsFromOwner);

#if UNITY_EDITOR
    internal static string TestExhibitionSettingsDirectory;
    internal static void ResetExhibitionSettingsForTests()
    {
        TestExhibitionSettingsDirectory = null;
#if !HOMECOMING_SHARE
        ownerQuitRequested = false;
#endif
    }
#endif

#if (HOMECOMING_EXHIBITION || HOMECOMING_SHARE) && !UNITY_EDITOR
    private static readonly bool ExhibitionMuted = Array.IndexOf(Environment.GetCommandLineArgs(), "-mute") >= 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyStartupMute()
    {
        if (ExhibitionMuted) AudioListener.volume = 0f;
    }
#else
    private const bool ExhibitionMuted = false;
#endif

#if HOMECOMING_EXHIBITION && !HOMECOMING_SHARE && !UNITY_EDITOR
    private const string QuitMarkerArgument = "-exhibition-quit-marker";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterExhibitionQuitGuard()
    {
        Application.wantsToQuit += AllowExhibitionQuit;
        Application.quitting += WriteExhibitionQuitMarker;
    }

    private static void WriteExhibitionQuitMarker()
    {
        if (!AllowExhibitionQuit()) return;
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, QuitMarkerArgument);
        if (index < 0 || index + 1 >= args.Length) return;
        try
        {
            using var marker = new FileStream(args[index + 1], FileMode.CreateNew, FileAccess.Write);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            Debug.LogWarning("[Exhibition] Could not notify the launcher: " + ex.Message);
        }
    }
#endif

#if !HOMECOMING_SHARE
    private static bool AllowExhibitionQuit() => ownerQuitRequested;

    private void InitializeExhibitionSettings()
    {
        var defaults = CampaignSaveStore.ProfileData.Defaults(fov);
        defaults.volume = .8f;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        defaults.displaySet = defaults.fullscreen = true;
        defaults.width = HomecomingExhibition.MacWidth;
        defaults.height = HomecomingExhibition.MacHeight;
        defaults.quality = "High";
#endif
#if UNITY_EDITOR
        string directory = TestExhibitionSettingsDirectory;
#else
        string directory = Path.Combine(Application.persistentDataPath, "Exhibition");
#endif
        if (directory != null) exhibitionStore = new CampaignSaveStore(directory, defaults);
        ownerProfile = exhibitionStore?.Profile ?? defaults;
        RestoreOwnerSettings();
    }

    private void RestoreOwnerSettings()
    {
        ApplyVisitorSettings(ownerProfile);
        ApplyDisplaySettings(ownerProfile);
        visitorSettingsChanged = false;
    }

    private void DrawOwnerSettings()
    {
        Clear("ExhibitionOwner");
        Heading(W("exhibition.owner.heading", "持ち主の設定"));
        AddDisplayControls(true);
        AddSensitivity(true);
        AddBrightnessAndVolume(true);
        ownerSaveWarning = null;
        ShowOwnerSaveWarning();
        Button(W("menu.ShowSettings.11", "戻る"), CloseOwnerSettings);
        Button(W("exhibition.owner.quit", "終了"), ConfirmExhibitionQuit);
    }
#endif

    private void ShowOwnerSaveWarning()
    {
        if (exhibitionStore?.Error == null || page != "ExhibitionOwner" || ownerSaveWarning != null) return;
        ownerSaveWarning = Copy(W("exhibition.owner.saveError", "持ち主の設定を保存できません。保存先を確認してください。"), 21);
    }

    private void QueueOwnerSave() => ownerSaveAt = Time.unscaledTimeAsDouble + .35;

    private void FlushOwnerSettings()
    {
        if (ownerSaveAt < 0) return;
        ownerSaveAt = -1;
        exhibitionStore?.SaveProfile();
        ShowOwnerSaveWarning();
    }

#if !HOMECOMING_SHARE
    private void CloseOwnerSettings()
    {
        FlushOwnerSettings();
        SetIdleWarning(false);
        ShowTitle();
    }

    private void ConfirmExhibitionQuit()
    {
        Clear("ExhibitionQuit");
        Heading(W("exhibition.owner.quitPrompt", "本当に終了しますか？"));
        Button(W("exhibition.owner.quitConfirm", "終了する"), RequestExhibitionQuit);
        Button(W("menu.ShowSettings.11", "戻る"), DrawOwnerSettings);
    }

    private void RequestExhibitionQuit()
    {
        if (page != "ExhibitionQuit") return;
        FlushOwnerSettings();
        ownerQuitRequested = true;
#if !UNITY_EDITOR
        Application.Quit();
#endif
    }
#endif

    private void ShowExhibitionNotice()
    {
        if (exhibitionNotice == null) return;
        var copy = W("exhibition.notice.arrival", "表示が「8」で、廊下がいつもどおりのときだけ降りてください。\n\n" +
            "表示や廊下が違うときは、身体をかごの中に戻して「閉」を押してください。");
        foreach (var encounter in campaign.ExhibitionEncounters)
        {
            if (encounter.Category != AnomalyCategory.Hijack) continue;
            copy += "\n\n" + W("exhibition.notice.runaway", "かごの様子がおかしくなったら「非常停止」を押してください。");
            break;
        }
        exhibitionNotice.ShowOverride(W("exhibition.notice.heading", "お降りの際のお願い"), copy, .22f);
    }

    private void ShowExhibitionClear()
    {
        completed = true;
        run.HideClearMessage();
        SetIdleWarning(false);
        SetMenu(true);
        Clear("ExhibitionClear");
        dimmer.color = Color.black;
        Heading(W("exhibition.clear.heading", "クリア！"));
        Copy(W("exhibition.clear.body", "感想をお願いします！"));
        clearStarted = Time.unscaledTimeAsDouble;
    }

    private bool TickExhibition()
    {
#if HOMECOMING_SHARE
        if (page != "ExhibitionClear") return false;
#endif
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        bool mousePress = mouse != null && (mouse.leftButton.wasPressedThisFrame ||
            mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame ||
            mouse.forwardButton.wasPressedThisFrame || mouse.backButton.wasPressedThisFrame);
        double now = Time.unscaledTimeAsDouble;
#if !HOMECOMING_SHARE
        bool activity = (keyboard != null && (keyboard.anyKey.isPressed || keyboard.anyKey.wasPressedThisFrame)) ||
            mousePress || (mouse != null && (mouse.delta.ReadValue() != Vector2.zero ||
                mouse.scroll.ReadValue() != Vector2.zero));
        TickTitleDoors(now, activity);
        if (ownerSaveAt >= 0 && now >= ownerSaveAt) FlushOwnerSettings();
        if (page == "Title" && keyboard != null && keyboard.shiftKey.isPressed && keyboard.oKey.isPressed)
        {
            if (ownerHoldStarted < 0) ownerHoldStarted = now;
            if (now - ownerHoldStarted >= 2)
            {
                RestoreOwnerSettings();
                lastActivity = now;
                DrawOwnerSettings();
                ownerHoldStarted = -1;
                return true;
            }
        }
        else ownerHoldStarted = -1;
#endif

        if (page == "ExhibitionClear")
        {
            double elapsed = now - clearStarted;
            if (elapsed >= exhibition.ClearSeconds ||
                (elapsed >= exhibition.ClearInputDelay && (mousePress || AnyKeyPressed(keyboard))))
                Restart();
            return true;
        }
#if !HOMECOMING_SHARE
        if (page == "Title" && !visitorSettingsChanged) return false;

        if (activity) lastActivity = now;

        double idle = now - lastActivity;
        bool ownerPage = IsOwnerPage;
        float timeout = ownerPage ? OwnerIdleSeconds : exhibition.IdleSeconds;
        if (idle >= timeout)
        {
            if (ownerPage) CloseOwnerSettings();
            else if (page == "Title") RestoreOwnerSettings();
            else if (page == "Settings" && settingsFromTitle)
            {
                RestoreOwnerSettings();
                ShowPrevious();
            }
            else Restart();
            return true;
        }
        SetIdleWarning(page != "Title" && exhibition.IdleWarningSeconds > 0 &&
            idle >= timeout - Mathf.Min(exhibition.IdleWarningSeconds, timeout));
#endif
        return false;
    }

    private IntroductionHint FindIntroductionHint()
    {
        if (!exhibitionEntrance.DoorOpen) return IntroductionHint.None;
        if (journey.State == NormalJourneyController.JourneyState.WaitingForCall) return IntroductionHint.Call;
        if (journey.State == NormalJourneyController.JourneyState.Arrived && exhibitionHomeLight != null &&
            Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z),
                new Vector2(exhibitionHomeLight.transform.position.x, exhibitionHomeLight.transform.position.z)) > 1.9f)
            return IntroductionHint.Home;
        return IntroductionHint.None;
    }

    private void TickIntroductionHint()
    {
        if (exhibition == null || !introduction || campaign == null || campaign.CurrentNight != 0 ||
            transition || menuOpen || exhibitionEntrance == null) return;
        var next = FindIntroductionHint();
        if (next != pendingHint)
        {
            SetIntroductionHint(IntroductionHint.None);
            pendingHint = next;
            hintElapsed = 0;
        }
        if (next == IntroductionHint.None) return;
        hintElapsed += Time.deltaTime;
        float hintSeconds = exhibition.IntroductionHintSeconds;
        if (hintElapsed < hintSeconds) return;
        SetIntroductionHint(next);
        if (hintLight != null)
        {
            float phase = (hintElapsed - hintSeconds) * (2 * Mathf.PI / 3f);
            hintLight.intensity = hintLightIntensity * (.65f - .35f * Mathf.Cos(phase));
        }
    }

    private void SetIntroductionHint(IntroductionHint next)
    {
        if (next == visibleHint) return;
        if (hintLight != null)
        {
            hintLight.enabled = false;
            hintLight.intensity = hintLightIntensity;
        }
        visibleHint = next;
        hintLight = next switch
        {
            IntroductionHint.Call => exhibitionCallLight,
            IntroductionHint.Home => exhibitionHomeLight,
            _ => null
        };
        if (hintLight != null)
        {
            hintLightIntensity = hintLight.intensity;
            hintLight.enabled = true;
        }
    }

    private static bool AnyKeyPressed(Keyboard keyboard)
    {
        if (keyboard == null) return false;
        foreach (var key in keyboard.allKeys)
            if (key.wasPressedThisFrame) return true;
        return false;
    }

    partial void SetIdleWarning(bool visible);

#if !HOMECOMING_SHARE
    partial void SetIdleWarning(bool visible)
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
#endif
}
