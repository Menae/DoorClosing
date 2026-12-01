using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class HomecomingPresentation : MonoBehaviour
{
    [Header("本編の開始・夜のつなぎ")]
    [SerializeField, Min(0)] private float fadeInSeconds = 1.1f;
    [SerializeField, Min(0)] private float nightBlackSeconds = 2f;
    [SerializeField] private Transform followingNightStart;
    private Image cover;
    private TMP_Text nightTitle, nightObjective;
    internal void PrepareFollowingNight(NormalJourneyController journey)
    {
        if (followingNightStart != null) journey.SetNightStartPose(followingNightStart.position, followingNightStart.rotation);
    }
    internal void Cover()
    {
        if (cover == null)
        {
            var go = new GameObject("夜の暗転", typeof(RectTransform), typeof(Canvas), typeof(Image));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 490;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            cover = go.GetComponent<Image>(); cover.raycastTarget = false;
        }
        cover.gameObject.SetActive(true); cover.color = Color.black;
    }
    internal IEnumerator ShowNightTitle(string title, TMP_FontAsset font, string objective = null, float? seconds = null)
    {
        Cover();
        if (nightTitle == null)
        {
            nightTitle = new GameObject("夜の区切り", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            nightTitle.transform.SetParent(cover.transform, false);
            nightTitle.rectTransform.sizeDelta = new Vector2(600, 120);
            nightTitle.alignment = TextAlignmentOptions.Center;
            nightTitle.fontSize = 38;
            nightTitle.raycastTarget = false;
            nightTitle.font = font;
        }
        nightTitle.text = title;
        nightTitle.rectTransform.anchoredPosition = objective == null ? Vector2.zero : new Vector2(0, 32);
        nightTitle.gameObject.SetActive(true);
        if (objective != null)
        {
            if (nightObjective == null)
            {
                nightObjective = new GameObject("展示版の目的", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                nightObjective.transform.SetParent(cover.transform, false);
                nightObjective.rectTransform.sizeDelta = new Vector2(1200, 80);
                nightObjective.rectTransform.anchoredPosition = new Vector2(0, -44);
                nightObjective.alignment = TextAlignmentOptions.Center;
                nightObjective.fontSize = 32;
                nightObjective.raycastTarget = false;
                nightObjective.font = font;
            }
            nightObjective.text = objective;
            nightObjective.gameObject.SetActive(true);
        }
        yield return new WaitForSeconds(seconds ?? nightBlackSeconds);
        nightTitle.gameObject.SetActive(false);
        if (nightObjective != null) nightObjective.gameObject.SetActive(false);
    }
    internal IEnumerator Reveal()
    {
        Cover();
        float elapsed = 0;
        while (elapsed < fadeInSeconds)
        {
            elapsed += Time.deltaTime;
            cover.color = new Color(0, 0, 0, 1 - Mathf.Clamp01(elapsed / fadeInSeconds));
            yield return null;
        }
        cover.gameObject.SetActive(false);
    }
}
