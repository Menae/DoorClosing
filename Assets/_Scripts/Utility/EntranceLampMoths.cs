using UnityEngine;

// The silhouette moves. The fixture and its light stay steady.
public sealed class EntranceLampMoths : MonoBehaviour
{
    [SerializeField] private HomecomingCampaign campaign;
    [SerializeField] private Transform[] moths;
    private bool? visible;

    private void LateUpdate()
    {
        bool show = campaign && campaign.CurrentNight == 0;
        if (visible != show)
        {
            foreach (var moth in moths) moth.gameObject.SetActive(show);
            visible = show;
        }
        if (!show) return;

        float time = Time.time;
        for (int i = 0; i < moths.Length; i++)
        {
            float phase = time * (2.6f + .41f * i) + i * 2.4f + transform.position.x;
            float alongTube = (i - (moths.Length - 1) * .5f) * .37f;
            moths[i].localPosition = new Vector3(.13f * Mathf.Sin(phase) + .024f * Mathf.Sin(phase * 3.6f),
                -.075f + .052f * Mathf.Sin(phase * 1.7f), alongTube + .11f * Mathf.Cos(phase));
            moths[i].localRotation = Quaternion.Euler(15 + 35 * Mathf.Sin(phase * 4), phase * Mathf.Rad2Deg, 12);
        }
    }
}
