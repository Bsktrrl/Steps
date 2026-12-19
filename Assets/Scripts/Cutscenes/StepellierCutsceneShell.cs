using UnityEngine;

public class StepellierCutsceneShell : MonoBehaviour
{
    private const CutscenesTriggerPoints Showcase = CutscenesTriggerPoints.Tutorial_GlueplantShowcase;

    private void Awake()
    {
        DataManager.Action_dataHasLoaded += RefreshVisibility;
        CutSceneManager.CutsceneCompleted += OnCutsceneCompleted;
    }

    private void OnEnable()
    {
        if (DataManager.Instance && DataManager.Instance.dataHasLoaded_Check)
            RefreshVisibility();
    }

    private void OnDestroy()
    {
        DataManager.Action_dataHasLoaded -= RefreshVisibility;
        CutSceneManager.CutsceneCompleted -= OnCutsceneCompleted;
    }

    private void OnCutsceneCompleted(CutscenesTriggerPoints trigger)
    {
        if (trigger == Showcase)
            RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        var persistence = DataPersistanceManager.instance;
        var save = persistence ? persistence.gameData : null;
        if (save != null)
            gameObject.SetActive(!save.HasCompletedCutscene(Showcase));
    }
}
