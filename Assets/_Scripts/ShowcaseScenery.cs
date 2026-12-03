using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public enum ShowcaseWorld { None, Blackout, Daylight, Snow }

// Owns the temporary exterior. The regular night vista has its own vertex colors.
public sealed class ShowcaseScenery
{
    private static readonly int WorldId = Shader.PropertyToID("_World");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int EscalationId = Shader.PropertyToID("_Escalation");

    private readonly Transform corridor;
    private readonly MeshRenderer vista;
    private readonly MeshFilter vistaFilter;
    private readonly Mesh showcaseMesh;
    private Material originalVista, exterior, deposits, spindrift;
    private Mesh originalMesh;
    private GameObject snow;
    private bool replaced;

    public ShowcaseScenery(Transform corridor, Mesh showcaseMesh = null)
    {
        this.corridor = corridor;
        var night = corridor ? corridor.Find("NightView") : null;
        vista = night ? night.GetComponent<MeshRenderer>() : null;
        vistaFilter = night ? night.GetComponent<MeshFilter>() : null;
        this.showcaseMesh = showcaseMesh;
    }

    public void Apply(ShowcaseWorld world, float escalation, float daylightIntensity, float snowIntensity)
    {
        if (world == ShowcaseWorld.None || !vista)
        {
            Restore();
            return;
        }
        Prepare(world);
        if (!replaced)
        {
            originalVista = vista.sharedMaterial;
            vista.sharedMaterial = exterior;
            if (vistaFilter && showcaseMesh)
            {
                originalMesh = vistaFilter.sharedMesh;
                vistaFilter.sharedMesh = showcaseMesh;
            }
            replaced = true;
        }
        float t = Mathf.Clamp01(escalation);
        float exposure = Mathf.Max(0, world == ShowcaseWorld.Snow ? snowIntensity : daylightIntensity);
        exterior.SetFloat(WorldId, (float)world);
        exterior.SetFloat(StrengthId, exposure);
        exterior.SetFloat(EscalationId, t);

        if (world == ShowcaseWorld.Snow)
        {
            deposits.SetFloat(StrengthId, exposure);
            spindrift.SetFloat(StrengthId, exposure);
            spindrift.SetFloat(EscalationId, t);
        }
        if (snow && snow.activeSelf != (world == ShowcaseWorld.Snow))
            snow.SetActive(world == ShowcaseWorld.Snow);
    }

    internal void Prepare(ShowcaseWorld world)
    {
        if (!vista) return;
        if (!exterior) exterior = NewMaterial("SYS006Exterior", "Showcase exterior");
        if (world == ShowcaseWorld.Snow && !snow) CreateSnow();
    }

    public void Restore()
    {
        if (replaced)
        {
            if (vista) vista.sharedMaterial = originalVista;
            if (vistaFilter && showcaseMesh) vistaFilter.sharedMesh = originalMesh;
        }
        replaced = false;
        if (snow && snow.activeSelf) snow.SetActive(false);
    }

    public void Dispose()
    {
        Restore();
        if (snow) Object.Destroy(snow);
        if (exterior) Object.Destroy(exterior);
        if (deposits) Object.Destroy(deposits);
        if (spindrift) Object.Destroy(spindrift);
    }

    private static Material NewMaterial(string shaderName, string name) =>
        new Material(Resources.Load<Shader>(shaderName)) { name = name };

    private void CreateSnow()
    {
        snow = new GameObject("ShowcaseSnow");
        snow.SetActive(false);
        snow.transform.SetParent(corridor, false);
        deposits = NewMaterial("SYS006Exterior", "Wind-packed snow");
        deposits.SetFloat(WorldId, 4);
        spindrift = NewMaterial("SYS006Spindrift", "Windborne powder");
        AddSnowModel("SYS006Deposits", deposits);
        AddSnowModel("SYS006SnowAir", spindrift);
    }

    private void AddSnowModel(string name, Material material)
    {
        var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        shape.transform.SetParent(snow.transform, false);
        shape.GetComponent<MeshFilter>().sharedMesh =
            Resources.Load<GameObject>(name).GetComponentInChildren<MeshFilter>().sharedMesh;
        var renderer = shape.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        renderer.allowOcclusionWhenDynamic = false;
    }
}
