using UnityEngine;

public class PlayerSpawnIntroCutscene : MonoBehaviour
{

    public void StartPlayerSpawnCutscene()
    {
        var cutscene = CutSceneManager.ExistingInstance;
        if (!cutscene || !cutscene.IsInvokingFunctionCall || !MapManager.SpawnedPlayer) return;

        var spawn = MapManager.SpawnedPlayer.GetComponentInChildren<PlayerSpawnScript>(true);
        if (spawn && spawn.TryStartFirstHubSpawn())
            cutscene.WaitForFunctionCompletion(() => !spawn || !spawn.playerIsSpawning);
    }
}
