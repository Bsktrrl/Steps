using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HintManager : MonoBehaviour
{
    [Tooltip("On a completed level replay, the last entry is used as the goal hint.")]
    public List<HintSetup> HintSetups_List = new List<HintSetup>();

    [Min(0f)] public float hintDuration = 4f;
    [Min(0.01f)] public float hintFadeDuration = 0.25f;
    [SerializeField, Min(0f), Tooltip("How far to lower Glueplant hints in world units.")]
    float glueplantHintLowering = 0.5f;

    [SerializeField] AudioClip hintSound;
    [SerializeField] AudioSource hintAudioSource;

    static readonly int SmokeOpacity = Shader.PropertyToID("_SmokeOpacity");
    static readonly int LightOpacity = Shader.PropertyToID("_LightOpacity");
    readonly List<HintFade> activeFades = new List<HintFade>();
    readonly List<GameObject> tutorialEffects = new List<GameObject>();
    Coroutine tutorialHintRoutine;
    HintSetup activeSetup;
    GameObject activeEffect;
    Vector3? originalHintLocalPosition;
    Coroutine hintRoutine;
    float currentOpacity;
    bool fadeOutRequested;
    bool restartRequested;
    bool goalReached;

    public bool CheckIfHint() => FindHintEffect(FindMatchingSetup()) != null;

    public void PerformHint() => PerformHint(playPressSound: true);

    void PerformHint(bool playPressSound)
    {
        if (!isActiveAndEnabled || goalReached) return;

        print("4. OnHintButton");

        if (hintRoutine != null)
        {
            restartRequested = true;
            fadeOutRequested = true;
            if (playPressSound && hintSound && CheckIfHint())
                PlayHintSound();
            return;
        }

        activeSetup = FindMatchingSetup();
        activeEffect = FindHintEffect(activeSetup);
        if (!activeEffect) return;

        CollectFades(activeEffect, activeFades);
        currentOpacity = 0f;
        SetOpacity(activeFades, 0f);
        GameObject checkpoint = activeSetup.checkpointToLighten;
        if (activeEffect != checkpoint && checkpoint.TryGetComponent(out Interactable_Pickup pickup) && pickup.goal)
        {
            Transform effectTransform = activeEffect.transform;
            originalHintLocalPosition = effectTransform.localPosition;
            effectTransform.position += Vector3.down * glueplantHintLowering;
        }
        activeEffect.SetActive(true);
        if (playPressSound && hintSound)
            PlayHintSound();
        Player_Statistics_Manager.Active?.RecordHint();
        hintRoutine = StartCoroutine(PlayHint());
    }

    internal void PlayTutorialHints(GameObject effect, Transform[] targets)
    {
        if (!isActiveAndEnabled || goalReached || !effect || targets == null || tutorialHintRoutine != null)
            return;

        var fades = new List<HintFade>();
        foreach (Transform target in targets)
        {
            if (!target || !target.gameObject.activeInHierarchy)
                continue;

            GameObject hint = Instantiate(effect, target.position, effect.transform.rotation, target);
            CollectFades(hint, fades);
            tutorialEffects.Add(hint);
        }

        if (tutorialEffects.Count == 0)
            return;

        SetOpacity(fades, 0f);
        foreach (GameObject hint in tutorialEffects)
            hint.SetActive(true);
        tutorialHintRoutine = StartCoroutine(PlayTutorialHint(fades));
    }

    static void CollectFades(GameObject effect, List<HintFade> fades)
    {
        foreach (var renderer in effect.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (!material) continue;

                if (material.HasProperty(SmokeOpacity))
                    fades.Add(new HintFade(renderer, i, material, SmokeOpacity));
                else if (material.HasProperty(LightOpacity))
                    fades.Add(new HintFade(renderer, i, material, LightOpacity));
            }
        }
    }

    void PlayHintSound()
    {
        if (!hintAudioSource || !hintAudioSource.isActiveAndEnabled)
            return;

        hintAudioSource.Stop();
        hintAudioSource.PlayOneShot(hintSound);
    }

    HintSetup FindMatchingSetup()
    {
        if (HintSetups_List == null || HintSetups_List.Count == 0 || !TryGetComponent(out MapManager map))
            return null;

        var player = MapManager.SpawnedPlayer;
        if (!player || player.scene != gameObject.scene || !player.TryGetComponent(out PlayerStats playerStats) ||
            playerStats.stats == null)
            return null;

        if (map.mapInfo_ToSave?.isCompleted == true)
            return HintSetups_List[HintSetups_List.Count - 1];

        Stats stats = playerStats.stats;
        var ownedAbilities = new HashSet<Abilities>();
        // Only abilities used by this level's hint rows affect matching.
        foreach (var setup in HintSetups_List)
        {
            if (setup?.abilitiesGot == null) continue;
            foreach (var ability in setup.abilitiesGot)
            {
                if (ability != Abilities.None && (stats.abilitiesGot_Temporary?.HasAbility(ability) == true ||
                    stats.abilitiesGot_Permanent?.HasAbility(ability) == true))
                    ownedAbilities.Add(ability);
            }
        }

        // The first matching row can intentionally leave its checkpoint unassigned.
        foreach (var setup in HintSetups_List)
            if (setup != null && setup.maxStepsGot == stats.steps_Max && MatchesAbilities(setup, ownedAbilities))
                return setup;

        return null;
    }

    GameObject FindHintEffect(HintSetup setup)
    {
        var checkpoint = setup?.checkpointToLighten;
        if (!checkpoint || checkpoint.scene != gameObject.scene)
            return null;

        foreach (var hint in checkpoint.GetComponentsInChildren<HintObject>(true))
            if (hint.hintObject)
                return hint.hintObject;
        return null;
    }

    static bool MatchesAbilities(HintSetup setup, HashSet<Abilities> ownedAbilities)
    {
        if (setup.abilitiesGot == null) return ownedAbilities.Count == 0;
        foreach (var ability in setup.abilitiesGot)
            if (ability != Abilities.None && !ownedAbilities.Contains(ability))
                return false;
        foreach (var ability in ownedAbilities)
            if (!setup.abilitiesGot.Contains(ability))
                return false;
        return true;
    }

    IEnumerator PlayHint()
    {
        print("6. OnHintButton");

        yield return PlayTimedHint(activeFades, playerHint: true);
        ClearHint();
        hintRoutine = null;

        if (restartRequested)
        {
            restartRequested = false;
            PerformHint(playPressSound: false);
        }
    }

    IEnumerator PlayTutorialHint(List<HintFade> fades)
    {
        yield return PlayTimedHint(fades, playerHint: false);
        ClearTutorialHints();
    }

    IEnumerator PlayTimedHint(List<HintFade> fades, bool playerHint)
    {
        yield return FadeHint(fades, 0f, 1f, playerHint);
        for (float elapsed = 0f; (!playerHint || !fadeOutRequested) && elapsed < hintDuration; elapsed += Time.deltaTime)
            yield return null;

        if (playerHint)
            fadeOutRequested = true;
        yield return FadeHint(fades, playerHint ? currentOpacity : 1f, 0f, playerHint);
    }

    IEnumerator FadeHint(List<HintFade> fades, float from, float to, bool playerHint)
    {
        print("7. OnHintButton");

        float duration = Mathf.Max(0.01f, hintFadeDuration);
        bool fadingIn = to > from;
        // Keep intermediate frames visible even when a pickup causes a long frame.
        for (float elapsed = 0f; (!playerHint || activeEffect) && elapsed < duration;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, duration / 4f))
        {
            if (playerHint && fadingIn && fadeOutRequested)
                yield break;

            float opacity = Mathf.SmoothStep(from, to, elapsed / duration);
            if (playerHint)
                currentOpacity = opacity;
            SetOpacity(fades, opacity);
            yield return null;
        }

        if (!playerHint || !fadingIn || !fadeOutRequested)
        {
            if (playerHint)
                currentOpacity = to;
            SetOpacity(fades, to);
        }
    }

    static void SetOpacity(List<HintFade> fades, float opacity)
    {
        foreach (var fade in fades)
            fade.SetOpacity(opacity);
    }

    void OnEnable()
    {
        Interactable_Pickup.Action_AbilityPickupGot += OnProgressPickup;
        PlayerStats.PermanentAbilitiesChanged += OnProgressPickup;
        Interactable_Pickup.Action_FootprintPickupGot += OnProgressPickup;
        Interactable_Pickup.Action_goalReached_Early += OnGoalReached;
    }

    void OnDisable()
    {
        Interactable_Pickup.Action_AbilityPickupGot -= OnProgressPickup;
        PlayerStats.PermanentAbilitiesChanged -= OnProgressPickup;
        Interactable_Pickup.Action_FootprintPickupGot -= OnProgressPickup;
        Interactable_Pickup.Action_goalReached_Early -= OnGoalReached;
        StopHint();
        if (tutorialHintRoutine != null)
            StopCoroutine(tutorialHintRoutine);
        ClearTutorialHints();
    }

    void ClearTutorialHints()
    {
        foreach (GameObject hint in tutorialEffects)
        {
            if (hint)
                Destroy(hint);
        }
        tutorialEffects.Clear();
        tutorialHintRoutine = null;
    }

    void OnProgressPickup()
    {
        if (activeEffect && !fadeOutRequested && FindMatchingSetup() != activeSetup)
            fadeOutRequested = true;
    }

    void OnGoalReached()
    {
        goalReached = true;
        restartRequested = false;
        fadeOutRequested = true;
    }

    void StopHint()
    {
        restartRequested = false;
        if (hintRoutine != null)
        {
            StopCoroutine(hintRoutine);
            hintRoutine = null;
        }
        ClearHint();
    }

    void ClearHint()
    {
        if (activeEffect)
        {
            activeEffect.SetActive(false);
            if (originalHintLocalPosition.HasValue)
                activeEffect.transform.localPosition = originalHintLocalPosition.Value;
        }
        originalHintLocalPosition = null;
        activeEffect = null;
        activeSetup = null;
        fadeOutRequested = false;

        foreach (var fade in activeFades)
            fade.Restore();
        activeFades.Clear();
    }

    sealed class HintFade
    {
        readonly Renderer renderer;
        readonly int materialIndex;
        readonly int property;
        readonly float fullOpacity;
        readonly MaterialPropertyBlock original = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock faded = new MaterialPropertyBlock();

        public HintFade(Renderer renderer, int materialIndex, Material material, int property)
        {
            this.renderer = renderer;
            this.materialIndex = materialIndex;
            this.property = property;
            renderer.GetPropertyBlock(original, materialIndex);
            if (original.isEmpty)
                renderer.GetPropertyBlock(faded);
            else
                renderer.GetPropertyBlock(faded, materialIndex);

            fullOpacity = faded.HasFloat(property) ? faded.GetFloat(property) : material.GetFloat(property);
        }

        public void SetOpacity(float opacity)
        {
            if (!renderer) return;
            faded.SetFloat(property, fullOpacity * opacity);
            renderer.SetPropertyBlock(faded, materialIndex);
        }

        public void Restore()
        {
            if (renderer)
                renderer.SetPropertyBlock(original.isEmpty ? null : original, materialIndex);
        }
    }
}

[Serializable]
public class HintSetup
{
    [Tooltip("Exact maximum step count shown in the HUD, including the starting steps.")]
    [Min(0)] public int maxStepsGot;
    [Tooltip("Exact set of owned abilities from this level's hint rows. Both temporary and permanent abilities count.")]
    public List<Abilities> abilitiesGot = new List<Abilities>();

    [Tooltip("Assign a checkpoint with a HintObject on it or on one of its children.")]
    public GameObject checkpointToLighten;
}
