using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class NPC_WorldAnimations : MonoBehaviour
{
    [SerializeField] Interactable_NPC interactable_NPC;

    [SerializeField, Min(-1), Tooltip("Fallback trigger suffix when no dialogue state is earned and no state-0 rule matches. Use -1 for the standard idle.")]
    private int startingAnimationNumber = -1;
    [SerializeField] List<WorldAnimationRequirement> WorldAnimationRequirement_List = new List<WorldAnimationRequirement>();

    private static readonly int EmptyIdleState = Animator.StringToHash("Idles.Empty");
    private static readonly int StandardIdleState = Animator.StringToHash("Base Layer.Friendly");
    private string activeAnimation;
    private bool hasAppliedAnimation;
    private Coroutine pendingRefresh;
    private bool replayAfterDialogue;
    private string pendingDialogueAnimation;

    private void OnEnable()
    {
        if (!interactable_NPC)
            TryGetComponent(out interactable_NPC);

        DataManager.Action_dataHasLoaded += RequestAnimationRefresh;
        NPCManager.Action_DialogueIsFinished += OnDialogueFinished;

        if (DataManager.ExistingInstance is { dataHasLoaded_Check: true })
            RequestAnimationRefresh();
    }

    private void OnDisable()
    {
        DataManager.Action_dataHasLoaded -= RequestAnimationRefresh;
        NPCManager.Action_DialogueIsFinished -= OnDialogueFinished;
        if (pendingRefresh != null)
        {
            StopCoroutine(pendingRefresh);
            pendingRefresh = null;
        }
        replayAfterDialogue = false;
        pendingDialogueAnimation = null;
        hasAppliedAnimation = false;
    }

    internal void SetDialogueAnimation(int animationNumber)
    {
        if (!interactable_NPC || !interactable_NPC.isInteracting || animationNumber < 0 ||
            interactable_NPC.characterName == NPCs.None)
            return;

        pendingDialogueAnimation = GetTriggerName(interactable_NPC.characterName, animationNumber);
        RequestAnimationRefresh();
    }

    private void OnDialogueFinished()
    {
        if (DialogueManager.ExistingInstance?.npcObject == interactable_NPC)
        {
            pendingDialogueAnimation = null;
            replayAfterDialogue = true;
        }
        RequestAnimationRefresh();
    }

    private void RequestAnimationRefresh()
    {
        if (isActiveAndEnabled && pendingRefresh == null)
            pendingRefresh = StartCoroutine(RefreshWhenReady());
    }

    private IEnumerator RefreshWhenReady()
    {
        // Let save-load listeners finish, including those that enable or hide this NPC.
        yield return null;

        while (interactable_NPC && interactable_NPC.anim && interactable_NPC.anim.runtimeAnimatorController)
        {
            Animator animator = interactable_NPC.anim;
            if (animator.isActiveAndEnabled && animator.isInitialized)
            {
                if (!interactable_NPC.isInteracting)
                {
                    string animation = GetMatchingAnimation(interactable_NPC.characterName);
                    bool restoreIdle = replayAfterDialogue && (animation == null || IsIdleLayerEmpty(animator));
                    if (!hasAppliedAnimation || activeAnimation != animation || restoreIdle)
                        PlayNPCWorldAnimation(animation);
                    break;
                }

                if (pendingDialogueAnimation != null)
                {
                    if (pendingDialogueAnimation != activeAnimation || IsIdleLayerEmpty(animator))
                        TryPlayIdleTrigger(animator, pendingDialogueAnimation);
                    break;
                }
            }

            yield return null;
        }

        replayAfterDialogue = false;
        pendingDialogueAnimation = null;
        pendingRefresh = null;
    }

    private static bool IsIdleLayerEmpty(Animator animator)
    {
        int idleLayer = animator.GetLayerIndex("Idles");
        return idleLayer >= 0 && !animator.IsInTransition(idleLayer) &&
               animator.GetCurrentAnimatorStateInfo(idleLayer).fullPathHash == EmptyIdleState;
    }

    private string GetMatchingAnimation(NPCs npc)
    {
        if (npc == NPCs.None)
            return null;

        List<DialogueStat> savedStates = interactable_NPC.GetPlayerStatsForNPC(npc);
        int highestState = 0;
        if (savedStates != null)
        {
            foreach (DialogueStat saved in savedStates)
            {
                if (saved?.character == npc && saved.value > highestState)
                    highestState = saved.value;
            }
        }

        MapManager map = MapManager.Instance;
        if (map && map.gameObject.scene == gameObject.scene && WorldAnimationRequirement_List != null)
        {
            for (int i = WorldAnimationRequirement_List.Count - 1; i >= 0; i--)
            {
                WorldAnimationRequirement rule = WorldAnimationRequirement_List[i];
                if (rule == null || rule.npcName != npc || rule.levelName != map.levelName ||
                    rule.npcStateNumber != highestState)
                    continue;

                return GetTriggerName(npc, rule.animationNumber);
            }
        }

        return highestState == 0 && startingAnimationNumber >= 0 ? GetTriggerName(npc, startingAnimationNumber) : null;
    }

    private static string GetTriggerName(NPCs npc, int number)
    {
        return npc.ToString() + number.ToString(CultureInfo.InvariantCulture);
    }

    void PlayNPCWorldAnimation(string animation)
    {
        Animator animator = interactable_NPC.anim;
        if (animation != null && TryPlayIdleTrigger(animator, animation))
            return;

        if (activeAnimation != null)
            animator.ResetTrigger(activeAnimation);
        activeAnimation = null;
        hasAppliedAnimation = true;

        int idleLayer = animator.GetLayerIndex("Idles");
        if (idleLayer >= 0 && animator.HasState(idleLayer, EmptyIdleState))
            animator.CrossFadeInFixedTime(EmptyIdleState, 0.15f, idleLayer);
        if (animator.HasState(0, StandardIdleState))
            animator.CrossFadeInFixedTime(StandardIdleState, 0.15f, 0);
    }

    private bool TryPlayIdleTrigger(Animator animator, string animation)
    {
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type != AnimatorControllerParameterType.Trigger || parameter.name != animation)
                continue;

            if (activeAnimation != null)
                animator.ResetTrigger(activeAnimation);
            animator.SetTrigger(animation);
            activeAnimation = animation;
            hasAppliedAnimation = true;
            return true;
        }

        return false;
    }
}

[System.Serializable]
public class WorldAnimationRequirement
{
    public NPCs npcName;
    public LevelNames levelName;
    [Tooltip("Use 0 when this NPC has no earned dialogue state.")]
    public int npcStateNumber;
    [Min(0), Tooltip("Animator trigger suffix for this rule, for example 2 uses Floriel2 for Floriel.")]
    public int animationNumber;
}
