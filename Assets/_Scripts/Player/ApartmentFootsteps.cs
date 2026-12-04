using UnityEngine;

// Distance-driven steps: turning in place or walking into a wall must remain silent.
[RequireComponent(typeof(CharacterController), typeof(PlayerLook))]
public sealed class ApartmentFootsteps : MonoBehaviour
{
    [SerializeField, AudioLabel("タイルの足音"), Tooltip("エントランス、ホール、かごで一歩ずつ順に使う録音。")]
    private AudioClip[] steps;
    [SerializeField, AudioLabel("コンクリートの足音"), Tooltip("外廊下で一歩ずつ順に使う録音。")]
    private AudioClip[] concreteSteps;
    [SerializeField, AudioLabel("水たまりの足音"), Tooltip("濡れた廊下の水面を踏んだ音。")]
    private AudioClip wetSound;
    private ApartmentRoomTone roomTone;
    [SerializeField] private AudioClip ventilation;
    private ElevatorTuning tuning;
    private CharacterController body;
    private PlayerLook movement;
    private AudioSource foot, room;
    private AudioSource wetFoot;
    private LureAnomaly wetFloor;
    private Vector3 previous;
    private float distance;
    private int index;

    internal bool GuidedWalk { get; set; }
    internal void CrossDoorThreshold(Vector3 arrival)
    {
        foot.Stop();
        if (wetFoot != null) wetFoot.Stop();
        previous = arrival;
        distance = 0;
    }

    internal void SetWetFloor(LureAnomaly lure) => wetFloor = lure;
    internal void ClearWetFloor(LureAnomaly lure)
    {
        if (wetFloor == lure) wetFloor = null;
    }

    private void Awake()
    {
        tuning=FindFirstObjectByType<ElevatorTuning>();
        body=GetComponent<CharacterController>(); movement=GetComponent<PlayerLook>();
        foot=gameObject.AddComponent<AudioSource>(); foot.playOnAwake=false;
        foot.volume=.38f; foot.spatialBlend=0;
        room=gameObject.AddComponent<AudioSource>(); room.playOnAwake=false;
        room.clip=ventilation; room.loop=true; room.volume=.3f; room.spatialBlend=0;
        // Older standalone scenes keep their authored bed. Homecoming supplies fixed
        // room sources, so the same ventilation is not doubled at the listener.
        roomTone = FindFirstObjectByType<ApartmentRoomTone>();
        if (ventilation != null && roomTone == null) room.Play();
        previous=transform.position;
    }

    private void LateUpdate()
    {
        if(tuning!=null) { foot.volume=tuning.足音; room.volume=tuning.換気音; }
        Vector3 delta=transform.position-previous;previous=transform.position;delta.y=0;
        float moved=delta.magnitude;
        if((!GuidedWalk && (DemoSession.BlocksGameplay || !movement.enabled || !body.isGrounded)) || moved>1.5f)
        { distance=0;return; }
        if(moved<.0001f)return;
        distance+=moved;
        float stride = GuidedWalk ? .58f : 1.1f;
        if(distance<stride || steps==null || steps.Length==0)return;
        distance%=stride;
        if (wetFloor != null && wetFloor.HasWaterAt(new Vector3(transform.position.x, body.bounds.min.y, transform.position.z)))
        {
            if (wetFoot == null)
            {
                wetFoot = gameObject.AddComponent<AudioSource>();
                wetFoot.playOnAwake = false;
                wetFoot.clip = wetSound ?? GeneratedTone.CreateWaterSplash(bucket: false);
            }
            wetFoot.volume = foot.volume;
            wetFoot.pitch = (index++ % 2 == 0) ? .975f : 1.025f;
            wetFoot.PlayOneShot(wetFoot.clip);
            return;
        }
        var surface = concreteSteps != null && concreteSteps.Length > 0 && roomTone != null &&
            roomTone.UsesConcreteFootsteps(transform.position) ? concreteSteps : steps;
        var clip = surface[index % surface.Length];
        index++;
        foot.pitch=(index%2==0)?1.025f:.975f;
        if(clip!=null)foot.PlayOneShot(clip);
    }

    private void OnDestroy()
    {
        if (wetFoot != null && wetFoot.clip != null && wetFoot.clip != wetSound) Destroy(wetFoot.clip);
    }
}
