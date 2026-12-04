using System.Collections;
using UnityEngine;

public class Interactable : MonoBehaviour
{
    private enum Feedback { None, RejectedButton, LockedDoor }

    [Header("Action")]
    [SerializeField] private PlayerAction actionType = PlayerAction.None;
    [SerializeField] private int floorNumber = -1;
    [SerializeField] private Feedback clickFeedback;
    [SerializeField, AudioLabel("操作音"), Tooltip("押下・拒否・施錠の応答音。操作を受け付けたボタンは小さなクリック音を鳴らす。")]
    private AudioClip feedbackSound;

    [Header("Hover Highlight")]
    [SerializeField] private Renderer[] targetRenderers;
    [SerializeField] private Color hoverColor = Color.white;
    [SerializeField, Min(0f)] private float hoverEmissionIntensity = 1.5f;
    [SerializeField] private bool highlightOnHover = true;
    [SerializeField] private Transform markerAnchor;
    [SerializeField] private Renderer pressLampRim;

    private Material[] runtimeMaterials;
    private Color[] originalColors;
    private Color[] originalEmissionColors;
    private bool isHovered;
    private Material unlitRim, litRim;
    private Coroutine pressFlash;
    private AudioSource feedbackAudio;

    public PlayerAction ActionType => actionType;
    public int FloorNumber => floorNumber;
    internal Transform MarkerAnchor => markerAnchor;
    internal bool SoundOnly => clickFeedback != Feedback.None;

    private void Awake()
    {
        if (highlightOnHover && !SoundOnly) CacheMaterials();
        if (pressLampRim != null)
        {
            unlitRim = pressLampRim.sharedMaterial;
            litRim = DestinationButtonLamp.CreateLitMaterial();
        }
    }

    internal void PlayAcceptedClick()
    {
        if (feedbackSound != null && !SoundOnly) PlayClickFeedback();
    }

    internal void PlayClickFeedback()
    {
        if (feedbackAudio == null)
        {
            var sound = new GameObject("操作の応答音");
            sound.transform.SetParent(transform, false);
            if (TryGetComponent<Collider>(out var collider)) sound.transform.position = collider.bounds.center;
            feedbackAudio = sound.AddComponent<AudioSource>();
            feedbackAudio.playOnAwake = false;
            feedbackAudio.spatialBlend = 1;
            feedbackAudio.minDistance = 1;
            feedbackAudio.maxDistance = 5;
            var tuning = !SoundOnly ? FindFirstObjectByType<ElevatorTuning>() : null;
            feedbackAudio.volume = tuning != null ? tuning.ボタンの受け付け音 :
                clickFeedback == Feedback.RejectedButton ? .11f : .15f;
            feedbackAudio.clip = feedbackSound;
            if (feedbackAudio.clip == null && SoundOnly)
                feedbackAudio.clip = clickFeedback == Feedback.RejectedButton
                    ? GeneratedTone.CreateRejectedPress() : GeneratedTone.CreateLockedDoorRattle();
        }
        feedbackAudio.Play();
    }

    private void Reset()
    {
        targetRenderers = GetComponentsInChildren<Renderer>();
    }

    public void SetHovered(bool hovered)
    {
        if (isHovered == hovered)
        {
            return;
        }

        isHovered = hovered;
        ApplyHoverState();
    }

    internal void SetPressLamp(bool pressed)
    {
        if (pressLampRim != null && litRim != null)
            pressLampRim.sharedMaterial = pressed ? litRim : unlitRim;
    }

    internal void FlashPress()
    {
        if (actionType != PlayerAction.PressEmergencyStop) return;
        if (pressFlash != null) StopCoroutine(pressFlash);
        pressFlash = StartCoroutine(ClearPressFlash());
        ApplyHoverState();
    }

    private IEnumerator ClearPressFlash()
    {
        yield return new WaitForSeconds(.18f);
        pressFlash = null;
        ApplyHoverState();
    }

    private void OnDisable()
    {
        SetPressLamp(false);
        SetHovered(false);
        if (pressFlash == null) return;
        StopCoroutine(pressFlash);
        pressFlash = null;
        ApplyHoverState();
    }

    private void OnDestroy()
    {
        if (feedbackAudio != null && feedbackAudio.clip != null && feedbackAudio.clip != feedbackSound) Destroy(feedbackAudio.clip);
        if (litRim != null) Destroy(litRim);
        if (runtimeMaterials == null) return;
        foreach (var material in runtimeMaterials)
            if (material != null) Destroy(material);
    }

    private void CacheMaterials()
    {
        if (targetRenderers == null || targetRenderers.Length == 0)
        {
            targetRenderers = GetComponentsInChildren<Renderer>();
        }

        int materialCount = 0;
        for (int i = 0; i < targetRenderers.Length; i++)
        {
            if (targetRenderers[i] != null)
            {
                materialCount += targetRenderers[i].materials.Length;
            }
        }

        runtimeMaterials = new Material[materialCount];
        originalColors = new Color[materialCount];
        originalEmissionColors = new Color[materialCount];

        int index = 0;
        for (int i = 0; i < targetRenderers.Length; i++)
        {
            if (targetRenderers[i] == null)
            {
                continue;
            }

            Material[] materials = targetRenderers[i].materials;
            for (int j = 0; j < materials.Length; j++)
            {
                Material material = materials[j];
                runtimeMaterials[index] = material;
                originalColors[index] = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                originalEmissionColors[index] = material.HasProperty("_EmissionColor") ? material.GetColor("_EmissionColor") : Color.black;
                index++;
            }
        }
    }

    private void ApplyHoverState()
    {
        if (runtimeMaterials == null)
        {
            return;
        }

        for (int i = 0; i < runtimeMaterials.Length; i++)
        {
            Material material = runtimeMaterials[i];
            if (material == null)
            {
                continue;
            }

            if (pressFlash != null || isHovered)
            {
                Color surface = pressFlash != null ? new Color(1f, .35f, .18f) : hoverColor;
                SetMaterialColor(material, surface);

                if (material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    Color emission = pressFlash != null ? surface * 1.6f :
                        actionType == PlayerAction.PressEmergencyStop ? originalEmissionColors[i] : surface * hoverEmissionIntensity;
                    material.SetColor("_EmissionColor", emission);
                }
            }
            else
            {
                SetMaterialColor(material, originalColors[i]);

                if (material.HasProperty("_EmissionColor"))
                {
                    material.SetColor("_EmissionColor", originalEmissionColors[i]);
                }
            }
        }
    }

    private static void SetMaterialColor(Material material, Color color)
    {
        if (material.HasProperty("_BaseColor"))
        {
            material.SetColor("_BaseColor", color);
            return;
        }

        if (material.HasProperty("_Color"))
        {
            material.SetColor("_Color", color);
        }
    }
}
