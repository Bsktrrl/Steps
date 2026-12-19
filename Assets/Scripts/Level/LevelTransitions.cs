using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider))]
public class LevelTransitions : MonoBehaviour
{
    [SerializeField] LevelNames levelToMoveTo;

    [Header("HUB Arrival Only")]
    [SerializeField] bool overrideHubSpawn;
    [SerializeField, Tooltip("Exact world position of the arriving player root.")] Vector3 hubSpawnPosition;
    [SerializeField] MovementDirection hubSpawnFacing = MovementDirection.Forward;

    private static string arrivalScene;
    private static PlayerSpawnParameters arrivalHubSpawn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearArrival()
    {
        arrivalScene = null;
        arrivalHubSpawn = null;
    }

    internal static bool TryTakeArrival(string sceneName, out PlayerSpawnParameters hubSpawn)
    {
        hubSpawn = null;
        if (arrivalScene != sceneName)
            return false;

        hubSpawn = arrivalHubSpawn;
        ClearArrival();
        return true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (CutSceneManager.Playing) return;
        GameObject player = MapManager.SpawnedPlayer;
        if (!isActiveAndEnabled || !player || other.gameObject != player || levelToMoveTo == LevelNames.None)
            return;

        MapManager map = MapManager.Instance;
        DataPersistanceManager persistence = DataPersistanceManager.instance;
        if (!map || map.gameObject.scene != gameObject.scene || map.IntroInputLocked || !persistence)
            return;

        string sceneName = levelToMoveTo.ToString().Replace("_Lv", "_Lv_");
        if (sceneName == gameObject.scene.name && levelToMoveTo != LevelNames.HUB)
            return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"Portal destination '{sceneName}' needs an enabled scene in Build Settings.", this);
            return;
        }

        if (!persistence.TryBeginSceneChange())
            return;

        PlayerSpawnParameters hubSpawn = levelToMoveTo == LevelNames.HUB && overrideHubSpawn
            ? new PlayerSpawnParameters { pos = hubSpawnPosition, rot = hubSpawnFacing }
            : null;
        map.StartCoroutine(Transition(map, persistence, sceneName, hubSpawn));
    }

    private static IEnumerator Transition(MapManager map, DataPersistanceManager persistence, string sceneName,
        PlayerSpawnParameters hubSpawn)
    {
        yield return map.StartFadeInBlackScreen();
        Player_Statistics_Manager.Active?.FinishLevelAttempt();
        yield return persistence.SaveBeforeSceneChange();
        arrivalScene = sceneName;
        arrivalHubSpawn = hubSpawn;
        yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
    }
}
