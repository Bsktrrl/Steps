using System.Collections;
using UnityEngine;

public class StepellierCutsceneShell : MonoBehaviour
{
    private const CutscenesTriggerPoints Showcase = CutscenesTriggerPoints.Tutorial_GlueplantShowcase;
    public const float TeleportDuration = 0.2f;
    [SerializeField] private RuntimeAnimatorController teleportController;
    private Animator teleportAnimator;
    private RuntimeAnimatorController dialogueController;
    public RuntimeAnimatorController TeleportController => teleportController;

    public void TeleportAway()
    {
        if (!isActiveAndEnabled) return;

        if (CutSceneManager.Playing)
            CutSceneManager.Instance.WaitForFunctionCompletion(() => !this || !isActiveAndEnabled);
        StartCoroutine(DisappearAfterTeleport());
    }

    private IEnumerator DisappearAfterTeleport()
    {
        teleportAnimator = GetComponentInChildren<Animator>();
        if (teleportAnimator && teleportController)
        {
            dialogueController = teleportAnimator.runtimeAnimatorController;
            teleportAnimator.runtimeAnimatorController = teleportController;
        }
        yield return HUBTutorial.PlayStepellierDespawnEffect(teleportAnimator, TeleportDuration);
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if (teleportAnimator && teleportController)
            teleportAnimator.runtimeAnimatorController = dialogueController;
        teleportAnimator = null;
        dialogueController = null;
    }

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
        var manager = CutSceneManager.ExistingInstance;
        if (trigger == Showcase && (!manager || !manager.HasOpeningPose(trigger, gameObject)))
            RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        var manager = CutSceneManager.ExistingInstance;
        if (manager && manager.ControlsOpeningActor(gameObject)) return;

        var persistence = DataPersistanceManager.instance;
        var save = persistence ? persistence.gameData : null;
        if (save != null)
            gameObject.SetActive(!save.HasCompletedCutscene(Showcase));
    }
}
