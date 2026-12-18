using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class Menu_KeyInputs : Singleton<Menu_KeyInputs>
{
    public static event Action Action_MenuNavigationUp_isPressed;
    public static event Action Action_MenuNavigationDown_isPressed;
    public static event Action Action_MenuNavigationLeft_isPressed;
    public static event Action Action_MenuNavigationRight_isPressed;

    public static event Action Action_MenuSettingsNavigationUp_isPressed;
    public static event Action Action_MenuSettingsNavigationDown_isPressed;
    public static event Action Action_MenuSettingsNavigationLeft_isPressed;
    public static event Action Action_MenuSettingsNavigationRight_isPressed;

    [Header("Input System")]
    public PlayerControls playerControls;

    [Header("Hold Settings")]
    [SerializeField] float holdDelay = 0.2f;
    [SerializeField] float holdRepeatRate = 0.1f;

    MenuManager optionsManager;

    InputAction leftAction;
    InputAction rightAction;
    InputAction shiftLeftAction;
    InputAction shiftRightAction;

    struct HorizontalHold
    {
        public MenuCategorySelected row;
        public DataPersistanceManager persistence;
        public float elapsed;
        public bool repeating;
    }

    HorizontalHold leftHold;
    HorizontalHold rightHold;
    HorizontalHold pointerHold;
    OptionSelectAnimation pointerArrow;
    bool pointerLeft;
    int pointerSteps;


    //--------------------


    private void OnEnable()
    {
        // Like UI navigation, listen independently of gameplay PlayerInput device pairing.
        playerControls ??= new PlayerControls();
        var actions = playerControls.PlayerMovement;
        leftAction = actions.MenuNavigation_Left;
        rightAction = actions.MenuNavigation_Right;
        shiftLeftAction = actions.OptionsMenuShift_Left;
        shiftRightAction = actions.OptionsMenuShift_Right;
        leftAction.Enable();
        rightAction.Enable();
        shiftLeftAction.Enable();
        shiftRightAction.Enable();
    }

    private void Update()
    {
        if (pointerArrow)
        {
            if (!EventSystem.current || !pointerHold.row ||
                EventSystem.current.currentSelectedGameObject != pointerHold.row.gameObject)
                EndPointerHold(pointerArrow);
            else
                RepeatSettingsArrow(ref pointerHold, pointerLeft, pointerSteps);
        }

        EventSystem eventSystem = EventSystem.current;
        if (!optionsManager)
            optionsManager = MenuManager.ExistingInstance;
        if (!eventSystem || !optionsManager)
        {
            EndSettingsHold(ref leftHold);
            EndSettingsHold(ref rightHold);
            return;
        }

        bool shiftLeft = shiftLeftAction?.WasPressedThisFrame() == true;
        if (shiftLeft || shiftRightAction?.WasPressedThisFrame() == true)
        {
            optionsManager.ShiftTab(eventSystem, shiftLeft);
            EndSettingsHold(ref leftHold);
            EndSettingsHold(ref rightHold);
            return;
        }

        GameObject selected = eventSystem.currentSelectedGameObject;
        HandleSettingsArrow(leftAction, selected, true, ref leftHold);
        HandleSettingsArrow(rightAction, selected, false, ref rightHold);
    }

    private void OnDisable()
    {
        playerControls?.Disable();
        EndPointerHold(pointerArrow);
        EndSettingsHold(ref leftHold);
        EndSettingsHold(ref rightHold);
    }

    private void OnDestroy() => playerControls?.Dispose();


    //--------------------


    void OnMenuNavigation_Up()
    {
        // Existing up logic if needed later.
    }

    void OnMenuNavigation_Down()
    {
        // Existing down logic if needed later.
    }

    void OnMenuNavigation_Left()
    {
        // Do nothing here.
        // Left input is handled safely in Update() instead.
    }

    void OnMenuNavigation_Right()
    {
        // Do nothing here.
        // Right input is handled safely in Update() instead.
    }


    //--------------------
    // LEFT / RIGHT HOLD INPUT
    //--------------------


    void HandleSettingsArrow(InputAction action, GameObject selected, bool left, ref HorizontalHold hold)
    {
        if (action == null ||
            optionsManager.currentMenuCategorySelected is not (MenuCategories.Settings or MenuCategories.Audio or MenuCategories.Video) ||
            !optionsManager.TryGetSelectedOptionRow(selected, out MenuCategorySelected row))
        {
            EndSettingsHold(ref hold);
            return;
        }

        if (action.WasPressedThisFrame())
        {
            BeginSettingsHold(ref hold, row, left, 1);
            if (!action.IsPressed())
                EndSettingsHold(ref hold);
            return;
        }

        if (hold.row != row || !action.IsPressed())
        {
            EndSettingsHold(ref hold);
            return;
        }

        RepeatSettingsArrow(ref hold, left, 1);
    }

    internal void BeginPointerHold(OptionSelectAnimation arrow, MenuCategorySelected row, bool left, int steps)
    {
        pointerArrow = arrow;
        pointerLeft = left;
        pointerSteps = steps;
        BeginSettingsHold(ref pointerHold, row, left, steps);
    }

    internal void EndPointerHold(OptionSelectAnimation arrow)
    {
        if (pointerArrow != arrow) return;
        pointerArrow = null;
        EndSettingsHold(ref pointerHold);
    }

    static void BeginSettingsHold(ref HorizontalHold hold, MenuCategorySelected row, bool left, int steps)
    {
        EndSettingsHold(ref hold);
        hold = new HorizontalHold { row = row, persistence = DataPersistanceManager.instance };
        if (hold.persistence)
            hold.persistence.BeginSettingsAdjustment();
        PressSettingsArrow(row.settingState, left, steps);
    }

    void RepeatSettingsArrow(ref HorizontalHold hold, bool left, int steps)
    {
        hold.elapsed += Time.unscaledDeltaTime;
        if (hold.elapsed < (hold.repeating ? holdRepeatRate : holdDelay))
            return;

        hold.elapsed = 0f;
        hold.repeating = true;
        PressSettingsArrow(hold.row.settingState, left, steps);
    }

    static void EndSettingsHold(ref HorizontalHold hold)
    {
        if (hold.persistence)
            hold.persistence.EndSettingsAdjustment();
        hold = default;
    }

    public static void PressSettingsArrow(SettingState state, bool left, int steps = 1)
    {
        SettingsManager.Instance.settingState = state;
        for (int i = 0; i < steps; i++)
        {
            if (left)
                Action_MenuSettingsNavigationLeft_isPressed?.Invoke();
            else
                Action_MenuSettingsNavigationRight_isPressed?.Invoke();
        }
    }

}
