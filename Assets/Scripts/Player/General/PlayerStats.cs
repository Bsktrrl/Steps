using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting.Antlr3.Runtime.Misc;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerStats : Singleton<PlayerStats>
{
    public Stats stats = new Stats();
    internal static event System.Action PermanentAbilitiesChanged;

    internal void GrantPermanentAbilities(IEnumerable<Abilities> abilities)
    {
        var data = DataManager.ExistingInstance;
        if (!data || !data.dataHasLoaded_Check || stats == null) return;

        var permanent = stats.abilitiesGot_Permanent ??= new AbilitiesGot();
        bool changed = false;
        foreach (var ability in abilities)
            changed |= permanent.Grant(ability);

        if (!changed) return;
        data.playerStats_Store = stats;
        if (DataPersistanceManager.instance) DataPersistanceManager.instance.SaveGame();
        PermanentAbilitiesChanged?.Invoke();
    }

    //--------------------


    private void OnEnable()
    {
        DataManager.Action_dataHasLoaded += RefillStepsToMax;
    }

    private void OnDisable()
    {
        DataManager.Action_dataHasLoaded -= RefillStepsToMax;
    }


    //--------------------


    public void RefillStepsToMax()
    {
        MapManager map = FindAnyObjectByType<MapManager>();
        if (!map || map.gameObject.scene != gameObject.scene) return;

        StepsHUD.Instance.stepCounter = stats.steps_Current;

        int counter = 0;

        //Add steps gotten from active level
        if (map.mapInfo_ToSave?.maxStepList != null)
        {
            foreach (var footprint in map.mapInfo_ToSave.maxStepList)
            {
                if (footprint.isTaken)
                    counter++;
            }
        }

        stats.steps_Max = 7 + counter;
        stats.steps_Current = stats.steps_Max;
    }

    public void RestoreMissingSteps()
    {
        SetReplenishedSteps(stats.steps_Max);
    }

    public void SetReplenishedSteps(int newBalance)
    {
        int restored = Mathf.Max(0, newBalance - Mathf.Max(0, stats.steps_Current));
        stats.steps_Current = newBalance;
        Player_Statistics_Manager.Active?.RecordStepRefill(restored);
    }

    private IEnumerator LoadSceneCoroutine(string sceneName)
    {
        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        while (!operation.isDone)
        {
            Debug.Log($"Loading progress: {operation.progress * 100}%");
            yield return null;
        }
    }
}
