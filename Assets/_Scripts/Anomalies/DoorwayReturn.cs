using System.Collections;
using UnityEngine;

public sealed class DoorwayReturn : MonoBehaviour
{
    // Open into the stairwell so the landing seen through 805 has a single door leaf.
    private const float OpenAngle = -86f;
    [SerializeField] private Transform threshold;
    [SerializeField] private Transform hallDoor;
    [SerializeField] private Transform hinge;
    [SerializeField] private Transform elevator;
    [SerializeField] private PlayerLook player;
    [SerializeField] private AudioSource slam;
    [SerializeField, Min(.2f)] private float speed = 1.15f;
    [SerializeField, Range(0, 1)] private float slamVolume = .36f;

    internal bool CanWalk => threshold && hallDoor && hinge && elevator && slam && slam.clip &&
        player && player.GetComponent<CharacterController>() && player.GetComponentInChildren<Camera>();

    internal IEnumerator GiveDoorClearance()
    {
        var start = threshold.InverseTransformPoint(player.transform.position);
        // Clear the 0.83 m swing and keep the following diagonal walk inside the doorway.
        var target = new Vector3(Mathf.Clamp(start.x, -.23f, .23f), start.y, Mathf.Max(start.z, 1.08f));
        if (start == target) yield break;
        var foot = player.GetComponent<ApartmentFootsteps>();
        if (foot != null) foot.GuidedWalk = true;
        float duration = Vector3.Distance(start, target) / speed;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            player.transform.position = threshold.TransformPoint(Vector3.Lerp(start, target, Mathf.SmoothStep(0, 1, t / duration)));
            yield return null;
        }
        player.transform.position = threshold.TransformPoint(target);
        if (foot != null) foot.GuidedWalk = false;
    }

    internal IEnumerator WalkIntoDoor()
    {
        var foot = player.GetComponent<ApartmentFootsteps>();
        if (foot != null) foot.GuidedWalk = true;
        var tone = FindFirstObjectByType<ApartmentRoomTone>();
        if (tone != null) tone.GuidedWalk = true;
        var target = threshold.position;
        target.y = player.transform.position.y;
        // Keep the camera moving into the opening even from an oblique click.
        var eye = player.GetComponentInChildren<Camera>().transform;
        var face = player.CreateFocusTransition(eye.position - threshold.forward * 2);
        Vector3 start = player.transform.position;
        float duration = Mathf.Max(.01f, Vector3.Distance(start, target) / speed);
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            player.transform.position = Vector3.Lerp(start, target, t / duration);
            face?.Invoke(Mathf.Clamp01(t / .4f));
            yield return null;
        }
        player.transform.position = target;
        face?.Invoke(1);
    }

    internal IEnumerator WalkIntoHall(System.Action switchLanding)
    {
        var body = player.GetComponent<CharacterController>();
        bool wasEnabled = body.enabled;
        body.enabled = false;
        Vector3 forward = -hallDoor.forward;
        Vector3 start = hallDoor.TransformPoint(threshold.InverseTransformPoint(player.transform.position));
        var foot = player.GetComponent<ApartmentFootsteps>();
        if (foot != null) foot.CrossDoorThreshold(start);
        player.transform.position = start;
        player.ResetView(Quaternion.LookRotation(forward));
        hinge.localRotation = Quaternion.Euler(0, OpenAngle, 0);
        switchLanding();
        bool sounded = false;
        const float hallStep = 1.35f;
        float releaseAt = hallStep / speed + .76f;
        for (float t = 0; t < releaseAt; t += Time.deltaTime)
        {
            player.transform.position = start + forward * Mathf.Min(t * speed, hallStep);
            float close = Mathf.SmoothStep(0, 1, (t * speed - .35f) / .52f);
            hinge.localRotation = Quaternion.Euler(0, OpenAngle * (1 - close), 0);
            if (!sounded && close >= 1)
            {
                if (slam != null) slam.PlayOneShot(slam.clip, slamVolume);
                sounded = true;
            }
            var toCar = Vector3.ProjectOnPlane(elevator.position - player.transform.position, Vector3.up);
            player.ResetView(Quaternion.Slerp(Quaternion.LookRotation(forward), Quaternion.LookRotation(toCar),
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f / speed, releaseAt - .08f, t))));
            yield return null;
        }
        hinge.localRotation = Quaternion.identity;
        body.enabled = wasEnabled;
        Physics.SyncTransforms();
        if (foot != null) foot.GuidedWalk = false;
        var tone = FindFirstObjectByType<ApartmentRoomTone>();
        if (tone != null) tone.GuidedWalk = false;
    }
}
