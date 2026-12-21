using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class Player_AbilityButtonDisplay : MonoBehaviour
{
    [Header("Ability Parent")]
    public GameObject abilityParent;

    [Header("Ability Displays")]
    [SerializeField] GameObject abilitySprite_Swim;
    [SerializeField] GameObject abilitySprite_SwiftSwim;
    [SerializeField] GameObject abilitySprite_FreeSwim;
    [SerializeField] GameObject abilitySprite_Ascend;
    [SerializeField] GameObject abilitySprite_Descend;
    [SerializeField] GameObject abilitySprite_Dash;
    [SerializeField] GameObject abilitySprite_Jump;
    [SerializeField] GameObject abilitySprite_CeilingGrab;
    [SerializeField] GameObject abilitySprite_GrapplingHook;

    bool swimHighlighted;
    bool freeSwimHighlighted;
    private CanvasGroup abilityVisibility;


    //--------------------


    private void Start()
    {
        HideDisplay();
    }

    private void OnEnable()
    {
        MapManager.Action_EndIntroSequence += UpdateDisplay;
        SettingsManager.Action_SetNewStepDisplay += ApplyStepsDisplaySetting;

        //if (MapManager.Instance.haveIntroSequence)
        //    MapManager.Action_EndIntroSequence += UpdateDisplay;
        //else
        //    DataManager.Action_dataHasLoaded += UpdateDisplay;

        Interactable_Pickup.Action_AbilityPickupGot += UpdateDisplay;
        PlayerStats.PermanentAbilitiesChanged += UpdateDisplay;

        Movement.Action_StepTaken += CheckIfStandingInWater;
        Movement.Action_LandedFromFalling += CheckIfStandingInWater;
        Movement.Action_RespawnPlayerLate += RefreshAfterRespawn;

        Movement.Action_isDashing += Ability_Dash_Activation;
        Movement.Action_isDashing_Finished += Ability_Dash_Deactivation;
        Movement.Action_isJumping += Ability_Jump_Activation;
        Movement.Action_isJumping_Finished += Ability_Jump_Deactivation;

        Movement.Action_isSwiftSwim += Ability_SwiftSwim_Activation;
        Movement.Action_isSwiftSwim_Finished += Ability_SwiftSwim_Deactivation;

        Movement.Action_isAscending += Ability_Ascend_Activation;
        Movement.Action_isAscending_Finished += Ability_Ascend_Deactivation;
        Movement.Action_isDescending += Ability_Descend_Activation;
        Movement.Action_isDescending_Finished += Ability_Descend_Deactivation;

        Movement.Action_isGrapplingHooking += Ability_GrapplingHook_Activation;
        Movement.Action_isGrapplingHooking_Finished += Ability_GrapplingHook_Deactivation;

        Player_CeilingGrab.Action_isCeilingGrabbing += Ability_CeilingGrab_Activation;
        Player_CeilingGrab.Action_isCeilingGrabbing_Finished += Ability_CeilingGrab_Deactivation;
    }
    private void OnDisable()
    {
        if (rewardReveal != null)
        {
            StopCoroutine(rewardReveal);
            rewardReveal = null;
        }
        MapManager.Action_EndIntroSequence -= UpdateDisplay;
        SettingsManager.Action_SetNewStepDisplay -= ApplyStepsDisplaySetting;

        //if (MapManager.Instance.haveIntroSequence)
        //    MapManager.Action_EndIntroSequence -= UpdateDisplay;
        //else
        //    DataManager.Action_dataHasLoaded -= UpdateDisplay;

        Interactable_Pickup.Action_AbilityPickupGot -= UpdateDisplay;
        PlayerStats.PermanentAbilitiesChanged -= UpdateDisplay;

        Movement.Action_StepTaken -= CheckIfStandingInWater;
        Movement.Action_LandedFromFalling -= CheckIfStandingInWater;
        Movement.Action_RespawnPlayerLate -= RefreshAfterRespawn;

        Movement.Action_isDashing -= Ability_Dash_Activation;
        Movement.Action_isDashing_Finished -= Ability_Dash_Deactivation;
        Movement.Action_isJumping -= Ability_Jump_Activation;
        Movement.Action_isJumping_Finished -= Ability_Jump_Deactivation;

        Movement.Action_isSwiftSwim -= Ability_SwiftSwim_Activation;
        Movement.Action_isSwiftSwim_Finished -= Ability_SwiftSwim_Deactivation;

        Movement.Action_isAscending -= Ability_Ascend_Activation;
        Movement.Action_isAscending_Finished -= Ability_Ascend_Deactivation;
        Movement.Action_isDescending -= Ability_Descend_Activation;
        Movement.Action_isDescending_Finished -= Ability_Descend_Deactivation;

        Movement.Action_isGrapplingHooking -= Ability_GrapplingHook_Activation;
        Movement.Action_isGrapplingHooking_Finished -= Ability_GrapplingHook_Deactivation;

        Player_CeilingGrab.Action_isCeilingGrabbing -= Ability_CeilingGrab_Activation;
        Player_CeilingGrab.Action_isCeilingGrabbing_Finished -= Ability_CeilingGrab_Deactivation;
    }


    //--------------------


    void CheckIfStandingInWater()
    {
        GameObject block = Movement.Instance.blockStandingOn;
        bool inWater = block && block.TryGetComponent(out BlockInfo info) && info.blockElement == BlockElement.Water;
        Stats stats = PlayerStats.Instance.stats;
        var temporary = stats?.abilitiesGot_Temporary;
        var permanent = stats?.abilitiesGot_Permanent;

        UpdateSwimHighlight(abilitySprite_Swim, inWater && (temporary?.Snorkel == true || permanent?.Snorkel == true), ref swimHighlighted);
        UpdateSwimHighlight(abilitySprite_FreeSwim, inWater && (temporary?.Flippers == true || permanent?.Flippers == true), ref freeSwimHighlighted);
    }

    static void UpdateSwimHighlight(GameObject icon, bool shouldHighlight, ref bool highlighted)
    {
        if (!icon || !icon.activeInHierarchy)
        {
            highlighted = false;
            return;
        }

        if (highlighted == shouldHighlight || !icon.TryGetComponent(out AbilityUIAnimator animator))
            return;

        highlighted = shouldHighlight;
        if (highlighted)
            animator.Activating();
        else
            animator.Deactivating();
    }

    void RefreshAfterRespawn()
    {
        // The respawn animation resets the icons before the checkpoint tile is refreshed.
        swimHighlighted = false;
        freeSwimHighlighted = false;
        StartCoroutine(RefreshSwimHighlightsNextFrame());
    }

    IEnumerator RefreshSwimHighlightsNextFrame()
    {
        yield return null;
        if (isActiveAndEnabled)
            CheckIfStandingInWater();
    }


    //--------------------


    public void UpdateDisplay()
    {
        if (rewardReveal != null) return;
        if (abilityParent)
        {
            ApplyStepsDisplaySetting();
            abilityParent.SetActive(true);

            if (!abilityParent.activeInHierarchy) return;

            Ability_Appearances_Setup();
        }
        else
        {
            StartCoroutine(UpdateDisplay_Delay(0.4f));
        }
    }

    private bool cutsceneHidden;

    internal void SetCutsceneHidden(bool hidden)
    {
        cutsceneHidden = hidden;
        ApplyStepsDisplaySetting();
        var owned = PlayerStats.ExistingInstance?.stats?.abilitiesGot_Permanent;
        if (hidden)
        {
            CancelRewardReveal();
            beforeCutscene = owned?.Copy();
            newRewards.Clear();
            return;
        }

        if (beforeCutscene == null || owned == null || !abilityParent || !isActiveAndEnabled) return;
        foreach (Abilities ability in System.Enum.GetValues(typeof(Abilities)))
            if (owned.HasAbility(ability) && !beforeCutscene.HasAbility(ability))
                newRewards.Add(ability);
        beforeCutscene = null;
        if (newRewards.Count == 0 || abilityVisibility.alpha == 0f) return;

        HideDisplay();
        swimHighlighted = freeSwimHighlighted = false;
        rewardReveal = StartCoroutine(RevealRewards());
    }

    private AbilitiesGot beforeCutscene;
    private readonly HashSet<Abilities> newRewards = new();
    private Coroutine rewardReveal;

    internal void MarkNewReward(Abilities ability) => newRewards.Add(ability);

    private void CancelRewardReveal()
    {
        if (rewardReveal == null) return;
        StopCoroutine(rewardReveal);
        rewardReveal = null;
        if (abilityParent && abilityParent.activeInHierarchy)
        {
            foreach (var icon in abilityParent.GetComponentsInChildren<AbilityUIAnimator>(true))
                icon.isActive = false;
            Ability_Appearances_Setup();
        }
    }

    private IEnumerator RevealRewards()
    {
        // RestoreInterface runs under black. Wait for the return fade before animating.
        yield return null;
        while (CutSceneManager.Playing) yield return null;
        abilityParent.SetActive(true);
        var icons = abilityParent.GetComponentsInChildren<AbilityUIAnimator>(true);
        foreach (var icon in icons) icon.isActive = false;
        Ability_Appearances_Setup(newRewards);
        while (System.Array.Exists(icons, icon => icon && icon.isActiveAndEnabled && icon.IsAnimating))
            yield return null;
        yield return new WaitForSeconds(0.35f);
        rewardReveal = null;
        UpdateDisplay();
    }

    private void ApplyStepsDisplaySetting()
    {
        if (!abilityParent) return;

        if (!abilityVisibility && !abilityParent.TryGetComponent(out abilityVisibility))
            abilityVisibility = abilityParent.AddComponent<CanvasGroup>();

        bool showAbilities = !cutsceneHidden && DataManager.Instance.settingData_StoreList?.currentStepDisplay != StepDisplay.None;
        abilityVisibility.alpha = showAbilities ? 1f : 0f;
        abilityVisibility.blocksRaycasts = showAbilities;
    }

    IEnumerator UpdateDisplay_Delay(float waitTime)
    {
        yield return new WaitForSeconds(waitTime);

        if (rewardReveal == null) Ability_Appearances_Setup();
    }
    void Ability_Appearances_Setup(HashSet<Abilities> deferred = null)
    {
        var stats = PlayerStats.Instance.stats;
        void Show(GameObject icon, Abilities ability)
        {
            if (deferred != null && deferred.Contains(ability)) return;
            Ability_Appearance(icon, stats.abilitiesGot_Temporary.HasAbility(ability),
                stats.abilitiesGot_Permanent.HasAbility(ability));
        }

        Show(abilitySprite_Swim, Abilities.Snorkel);
        Show(abilitySprite_SwiftSwim, Abilities.OxygenTank);
        Show(abilitySprite_FreeSwim, Abilities.Flippers);
        Show(abilitySprite_Ascend, Abilities.DrillHelmet);
        Show(abilitySprite_Descend, Abilities.DrillBoots);
        Show(abilitySprite_Dash, Abilities.HandDrill);
        Show(abilitySprite_Jump, Abilities.SpringShoes);
        Show(abilitySprite_CeilingGrab, Abilities.ClimingGloves);
        Show(abilitySprite_GrapplingHook, Abilities.GrapplingHook);
        CheckIfStandingInWater();
    }

    void Ability_Appearance(GameObject abilityObject, bool tempAbility, bool permAbility)
    {
        if (tempAbility || permAbility)
        {
            if (!abilityObject.GetComponent<AbilityUIAnimator>().isActive)
                abilityObject.GetComponent<RectTransform>().localScale = Vector3.zero;

            abilityObject.SetActive(true);

            if (!abilityObject.GetComponent<AbilityUIAnimator>().isActive)
                abilityObject.GetComponent<AbilityUIAnimator>().Appearing();
        }
        else
        {
            abilityObject.SetActive(false);
        }
    }

    public void HideDisplay()
    {
        abilitySprite_Swim.SetActive(false);
        abilitySprite_SwiftSwim.SetActive(false);
        abilitySprite_FreeSwim.SetActive(false);
        abilitySprite_Ascend.SetActive(false);
        abilitySprite_Descend.SetActive(false);
        abilitySprite_Dash.SetActive(false);
        abilitySprite_Jump.SetActive(false);
        abilitySprite_CeilingGrab.SetActive(false);
        abilitySprite_GrapplingHook.SetActive(false);
    }


    //--------------------


    void Ability_SwiftSwim_Activation()
    {
        abilitySprite_SwiftSwim.GetComponent<AbilityUIAnimator>().Activating();
    }
    void Ability_SwiftSwim_Deactivation()
    {
        abilitySprite_SwiftSwim.GetComponent<AbilityUIAnimator>().Deactivating();
    }


    void Ability_Ascend_Activation()
    {
        abilitySprite_Ascend.GetComponent<AbilityUIAnimator>().Activating();
    }
    void Ability_Ascend_Deactivation()
    {
        abilitySprite_Ascend.GetComponent<AbilityUIAnimator>().Deactivating();
    }
    void Ability_Descend_Activation()
    {
        abilitySprite_Descend.GetComponent<AbilityUIAnimator>().Activating();
    }
    void Ability_Descend_Deactivation()
    {
        abilitySprite_Descend.GetComponent<AbilityUIAnimator>().Deactivating();
    }


    void Ability_Dash_Activation()
    {
        abilitySprite_Dash.GetComponent<AbilityUIAnimator>().Activating();
    }
    void Ability_Dash_Deactivation()
    {
        abilitySprite_Dash.GetComponent<AbilityUIAnimator>().Deactivating();
    }
    void Ability_Jump_Activation()
    {
        abilitySprite_Jump.GetComponent<AbilityUIAnimator>().Activating();
    }
    void Ability_Jump_Deactivation()
    {
        abilitySprite_Jump.GetComponent<AbilityUIAnimator>().Deactivating();
    }
    void Ability_CeilingGrab_Activation()
    {
        abilitySprite_CeilingGrab.GetComponent<AbilityUIAnimator>().Activating();
    }
    void Ability_CeilingGrab_Deactivation()
    {
        abilitySprite_CeilingGrab.GetComponent<AbilityUIAnimator>().Deactivating();
    }
    void Ability_GrapplingHook_Activation()
    {
        abilitySprite_GrapplingHook.GetComponent<AbilityUIAnimator>().Activating();
    }
    void Ability_GrapplingHook_Deactivation()
    {
        abilitySprite_GrapplingHook.GetComponent<AbilityUIAnimator>().Deactivating();
    }
}
