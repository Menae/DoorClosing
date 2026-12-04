#if UNITY_EDITOR
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class DemoSession
{
    private static readonly (string asset, string label)[] PreviewChoices =
    {
        ("lure_blackout", "夜景がない"), ("lure_daylight", "昼"), ("lure_snow", "雪"),
        ("hijack", "暴走"), ("hijack_space", "天井"), ("other_home_5", "別階の自宅5階"),
        ("other_home_3", "別階の自宅3階"), ("lure", "柱"), ("lure_wet", "濡れた廊下")
    };

    private GameObject previewPicker, previousUiSelection;
    private TMP_Text previewStatus;
    private float previewTimeScale;
    private double previewOpenedAt;
    private CursorLockMode previewCursorLock;
    private bool previewCursorVisible, previewAudioPause, previousOverlay, previousScroll;
    internal static bool PreviewPickerOpen => instance != null && instance.previewPicker != null &&
        instance.previewPicker.activeSelf;

    private bool TickPreviewPicker()
    {
        if (exhibition == null) return false;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.uKey.wasPressedThisFrame)
        {
            if (PreviewPickerOpen) ClosePreviewPicker();
            else OpenPreviewPicker();
            blockedFrame = Time.frameCount + 1;
            return true;
        }
        if (!PreviewPickerOpen) return false;
        blockedFrame = Time.frameCount + 1;
        if (keyboard == null) return true;
        if (keyboard.digit0Key.wasPressedThisFrame) SelectPreview(null);
        for (int i = 0; i < PreviewChoices.Length; i++)
            if (keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                SelectPreview(exhibition.FindPreviewCandidate(PreviewChoices[i].asset));
        return true;
    }

    private void OpenPreviewPicker()
    {
        previewTimeScale = Time.timeScale;
        previewAudioPause = AudioListener.pause;
        previewCursorLock = Cursor.lockState;
        previewCursorVisible = Cursor.visible;
        previousOverlay = overlay.activeSelf;
        previousScroll = copyScroll.gameObject.activeSelf;
        previousUiSelection = EventSystem.current?.currentSelectedGameObject;
        previewOpenedAt = Time.unscaledTimeAsDouble;

        Time.timeScale = 0;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EventSystem.current?.SetSelectedGameObject(null);
        copyScroll.gameObject.SetActive(false);
        overlay.SetActive(true);
        if (previewPicker == null) CreatePreviewPicker();
        previewPicker.SetActive(true);
        RefreshPreviewStatus();
    }

    private void ClosePreviewPicker()
    {
        previewPicker.SetActive(false);
        copyScroll.gameObject.SetActive(previousScroll);
        overlay.SetActive(previousOverlay);
        EventSystem.current?.SetSelectedGameObject(previousUiSelection);
        Time.timeScale = previewTimeScale;
        AudioListener.pause = previewAudioPause;
        Cursor.lockState = previewCursorLock;
        Cursor.visible = previewCursorVisible;
        lastActivity = titleActivity = Time.unscaledTimeAsDouble;
        if (page == "ExhibitionClear") clearStarted += lastActivity - previewOpenedAt;
    }

    private void CreatePreviewPicker()
    {
        previewPicker = new GameObject("展示プレビューの怪異選択", typeof(RectTransform), typeof(VerticalLayoutGroup));
        var rect = (RectTransform)previewPicker.transform;
        rect.SetParent(overlay.transform, false);
        rect.sizeDelta = new Vector2(820, 880);
        var layout = previewPicker.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 7;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childForceExpandHeight = false;
        layout.childControlHeight = layout.childControlWidth = true;

        previewStatus = Text(rect, "次の怪異", 26);
        previewStatus.alignment = TextAlignmentOptions.Center;
        previewStatus.gameObject.AddComponent<LayoutElement>().preferredHeight = 160;
        for (int i = 0; i < PreviewChoices.Length; i++)
        {
            var choice = PreviewChoices[i];
            AddChoice($"{i + 1}　{choice.label}", exhibition.FindPreviewCandidate(choice.asset));
        }
        AddChoice("0　選ばない（抽選のまま）", null);

        void AddChoice(string label, BeatDefinition beat)
        {
            var row = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(rect, false);
            row.GetComponent<Image>().color = new Color(.14f, .18f, .16f);
            row.GetComponent<LayoutElement>().preferredHeight = 48;
            row.GetComponent<Button>().onClick.AddListener(() => SelectPreview(beat));
            var caption = Text(row.transform, label, 26);
            caption.alignment = TextAlignmentOptions.Center;
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.sizeDelta = Vector2.zero;
        }
    }

    private void SelectPreview(BeatDefinition beat)
    {
        campaign.PreviewSelection = beat;
        RefreshPreviewStatus();
    }

    private void RefreshPreviewStatus()
    {
        var remaining = campaign.PreviewSchedule(out string note);
        var labels = remaining.ConvertAll(beat => beat == null ? "帰宅" : PreviewName(beat));
        labels.Add("帰宅");
        previewStatus.text = $"{GameTextCollection.NightName(this, campaign.CurrentNight)}　（Uで閉じる）\n" +
            $"残りの予定　{string.Join(" → ", labels)}\n予約　{PreviewName(campaign.PreviewSelection)}" +
            (note == null ? "" : "\n" + note);
    }

    private static string PreviewName(BeatDefinition beat)
    {
        if (beat == null) return "選ばない（抽選のまま）";
        foreach (var choice in PreviewChoices)
            if (choice.asset == beat.name) return choice.label;
        return beat.DebugLabel;
    }
}
#endif
