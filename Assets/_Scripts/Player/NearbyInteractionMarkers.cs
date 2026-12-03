using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Scene opt-in. Occlusion and distance use the same physical targets as interaction.
public sealed class NearbyInteractionMarkers : MonoBehaviour
{
    [SerializeField] private Camera view;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField, Range(8, 24)] private float size = 18;
    [SerializeField, Min(0)] private float fadeSeconds = .18f;
    [SerializeField, Min(0)] private float floatPixels = 2.5f;
    [SerializeField, Min(.1f)] private float floatPeriod = 2.4f;
    [SerializeField, Range(1, 1.6f)] private float focusScale = 1.25f;
    private InteractionRaycaster raycaster;
    private RectTransform canvasRect;
    private sealed class Marker
    {
        public Interactable target;
        public Collider collider;
        public TMP_Text mark;
        public TMP_Text shadow;
        public bool compact;
        public float alpha, focus;
    }
    private readonly List<Marker> marks = new();
    private void Start()
    {
        raycaster = GetComponent<InteractionRaycaster>();
        var canvasObject = new GameObject("操作対象の▲", typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 15;
        canvasRect = (RectTransform)canvas.transform;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        foreach (var target in root.GetComponentsInChildren<Interactable>(true))
        {
            if (target.ActionType == PlayerAction.PressCall) continue;
            if (target.ActionType == PlayerAction.PressFloor && target.FloorNumber != 8) continue;
            if (target.SoundOnly) continue;
            var collider = target.GetComponent<Collider>();
            if (collider == null) continue;
            var shadow = CreateTriangle(target.name + "_影");
            var mark = CreateTriangle(target.name + "_▲");
            marks.Add(new Marker { target = target, collider = collider, mark = mark, shadow = shadow,
                compact = target.TryGetComponent<EntranceControl>(out var entry) && entry.IsMailbox });
        }
    }

    private TMP_Text CreateTriangle(string name)
    {
        var triangle = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        triangle.transform.SetParent(canvasRect, false);
        triangle.font = font;
        triangle.text = "▲";
        triangle.fontSize = size * 2.15f;
        triangle.alignment = TextAlignmentOptions.Center;
        triangle.raycastTarget = false;
        triangle.rectTransform.sizeDelta = new Vector2(80, 80);
        triangle.gameObject.SetActive(false);
        return triangle;
    }
    private void LateUpdate()
    {
        bool canShow = !DemoSession.BlocksGameplay && !raycaster.EmergencyBlackout;
        foreach (var item in marks)
        {
            bool visible = canShow && item.target != null && item.target.isActiveAndEnabled &&
                item.collider != null && item.collider.enabled && view != null;
            bool available = visible && (!item.target.TryGetComponent<EntranceControl>(out var entrance) || entrance.Available);
            var anchor = visible ? item.target.MarkerAnchor : null;
            Vector3 point = visible ? (anchor != null ? anchor.position : item.collider.bounds.center) : Vector3.zero;
            bool inRange = false;
            if (visible)
            {
                Vector3 direction = point - view.transform.position;
                inRange = direction.magnitude <= raycaster.InteractionDistance;
                visible = Physics.Raycast(view.transform.position, direction.normalized, out var hit,
                        direction.magnitude + .1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    hit.collider.GetComponentInParent<Interactable>() == item.target;
            }
            bool focused = raycaster.CurrentTarget == item.target;
            // Pin to the physical object, never smooth camera tracking (which creates screen-space lag).
            if (visible && anchor == null)
                point += Vector3.up * (item.compact ? 0 : item.collider.bounds.extents.y);
            Vector3 screen = visible ? view.WorldToScreenPoint(point) : Vector3.zero;
            visible &= screen.z > 0 && screen.x >= 0 && screen.x <= Screen.width && screen.y >= 0 && screen.y <= Screen.height;
            // Occlusion, menus and disabled targets hide immediately; proximity/availability fade out.
            if (!visible) { Hide(item); continue; }
            float step = fadeSeconds <= 0 ? 1 : Time.deltaTime / fadeSeconds;
            item.alpha = Mathf.MoveTowards(item.alpha, available && inRange ? 1 : 0, step);
            item.focus = Mathf.MoveTowards(item.focus, focused && available && inRange ? 1 : 0, step);
            item.mark.gameObject.SetActive(item.alpha > 0);
            item.shadow.gameObject.SetActive(item.alpha > 0);
            if (item.alpha <= 0) continue;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
            float bob = Mathf.Sin(Time.time * Mathf.PI * 2 / Mathf.Max(.1f, floatPeriod)) * floatPixels;
            float lift = item.compact ? size : size + 3;
            item.mark.rectTransform.anchoredPosition = local + new Vector2(0, lift + bob * (1 - item.focus * .7f));
            item.mark.transform.localScale = Vector3.one * Mathf.Lerp(1, focusScale, Mathf.SmoothStep(0, 1, item.focus));
            float opacity = Mathf.SmoothStep(0, 1, item.alpha);
            var color = Color.Lerp(new Color(.93f, .94f, .90f, .68f), new Color(1, .94f, .78f, .94f), item.focus);
            color.a *= opacity;
            item.mark.color = color;
            // The silhouette is its own glyph so a fallback font keeps the same edge.
            item.shadow.transform.localScale = item.mark.transform.localScale * 1.26f;
            item.shadow.rectTransform.anchoredPosition = item.mark.rectTransform.anchoredPosition + Vector2.down;
            item.shadow.color = new Color(.025f, .032f, .035f, .88f * opacity);
        }
    }
    private void OnDisable()
    {
        foreach (var item in marks) Hide(item);
    }

    private static void Hide(Marker item)
    {
        item.alpha = 0;
        item.focus = 0;
        if (item.mark != null) item.mark.gameObject.SetActive(false);
        if (item.shadow != null) item.shadow.gameObject.SetActive(false);
    }
}
