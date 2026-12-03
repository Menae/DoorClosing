#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The launcher scene holds the selection. The normal scene is only loaded into Play Mode.
public sealed class AnomalyDebugStart : MonoBehaviour
{
    public const string HomecomingPath = "Assets/Scenes/Homecoming.unity";

    [SerializeField] private BeatDefinition anomaly;
    [SerializeField, Range(0, HomecomingCampaign.LastNight)] private int night = 1;

    private static AnomalyDebugStart pending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSelection() => pending = null;

    private void Start()
    {
        if (anomaly == null)
        {
            Debug.LogError("怪異確認シーンの Inspector で怪異を選んでください。", this);
            return;
        }

        // The selection must survive until Homecoming's Awake, regardless of scene unload order.
        DontDestroyOnLoad(gameObject);
        pending = this;
        EditorSceneManager.LoadSceneAsyncInPlayMode(HomecomingPath, new LoadSceneParameters(LoadSceneMode.Single));
    }

    internal static bool TryConfigure(HomecomingCampaign campaign)
    {
        if (pending == null || campaign == null || campaign.gameObject.scene.path != HomecomingPath) return false;
        campaign.ConfigureAnomalyDebug(pending.anomaly, pending.night);
        Destroy(pending.gameObject);
        pending = null;
        return true;
    }
}
#endif
