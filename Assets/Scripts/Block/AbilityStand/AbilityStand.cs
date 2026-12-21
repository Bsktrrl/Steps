using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AbilityStand : MonoBehaviour
{
    [SerializeField] List<Abilities> abilities = new();
    [SerializeField] GameObject Ability;

    private const float GrowDuration = 6.5f;
    private const float SettleDuration = 1.6f;
    public const float RevealDuration = GrowDuration + SettleDuration;
    [SerializeField] float overshootMultiplier = 1.2f;

    private Coroutine showRoutine;
    private bool waitingForReveal;
    private Vector3 initialScale;

    private void Awake()
    {
        if (Ability) initialScale = Ability.transform.localScale;
    }

    private void OnEnable()
    {
        DataManager.Action_dataHasLoaded += SetAbilityVisibility;
    }

    private void OnDisable()
    {
        DataManager.Action_dataHasLoaded -= SetAbilityVisibility;
        if (showRoutine == null) return;

        StopCoroutine(showRoutine);
        showRoutine = null;
        if (Ability) Ability.transform.localScale = initialScale;
    }

    public void SetAbilityVisibility()
    {
        if (!Ability || showRoutine != null) return;
        if (waitingForReveal)
        {
            Ability.SetActive(false);
            return;
        }

        var owned = DataManager.ExistingInstance?.playerStats_Store?.abilitiesGot_Permanent;
        bool hasReward = false;
        foreach (var ability in abilities)
        {
            if (ability == Abilities.None) continue;
            if (owned?.HasAbility(ability) != true)
            {
                Ability.SetActive(false);
                return;
            }
            hasReward = true;
        }

        Ability.SetActive(hasReward);
    }

    internal void PrepareCutsceneReveal()
    {
        waitingForReveal = true;
        SetAbilityVisibility();
    }

    internal void FinishCutsceneReveal()
    {
        waitingForReveal = false;
        SetAbilityVisibility();
    }

    public void RevealAbility()
    {
        if (!isActiveAndEnabled || !Ability) return;

        waitingForReveal = false;
        if (showRoutine == null) showRoutine = StartCoroutine(RevealRoutine());
        var cutscene = CutSceneManager.ExistingInstance;
        if (cutscene && cutscene.IsInvokingFunctionCall)
            cutscene.WaitForFunctionCompletion(() => !this || !isActiveAndEnabled || showRoutine == null);
    }

    private IEnumerator RevealRoutine()
    {
        Ability.transform.localScale = Vector3.zero;
        Ability.SetActive(true);
        yield return ScaleAbility(Vector3.zero, initialScale * overshootMultiplier, GrowDuration);
        yield return ScaleAbility(initialScale * overshootMultiplier, initialScale, SettleDuration);

        showRoutine = null;
        var player = PlayerStats.ExistingInstance;
        if (player) player.GrantPermanentAbilities(abilities);
        if (CutSceneManager.Playing) CutSceneManager.Instance.RecordStandReveal(abilities);
    }

    private IEnumerator ScaleAbility(Vector3 from, Vector3 to, float duration)
    {
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, time / duration);
            Ability.transform.localScale = Vector3.LerpUnclamped(from, to, progress);
            yield return null;
        }
        Ability.transform.localScale = to;
    }
}
