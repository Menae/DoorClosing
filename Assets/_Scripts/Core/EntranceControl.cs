using UnityEngine;

[RequireComponent(typeof(Interactable))]
public sealed class EntranceControl : MonoBehaviour
{
    public enum Kind { Mailbox, Panel }
    [SerializeField] private EntranceAccessController entrance;
    [SerializeField] private Kind kind;
    internal bool Available => entrance != null && entrance.CanUse(kind);
    internal bool IsMailbox => kind == Kind.Mailbox;
    internal void Use()
    {
        if (!Available) return;
        if (kind == Kind.Mailbox) entrance.InspectMailbox();
        else entrance.UsePanel();
    }
}
