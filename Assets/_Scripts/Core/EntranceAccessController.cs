using System.Collections;
using TMPro;
using UnityEngine;

public sealed class EntranceAccessController : MonoBehaviour
{
    [Header("入口の設定")]
    [SerializeField] private TMP_Text display;
    [SerializeField] private Transform leftDoor, rightDoor, mailboxLid;
    [SerializeField, Min(.1f)] private float doorSeconds = 1.6f;
    [SerializeField, Min(0f)] private float doorTravel = 1.08f;
    [SerializeField, Range(0, 1)] private float keyVolume = .035f;
    [SerializeField, AudioLabel("操作盤の受け付け音"), Tooltip("入口の操作盤が入力を受け付けたときの短い電子音。")]
    private AudioClip keySound;
    [SerializeField, AudioLabel("操作盤の拒否音")] private AudioClip rejectedSound;
    [SerializeField, Range(0, 1)] private float rejectedVolume = .11f;
    [SerializeField, AudioLabel("ガラス扉の開閉音"), Tooltip("入口の自動扉のレールとモーター。")]
    private AudioClip doorSound;
    [SerializeField, AudioLabel("郵便受けのふた"), Tooltip("805のふたを開けたときの金属音。")]
    private AudioClip mailboxSound;
    [SerializeField, Tooltip("郵便受けのふたの位置に置いた音源。")]
    private AudioSource mailboxSpeaker;
    [SerializeField, Tooltip("自動扉の中央に置いた駆動音の音源。")]
    private AudioSource doorSpeaker;
    [SerializeField, Range(0, 1)] private float doorVolume = .025f;
    [SerializeField, Range(0, 1)] private float exhibitionDoorVolume = .12f;
    private AudioSource audioSource;
    private AudioClip generatedKeySound;
    private AudioClip generatedRejectedSound;
    public bool MailboxInspected { get; private set; }
    public bool Unlocked { get; private set; }
    public bool DoorOpen { get; private set; }

    private void Awake()
    {
        var soundObject = new GameObject("オートロック操作音");
        soundObject.transform.SetParent(transform, false);
        if (display != null) soundObject.transform.position = display.transform.position;
        audioSource = soundObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false; audioSource.spatialBlend = 1;
        audioSource.minDistance = 1; audioSource.maxDistance = 5;
        if (keySound == null) keySound = generatedKeySound = GeneratedTone.CreateEntranceAcknowledgement();
        if (rejectedSound == null) rejectedSound = generatedRejectedSound = GeneratedTone.CreateRejectedPress();
        Draw("---", new Color(.55f, .67f, .64f));
    }

    internal bool CanUse(EntranceControl.Kind kind) =>
        kind == EntranceControl.Kind.Mailbox ? !MailboxInspected : !Unlocked;

    internal void InspectMailbox()
    {
        if (!CanUse(EntranceControl.Kind.Mailbox)) return;
        MailboxInspected = true;
        StartCoroutine(OpenMailbox());
    }

    private IEnumerator OpenMailbox()
    {
        if (mailboxLid == null) yield break;
        if (mailboxSound != null && mailboxSpeaker != null)
        {
            mailboxSpeaker.clip = mailboxSound;
            mailboxSpeaker.Play();
        }
        var start = mailboxLid.localRotation;
        float time = 0;
        while (time < .45f)
        {
            time += Time.deltaTime;
            mailboxLid.localRotation = start * Quaternion.Euler(0, 55 * Mathf.SmoothStep(0, 1, time / .45f), 0);
            yield return null;
        }
    }

    internal void UsePanel()
    {
        if (!CanUse(EntranceControl.Kind.Panel)) return;
        if (!MailboxInspected)
        {
            audioSource.PlayOneShot(rejectedSound, rejectedVolume);
            return;
        }
        Unlocked = true;
        Draw("---", new Color(.64f, 1, .72f));
        audioSource.PlayOneShot(keySound, keyVolume);
        StartCoroutine(OpenDoors());
    }

    private IEnumerator OpenDoors()
    {
        yield return new WaitForSeconds(.7f);
        if (doorSound != null)
        {
            var speaker = doorSpeaker != null ? doorSpeaker : audioSource;
            speaker.PlayOneShot(doorSound, HomecomingExhibition.Enabled ? exhibitionDoorVolume : doorVolume);
        }
        Vector3 left = leftDoor.localPosition, right = rightDoor.localPosition;
        float time = 0;
        while (time < doorSeconds)
        {
            time += Time.deltaTime;
            float amount = Mathf.SmoothStep(0, 1, time / doorSeconds) * doorTravel;
            leftDoor.localPosition = left + Vector3.left * amount;
            rightDoor.localPosition = right + Vector3.right * amount;
            yield return null;
        }
        DoorOpen = true;
    }

    private void Draw(string value, Color color)
    {
        if (display == null) return;
        display.text = value; display.color = color;
    }
    private void OnDestroy()
    {
        if (generatedKeySound != null) Destroy(generatedKeySound);
        if (generatedRejectedSound != null) Destroy(generatedRejectedSound);
    }
}
