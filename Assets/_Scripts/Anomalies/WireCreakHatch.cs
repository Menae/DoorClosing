using UnityEngine;

public sealed class WireCreakHatch : MonoBehaviour
{
    [SerializeField] private Transform cover;
    [SerializeField] private ParticleSystem dust;
    private Quaternion closedRotation;
    private float openedAt;
    private bool lifting;

    private void Awake() => closedRotation = cover.localRotation;

    internal void Reveal()
    {
        openedAt = Time.time;
        lifting = true;
        dust.Play();
        dust.Emit(48);
    }

    private void Update()
    {
        if (!lifting) return;
        float fraction = Mathf.Clamp01((Time.time - openedAt) / .42f);
        cover.localRotation = closedRotation * Quaternion.Euler(Mathf.SmoothStep(0, -13f, fraction), 0, 0);
        lifting = fraction < 1;
    }

    internal void Restore()
    {
        lifting = false;
        cover.localRotation = closedRotation;
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
