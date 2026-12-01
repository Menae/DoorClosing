using UnityEngine;

// Each child adds the next night's post to the layers already in the vestibule.
public sealed class MailOverflowPresentation : MonoBehaviour
{
    [SerializeField] private HomecomingCampaign campaign;
    [SerializeField] private GameObject[] additions;
    private int displayedNight = -1;

    private void OnEnable()
    {
        displayedNight = -1;
        Refresh();
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (!campaign || additions == null || campaign.CurrentNight == displayedNight) return;
        displayedNight = campaign.CurrentNight;
        for (int night = 0; night < additions.Length; night++)
            additions[night].SetActive(night <= displayedNight);
    }
}
