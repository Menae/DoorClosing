using UnityEngine;

// The ordinary landing alone starts this sequence; showcase worlds share its prefab.
public sealed class PillarBlockade : MonoBehaviour
{
    [SerializeField] private Transform column;
    [SerializeField, Min(0)] private float firstDelay = 1f;
    [SerializeField, Min(.1f)] private float fillSeconds = 10f;
    [SerializeField, Range(2, 6)] private int count = 4;
    [SerializeField, Min(0)] private float crushDelay = 1f;
    [SerializeField, AudioLabel("コンクリートの衝撃")] private AudioClip impact;
    [SerializeField, Range(0, 1)] private float volume = .35f;

    private CharacterController passenger;
    private AudioSource speaker;
    private Transform[] columns;
    private int placed;
    private float firstAt;
    internal bool Running => passenger != null;
    internal float Deadline => firstAt + fillSeconds + crushDelay;
    internal bool Past(Vector3 position) => position.z < column.position.z - column.lossyScale.z * .5f;

    internal void StartClosing(CharacterController player)
    {
        if (Running || placed > 0 || player == null) return;
        passenger = player;
        firstAt = Time.time + firstDelay;
        columns = new Transform[count];
        speaker = new GameObject("柱の衝撃音").AddComponent<AudioSource>();
        speaker.transform.SetParent(transform, false);
        speaker.playOnAwake = false;
        speaker.spatialBlend = .65f;
        speaker.minDistance = 2;
    }

    private void Update()
    {
        if (!Running) return;
        while (placed < count && Time.time >= firstAt + fillSeconds * placed / (count - 1))
        {
            bool last = placed == count - 1;
            float width = Mathf.Lerp(.42f, .70f, (float)placed / Mathf.Max(1, count - 2));
            float x = -.73f + width * .5f;
            float z = SelectRow(x);
            if (last)
            {
                // Complete a pair across one clear cross-section. A player standing in
                // the only existing gap (two-column setting) gets a different safe row.
                Transform partner = null;
                for (int j = placed - 1; j >= 0; j--)
                {
                    var p = columns[j];
                    if (!ClearOfPlayer(p.position.z)) continue;
                    if (partner == null) partner = p;
                    if (p.position.z > passenger.transform.position.z) { partner = p; break; }
                }
                float edge = partner != null ? partner.position.x + partner.lossyScale.x * .5f : -.74f;
                if (partner != null) z = partner.position.z;
                width = .74f - edge;
                x = edge + width * .5f;
            }
            var pillar = Instantiate(column, transform);
            pillar.name = "帰り道の柱" + (placed + 1);
            pillar.position = new Vector3(x, column.position.y, z);
            var parentScale = transform.lossyScale;
            pillar.localScale = new Vector3(width / parentScale.x, column.localScale.y, .36f / parentScale.z);
            columns[placed] = pillar;
            Physics.SyncTransforms();
            speaker.transform.position = pillar.position;
            if (impact != null) speaker.PlayOneShot(impact, volume);
            placed++;
        }
    }

    private bool ClearOfPlayer(float z) =>
        Mathf.Abs(z - passenger.transform.position.z) > passenger.radius + .29f;

    private float SelectRow(float x)
    {
        float best = float.NegativeInfinity, selected = -3f;
        float preferredZ = placed == 0 && passenger.transform.position.z > 0
            ? -2.52f : -4.8f + 2.4f * placed / (count - 1);
        for (int i = 0; i < 8; i++)
        {
            float z = -2.05f - i * .47f;
            if (!ClearOfPlayer(z)) continue;
            bool occupied = false;
            for (int j = 0; j < placed; j++)
                if (Mathf.Abs(columns[j].position.z - z) < .4f) occupied = true;
            if (occupied) continue;
            Vector3 offset = new Vector3(x, passenger.transform.position.y, z) - passenger.transform.position;
            float score = (z > passenger.transform.position.z ? 10f : 0f) +
                (Vector3.Dot(passenger.transform.forward, offset) < 0 ? 2f : 0f) -
                Mathf.Abs(z - preferredZ);
            if (score > best) { best = score; selected = z; }
        }
        return selected;
    }

    internal void PlayCrush()
    {
        if (impact == null || speaker == null) return;
        speaker.ignoreListenerPause = true;
        speaker.spatialBlend = 0;
        speaker.PlayOneShot(impact, Mathf.Min(1f, volume * 1.2f));
    }

    internal void StopClock() => passenger = null;

    internal void Clear()
    {
        for (int i = 0; i < placed; i++)
        {
            var item = columns[i].gameObject;
            item.SetActive(false);
            Destroy(item);
        }
        passenger = null;
        placed = 0;
    }
}
