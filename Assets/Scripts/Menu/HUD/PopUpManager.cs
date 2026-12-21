using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PopUpManager : Singleton<PopUpManager>
{
    [Header("Parents")]
    [SerializeField] GameObject popupManager;


    //-----


    //Pickups
    [Header("Popup - Parents")]
    [SerializeField] GameObject popup_LevelName_Parent;
    [SerializeField] GameObject popup_Footprint_Parent;
    [SerializeField] GameObject popup_Essence_Parent;
    [SerializeField] GameObject popup_Skin_Parent;

    [Header("Popup - Children")]
    [SerializeField] List<GameObject> popup_LevelName_Children;
    [SerializeField] List<GameObject> popup_Footprint_Children;
    [SerializeField] List<GameObject> popup_Essence_Children;
    [SerializeField] List<GameObject> popup_Skin_Children;

    [Header("Popup - Text")]
    [SerializeField] TextMeshProUGUI popup_LevelName_Text;


    //-----


    //Abilities
    [Header("Ability Active State")]
    public bool ability_Active;
    public bool ability_CanBeClosed;
    public float ability_CanBeClosed_Timer = 0.5f;

    [Header("Abilities - Parents")]
    [SerializeField] GameObject ability_SwimSuit_Parent;
    [SerializeField] GameObject ability_SwiftSwim_Parent;
    [SerializeField] GameObject ability_Freeswim_Parent;

    [SerializeField] GameObject ability_Ascend_Parent;
    [SerializeField] GameObject ability_Descend_Parent;

    [SerializeField] GameObject ability_Dash_Parent;
    [SerializeField] GameObject ability_Jump_Parent;

    [SerializeField] GameObject ability_GrapplingHook_Parent;
    [SerializeField] GameObject ability_CeilingGrab_Parent;

    [Header("Abilities - Children")]
    [SerializeField] List<GameObject> abilities_SwimSuit_Children;
    [SerializeField] List<GameObject> abilities_SwiftSwim_Children;
    [SerializeField] List<GameObject> abilities_Freeswim_Children;
    [SerializeField] List<GameObject> abilities_Ascend_Children;
    [SerializeField] List<GameObject> abilities_Descend_Children;
    [SerializeField] List<GameObject> abilities_Dash_Children;
    [SerializeField] List<GameObject> abilities_Jump_Children;
    [SerializeField] List<GameObject> abilities_GrapplingHook_Children;
    [SerializeField] List<GameObject> abilities_CeilingGrab_Children;


    //-----


    //Hats
    [Header("Hats - Parents")]
    [SerializeField] GameObject hats_Floríel_Parent;
    [SerializeField] GameObject hats_Archie_Parent;
    [SerializeField] GameObject hats_Aisa_Parent;
    [SerializeField] GameObject hats_Granith_Parent;
    [SerializeField] GameObject hats_Mossy_Parent;
    [SerializeField] GameObject hats_Larry_Parent;

    [Header("Hats - Children")]
    [SerializeField] List<GameObject> hats_Floríel_Children;
    [SerializeField] List<GameObject> hats_Archie_Children;
    [SerializeField] List<GameObject> hats_Aisa_Children;
    [SerializeField] List<GameObject> hats_Granith_Children;
    [SerializeField] List<GameObject> hats_Mossy_Children;
    [SerializeField] List<GameObject> hats_Larry_Children;


    //-----


    //One Timer
    [Header("One Timer")]
    public bool oneTimer_Active;
    public bool oneTimer_CanBeClosed;
    public float oneTimer_CanBeClosed_Timer = 0.5f;

    [Header("Footprint")]
    public GameObject footprint_Parent;
    public List<GameObject> footprint_Children;


    //-----

    [Header("Fade Settings")]
    public float fadeDuration_In = 0.35f;
    public float fadeDuration_Out = 0.75f;
    //public float fadeDuration_Ability_In = 0.35f;
    //public float fadeDuration_Ability_Out = 0.65f;
    [SerializeField] float pickupMessageDuration = 1.5f;
    [SerializeField] float levelNameMessageDuration = 3f;

    // Keep track of running fades so we can stop/replace them per parent
    private readonly Dictionary<GameObject, Coroutine> _runningFades = new();
    private (GameObject Panel, List<GameObject> Children, float Duration) pendingPickup;
    private GameObject activePickupPanel;
    private Coroutine pickupNotifications;


    //--------------------


    public void OnEnable()
    {
        DataManager.Action_dataHasLoaded += ShowLevelNamePopup;
        //MapManager.Action_StartIntroSequence += ShowLevelNamePopup;

        Interactable_Pickup.Action_FootprintPickupGot += ShowFootprintPopup;
        Interactable_Pickup.Action_EssencePickupGot += ShowEssencePopup;
        Interactable_Pickup.Action_SkinPickupGot += ShowSkinPopup;
    }
    private void OnDisable()
    {
        DataManager.Action_dataHasLoaded -= ShowLevelNamePopup;
        //MapManager.Action_StartIntroSequence -= ShowLevelNamePopup;

        Interactable_Pickup.Action_FootprintPickupGot -= ShowFootprintPopup;
        Interactable_Pickup.Action_EssencePickupGot -= ShowEssencePopup;
        Interactable_Pickup.Action_SkinPickupGot -= ShowSkinPopup;

        if (pickupNotifications != null)
            StopCoroutine(pickupNotifications);
        pickupNotifications = null;
        pendingPickup = default;

        if (activePickupPanel)
        {
            StopFadeIfRunning(activePickupPanel);
            activePickupPanel.SetActive(false);
        }
        activePickupPanel = null;
    }


    //--------------------


    void ShowLevelNamePopup()
    {
        StartCoroutine(LevelNameRoutine());
    }
    void ShowFootprintPopup()
    {
        if (!DataManager.Instance.oneTimeRunData_Store.pickup_FirstFootprint)
        {
            if (GuidePopupsEnabled)
                ShowOneTimerPopup(footprint_Parent, footprint_Children);
            else
                ShowPickupNotification(popup_Footprint_Parent, popup_Footprint_Children, 1.5f);

            DataManager.Instance.oneTimeRunData_Store.pickup_FirstFootprint = true;
            DataPersistanceManager.instance.SaveGame();
        }
        else
        {
            ShowPickupNotification(popup_Footprint_Parent, popup_Footprint_Children, 1.5f);
        }
    }
    void ShowEssencePopup()
    {
        ShowPickupNotification(popup_Essence_Parent, popup_Essence_Children, 1.5f);
    }
    void ShowSkinPopup(SkinType skin)
    {
        ShowPickupNotification(popup_Skin_Parent, popup_Skin_Children, 3f);
    }

    //-----

    public void ShowAbilityPopup(Abilities ability)
    {
        if (GuidePopupsEnabled)
            StartCoroutine(ShowAbilityPopup_Routine(ability, 0.5f));
    }

    private static bool GuidePopupsEnabled => DataManager.Instance.settingData_StoreList?.disableGuidePopups != true;

    IEnumerator ShowAbilityPopup_Routine(Abilities ability, float waitTime)
    {
        ability_Active = true;
        PlayerManager.Instance.PauseGame();

        yield return new WaitForSeconds(waitTime);

        switch (ability)
        {
            case Abilities.None:
                break;

            case Abilities.Snorkel:
                ShowDisplay(popupManager, ability_SwimSuit_Parent, abilities_SwimSuit_Children);
                break;
            case Abilities.Flippers:
                ShowDisplay(popupManager, ability_SwiftSwim_Parent, abilities_SwiftSwim_Children);
                break;
            case Abilities.OxygenTank:
                ShowDisplay(popupManager, ability_Freeswim_Parent, abilities_Freeswim_Children);
                break;
            case Abilities.DrillHelmet:
                ShowDisplay(popupManager, ability_Ascend_Parent, abilities_Ascend_Children);
                break;
            case Abilities.DrillBoots:
                ShowDisplay(popupManager, ability_Descend_Parent, abilities_Descend_Children);
                break;
            case Abilities.HandDrill:
                ShowDisplay(popupManager, ability_Dash_Parent, abilities_Dash_Children);
                break;
            case Abilities.SpringShoes:
                ShowDisplay(popupManager, ability_Jump_Parent, abilities_Jump_Children);
                break;
            case Abilities.ClimingGloves:
                ShowDisplay(popupManager, ability_CeilingGrab_Parent, abilities_CeilingGrab_Children);
                break;
            case Abilities.GrapplingHook:
                ShowDisplay(popupManager, ability_GrapplingHook_Parent, abilities_GrapplingHook_Children);
                break;

            default:
                break;
        }

        yield return new WaitForSeconds(ability_CanBeClosed_Timer);

        ability_CanBeClosed = true;
    }
    public void HideAbilityPopup()
    {
        ability_Active = false;
        StartCoroutine(ButtonCanBePressedDuringAbilityMenuFadeIut_Delay(0.4f));
        PlayerManager.Instance.UnpauseGame();

        HideDisplay(popupManager, ability_SwimSuit_Parent, abilities_SwimSuit_Children);
        HideDisplay(popupManager, ability_SwiftSwim_Parent, abilities_SwiftSwim_Children);
        HideDisplay(popupManager, ability_Freeswim_Parent, abilities_Freeswim_Children);

        HideDisplay(popupManager, ability_Ascend_Parent, abilities_Ascend_Children);
        HideDisplay(popupManager, ability_Descend_Parent, abilities_Descend_Children);

        HideDisplay(popupManager, ability_Dash_Parent, abilities_Dash_Children);
        HideDisplay(popupManager, ability_Jump_Parent, abilities_Jump_Children);

        HideDisplay(popupManager, ability_CeilingGrab_Parent, abilities_CeilingGrab_Children);
        HideDisplay(popupManager, ability_GrapplingHook_Parent, abilities_GrapplingHook_Children);
    }
    IEnumerator ButtonCanBePressedDuringAbilityMenuFadeIut_Delay(float waitTime)
    {
        yield return new WaitForSeconds(waitTime);

        ability_CanBeClosed = false;
    }


    //-----


    public void ShowHat_Floríel()
    {
        print("3. ShowHat_Floríel");
        StartCoroutine(HatRoutine(hats_Floríel_Parent, hats_Floríel_Children));
    }
    public void ShowHat_Archie()
    {
        StartCoroutine(HatRoutine(hats_Archie_Parent, hats_Archie_Children));
    }
    public void ShowHat_Aisa()
    {
        StartCoroutine(HatRoutine(hats_Aisa_Parent, hats_Aisa_Children));
    }
    public void ShowHat_Granith()
    {
        StartCoroutine(HatRoutine(hats_Granith_Parent, hats_Granith_Children));
    }
    public void ShowHat_Mossy()
    {
        StartCoroutine(HatRoutine(hats_Mossy_Parent, hats_Mossy_Children));
    }
    public void ShowHat_Larry()
    {
        StartCoroutine(HatRoutine(hats_Larry_Parent, hats_Larry_Children));
    }


    //--------------------


    IEnumerator LevelNameRoutine()
    {
        yield return null;
        var map = MapManager.ExistingInstance;
        while (map && map.isActiveAndEnabled && !map.IntroDecisionMade) yield return null;
        if (!map || map.OpenedWithCutscene) yield break;
        ShowDisplay(popupManager, popup_LevelName_Parent, popup_LevelName_Children);

        if (MapManager.Instance.gameObject.GetComponent<TMPro_TextDisplay>())
            popup_LevelName_Text.text = MapManager.Instance.gameObject.GetComponent<TMPro_TextDisplay>().GetText();

        //switch (DataManager.Instance.settingData_StoreList.currentLanguage)
        //{
        //    case Languages.Norwegian:
        //        popup_LevelName_Text.text = MapManager.Instance.mapInfo_ToSave.mapNameDisplay.mapNameDisplay_norwegian;
        //        break;
        //    case Languages.English:
        //        popup_LevelName_Text.text = MapManager.Instance.mapInfo_ToSave.mapNameDisplay.mapNameDisplay_english;
        //        break;
        //    case Languages.German:
        //        popup_LevelName_Text.text = MapManager.Instance.mapInfo_ToSave.mapNameDisplay.mapNameDisplay_german;
        //        break;
        //    case Languages.Japanese:
        //        popup_LevelName_Text.text = MapManager.Instance.mapInfo_ToSave.mapNameDisplay.mapNameDisplay_japanese;
        //        break;
        //    case Languages.Chinese:
        //        popup_LevelName_Text.text = MapManager.Instance.mapInfo_ToSave.mapNameDisplay.mapNameDisplay_chinese;
        //        break;
        //    case Languages.Korean:
        //        popup_LevelName_Text.text = MapManager.Instance.mapInfo_ToSave.mapNameDisplay.mapNameDisplay_korean;
        //        break;

        //    default:
        //        break;
        //}

        yield return new WaitForSeconds(levelNameMessageDuration);

        HideDisplay(popupManager, popup_LevelName_Parent, popup_LevelName_Children);
    }
    private void ShowPickupNotification(GameObject panel, List<GameObject> children, float durationMultiplier)
    {
        if (!panel)
            return;

        pendingPickup = (panel, children, pickupMessageDuration * durationMultiplier);
        if (pickupNotifications == null)
            pickupNotifications = StartCoroutine(RunPickupNotifications());
    }

    private IEnumerator RunPickupNotifications()
    {
        while (pendingPickup.Panel)
        {
            var notification = pendingPickup;
            pendingPickup = default;
            activePickupPanel = notification.Panel;
            ShowDisplay(popupManager, activePickupPanel, notification.Children);

            float remaining = notification.Duration;
            do
            {
                yield return null;
                remaining -= Time.deltaTime;
            } while (!pendingPickup.Panel && remaining > 0f);

            Coroutine fadeOut = StartFadeOut(activePickupPanel);
            if (fadeOut != null)
                yield return fadeOut;

            activePickupPanel = null;
        }

        pickupNotifications = null;
    }


    //--------------------


    IEnumerator HatRoutine(GameObject parent, List<GameObject> childerenLIst)
    {
        ShowDisplay(popupManager, parent, childerenLIst);

        yield return new WaitForSeconds(pickupMessageDuration * 3f);

        HideDisplay(popupManager, parent, childerenLIst);
    }


    //--------------------


    public void ShowOneTimerPopup(GameObject parent, List<GameObject> children)
    {
        StartCoroutine(ShowOneTimer_Routine(parent, children, 0.5f));
    }
    IEnumerator ShowOneTimer_Routine(GameObject parent, List<GameObject> children, float waitTime)
    {
        oneTimer_Active = true;
        PlayerManager.Instance.PauseGame();

        yield return new WaitForSeconds(waitTime);

        ShowDisplay(popupManager, parent, children);

        yield return new WaitForSeconds(oneTimer_CanBeClosed_Timer);

        oneTimer_CanBeClosed = true;
    }
    public void HideOneTimerPopup()
    {
        StartCoroutine(ButtonCanBePressedDuringOneTimerMenuFadeIut_Delay(footprint_Parent, footprint_Children, 0.4f));
    }
    IEnumerator ButtonCanBePressedDuringOneTimerMenuFadeIut_Delay(GameObject parent, List<GameObject> children, float waitTime)
    {
        oneTimer_Active = false;
        PlayerManager.Instance.UnpauseGame();

        HideDisplay(popupManager, parent, children);

        yield return new WaitForSeconds(waitTime);

        oneTimer_CanBeClosed = false;
    }


    //--------------------


    public void ShowDisplay(GameObject popupParent, GameObject categoryParent, List<GameObject> controllerVersions_Child)
    {
        if (categoryParent == null) return;

        popupParent.SetActive(true);
        popupManager.SetActive(true);

        if (ControllerState.Instance.activeController == InputType.Keyboard)
            controllerVersions_Child[0].SetActive(true);
        else if (ControllerState.Instance.activeController == InputType.PlayStation)
            controllerVersions_Child[1].SetActive(true);
        else if (ControllerState.Instance.activeController == InputType.Xbox)
            controllerVersions_Child[2].SetActive(true);

        StopFadeIfRunning(categoryParent);

        categoryParent.SetActive(true);

        var cg = GetOrAddCanvasGroup(categoryParent);
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        _runningFades[categoryParent] = StartCoroutine(FadeUI(categoryParent, 0f, 1f, fadeDuration_In, disableParentAtEnd: false));
    }
    public void HideDisplay(GameObject popupParent, GameObject categoryParent, List<GameObject> controllerVersions_Child)
    {
        StartFadeOut(categoryParent);
    }

    private Coroutine StartFadeOut(GameObject categoryParent)
    {
        if (categoryParent == null) return null;

        StopFadeIfRunning(categoryParent);

        if (!categoryParent.activeInHierarchy) return null;

        var cg = GetOrAddCanvasGroup(categoryParent);
        cg.interactable = false;
        cg.blocksRaycasts = false;

        Coroutine fadeOut = StartCoroutine(FadeUI(categoryParent, cg.alpha, 0f, fadeDuration_Out, disableParentAtEnd: true));
        _runningFades[categoryParent] = fadeOut;
        return fadeOut;
    }

    void StopFadeIfRunning(GameObject parent)
    {
        if (_runningFades.TryGetValue(parent, out var c) && c != null)
            StopCoroutine(c);

        _runningFades[parent] = null;
    }
    CanvasGroup GetOrAddCanvasGroup(GameObject parent)
    {
        if (!parent.TryGetComponent(out CanvasGroup cg))
            cg = parent.AddComponent<CanvasGroup>();

        return cg;
    }
    IEnumerator FadeUI(GameObject parent, float from, float to, float duration, bool disableParentAtEnd)
    {
        var cg = GetOrAddCanvasGroup(parent);

        if (duration <= 0f)
        {
            cg.alpha = to;

            bool visible = to >= 1f;
            cg.interactable = visible;
            cg.blocksRaycasts = visible;

            if (disableParentAtEnd && !visible)
                parent.SetActive(false);

            yield break;
        }

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float eased = Mathf.SmoothStep(0f, 1f, t);
            cg.alpha = Mathf.Lerp(from, to, eased);
            yield return null;
        }

        cg.alpha = to;

        bool nowVisible = to >= 1f;
        cg.interactable = nowVisible;
        cg.blocksRaycasts = nowVisible;

        if (disableParentAtEnd && !nowVisible)
            parent.SetActive(false);
    }
}
