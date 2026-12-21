using System.Collections;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class PauseMenuManager : Singleton<PauseMenuManager>
{
    public static event Action Action_openPauseMenu;
    public static event Action Action_closePauseMenu;

    public bool isVisible;
    public bool isActive;

    [Header("Parents")]
    public GameObject pauseMenu_Parent;

    public GameObject pauseMenu_MainMenu_Parent;
    public GameObject pauseMenu_Skins_Parent;
    public GameObject pauseMenu_Options_Parent;
    public GameObject pauseMenu_Info_Parent;

    public GameObject pauseMenu_StartButton;

    [Header("Menu State")]
    public MenuState menuState;

    [Header("LevelDisplay")]
    public GameObject levelDisplay_Parent;
    [SerializeField] TextMeshProUGUI levelName;
    [SerializeField] Image glueplantImage;
    [SerializeField] Image skinImage;

    [SerializeField] TextMeshProUGUI glueplant_Aquired;
    [SerializeField] TextMeshProUGUI Essence_Aquired;
    [SerializeField] TextMeshProUGUI Skin_Aquired;
    [SerializeField] TextMeshProUGUI StepsMax_Aquired;

    [SerializeField] GameObject ability_Swimming;
    [SerializeField] GameObject ability_SwiftSwim;
    [SerializeField] GameObject ability_Flippers;
    [SerializeField] GameObject ability_Ascend;
    [SerializeField] GameObject ability_Descend;
    [SerializeField] GameObject ability_Jumping;
    [SerializeField] GameObject ability_GrapplingHook;
    [SerializeField] GameObject ability_Dash;
    [SerializeField] GameObject ability_CeilingGrab;

    [Header("LevelInfo Display")]
    [SerializeField] Image levelName_FillImage;
    [SerializeField] Image glueplant_FillImage;
    [SerializeField] Image essence_FillImage;
    [SerializeField] Image skin_FillImage;
    [SerializeField] Image footprint_FillImage;

    [Header("Glueplant Sprites")]
    #region Sprites
    public Sprite glueplant_PauseMenu_Rivergreen;
    public Sprite glueplant_PauseMenu_Sandlands;
    public Sprite glueplant_PauseMenu_Frostfield;
    public Sprite glueplant_PauseMenu_Firevein;
    public Sprite glueplant_PauseMenu_Witchmire;
    public Sprite glueplant_PauseMenu_Metalworks;
    #endregion

    [Header("Skin Sprites")]
    #region Sprites
    public Sprite sprite_PauseMenu_HUB;
    public Sprite sprite_PauseMenu_HUB_SourceBlock;

    public Sprite sprite_PauseMenu_Rivergreen_Lv1;
    public Sprite sprite_PauseMenu_Rivergreen_Lv2;
    public Sprite sprite_PauseMenu_Rivergreen_Lv3;
    public Sprite sprite_PauseMenu_Rivergreen_Lv4;
    public Sprite sprite_PauseMenu_Rivergreen_Lv5;

    public Sprite sprite_PauseMenu_Sandlands_Lv1;
    public Sprite sprite_PauseMenu_Sandlands_Lv2;
    public Sprite sprite_PauseMenu_Sandlands_Lv3;
    public Sprite sprite_PauseMenu_Sandlands_Lv4;
    public Sprite sprite_PauseMenu_Sandlands_Lv5;

    public Sprite sprite_PauseMenu_Frostfield_Lv1;
    public Sprite sprite_PauseMenu_Frostfield_Lv2;
    public Sprite sprite_PauseMenu_Frostfield_Lv3;
    public Sprite sprite_PauseMenu_Frostfield_Lv4;
    public Sprite sprite_PauseMenu_Frostfield_Lv5;

    public Sprite sprite_PauseMenu_Firevein_Lv1;
    public Sprite sprite_PauseMenu_Firevein_Lv2;
    public Sprite sprite_PauseMenu_Firevein_Lv3;
    public Sprite sprite_PauseMenu_Firevein_Lv4;
    public Sprite sprite_PauseMenu_Firevein_Lv5;

    public Sprite sprite_PauseMenu_Witchmire_Lv1;
    public Sprite sprite_PauseMenu_Witchmire_Lv2;
    public Sprite sprite_PauseMenu_Witchmire_Lv3;
    public Sprite sprite_PauseMenu_Witchmire_Lv4;
    public Sprite sprite_PauseMenu_Witchmire_Lv5;

    public Sprite sprite_PauseMenu_Metalworks_Lv1;
    public Sprite sprite_PauseMenu_Metalworks_Lv2;
    public Sprite sprite_PauseMenu_Metalworks_Lv3;
    public Sprite sprite_PauseMenu_Metalworks_Lv4;
    public Sprite sprite_PauseMenu_Metalworks_Lv5;
    #endregion


    [Header("Active Button")]
    public Button activeMainButton;
    public Button activeAbilityButton;


    //--------------------


    private void Update()
    {
        if (isVisible)
            PlayerManager.Instance.PauseGame();
    }

    private void OnEnable()
    {
        Movement.Action_StepTaken += SetLevelInfo;
        Movement.Action_RespawnPlayer += SetLevelInfo;
        Map_SaveInfo.Action_SetupMap_hasLoaded += SetLevelInfo;
        SettingsManager.Action_SetNewLanguage += SetLevelInfo;
    }
    private void OnDisable()
    {
        Movement.Action_StepTaken -= SetLevelInfo;
        Movement.Action_RespawnPlayer -= SetLevelInfo;
        Map_SaveInfo.Action_SetupMap_hasLoaded -= SetLevelInfo;
        SettingsManager.Action_SetNewLanguage -= SetLevelInfo;
    }


    //--------------------


    public void OpenPauseMenu()
    {
        if (CutSceneManager.Playing) return;
        if (PlayerManager.Instance.npcInteraction) return;

        Action_openPauseMenu?.Invoke();

        SetLevelInfo();

        ShowPausePage(MenuState.Pause_Menu_Main);
        pauseMenu_Parent.SetActive(true);

        isActive = true;

        //Set the first selected button for controller input
        EventSystem.current.SetSelectedGameObject(pauseMenu_StartButton);

        StartCoroutine(CheckPauseMenu());
    }

    public void ClosePauseMenu()
    {
        if (DataPersistanceManager.GameplayInputBlocked)
            return;

        ////Set the first selected button for controller input
        //EventSystem.current.SetSelectedGameObject(pauseMenu_StartButton);
        //print("8. pauseMenuManager = true");

        pauseMenu_Parent.SetActive(false);
        ShowPausePage(MenuState.None);
        isVisible = false;
        isActive = false;
        PlayerManager.Instance.pauseGame = Player_KeyInputs.Instance.freeCam_isPressed;
        Action_closePauseMenu_Action();
    }

    internal void ShowPausePage(MenuState state)
    {
        if (menuState == MenuState.Pause_Menu_Info && state != MenuState.Pause_Menu_Info)
            MenuManager.Instance.CloseInfoMenu();

        menuState = state;
        pauseMenu_MainMenu_Parent.SetActive(state == MenuState.Pause_Menu_Main);
        pauseMenu_Skins_Parent.SetActive(state == MenuState.Pause_Menu_Skins);
        if (state == MenuState.Pause_Menu_Options)
            pauseMenu_Options_Parent.SetActive(true);
        else
            MenuManager.CloseOptionsMenu(pauseMenu_Options_Parent);

        if (pauseMenu_Info_Parent)
        {
            pauseMenu_Info_Parent.SetActive(state == MenuState.Pause_Menu_Info);
            if (state == MenuState.Pause_Menu_Info)
                MenuManager.Instance.OpenInfoMenu();
        }
    }

    IEnumerator CheckPauseMenu()
    {
        ////Set the first selected button for controller input
        //EventSystem.current.SetSelectedGameObject(pauseMenu_StartButton);
        //print("9. pauseMenuManager = true");

        yield return null /*new WaitForSeconds(0.02f)*/;
        isVisible = true;
    }


    //--------------------


    void SetLevelInfo()
    {
        Map_SaveInfo mapInfo = SaveLoad_MapInfo.Instance.GetMapInfo(MapManager.Instance.mapInfo_ToSave.mapName);
        if (mapInfo == null) { return; }

        //Set variables

        if (MapManager.Instance.gameObject && MapManager.Instance.gameObject.GetComponent<TMPro_TextDisplay>())
            levelName.text = MapManager.Instance.gameObject.GetComponent<TMPro_TextDisplay>().GetText();

        //Skin
        skinImage.sprite = SelectSpriteForLevel(mapInfo.skintype);


        //-----


        //Changeable variables

        //Glueplant
        switch (mapInfo.skintype)
        {
            case SkinType.None:
                break;

            case SkinType.Default:
                break;

            case SkinType.Rivergreen_Lv1:
                glueplantImage.sprite = glueplant_PauseMenu_Rivergreen;
                break;
            case SkinType.Rivergreen_Lv2:
                glueplantImage.sprite = glueplant_PauseMenu_Rivergreen;
                break;
            case SkinType.Rivergreen_Lv3:
                glueplantImage.sprite = glueplant_PauseMenu_Rivergreen;
                break;
            case SkinType.Rivergreen_Lv4:
                glueplantImage.sprite = glueplant_PauseMenu_Rivergreen;
                break;
            case SkinType.Rivergreen_Lv5:
                glueplantImage.sprite = glueplant_PauseMenu_Rivergreen;
                break;

            case SkinType.Sandlands_Lv1:
                glueplantImage.sprite = glueplant_PauseMenu_Sandlands;
                break;
            case SkinType.Sandlands_Lv2:
                glueplantImage.sprite = glueplant_PauseMenu_Sandlands;
                break;
            case SkinType.Sandlands_Lv3:
                glueplantImage.sprite = glueplant_PauseMenu_Sandlands;
                break;
            case SkinType.Sandlands_Lv4:
                glueplantImage.sprite = glueplant_PauseMenu_Sandlands;
                break;
            case SkinType.Sandlands_Lv5:
                glueplantImage.sprite = glueplant_PauseMenu_Sandlands;
                break;

            case SkinType.Frostfield_Lv1:
                glueplantImage.sprite = glueplant_PauseMenu_Frostfield;
                break;
            case SkinType.Frostfield_Lv2:
                glueplantImage.sprite = glueplant_PauseMenu_Frostfield;
                break;
            case SkinType.Frostfield_Lv3:
                glueplantImage.sprite = glueplant_PauseMenu_Frostfield;
                break;
            case SkinType.Frostfield_Lv4:
                glueplantImage.sprite = glueplant_PauseMenu_Frostfield;
                break;
            case SkinType.Frostfield_Lv5:
                glueplantImage.sprite = glueplant_PauseMenu_Frostfield;
                break;

            case SkinType.Firevein_Lv1:
                glueplantImage.sprite = glueplant_PauseMenu_Firevein;
                break;
            case SkinType.Firevein_Lv2:
                glueplantImage.sprite = glueplant_PauseMenu_Firevein;
                break;
            case SkinType.Firevein_Lv3:
                glueplantImage.sprite = glueplant_PauseMenu_Firevein;
                break;
            case SkinType.Firevein_Lv4:
                glueplantImage.sprite = glueplant_PauseMenu_Firevein;
                break;
            case SkinType.Firevein_Lv5:
                glueplantImage.sprite = glueplant_PauseMenu_Firevein;
                break;

            case SkinType.Witchmire_Lv1:
                glueplantImage.sprite = glueplant_PauseMenu_Witchmire;
                break;
            case SkinType.Witchmire_Lv2:
                glueplantImage.sprite = glueplant_PauseMenu_Witchmire;
                break;
            case SkinType.Witchmire_Lv3:
                glueplantImage.sprite = glueplant_PauseMenu_Witchmire;
                break;
            case SkinType.Witchmire_Lv4:
                glueplantImage.sprite = glueplant_PauseMenu_Witchmire;
                break;
            case SkinType.Witchmire_Lv5:
                glueplantImage.sprite = glueplant_PauseMenu_Witchmire;
                break;

            case SkinType.Metalworks_Lv1:
                glueplantImage.sprite = glueplant_PauseMenu_Metalworks;
                break;
            case SkinType.Metalworks_Lv2:
                glueplantImage.sprite = glueplant_PauseMenu_Metalworks;
                break;
            case SkinType.Metalworks_Lv3:
                glueplantImage.sprite = glueplant_PauseMenu_Metalworks;
                break;
            case SkinType.Metalworks_Lv4:
                glueplantImage.sprite = glueplant_PauseMenu_Metalworks;
                break;
            case SkinType.Metalworks_Lv5:
                glueplantImage.sprite = glueplant_PauseMenu_Metalworks;
                break;

            default:
                break;
        }

        LevelNames level = MapManager.Instance.levelName;
        StandStats stands = DataManager.Instance.glueplantStandStats_Store?.GetForLevel(level);
        int glueplantTotal = GlueplantStandStats.IsMetalworks(level) ? StandStats.StandsPerLevel : 1;
        int glueplantCounter = stands?.CountTaken ?? (mapInfo.isCompleted ? 1 : 0);
        glueplant_Aquired.text = glueplantCounter + " / " + glueplantTotal;

        //Essence aquired
        int essenceCounter = 0;
        for (int i = 0; i < mapInfo.essenceList.Count; i++)
        {
            if (mapInfo.essenceList[i].isTaken)
            {
                essenceCounter++;
            }
        }
        Essence_Aquired.text = essenceCounter + " / 10";

        //Skin aquired
        int skinCounter = mapInfo.CountSkinsTaken();
        Skin_Aquired.text = skinCounter + " / " + mapInfo.SkinPickupTotal;

        //StepMax aquired
        int stepsCounter = 0;
        for (int i = 0; i < mapInfo.maxStepList.Count; i++)
        {
            if (mapInfo.maxStepList[i].isTaken)
            {
                stepsCounter++;
            }
        }
        StepsMax_Aquired.text = stepsCounter + " / 3";

        UpdateProgressBars(glueplantCounter, glueplantTotal, essenceCounter, skinCounter, mapInfo.SkinPickupTotal, stepsCounter);

        //Get Abilities to get in the Level
        ability_Swimming.SetActive(false);
        ability_SwiftSwim.SetActive(false);
        ability_Flippers.SetActive(false);

        ability_Ascend.SetActive(false);
        ability_Descend.SetActive(false);

        ability_Dash.SetActive(false);
        ability_Jumping.SetActive(false);
        ability_GrapplingHook.SetActive(false);
        ability_CeilingGrab.SetActive(false);

        if (mapInfo.abilitiesInLevel.Snorkel)
            ability_Swimming.SetActive(true);
        if (mapInfo.abilitiesInLevel.Flippers)
            ability_SwiftSwim.SetActive(true);
        if (mapInfo.abilitiesInLevel.OxygenTank)
            ability_Flippers.SetActive(true);

        if (mapInfo.abilitiesInLevel.DrillHelmet)
            ability_Ascend.SetActive(true);
        if (mapInfo.abilitiesInLevel.DrillBoots)
            ability_Descend.SetActive(true);

        if (mapInfo.abilitiesInLevel.HandDrill)
            ability_Dash.SetActive(true);
        if (mapInfo.abilitiesInLevel.SpringShoes)
            ability_Jumping.SetActive(true);
        if (mapInfo.abilitiesInLevel.GrapplingHook)
            ability_GrapplingHook.SetActive(true);
        if (mapInfo.abilitiesInLevel.ClimingGloves)
            ability_CeilingGrab.SetActive(true);
    }
    public Sprite SelectSpriteForLevel(SkinType skinType)
    {
        switch (skinType)
        {
            case SkinType.None:
                return null;

            case SkinType.Quartz:
                return sprite_PauseMenu_HUB;

            case SkinType.SourceBlock:
                return sprite_PauseMenu_HUB_SourceBlock;

            case SkinType.Rivergreen_Lv1:
                return sprite_PauseMenu_Rivergreen_Lv1;
            case SkinType.Rivergreen_Lv2:
                return sprite_PauseMenu_Rivergreen_Lv2;
            case SkinType.Rivergreen_Lv3:
                return sprite_PauseMenu_Rivergreen_Lv3;
            case SkinType.Rivergreen_Lv4:
                return sprite_PauseMenu_Rivergreen_Lv4;
            case SkinType.Rivergreen_Lv5:
                return sprite_PauseMenu_Rivergreen_Lv5;

            case SkinType.Firevein_Lv1:
                return sprite_PauseMenu_Firevein_Lv1;
            case SkinType.Firevein_Lv2:
                return sprite_PauseMenu_Firevein_Lv2;
            case SkinType.Firevein_Lv3:
                return sprite_PauseMenu_Firevein_Lv3;
            case SkinType.Firevein_Lv4:
                return sprite_PauseMenu_Firevein_Lv4;
            case SkinType.Firevein_Lv5:
                return sprite_PauseMenu_Firevein_Lv5;

            case SkinType.Sandlands_Lv1:
                return sprite_PauseMenu_Sandlands_Lv1;
            case SkinType.Sandlands_Lv2:
                return sprite_PauseMenu_Sandlands_Lv2;
            case SkinType.Sandlands_Lv3:
                return sprite_PauseMenu_Sandlands_Lv3;
            case SkinType.Sandlands_Lv4:
                return sprite_PauseMenu_Sandlands_Lv4;
            case SkinType.Sandlands_Lv5:
                return sprite_PauseMenu_Sandlands_Lv5;

            case SkinType.Frostfield_Lv1:
                return sprite_PauseMenu_Frostfield_Lv1;
            case SkinType.Frostfield_Lv2:
                return sprite_PauseMenu_Frostfield_Lv2;
            case SkinType.Frostfield_Lv3:
                return sprite_PauseMenu_Frostfield_Lv3;
            case SkinType.Frostfield_Lv4:
                return sprite_PauseMenu_Frostfield_Lv4;
            case SkinType.Frostfield_Lv5:
                return sprite_PauseMenu_Frostfield_Lv5;

            case SkinType.Witchmire_Lv1:
                return sprite_PauseMenu_Witchmire_Lv1;
            case SkinType.Witchmire_Lv2:
                return sprite_PauseMenu_Witchmire_Lv2;
            case SkinType.Witchmire_Lv3:
                return sprite_PauseMenu_Witchmire_Lv3;
            case SkinType.Witchmire_Lv4:
                return sprite_PauseMenu_Witchmire_Lv4;
            case SkinType.Witchmire_Lv5:
                return sprite_PauseMenu_Witchmire_Lv5;

            case SkinType.Metalworks_Lv1:
                return sprite_PauseMenu_Metalworks_Lv1;
            case SkinType.Metalworks_Lv2:
                return sprite_PauseMenu_Metalworks_Lv2;
            case SkinType.Metalworks_Lv3:
                return sprite_PauseMenu_Metalworks_Lv3;
            case SkinType.Metalworks_Lv4:
                return sprite_PauseMenu_Metalworks_Lv4;
            case SkinType.Metalworks_Lv5:
                return sprite_PauseMenu_Metalworks_Lv5;

            default:
                return null;
        }
    }

    void UpdateProgressBars(int glueplantCounter, int glueplantTotal, float essenceCounter, float skinCounter, int skinTotal, float stepsCounter)
    {
        SetProgressBar(glueplant_FillImage, glueplantCounter, glueplantTotal);
        SetProgressBar(essence_FillImage, essenceCounter, 10);
        SetProgressBar(skin_FillImage, skinCounter, skinTotal);
        SetProgressBar(footprint_FillImage, stepsCounter, 3);
        SetProgressBar(levelName_FillImage, glueplantCounter + essenceCounter + skinCounter + stepsCounter, 13 + glueplantTotal + skinTotal);
    }
    void SetProgressBar(Image fillImage, float current, float max)
    {
        fillImage.fillAmount = (current / max);
    }


    //--------------------


    public void ResetActivePauseMenuInfoButtons()
    {
        activeMainButton = null;
        activeAbilityButton = null;
    }


    public void Action_closePauseMenu_Action()
    {
        Action_closePauseMenu?.Invoke();
    }
}
