using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class DemoSession
{
    [SerializeField] private HomecomingTitle titleShot;
    private bool titleOpening;
    private int titleOpeningFrame;
    private bool titleMousePressed;
    private bool titleDoorsCycling;
    private double titleActivity;
    private GameObject titleSkip;
    private CanvasGroup titleCard;
    private static readonly Color MenuDimmer = new(.018f, .025f, .022f, .96f);
    private static readonly Color TitleInk = new(.93f, .93f, .88f);
    internal const string TitleName = "ドアが閉まります";
    internal const string TitleEnglish = "The Doors Are Closing";
    internal const string TitleSkipHint = "クリック・キーでスキップ";
    private const int TitleWidth = 636, PlatePadding = 34, TitleTextWidth = TitleWidth - PlatePadding * 2;
    private const float TitleFadeSeconds = 1.5f;
    private bool UsesTitleLayout => titleShot != null && page == "Title";

    private void StartTitle()
    {
        if (titleShot == null)
        {
            ShowTitle();
            return;
        }

        Clear("Title");
        titleShot.BeginShot(view);
        ShowTitleMenu();
        titleOpening = true;
        titleOpeningFrame = Time.frameCount;
        titleMousePressed = false;
        titleCard.interactable = false;
        titleCard.blocksRaycasts = false;
        SetTitleFade(0f);
        if (titleSkip == null) CreateTitleSkip();
        titleSkip.SetActive(true);
    }

    private void ShowTitle()
    {
        Clear("Title");
        if (reloadFailed)
        {
            Heading(W("menu.ShowTitle.1", TitleName));
            Copy(W("menu.Restart.error", "読み込みに失敗しました。再読み込みをお試しください。"));
            Button(W("menu.Restart.retry", "再読み込み"), Restart);
            Button(W("menu.ShowTitle.5", "設定"), ShowSettings);
            if (exhibition == null) Button(W("menu.ShowTitle.6", "終了"), Quit);
            return;
        }
        if (titleShot == null)
        {
            Heading(W("menu.ShowTitle.1", TitleName));
            if (opening == null) Copy(W("menu.ShowTitle.2", "あなたの自宅は８階です。\nまずは普段どおりに帰り、廊下の様子を覚えてください。\n\n乗る前に、エレベーター横の注意書きをご確認ください。"));
            ShowTitleButtons();
            return;
        }

        ShowTitleMenu();
    }

    private void CreateTitleSkip()
    {
        titleSkip = new GameObject("タイトル演出をスキップ", typeof(RectTransform), typeof(Image), typeof(Button));
        var hitArea = (RectTransform)titleSkip.transform;
        hitArea.SetParent(overlay.transform, false);
        hitArea.anchorMin = Vector2.zero;
        hitArea.anchorMax = Vector2.one;
        hitArea.sizeDelta = Vector2.zero;
        titleSkip.GetComponent<Image>().color = Color.clear;
        var button = titleSkip.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => { if (titleMousePressed) FinishTitleOpening(); });

        var hint = Text(hitArea, W("menu.ShowTitle.skip", TitleSkipHint), 21);
        hint.alignment = TextAlignmentOptions.BottomRight;
        hint.color = new Color(.88f, .89f, .84f, .85f);
        var rect = hint.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.right;
        rect.pivot = Vector2.right;
        rect.sizeDelta = new Vector2(420, 32);
        rect.anchoredPosition = new Vector2(-50, 34);
    }

    private void TickTitleOpening()
    {
        // A held key has no new press edge. Ignore the frame that opened the shot.
        if (Time.frameCount > titleOpeningFrame)
        {
            if (Mouse.current?.leftButton.wasPressedThisFrame == true) titleMousePressed = true;
            if (!titleCard.interactable && AnyKeyPressed(Keyboard.current))
            {
                FinishTitleOpening();
                return;
            }
        }

        if (titleShot.AdvanceShot())
        {
            FinishTitleOpening();
            return;
        }

        float alpha = Mathf.Clamp01(titleShot.SecondsSinceClosingStarted / TitleFadeSeconds);
        SetTitleFade(alpha);
        if (alpha >= 1f && !titleCard.interactable) EnableTitleButtons();
    }

    private void FinishTitleOpening()
    {
        if (!titleOpening) return;
        titleShot.FinishShot();
        titleOpening = false;
        titleActivity = Time.unscaledTimeAsDouble;
        SetTitleFade(1f);
        EnableTitleButtons();
    }

    private void EnableTitleButtons()
    {
        titleSkip.SetActive(false);
        titleCard.interactable = true;
        titleCard.blocksRaycasts = true;
    }

    private void SetTitleFade(float alpha)
    {
        titleCard.alpha = alpha;
        dimmer.color = new Color(.008f, .012f, .012f, Mathf.Lerp(.08f, .18f, alpha));
    }

    private void ShowTitleMenu()
    {
        titleActivity = Time.unscaledTimeAsDouble;
        if (titleCard == null) titleCard = copyScroll.gameObject.AddComponent<CanvasGroup>();
        SetTitleFade(1f);

        var viewport = copyScroll.viewport;
        viewport.anchorMin = viewport.anchorMax = new Vector2(.236f, .5f);
        viewport.sizeDelta = new Vector2(TitleWidth, 690);
        copyScroll.gameObject.SetActive(true);
        var layout = panel.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(PlatePadding, PlatePadding, 28, 28);
        layout.spacing = 8f;
        panel.GetComponent<LayoutElement>().minHeight = 560;
        CreateTitlePlate();

        var name = TitleLabel(W("menu.ShowTitle.1", TitleName), 60f, 76f);
        name.fontStyle = FontStyles.Bold;
        name.enableAutoSizing = true;
        name.fontSizeMin = 36f;
        name.fontSizeMax = 60f;
        var english = W("menu.ShowTitle.english", TitleEnglish);
        if (!string.IsNullOrWhiteSpace(english))
        {
            var subtitle = TitleLabel(english, 23f, 32f);
            subtitle.characterSpacing = 6f;
            subtitle.color = new Color(.72f, .74f, .69f);
        }
        TitleRule();
        ShowTitleButtons();
        TitleRule();
        var instructions = TitleLabel(TitleInstructions(), 22f, 64f);
        instructions.color = new Color(.76f, .78f, .73f);
    }

    private void TickTitleDoors(double now, bool activity)
    {
        if (page != "Title" || titleShot == null || reloadFailed) return;
        if (activity) titleActivity = now;
        if (titleDoorsCycling)
        {
            if (titleShot.AdvanceShot()) titleDoorsCycling = false;
        }
        else if (now - titleActivity >= exhibition.TitleIdleSeconds)
        {
            titleActivity = now;
            titleDoorsCycling = true;
            titleShot.StartDoorAnimation(1.45f);
        }
    }

    private void CreateTitlePlate()
    {
        var plate = new GameObject("タイトルの板", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var rect = (RectTransform)plate.transform;
        rect.SetParent(panel, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        plate.GetComponent<LayoutElement>().ignoreLayout = true;
        var image = plate.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = new Color(.055f, .064f, .062f, .985f);
    }

    private string TitleInstructions() => W("menu.ShowTitle.3", "WASD：移動　Shift：走る　マウス：視点\n左クリック：操作　Esc：一時停止");

    private void ShowTitleButtons()
    {
        if (!UsesTitleLayout) Copy(TitleInstructions(), 24);
        if (save == null || save.Available) Button(W("menu.ShowTitle.4", "はじめる"), Begin);
        if (save != null) PersistentTitle();
        Button(W("menu.ShowTitle.5", "設定"), ShowSettings);
        if (exhibition == null) Button(W("menu.ShowTitle.6", "終了"), Quit);
    }

    private TMP_Text TitleLabel(string value, float size, float height)
    {
        var text = Text(panel, value, size);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = TitleInk;
        text.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return text;
    }

    private void TitleRule()
    {
        var line = new GameObject("区切り線", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        line.transform.SetParent(panel, false);
        var image = line.GetComponent<Image>();
        image.color = new Color(.58f, .60f, .54f, .68f);
        image.raycastTarget = false;
        line.GetComponent<LayoutElement>().preferredHeight = 1;
    }

    private static void StyleTitleButton(Button button, TMP_Text text)
    {
        button.targetGraphic.color = new Color(.18f, .205f, .195f);
        var colors = button.colors;
        colors.highlightedColor = new Color(.93f, 1f, .89f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = colors.normalColor;
        colors.colorMultiplier = 1.22f;
        button.colors = colors;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.margin = new Vector4(17, 0, 17, 0);
        text.color = TitleInk;
    }

    private void ResetTitleLayout()
    {
        titleOpening = false;
        if (titleCard != null)
        {
            titleCard.alpha = 1f;
            titleCard.interactable = true;
            titleCard.blocksRaycasts = true;
        }
        if (titleDoorsCycling)
        {
            titleShot.FinishShot();
            titleDoorsCycling = false;
        }
        if (titleSkip != null) titleSkip.SetActive(false);
        dimmer.color = MenuDimmer;
        copyScroll.gameObject.SetActive(true);
        var viewport = copyScroll.viewport;
        viewport.anchorMin = viewport.anchorMax = new Vector2(.5f, .5f);
        viewport.sizeDelta = new Vector2(820, 960);
        var layout = panel.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset();
        layout.spacing = 16f;
        panel.GetComponent<LayoutElement>().minHeight = 960;
    }
}
