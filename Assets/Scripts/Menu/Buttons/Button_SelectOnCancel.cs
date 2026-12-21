using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CancelPauseMenuByButtonPress : MonoBehaviour
{
    public static event Action Action_BackButton_IsPressed;

    [Header("Select On Cancel")]
    [SerializeField] Button selectOnCancel;
    [SerializeField] Button_ToPress transitionOnCancel;
    [SerializeField] bool selectLocallyOnCancel;

    [Header("Menus SetActive")]
    [SerializeField] GameObject menuToOpen;
    [SerializeField] GameObject menuToClose;

    [Header("MenuStates")]
    public MenuState menuState_ToSelect;
    public LevelState levelState_ToSelect;
    public RegionState regionState_ToSelect;

    [Header("Change Current Menu Category")]
    public MenuCategories currentMenuCategoryToSelect;

    [Header("Other GameObject to be hidden with This")]
    [SerializeField] List<GameObject> gameObjectsToHideWithThis;

    [SerializeField] PauseMenuManager pauseMenuManager;

    [Header("Animator - Closing Animation")]
    [SerializeField] Animator closingMenuAnimator;
    float closingMenuDelay = 0.2f;

    Action beforeLocalCancelSelection;


    //--------------------


    private void Start()
    {
        pauseMenuManager = FindObjectOfType<PauseMenuManager>();
    }
    private void Reset()
    {
        if (ActionButtonsManager.Instance.eventSystem == null)
        {
            Debug.Log("Did not find an EventSystem in the Scene. ", this);
        }
    }

    void Update()
    {
        var buttons = ActionButtonsManager.ExistingInstance;
        if (buttons && buttons.TryConsumeMenuBack(gameObject))
            CancelMenu();
    }


    //--------------------


    internal void SetLocalCancelSelection(Button target, Action beforeSelection)
    {
        selectOnCancel = target;
        selectLocallyOnCancel = true;
        beforeLocalCancelSelection = beforeSelection;
    }

    private bool IsLocalCancelLink => selectLocallyOnCancel ||
        (selectOnCancel && !transitionOnCancel && !menuToClose && !closingMenuAnimator &&
         (!menuToOpen || menuToOpen.activeInHierarchy));

    internal void CancelMenu()
    {
        var exit = this;
        Action beforeExit = null;
        var visited = new HashSet<CancelPauseMenuByButtonPress>();
        while (exit.IsLocalCancelLink)
        {
            // Some panels link to a header whose cancel action closes the page.
            // Resolve the exit without changing selection along the way.
            if (!visited.Add(exit) || !exit.selectOnCancel || !exit.selectOnCancel.IsActive() ||
                !exit.selectOnCancel.TryGetComponent(out CancelPauseMenuByButtonPress target) ||
                !target.isActiveAndEnabled)
                return;

            beforeExit += exit.beforeLocalCancelSelection;
            exit = target;
        }

        if (!exit.transitionOnCancel && !exit.selectOnCancel)
            return;

        Action_BackButton_IsPressed?.Invoke();
        beforeExit?.Invoke();
        exit.RunExit();
    }

    private void RunExit()
    {
        if (transitionOnCancel)
        {
            transitionOnCancel.StartMenuTransition();
            return;
        }

        if (closingMenuAnimator)
        {
            //print("2. CloseWindow");
            closingMenuAnimator.SetTrigger("Close");

            StartCoroutine(CloseMenuDelay(closingMenuDelay));
        }
        else
        {
            CloseMenu();
        }
    }

    IEnumerator CloseMenuDelay(float waitTime)
    {
        yield return new WaitForSeconds(waitTime);

        CloseMenu();
    }

    void CloseMenu()
    {
        //print("3. CloseWindow");


        //Open/Close menus
        if (menuToOpen)
            menuToOpen.SetActive(true);

        if (menuToClose)
        {
            var mainOptions = MainMenuManager.ExistingInstance;
            if ((mainOptions && menuToClose == mainOptions.optionsMenu_Parent) ||
                (pauseMenuManager && menuToClose == pauseMenuManager.pauseMenu_Options_Parent))
                MenuManager.CloseOptionsMenu(menuToClose);
            else
                menuToClose.SetActive(false);

            for (int i = 0; i < gameObjectsToHideWithThis.Count; i++)
            {
                if (gameObjectsToHideWithThis[i]) gameObjectsToHideWithThis[i].SetActive(false);
            }
        }

        MenuManager.Instance.currentMenuCategorySelected = currentMenuCategoryToSelect;

        //Make sure that mainMenu isn't tried accessed during gameplay
        var mainMenu = MainMenuManager.Instance;
        if (menuState_ToSelect is MenuState.Pause_Menu_Main or MenuState.Pause_Menu_Options or
            MenuState.Pause_Menu_Skins or MenuState.Pause_Menu_Info)
        {
            if (pauseMenuManager)
                pauseMenuManager.menuState = menuState_ToSelect;
        }
        else if (mainMenu)
        {
            mainMenu.menuState = menuState_ToSelect;
            OverWorldManager.Instance.regionState = regionState_ToSelect;
            OverWorldManager.Instance.levelState = levelState_ToSelect;
        }

        if (mainMenu && !MapManager.Instance)
            RememberCurrentlySelectedUIElement.Instance.SaveSelectedUIElement(regionState_ToSelect, levelState_ToSelect);


        if (selectOnCancel)
        {
            ActionButtonsManager.Instance.eventSystem.SetSelectedGameObject(selectOnCancel.gameObject);
        }
    }
}
