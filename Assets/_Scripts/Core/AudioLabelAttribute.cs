using UnityEngine;

public sealed class AudioLabelAttribute : PropertyAttribute
{
    public string Label { get; }

    public AudioLabelAttribute(string label) : base(true) => Label = label;
}
