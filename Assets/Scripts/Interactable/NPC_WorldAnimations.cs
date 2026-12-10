using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class NPC_WorldAnimations : MonoBehaviour
{
    [SerializeField] Interactable_NPC interactable_NPC;

    [SerializeField, Min(-1), Tooltip("Animator trigger suffix before any dialogue state is earned. Use -1 for the standard idle.")]
    private int startingAnimationNumber = -1;
    [SerializeField] List<WorldAnimationRequirement> WorldAnimationRequirement_List = new List<WorldAnimationRequirement>();

    private static readonly int EmptyIdleState = Animator.StringToHash("Idles.Empty");
    private static readonly int StandardIdleState = Animator.StringToHash("Base Layer.Friendly");
    private string activeAnimation;
    private bool hasAppliedAnimation;

    private void OnEnable()
    {
        if (!interactable_NPC)
            TryGetComponent(out interactable_NPC);

        DataManager.Action_dataHasLoaded += RefreshWorldAnimation;
        NPCManager.Action_DialogueIsFinished += RefreshWorldAnimation;

        if (DataManager.ExistingInstance is { dataHasLoaded_Check: true })
            StartCoroutine(RefreshAfterEnable());
    }

    private void OnDisable()
    {
        DataManager.Action_dataHasLoaded -= RefreshWorldAnimation;
        NPCManager.Action_DialogueIsFinished -= RefreshWorldAnimation;
        hasAppliedAnimation = false;
    }

    private IEnumerator RefreshAfterEnable()
    {
        // A newly visible NPC's Animator can initialize after OnEnable.
        yield return null;
        RefreshWorldAnimation();
    }

    private void RefreshWorldAnimation()
    {
        if (!isActiveAndEnabled || !interactable_NPC || interactable_NPC.isInteracting || !interactable_NPC.anim)
            return;

        NPCs npc = interactable_NPC.characterName;
        string animation = GetMatchingAnimation(npc);
        bool finishedOwnDialogue = DialogueManager.ExistingInstance?.npcObject == interactable_NPC;
        if (hasAppliedAnimation && activeAnimation == animation && (animation != null || !finishedOwnDialogue))
            return;

        PlayNPCWorldAnimation(animation);
    }

    private string GetMatchingAnimation(NPCs npc)
    {
        if (npc == NPCs.None)
            return null;

        List<DialogueStat> savedStates = interactable_NPC.GetPlayerStatsForNPC(npc);
        int highestState = -1;
        if (savedStates != null)
        {
            foreach (DialogueStat saved in savedStates)
            {
                if (saved?.character == npc && saved.value > highestState)
                    highestState = saved.value;
            }
        }

        if (highestState < 0)
            return startingAnimationNumber >= 0 ? GetTriggerName(npc, startingAnimationNumber) : null;

        MapManager map = MapManager.Instance;
        if (!map || map.gameObject.scene != gameObject.scene || WorldAnimationRequirement_List == null)
            return null;

        for (int i = WorldAnimationRequirement_List.Count - 1; i >= 0; i--)
        {
            WorldAnimationRequirement rule = WorldAnimationRequirement_List[i];
            if (rule == null || rule.npcName != npc || rule.levelName != map.levelName ||
                rule.npcStateNumber != highestState)
                continue;

            int number = rule.overrideAnimationNumber ? rule.animationNumber : highestState;
            return GetTriggerName(npc, number);
        }

        return null;
    }

    private static string GetTriggerName(NPCs npc, int number)
    {
        return npc.ToString() + number.ToString(CultureInfo.InvariantCulture);
    }

    void PlayNPCWorldAnimation(string animation)
    {
        Animator animator = interactable_NPC.anim;
        if (activeAnimation != null)
            animator.ResetTrigger(activeAnimation);
        activeAnimation = null;
        hasAppliedAnimation = true;

        if (animation != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type != AnimatorControllerParameterType.Trigger || parameter.name != animation)
                    continue;

                animator.SetTrigger(animation);
                activeAnimation = animation;
                return;
            }
        }

        int idleLayer = animator.GetLayerIndex("Idles");
        if (idleLayer >= 0 && animator.HasState(idleLayer, EmptyIdleState))
            animator.CrossFadeInFixedTime(EmptyIdleState, 0.15f, idleLayer);
        if (animator.HasState(0, StandardIdleState))
            animator.CrossFadeInFixedTime(StandardIdleState, 0.15f, 0);
    }
}

[System.Serializable]
public class WorldAnimationRequirement
{
    public NPCs npcName;
    public LevelNames levelName;
    public int npcStateNumber;
    [Tooltip("Use a different Animator trigger suffix from the saved state number.")]
    public bool overrideAnimationNumber;
    [Min(0)] public int animationNumber;
}
