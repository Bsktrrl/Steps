using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Movement : Singleton<Movement>
{
    #region Actions

    public static event Action Action_RespawnToSavePos;
    public static event Action Action_RespawnPlayerEarly;
    public static event Action Action_RespawnPlayer;
    public static event Action Action_RespawnPlayerLate;
    public static event Action Action_RespawnPlayerByHolding;

    public static event Action Action_UpdatedBlocks;

    public static event Action Action_StepTaken_Early;
    public static event Action Action_StepTaken;
    public static event Action Action_StepTaken_Late;
    // Fired after paying a completed move, before IceGlide/SwiftSwim or other
    // late callbacks may immediately start another movement.
    public static event Action Action_StepSettledBeforeChaining;
    public static event Action Action_BodyRotated;
    public static event Action Action_isSwitchingBlocks;
    public static event Action Action_LandedFromFalling;

    public static event Action Action_PickupAnimation_Complete;

    public static event Action Action_HasLandedFromFalling;

    public static event Action Action_isSwiftSwim;
    public static event Action Action_isSwiftSwim_Finished;

    public static event Action Action_isDashing;
    public static event Action Action_isDashing_Finished;
    public static event Action Action_isJumping;
    public static event Action Action_isJumping_Finished;
    public static event Action Action_isAscending;
    public static event Action Action_isAscending_Finished;
    public static event Action Action_isDescending;
    public static event Action Action_isDescending_Finished;
    public static event Action Action_isGrapplingHooking;
    public static event Action Action_isGrapplingHooking_Finished;
    public static event Action Action_isGrapplingHooking_SendPlayer;
    public static event Action Action_isGrapplingHooking_RollBack;

    public static event Action Action_isDrowning;

    #endregion

    #region Variables

    [Header("States")]
    public bool isMoving;
    public MovementStates movementStates = MovementStates.Still;

    [Header("Stats")]
    public float heightOverBlock = 0.95f;
    float baseTime = 1f;
    public float fallSpeed = 10f;
    float abilitySpeed = 8f;
    public float ascendDescend_Distance = 2f;
    float grapplingLength = 5f;
    public Vector3 savePos;

    private const float StandingBlockProbeDistance = 1.25f;
    private const float StandingBlockProbeOffset = 0.05f;

    [Header("BlockIsStandingOn")]
    public Vector3 lookingDirection;
    public Vector3 lookingDirection_Old;
    [SerializeField] string lookingDirectionDescription;
    public GameObject blockStandingOn;
    public GameObject blockStandingOn_Previous;

    [Header("Current Move Target")]
    public GameObject currentMoveTargetBlock;
    // Frozen origin for the active move; physics may update blockStandingOn in transit.
    public GameObject currentMoveStartBlock { get; private set; }

    [Header("LookDirection")]
    [HideInInspector] public Vector3 lookDir;
    [HideInInspector] public float lookDir_Temp;

    [Header("CanMoveBlocks")]
    public MoveOptions moveToBlock_Forward;
    public MoveOptions moveToBlock_Back;
    public MoveOptions moveToBlock_Left;
    public MoveOptions moveToBlock_Right;

    public MoveOptions moveToBlock_Ascend;
    public MoveOptions moveToBlock_Descend;

    public MoveOptions moveToBlock_SwiftSwimUp;
    public MoveOptions moveToBlock_SwiftSwimDown;

    public MoveOptions moveToBlock_Dash_Forward;
    public MoveOptions moveToBlock_Dash_Back;
    public MoveOptions moveToBlock_Dash_Left;
    public MoveOptions moveToBlock_Dash_Right;

    public MoveOptions moveToBlock_Jump_Forward;
    public MoveOptions moveToBlock_Jump_Back;
    public MoveOptions moveToBlock_Jump_Left;
    public MoveOptions moveToBlock_Jump_Right;

    public MoveOptions moveToBlock_GrapplingHook;
    public MoveOptions moveToCeilingGrabbing;

    public MoveOptions moveToLadder_Forward;
    public MoveOptions moveToLadder_Back;
    public MoveOptions moveToLadder_Left;
    public MoveOptions moveToLadder_Right;

    public bool isUpdatingDarkenBlocks;

    public bool performGrapplingHooking;
    public bool grapplingTargetHasBeenSet;
    private Coroutine grapplingChargeRoutine;
    private Vector3 grapplingAimDirection;
    public bool grapplingTowardsStair;
    public List<GameObject> grapplingObjects = new List<GameObject>();

    public Vector3 previousPosition;
    public Vector3 teleportMovementDir;
    internal bool IsTeleporting { get; private set; }
    private Coroutine teleportRoutine;

    [Header("Ladder")]
    public Vector3 ladderEndPos_Up;
    public Vector3 ladderEndPos_Down;
    public bool isMovingOnLadder_Up;
    public bool isMovingOnLadder_Down;
    public bool IsClimbingLadder => isMovingOnLadder_Up || isMovingOnLadder_Down;
    public Vector3 LadderExitDirection { get; private set; }

    Vector3 ladderClimbPos_Start;
    Vector3 ladderClimbPos_End;
    public int ladderPartsToClimb;
    [SerializeField] Quaternion ladderToEnterRot;

    public Vector3 elevatorPos_Previous;
    private Transform elevatorBeingFollowed = null;
    private Vector3 elevatorOffset = Vector3.zero;
    private Vector3 lastFollowedElevatorPosition;
    [SerializeField] private float elevatorRefreshDistance = 0.05f;
    private float elevatorRefreshAccumulatedDistance = 0f;

    RaycastHit hit;
    private readonly Collider[] movementOverlapHits = new Collider[16];
    private RaycastHit[] carrierLandingHits;

    public bool isJumping;
    public bool isGrapplingHooking;
    public bool isDashing;
    public bool isIceGliding;
    public bool isSwiftSwim;
    // Both the public SwiftSwim flag and its visual/audio event span an
    // entire held-button chain. A brief false value at each intermediate
    // landing can make listeners flicker, even if the Finished event is stable.
    private bool swiftSwimEffectIsActive;
    public bool isAscending;
    public bool isDescending;

    [Header("Animations")]
    public Animator anim;
    [SerializeField] bool blink;
    [SerializeField] bool secondaryIdle;
    [SerializeField] bool walkAnimationCheck;

    [Header("Temp Movement Cost for Slope Gliding")]
    [SerializeField] bool hasSlopeGlided;
    [SerializeField] bool isSlopeGliding;
    [SerializeField] private bool slopeLandingIsFree;

    [Header("SwiftSwim")]
    [SerializeField] GameObject swiftSwimObject_StandingOn;
    [SerializeField] GameObject swiftSwimObject_Up;
    [SerializeField] GameObject swiftSwimObject_Down;
    [SerializeField] LayerMask swiftSwimLayersToIgnore;
    private readonly HashSet<GameObject> swiftSwimPreviewOverrideBlocks = new HashSet<GameObject>();

    public bool isRespawning;
    public bool isRespawningFirstTime;
    private bool portalArrivalStepActive;

    private readonly HashSet<GameObject> currentlyDarkenedBlocks = new HashSet<GameObject>();
    private readonly HashSet<GameObject> currentPreviewTargets = new HashSet<GameObject>();
    private readonly HashSet<BlockInfo> visibleBlockPreviews = new HashSet<BlockInfo>();
    private readonly List<BlockInfo> previewsToReset = new List<BlockInfo>();
    private readonly HashSet<MonoBehaviour> dialoguePreviewOwners = new HashSet<MonoBehaviour>();
    private const float DialoguePreviewFadeDuration = 0.25f;
    private float dialoguePreviewOpacity = 1f;
    private Action<MoveOptions> setMoveVisual;
    private Action<MoveOptions> resetMoveVisual;

    [SerializeField] private float turnBeforeMoveDelay = 0.12f;
    [SerializeField] private float dashThroughMoveableTurnDelay = 0.18f;
    private float lastTurnTime = -999f;
    private bool turnedThisFrame = false;
    private Vector3 lastTurnedToDir = Vector3.zero;

    private static readonly Vector3[] LocalDirections =
    {
        Vector3.forward,
        Vector3.back,
        Vector3.left,
        Vector3.right
    };

    [SerializeField] private Vector3 lastIceGlideDirection = Vector3.zero;

    [SerializeField] private bool slopeAutoExitInProgress;
    [SerializeField] private GameObject slopeAutoExitSourceBlock;
    [SerializeField] private Vector3 slopeAutoExitTargetPos;

    [SerializeField] private bool suppressDarkeningWhileChaining;
    [SerializeField] private bool pendingDarkeningRefreshAfterChain;

    [Header("Drowning")]
    [SerializeField] bool isDrowning;

    [Header("Slope X")]
    [SerializeField] private bool isSlopeFalling;
    private readonly Dictionary<GameObject, int> slopeDisplayTempOverrides = new Dictionary<GameObject, int>();
    [SerializeField] private bool pendingSlopeFallAfterUphillAttempt;
    [SerializeField] private bool isPlayingSlopeFallAnimation;

    [Header("Falling With Block")]
    [SerializeField] private bool isFallingWithCarrierBlock;
    [SerializeField] private GameObject fallingCarrierBlock;

    [SerializeField] private bool pendingFreeLandingFromSlope;
    // Snapshot the free downhill landing for the active movement transaction.
    // Temporary ground-raycast misses must not turn it into a paid step.
    private bool activeMoveFreeSlopeLanding;

    [Header("Pending Step Cost")]
    [SerializeField] private bool hasPendingStepCost;
    [SerializeField] private int pendingStepCost;
    private GameObject pendingStepTargetBlock;
    private bool pendingStepCostIsSwiftSwim;
    private int movementTransactionSerial;

    [Header("Cube Block Following")]
    [SerializeField] private Transform cubeBlockBeingFollowed = null;
    [SerializeField] private float cubeBlockYOffset = 0f;
    [SerializeField] private float lastFollowedCubeBlockY = 0f;
    [SerializeField] private float cubeBlockRefreshDistance = 0.05f;
    [SerializeField] private float cubeBlockRefreshAccumulatedDistance = 0f;

    [Header("Pickup Respawn waitTime")]
    [SerializeField] private float zeroStepRespawnDelay = 0.1f;
    [SerializeField] private float pickupRespawnDelayReduction = 0.0f;
    [SerializeField] private float abilityRespawnExtraDelay = 0.3f;

    [SerializeField] private bool blockMovementInputUntilReleased;
    [SerializeField] private bool zeroStepRespawnStarted;

    #endregion

    #region Cached Accessors

    private PlayerManager PM => PlayerManager.Instance;
    private Player_KeyInputs Inputs => Player_KeyInputs.Instance;
    private CameraController Cam => CameraController.Instance;
    private Player_CeilingGrab CeilingGrab => Player_CeilingGrab.Instance;
    private PlayerStats StatsRoot => PlayerStats.Instance;
    private MapManager Map => MapManager.Instance;
    private Player_Animations Anims => Player_Animations.Instance;

    #endregion

    #region Unity

    private void Start()
    {
        if (PM.playerBody != null && PM.playerBody.TryGetComponent(out Animator playerAnim))
            anim = playerAnim;

        savePos = transform.position;
        previousPosition = transform.position;
        elevatorPos_Previous = transform.position;

        lastFollowedElevatorPosition = transform.position;
        elevatorRefreshAccumulatedDistance = 0f;

        if (DataManager.Instance.dataHasLoaded_Check)
            InitializeAtCheckpoint();
    }

    private void InitializeAtCheckpoint()
    {
        if (Map && !isRespawningFirstTime)
            RespawnPlayer();
    }

    private void Update()
    {
        // Never let the old tile, an elevator follow, a falling update, or
        // another movement system overwrite a checkpoint teleport mid-respawn.
        var map = Map;
        if (isRespawning || IsTeleporting || !map)
            return;

        bool gameplayInputLocked = map.GameplayInputLocked ||
            Anims.IsPickupAnimationPending || zeroStepRespawnStarted;
        // Allow a step already in progress to settle, but do not start another.
        if (gameplayInputLocked && movementStates != MovementStates.Moving &&
            movementStates != MovementStates.Falling)
            return;

        if (isDrowning || TryStartDrowning())
            return;

        if (Tutorial.Instance.tutorial_isRunning && Inputs.tutorialMovementBlocker)
            return;

        switch (GetMovementState())
        {
            case MovementStates.Moving:
                UpdateBlockStandingOn();
                break;

            case MovementStates.Falling:
                float fallDistance = Mathf.Max(0f, fallSpeed * Time.deltaTime);
                bool reachesLanding = UpdateBlockStandingOn(fallDistance);
                PlayerIsFalling(fallDistance, reachesLanding);

                if (IsFallingWithCarrierBlockActive())
                {
                    UpdateBlocks();
                    if (!gameplayInputLocked)
                        MovementSetup_FallingWithCarrierBlock();
                }
                break;

            default:
                if (gameplayInputLocked || (!Tutorial.Instance.tutorial_isRunning && (PM.pauseGame || Cam.isRotating)))
                    return;

                MovementSetup();
                break;
        }

        if (gameplayInputLocked)
            return;

        if (!Block_Moveable.AnyBlockMoving &&
            Inputs.grapplingHook_isPressed &&
            !grapplingTargetHasBeenSet &&
            !CeilingGrab.isCeilingGrabbing)
        {
            StartGrapplingCharge();
        }

        CancelSlopeIfFalling();

        if (elevatorBeingFollowed != null && blockStandingOn != null && blockStandingOn.transform == elevatorBeingFollowed)
        {
            transform.position = elevatorBeingFollowed.position + elevatorOffset;
            RefreshBlocksWhileStandingOnMovingElevator();
        }
        else
        {
            elevatorRefreshAccumulatedDistance = 0f;

            if (elevatorBeingFollowed != null)
                lastFollowedElevatorPosition = elevatorBeingFollowed.position;
        }

        FollowStandingCubeBlock();
    }

    private void OnEnable()
    {
        DataManager.Action_dataHasLoaded += InitializeAtCheckpoint;
        // Cost is finalized inside TakeAStep BEFORE movement previews and
        // late auto-chaining are processed (see PublishSettledStep).
        Action_RespawnPlayerLate += UpdateAvailableMovementBlocks;
        Action_LandedFromFalling += UpdateAvailableMovementBlocks;


        Action_BodyRotated += UpdateLookDir;
        Action_BodyRotated += RefreshAvailableMovementBlocksSmooth;

        Action_RespawnPlayerEarly += ResetDarkenBlocks;
        Action_StepTaken += TakeAStep;

        Action_StepTaken_Late += RunIceGliding;
        Action_StepTaken_Late += CheckIfSwimming;

        CameraController.Action_RotateCamera_End += UpdateBlocksAfterCameraRotation;

        Player_KeyInputs.Action_WalkButton_isReleased += WalkButtonIsReleased;

        SFX_Respawn.Action_RespawnPlayer += RespawnPlayer;

        Interactable_Pickup.Action_AbilityPickupGot += UpdateLookDir;
        PlayerStats.PermanentAbilitiesChanged += UpdateLookDir;
        Interactable_Pickup.Action_AbilityPickupGot += RefreshAvailableMovementBlocksSmooth;
        PlayerStats.PermanentAbilitiesChanged += RefreshAvailableMovementBlocksSmooth;

        Action_RespawnPlayerEarly += ResetGrapplingHookMovementState;
    }

    private void OnDisable()
    {
        if (teleportRoutine != null)
        {
            StopCoroutine(teleportRoutine);
            teleportRoutine = null;
            IsTeleporting = false;
            SetMovementState(MovementStates.Still);
            ClearPendingStepCost();
        }

        DataManager.Action_dataHasLoaded -= InitializeAtCheckpoint;
        Action_RespawnPlayerLate -= UpdateAvailableMovementBlocks;
        Action_LandedFromFalling -= UpdateAvailableMovementBlocks;


        Action_BodyRotated -= UpdateLookDir;
        Action_BodyRotated -= RefreshAvailableMovementBlocksSmooth;

        Action_RespawnPlayerEarly -= ResetDarkenBlocks;
        Action_StepTaken -= TakeAStep;

        Action_StepTaken_Late -= RunIceGliding;
        Action_StepTaken_Late -= CheckIfSwimming;

        CameraController.Action_RotateCamera_End -= UpdateBlocksAfterCameraRotation;

        Player_KeyInputs.Action_WalkButton_isReleased -= WalkButtonIsReleased;

        SFX_Respawn.Action_RespawnPlayer -= RespawnPlayer;

        Interactable_Pickup.Action_AbilityPickupGot -= UpdateLookDir;
        PlayerStats.PermanentAbilitiesChanged -= UpdateLookDir;
        Interactable_Pickup.Action_AbilityPickupGot -= RefreshAvailableMovementBlocksSmooth;
        PlayerStats.PermanentAbilitiesChanged -= RefreshAvailableMovementBlocksSmooth;

        Action_RespawnPlayerEarly -= ResetGrapplingHookMovementState;
    }

    #endregion

    #region Helpers

    private bool TryGetBlockInfo(GameObject obj, out BlockInfo info)
    {
        info = null;
        return obj != null && obj.TryGetComponent(out info);
    }

    private bool TryGetStandingInfo(out BlockInfo info)
    {
        return TryGetBlockInfo(blockStandingOn, out info);
    }

    private Vector3 GroundCheckDir()
    {
        return CeilingGrab.isCeilingGrabbing ? Vector3.up : Vector3.down;
    }

    private Vector3 StandingOffsetDir()
    {
        return CeilingGrab.isCeilingGrabbing ? Vector3.down : Vector3.up;
    }

    private bool IsWater(GameObject obj)
    {
        return TryGetBlockInfo(obj, out BlockInfo info) && info.blockElement == BlockElement.Water;
    }

    private bool IsLava(GameObject obj)
    {
        return TryGetBlockInfo(obj, out BlockInfo info) && info.blockElement == BlockElement.Lava;
    }
    private bool IsBlockedPlayerMoveElement(BlockElement element)
    {
        return element == BlockElement.Lava ||
               element == BlockElement.Tablet;
    }

    private bool IsIce(GameObject obj)
    {
        return TryGetBlockInfo(obj, out BlockInfo info) && info.blockElement == BlockElement.Ice;
    }

    private bool IsStairOrSlope(GameObject obj)
    {
        return TryGetBlockInfo(obj, out BlockInfo info) &&
               (info.blockType == BlockType.Stair || info.blockType == BlockType.Slope);
    }

    private bool CanAfford(GameObject obj)
    {
        if (StatsRoot.stats == null)
            return false;

        if (obj &&
            obj.GetComponent<BlockInfo>() &&
            obj.GetComponent<BlockInfo>().blockElement == BlockElement.Water &&
            !PlayerHasSwimAbility())
        {
            return true;
        }

        int requiredCost = GetRequiredCost(obj);

        // Negative or zero-cost moves are always affordable
        if (requiredCost <= 0)
            return true;

        return StatsRoot.stats.steps_Current >= requiredCost;
    }

    private float MovementDuration(Vector3 startPos, Vector3 endPos, float movementSpeed)
    {
        float distance = Vector3.Distance(startPos, endPos);
        float currentSpeed = baseTime / Mathf.Max(movementSpeed, 0.01f);
        float speedFactor = 1f / Mathf.Max(currentSpeed, 0.01f);
        return distance / speedFactor;
    }

    private bool HasValidTarget(MoveOptions option)
    {
        return option != null && option.canMoveTo && option.targetBlock != null;
    }

    private void SetMoveTarget(MoveOptions moveOption, GameObject obj)
    {
        if (moveOption == null) return;
        moveOption.canMoveTo = true;
        moveOption.targetBlock = obj;
    }

    private void ClearMoveTarget(MoveOptions moveOption)
    {
        if (moveOption == null) return;
        moveOption.canMoveTo = false;
        moveOption.targetBlock = null;
    }

    private void ResetMoveVisual(MoveOptions moveOption)
    {
        if (moveOption != null && moveOption.targetBlock != null)
            ResetAvailableBlock(moveOption.targetBlock);
    }

    private void SetMoveVisual(MoveOptions moveOption)
    {
        if (moveOption != null && moveOption.targetBlock != null)
            SetAvailableBlock(moveOption.targetBlock);
    }

    private void ForEachAllMoveOptions(Action<MoveOptions> action)
    {
        action?.Invoke(moveToBlock_Forward);
        action?.Invoke(moveToBlock_Back);
        action?.Invoke(moveToBlock_Left);
        action?.Invoke(moveToBlock_Right);

        action?.Invoke(moveToBlock_Ascend);
        action?.Invoke(moveToBlock_Descend);

        action?.Invoke(moveToBlock_SwiftSwimUp);
        action?.Invoke(moveToBlock_SwiftSwimDown);

        action?.Invoke(moveToBlock_Dash_Forward);
        action?.Invoke(moveToBlock_Dash_Back);
        action?.Invoke(moveToBlock_Dash_Left);
        action?.Invoke(moveToBlock_Dash_Right);

        action?.Invoke(moveToBlock_Jump_Forward);
        action?.Invoke(moveToBlock_Jump_Back);
        action?.Invoke(moveToBlock_Jump_Left);
        action?.Invoke(moveToBlock_Jump_Right);

        action?.Invoke(moveToBlock_GrapplingHook);
        action?.Invoke(moveToCeilingGrabbing);

        action?.Invoke(moveToLadder_Forward);
        action?.Invoke(moveToLadder_Back);
        action?.Invoke(moveToLadder_Left);
        action?.Invoke(moveToLadder_Right);
    }

    private void ForEachDarkenMoveOptions(Action<MoveOptions> action)
    {
        action?.Invoke(moveToBlock_Forward);
        action?.Invoke(moveToBlock_Back);
        action?.Invoke(moveToBlock_Left);
        action?.Invoke(moveToBlock_Right);

        action?.Invoke(moveToBlock_Ascend);
        action?.Invoke(moveToBlock_Descend);

        action?.Invoke(moveToBlock_SwiftSwimUp);
        action?.Invoke(moveToBlock_SwiftSwimDown);

        action?.Invoke(moveToBlock_Dash_Forward);
        action?.Invoke(moveToBlock_Dash_Back);
        action?.Invoke(moveToBlock_Dash_Left);
        action?.Invoke(moveToBlock_Dash_Right);

        action?.Invoke(moveToBlock_Jump_Forward);
        action?.Invoke(moveToBlock_Jump_Back);
        action?.Invoke(moveToBlock_Jump_Left);
        action?.Invoke(moveToBlock_Jump_Right);

        action?.Invoke(moveToBlock_GrapplingHook);
        action?.Invoke(moveToCeilingGrabbing);
    }

    private MoveOptions GetMoveOptionForDirection(Vector3 localDir)
    {
        if (localDir == Vector3.forward) return moveToBlock_Forward;
        if (localDir == Vector3.back) return moveToBlock_Back;
        if (localDir == Vector3.left) return moveToBlock_Left;
        if (localDir == Vector3.right) return moveToBlock_Right;
        return null;
    }

    private MoveOptions GetDashOptionForDirection(Vector3 localDir)
    {
        if (localDir == Vector3.forward) return moveToBlock_Dash_Forward;
        if (localDir == Vector3.back) return moveToBlock_Dash_Back;
        if (localDir == Vector3.left) return moveToBlock_Dash_Left;
        if (localDir == Vector3.right) return moveToBlock_Dash_Right;
        return null;
    }

    private MoveOptions GetJumpOptionForDirection(Vector3 localDir)
    {
        if (localDir == Vector3.forward) return moveToBlock_Jump_Forward;
        if (localDir == Vector3.back) return moveToBlock_Jump_Back;
        if (localDir == Vector3.left) return moveToBlock_Jump_Left;
        if (localDir == Vector3.right) return moveToBlock_Jump_Right;
        return null;
    }

    private MoveOptions GetLadderOptionForDirection(Vector3 localDir)
    {
        if (localDir == Vector3.forward) return moveToLadder_Forward;
        if (localDir == Vector3.back) return moveToLadder_Back;
        if (localDir == Vector3.left) return moveToLadder_Left;
        if (localDir == Vector3.right) return moveToLadder_Right;
        return null;
    }

    private bool InputPressedForDirection(Vector3 localDir)
    {
        if (localDir == Vector3.forward) return Inputs.forward_isPressed;
        if (localDir == Vector3.back) return Inputs.back_isPressed;
        if (localDir == Vector3.left) return Inputs.left_isPressed;
        if (localDir == Vector3.right) return Inputs.right_isPressed;
        return false;
    }

    private bool TryRunAbilityMove(MoveOptions option, ref bool stateFlag, Action animationTrigger, Action startEvent)
    {
        if (!HasValidTarget(option))
            return false;

        if (!CanAfford(option.targetBlock))
        {
            RespawnAfterUnaffordableMove();
            return true;
        }

        animationTrigger?.Invoke();
        PerformMovement(option, MovementStates.Moving, abilitySpeed, ref stateFlag);
        startEvent?.Invoke();
        return true;
    }

    private bool IsNearPosition(Vector3 a, Vector3 b, float tolerance = 0.05f)
    {
        return Vector3.Distance(a, b) <= tolerance;
    }

    private bool ShouldSuppressDarkeningForHeldMovement()
    {
        if (movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return true;

        // Only suppress darkening when the player is HOLDING a movement key
        // and there is a valid next normal move in that same held direction.
        if (Inputs.forward_isHold && HasValidTarget(moveToBlock_Forward))
            return true;

        if (Inputs.back_isHold && HasValidTarget(moveToBlock_Back))
            return true;

        if (Inputs.left_isHold && HasValidTarget(moveToBlock_Left))
            return true;

        if (Inputs.right_isHold && HasValidTarget(moveToBlock_Right))
            return true;

        return false;
    }

    private bool ShouldSkipDarkeningBecauseNextHeldMoveWillStart()
    {
        if (movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return true;

        // If a direction is still pressed and that direction already has a valid target,
        // the player is about to continue moving immediately.
        if (Inputs.forward_isPressed && HasValidTarget(moveToBlock_Forward))
            return true;

        if (Inputs.back_isPressed && HasValidTarget(moveToBlock_Back))
            return true;

        if (Inputs.left_isPressed && HasValidTarget(moveToBlock_Left))
            return true;

        if (Inputs.right_isPressed && HasValidTarget(moveToBlock_Right))
            return true;

        return false;
    }

    private bool ShouldBypassWalkDarkeningForHeldChain()
    {
        if (movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return false;

        // Only suppress the brief flash for chained horizontal walking.
        // Do not affect vertical abilities or other move types.
        if (Inputs.forward_isPressed && HasValidTarget(moveToBlock_Forward))
            return true;

        if (Inputs.back_isPressed && HasValidTarget(moveToBlock_Back))
            return true;

        if (Inputs.left_isPressed && HasValidTarget(moveToBlock_Left))
            return true;

        if (Inputs.right_isPressed && HasValidTarget(moveToBlock_Right))
            return true;

        return false;
    }

    private bool IsAnyWalkButtonStillHeldOrPressed()
    {
        return Inputs.forward_isPressed ||
               Inputs.back_isPressed ||
               Inputs.left_isPressed ||
               Inputs.right_isPressed ||
               Inputs.forward_isHold ||
               Inputs.back_isHold ||
               Inputs.left_isHold ||
               Inputs.right_isHold;
    }

    private bool HasAnyImmediateGroundMoveFromCurrentState()
    {
        return HasValidTarget(moveToBlock_Forward) ||
               HasValidTarget(moveToBlock_Back) ||
               HasValidTarget(moveToBlock_Left) ||
               HasValidTarget(moveToBlock_Right);
    }

    private bool ShouldChainImmediatelyAfterStep()
    {
        if (isRespawning || isDrowning || IsClimbingLadder || zeroStepRespawnStarted ||
            Anims.IsPickupAnimationPending || Map.GameplayInputLocked || Block_Moveable.AnyBlockMoving ||
            (Tutorial.Instance.tutorial_isRunning ? Inputs.tutorialMovementBlocker : PM.pauseGame))
            return false;

        // Suppress previews only when the HELD direction has a valid next
        // move, not merely because some other adjacent block is available.
        foreach (Vector3 localDir in LocalDirections)
        {
            MoveOptions option = GetMoveOptionForDirection(localDir);
            if (InputPressedForDirection(localDir) && HasValidTarget(option) && CanAfford(option.targetBlock))
                return true;
        }

        // SwiftSwim chain:
        // Suppress visuals if the player is holding up/down and there is another
        // SwiftSwim water block ready.
        return !CeilingGrab.isCeilingGrabbing &&
            ((Inputs.up_isPressed && HasValidTarget(moveToBlock_SwiftSwimUp)) ||
             (Inputs.down_isPressed && HasValidTarget(moveToBlock_SwiftSwimDown)));
    }

    private void RefreshDarkeningNow()
    {
        if (isRespawning || isMoving ||
            movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return;

        // Diff the old and new target sets. Clearing EVERY old target first
        // causes a dark -> light -> dark flash when a held move ends.
        RestoreAllSlopeDisplayOverrides();
        UpdateBlocks();
        ApplySlopeDisplayOverridesToCurrentTargets();
        SyncDarkenedBlocksToCurrentTargets();
        EnsureCurrentTargetNumbersVisible();
        Action_UpdatedBlocks?.Invoke();
    }

    private int GetRequiredCost(GameObject obj)
    {
        if (!TryGetBlockInfo(obj, out BlockInfo info))
            return int.MaxValue;

        // Entering quicksand starts at cost 0. Player_Quicksand updates its
        // counter after the player changes standing blocks, so the normal
        // temporary-cost calculation can already be one step ahead at landing.
        // Use this same rule for affordability and the move-start snapshot.
        // Root ownership retains its existing highest-priority free cost.
        if (info.HasRootMovementCostOverride())
            return 0;

        if (obj.GetComponent<Block_Quicksand>() != null &&
            (Player_Quicksand.Instance == null ||
             !Player_Quicksand.Instance.isInQuicksand))
        {
            return 0;
        }

        return info.GetMovementCost_ForPlayerMove();
    }

    private bool ShouldShowSlopeAsX(GameObject obj)
    {
        if (!TryGetBlockInfo(obj, out BlockInfo targetInfo))
            return false;

        if (targetInfo.blockType != BlockType.Slope)
            return false;

        if (!TryGetStandingInfo(out BlockInfo standingInfo))
            return false;

        if (blockStandingOn == null)
            return false;

        // Player must be standing on a lower block than the slope.
        return blockStandingOn.transform.position.y < obj.transform.position.y;
    }

    private void ApplySlopeDisplayOverride(GameObject obj)
    {
        if (!TryGetBlockInfo(obj, out BlockInfo info))
            return;

        if (ShouldShowSlopeAsX(obj))
        {
            info.SetDisplayMovementCostOverride(-3);
        }
        else
        {
            RestoreSlopeDisplayOverride(obj);
        }
    }

    private void RestoreSlopeDisplayOverride(GameObject obj)
    {
        if (obj == null)
            return;

        if (!TryGetBlockInfo(obj, out BlockInfo info))
            return;

        info.ClearDisplayMovementCostOverride();
    }

    private void RestoreAllSlopeDisplayOverrides()
    {
        foreach (var kvp in slopeDisplayTempOverrides)
        {
            if (kvp.Key != null && TryGetBlockInfo(kvp.Key, out BlockInfo info))
                info.ClearDisplayMovementCostOverride();
        }

        slopeDisplayTempOverrides.Clear();
    }

    private void ApplySlopeDisplayOverridesToCurrentTargets()
    {
        ApplySlopeDisplayOverride(moveToBlock_Forward?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Back?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Left?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Right?.targetBlock);

        ApplySlopeDisplayOverride(moveToBlock_Ascend?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Descend?.targetBlock);

        ApplySlopeDisplayOverride(moveToBlock_SwiftSwimUp?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_SwiftSwimDown?.targetBlock);

        ApplySlopeDisplayOverride(moveToBlock_Dash_Forward?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Dash_Back?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Dash_Left?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Dash_Right?.targetBlock);

        ApplySlopeDisplayOverride(moveToBlock_Jump_Forward?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Jump_Back?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Jump_Left?.targetBlock);
        ApplySlopeDisplayOverride(moveToBlock_Jump_Right?.targetBlock);

        ApplySlopeDisplayOverride(moveToBlock_GrapplingHook?.targetBlock);
        ApplySlopeDisplayOverride(moveToCeilingGrabbing?.targetBlock);

        ApplySlopeDisplayOverride(moveToLadder_Forward?.targetBlock);
        ApplySlopeDisplayOverride(moveToLadder_Back?.targetBlock);
        ApplySlopeDisplayOverride(moveToLadder_Left?.targetBlock);
        ApplySlopeDisplayOverride(moveToLadder_Right?.targetBlock);
    }

    private bool IsBlockedDeepWater(GameObject obj)
    {
        if (!TryGetBlockInfo(obj, out BlockInfo info))
            return false;

        if (info.blockElement != BlockElement.Water)
            return false;

        if (PlayerCanEnterDeepWater())
            return false;

        // Check for another water block directly above this one.
        return PerformMovementRaycast(obj.transform.position, Vector3.up, 1f, out GameObject aboveObj) == RaycastHitObjects.BlockInfo &&
               TryGetBlockInfo(aboveObj, out BlockInfo aboveInfo) &&
               aboveInfo.blockElement == BlockElement.Water;
    }

    private bool IsFallingWithCarrierBlockActive()
    {
        if (!isFallingWithCarrierBlock || fallingCarrierBlock == null)
            return false;

        if (!fallingCarrierBlock.activeInHierarchy)
            return false;

        if (!TryGetBlockInfo(fallingCarrierBlock, out BlockInfo info))
            return false;

        return movementStates == MovementStates.Falling &&
               info.movementState == MovementStates.Falling;
    }

    private void SetFallingCarrierBlock(GameObject carrierBlock)
    {
        if (carrierBlock == null)
            return;

        isFallingWithCarrierBlock = true;
        fallingCarrierBlock = carrierBlock;
        blockStandingOn = carrierBlock;
    }

    private void ClearFallingCarrierBlock()
    {
        isFallingWithCarrierBlock = false;
        fallingCarrierBlock = null;

        foreach (var oldBlock in currentlyDarkenedBlocks)
        {
            if (oldBlock != null)
                ResetAvailableBlock(oldBlock);
        }

        currentlyDarkenedBlocks.Clear();
    }

    private void MovementSetup_FallingWithCarrierBlock()
    {
        if (!IsFallingWithCarrierBlockActive())
            return;

        if (isMoving) return;
        if (Block_Moveable.AnyBlockMoving) return;

        RotatePlayerBody_Setup();

        if (TryHandleNormalMovement())
            return;

        if (TryHandleJumpMovement())
            return;
    }

    bool PlayerCanEnterDeepWater()
    {
        var stats = StatsRoot.stats;

        if (stats == null)
            return false;

        return stats.abilitiesGot_Permanent.OxygenTank ||
               stats.abilitiesGot_Temporary.OxygenTank;
    }

    void RefreshBlocksWhileStandingOnMovingElevator()
    {
        if (movementStates != MovementStates.Still)
            return;

        if (elevatorBeingFollowed == null || blockStandingOn == null)
            return;

        if (blockStandingOn.transform != elevatorBeingFollowed)
            return;

        Vector3 elevatorDelta = elevatorBeingFollowed.position - lastFollowedElevatorPosition;
        float movedDistance = elevatorDelta.magnitude;

        if (movedDistance > 0f)
        {
            elevatorRefreshAccumulatedDistance += movedDistance;
            lastFollowedElevatorPosition = elevatorBeingFollowed.position;
        }

        if (elevatorRefreshAccumulatedDistance < elevatorRefreshDistance)
            return;

        elevatorRefreshAccumulatedDistance = 0f;

        RefreshAvailableMovementBlocksSmooth();
    }

    void ResetWalkAnimationCheck()
    {
        walkAnimationCheck = false;
    }

    public void StopFollowingElevator()
    {
        elevatorBeingFollowed = null;
        elevatorOffset = Vector3.zero;
        lastFollowedElevatorPosition = transform.position;
        elevatorRefreshAccumulatedDistance = 0f;
    }

    private bool TryGetLandingBlockWhileFollowingCarrier(out GameObject landingBlock)
    {
        return TryGetCarrierLandingBlock(0.05f, heightOverBlock + 0.4f, out landingBlock);
    }

    private bool TryGetPotentialLandingBlockBelowCarrier(out GameObject landingBlock)
    {
        return TryGetCarrierLandingBlock(0.1f, 3f, out landingBlock);
    }

    private bool TryGetCarrierLandingBlock(float originOffset, float distance, out GameObject landingBlock)
    {
        Vector3 origin = transform.position + Vector3.up * originOffset;
        int layers = Map.player_LayerMask;
        int hitCount = TerrainRaycasts.Cast(
            origin, Vector3.down, distance, layers, QueryTriggerInteraction.Ignore, ref carrierLandingHits);
        landingBlock = FindClosestCarrierLanding(carrierLandingHits, hitCount, out bool hasTie);

        // The two raycast APIs can enumerate equal-distance hits differently.
        // Keep the existing choice when separate blocks share the nearest surface.
        if (hasTie)
        {
            RaycastHit[] hits = Physics.RaycastAll(
                origin, Vector3.down, distance, layers, QueryTriggerInteraction.Ignore);
            landingBlock = FindClosestCarrierLanding(hits, hits.Length, out _);
        }

        return landingBlock != null;
    }

    private GameObject FindClosestCarrierLanding(RaycastHit[] hits, int hitCount, out bool hasTie)
    {
        GameObject landingBlock = null;
        float closestDistance = float.MaxValue;
        hasTie = false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit h = hits[i];
            GameObject obj = h.transform.gameObject;

            if (!obj.TryGetComponent(out BlockInfo info))
                continue;

            if (obj == fallingCarrierBlock)
                continue;

            if (info.movementState == MovementStates.Falling)
                continue;

            if (h.distance < closestDistance)
            {
                closestDistance = h.distance;
                landingBlock = obj;
                hasTie = false;
            }
            else if (h.distance == closestDistance && obj != landingBlock)
            {
                hasTie = true;
            }
        }

        return landingBlock;
    }

    private bool CarrierHasReachedLandingHeight(GameObject landingBlock)
    {
        if (fallingCarrierBlock == null || landingBlock == null)
            return false;

        float carrierTop = fallingCarrierBlock.transform.position.y + 0.5f;
        float landingTop = landingBlock.transform.position.y + 0.5f;

        return carrierTop <= landingTop + 0.001f;
    }

    private void ClearSlopeFreeLandingState()
    {
        slopeLandingIsFree = false;
        pendingFreeLandingFromSlope = false;
    }

    private bool TryStartDrowning()
    {
        if (isDrowning || isRespawning || isMoving || movementStates != MovementStates.Still ||
            !TryGetStandingInfo(out BlockInfo standingInfo))
            return false;

        bool inLava = standingInfo.blockElement == BlockElement.Lava;
        bool inUnswimmableWater = standingInfo.blockElement == BlockElement.Water && !PlayerHasSwimAbility();
        if ((!inLava && !inUnswimmableWater) || zeroStepRespawnStarted ||
            Map.GameplayInputLocked || Anims.IsPickupAnimationPending)
            return false;

        // Lock movement and schedule the respawn before notifying effects.
        isDrowning = true;
        StartCoroutine(StartDrowning());
        if (inLava)
            Player_Burning.Instance.IgniteImmediately();
        Action_isDrowning?.Invoke();
        return true;
    }

    private void CacheStepCostForMove(GameObject targetBlock)
    {
        // ALWAYS replace the cost for a new move. A previous landing on a
        // slope, a null block, or a free landing must not leak into this move.
        pendingStepTargetBlock = targetBlock;
        pendingStepCostIsSwiftSwim = false;
        hasPendingStepCost = targetBlock != null;
        pendingStepCost = hasPendingStepCost ? GetRequiredCost(targetBlock) : 0;
    }

    private void PrepareStepCostForNewMove(GameObject targetBlock)
    {
        // SwiftSwim has a deliberate special cost (1/2 steps); retain it
        // only for the move that was explicitly started as SwiftSwim.
        if (isSwiftSwim && hasPendingStepCost && pendingStepCostIsSwiftSwim)
        {
            pendingStepTargetBlock = targetBlock;
            if (TryGetBlockInfo(targetBlock, out BlockInfo info) &&
                info.HasRootMovementCostOverride())
            {
                pendingStepCost = 0;
            }
            return;
        }

        CacheStepCostForMove(targetBlock);
    }

    private int ConsumePendingStepCost(BlockInfo fallbackStandingInfo)
    {
        int cost = hasPendingStepCost
            ? pendingStepCost
            : (fallbackStandingInfo != null
                ? fallbackStandingInfo.GetMovementCost_ForPlayerMove()
                : 0);

        // A root might finish growing onto the destination while the player
        // is in transit. The final rooted destination always costs zero.
        BlockInfo targetInfo;
        if (TryGetBlockInfo(pendingStepTargetBlock, out targetInfo) ||
            TryGetBlockInfo(currentMoveTargetBlock, out targetInfo) ||
            (targetInfo = fallbackStandingInfo) != null)
        {
            if (targetInfo.HasRootMovementCostOverride())
            {
                cost = 0;
            }
            else if (hasPendingStepCost && !pendingStepCostIsSwiftSwim &&
                     targetInfo.gameObject == pendingStepTargetBlock &&
                     targetInfo.GetComponent<Block_Quicksand>() == null)
            {
                // Other temporary costs still use the final landing state.
                // Quicksand is the exception: its counter advances during
                // arrival, so the cost frozen at move START is authoritative.
                // Otherwise entry 0 is incorrectly charged as 1, etc.
                cost = targetInfo.GetMovementCost_ForPlayerMove();
            }
        }

        ClearPendingStepCost();
        return cost;
    }

    private void ClearPendingStepCost()
    {
        hasPendingStepCost = false;
        pendingStepCost = 0;
        pendingStepTargetBlock = null;
        pendingStepCostIsSwiftSwim = false;
    }

    private void CacheStepCostForSwiftSwim(GameObject targetBlock)
    {
        pendingStepTargetBlock = targetBlock;
        pendingStepCost = GetSwiftSwimCost();
        pendingStepCostIsSwiftSwim = true;
        hasPendingStepCost = true;

        if (TryGetBlockInfo(targetBlock, out BlockInfo info) &&
            info.HasRootMovementCostOverride())
        {
            pendingStepCost = 0;
        }
    }

    private int GetSwiftSwimCost()
    {
        if (StatsRoot.stats == null)
            return 0;

        bool hasFlippers =
            StatsRoot.stats.abilitiesGot_Temporary.Flippers ||
            StatsRoot.stats.abilitiesGot_Permanent.Flippers;

        return hasFlippers ? 1 : 2;
    }

    private void ApplySwiftSwimPreviewCost(MoveOptions swiftSwimOption)
    {
        if (!HasValidTarget(swiftSwimOption))
            return;

        GameObject target = swiftSwimOption.targetBlock;

        if (TryGetBlockInfo(target, out BlockInfo info))
        {
            info.SetTemporaryMovementCostOverride(GetSwiftSwimCost());
            swiftSwimPreviewOverrideBlocks.Add(target);
        }
    }

    private void ClearSwiftSwimPreviewCost(MoveOptions swiftSwimOption)
    {
        if (swiftSwimOption == null || swiftSwimOption.targetBlock == null)
            return;

        GameObject target = swiftSwimOption.targetBlock;

        if (!swiftSwimPreviewOverrideBlocks.Contains(target))
            return;

        if (TryGetBlockInfo(target, out BlockInfo info))
        {
            info.ClearTemporaryMovementCostOverride();
        }

        swiftSwimPreviewOverrideBlocks.Remove(target);
    }

    private void ClearAllSwiftSwimPreviewCosts()
    {
        foreach (GameObject block in swiftSwimPreviewOverrideBlocks)
        {
            if (block != null && TryGetBlockInfo(block, out BlockInfo info))
            {
                info.ClearTemporaryMovementCostOverride();
            }
        }

        swiftSwimPreviewOverrideBlocks.Clear();
    }

    private Collider[] GetMovementOverlapHits(Vector3 center, Vector3 halfExtents, out int hitCount)
    {
        int layerMask = Map.player_LayerMask;
        hitCount = Physics.OverlapBoxNonAlloc(
            center, halfExtents, movementOverlapHits, Quaternion.identity,
            layerMask, QueryTriggerInteraction.Ignore);

        if (hitCount < movementOverlapHits.Length)
            return movementOverlapHits;

        // Use all hits when the buffer might have been truncated.
        Collider[] hits = Physics.OverlapBox(
            center, halfExtents, Quaternion.identity, layerMask, QueryTriggerInteraction.Ignore);
        hitCount = hits.Length;
        return hits;
    }

    private bool HasStandingRoomAboveNormalTarget(GameObject targetBlock)
    {
        if (targetBlock == null)
            return false;

        // Do not change CeilingGrab movement.
        // CeilingGrab uses its own underside logic and already works as intended.
        if (CeilingGrab.isCeilingGrabbing)
            return true;

        bool targetIsWater =
            TryGetBlockInfo(targetBlock, out BlockInfo targetInfo) &&
            targetInfo.blockElement == BlockElement.Water;

        bool playerCanEnterWaterColumn =
            targetIsWater && PlayerCanEnterDeepWater();

        // Check the space directly above the target block.
        // This is more reliable than a raycast when elevators are moving
        // or when block scale is small, for example 0.5 x 1 x 0.5.
        Vector3 checkCenter = targetBlock.transform.position + Vector3.up;

        // Small X/Z extents so we only check the block column above this target,
        // not neighboring blocks.
        Vector3 halfExtents = new Vector3(0.22f, 0.45f, 0.22f);

        Collider[] hits = GetMovementOverlapHits(checkCenter, halfExtents, out int hitCount);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hits[i];
            if (hitCollider == null)
                continue;

            BlockInfo hitInfo = hitCollider.GetComponentInParent<BlockInfo>();

            if (hitInfo == null)
                continue;

            GameObject hitBlock = hitInfo.gameObject;

            // The target block itself is allowed.
            if (hitBlock == targetBlock)
                continue;

            // Water column exception:
            // If the target is water, the block above is also water,
            // and the player has OxygenTank, this is a valid space.
            // This allows normal movement into waterfalls / stacked water.
            if (playerCanEnterWaterColumn && hitInfo.blockElement == BlockElement.Water)
                continue;

            // Slab exception:
            // A slab directly above the target block should not block normal movement.
            // This allows the player to move onto blocks that have a slab/slope-cover setup above them.
            if (hitInfo.blockType == BlockType.Slab)
                continue;

            // Any other block in the space above the target means
            // the player should not be allowed to move there.
            return false;
        }

        return true;
    }

    // Check exact grid occupancy, not the collider shape of the slope.
    // The solid supporting tile one level BELOW the exit is allowed.
    private BlockInfo FindSlopeObstructionAtGridCell(Vector3 gridPosition)
    {
        Vector3Int cell = Vector3Int.RoundToInt(gridPosition);
        Collider[] hits = Physics.OverlapBox(
            (Vector3)cell,
            Vector3.one * 0.25f,
            Quaternion.identity,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        foreach (Collider hitCollider in hits)
        {
            if (hitCollider == null)
                continue;

            BlockInfo info = hitCollider.GetComponentInParent<BlockInfo>();
            if (info != null && info.GridPosition == cell)
                return info;
        }

        return null;
    }

    private Vector3 GetSlopeDownhillDirection(GameObject slope)
    {
        Vector3 forward = slope.transform.forward;
        return new Vector3(Mathf.Round(forward.x), 0f, Mathf.Round(forward.z));
    }

    private bool IsSlopeExitBlocked(GameObject slope)
    {
        if (!TryGetBlockInfo(slope, out BlockInfo info) ||
            info.blockType != BlockType.Slope)
            return false;

        Vector3 exitCell = slope.transform.position + GetSlopeDownhillDirection(slope);

        // A fixed cube AT the exit may simply be the next platform,
        // which the original slope code correctly allows the player to use.
        // A movable cube at that position occupies the path, however.
        BlockInfo exitBlock = FindSlopeObstructionAtGridCell(exitCell);
        if (exitBlock != null && exitBlock.GetComponent<Block_Moveable>() != null)
            return true;

        // A block one cell downhill and one cell above the slope does not
        // block the downhill glide. Keep the lower exit obstruction check above.
        return false;
    }

    private bool IsJumpableBlockAtSlopeSide(Vector3 gridPosition)
    {
        BlockInfo info = FindSlopeObstructionAtGridCell(gridPosition);
        // Only actual movable obstructions receive the new slope-jump
        // exception; existing rules for permanent walls remain unchanged.
        return info != null && info.GetComponent<Block_Moveable>() != null;
    }

    private bool TrySetBlockedSlopeJump(MoveOptions moveOption, Vector3 dir)
    {
        if (!PlayerHasJumpAbility() || CeilingGrab.isCeilingGrabbing || blockStandingOn == null)
            return false;

        Vector3 direction = new Vector3(Mathf.Round(dir.x), 0f, Mathf.Round(dir.z));
        GameObject slopeObject = null;
        Vector3 landingSupportCell;
        Vector3 obstacleCell;

        if (TryGetStandingInfo(out BlockInfo standingInfo) &&
            standingInfo.blockType == BlockType.Slope)
        {
            slopeObject = blockStandingOn;
            Vector3 down = GetSlopeDownhillDirection(slopeObject);
            if (direction != down && direction != -down)
                return false;

            bool downhill = direction == down;
            obstacleCell = slopeObject.transform.position + direction +
                           (downhill ? Vector3.zero : Vector3.up);
            landingSupportCell = slopeObject.transform.position + direction * 2f +
                                 (downhill ? Vector3.down : Vector3.up);
        }
        else
        {
            // Jump across a crate standing on the slope when approaching
            // from the upper side; it is a two-cell directional jump.
            Vector3 adjacentCell = blockStandingOn.transform.position + direction;
            BlockInfo candidate = FindSlopeObstructionAtGridCell(adjacentCell);
            if (candidate == null || candidate.blockType != BlockType.Slope ||
                GetSlopeDownhillDirection(candidate.gameObject) != direction)
                return false;

            slopeObject = candidate.gameObject;
            obstacleCell = adjacentCell + Vector3.up;
            landingSupportCell = adjacentCell + direction + Vector3.down;

            // A crate at the LOWER exit also blocks entering the slope.
            // The usual two-cell jump can land on top of that crate.
            if (!IsJumpableBlockAtSlopeSide(obstacleCell))
            {
                obstacleCell = adjacentCell + direction;
                landingSupportCell = obstacleCell;

                // The lower exit may be a normal platform with a
                // movable block ON TOP of it instead.
                if (!IsJumpableBlockAtSlopeSide(obstacleCell))
                {
                    obstacleCell += Vector3.up;
                    landingSupportCell = obstacleCell;
                }
            }
        }

        if (!IsJumpableBlockAtSlopeSide(obstacleCell))
            return false;

        BlockInfo landing = FindSlopeObstructionAtGridCell(landingSupportCell);
        if (landing == null ||
            IsBlockedPlayerMoveElement(landing.blockElement) ||
            !HasStandingRoomAboveNormalTarget(landing.gameObject))
            return false;

        SetMoveTarget(moveOption, landing.gameObject);
        return true;
    }

    private bool WantsJumpAgainstSlopeUpperBlock(GameObject slope)
    {
        if (!PlayerHasJumpAbility() || slope == null)
            return false;

        Vector3 uphill = -GetSlopeDownhillDirection(slope);
        Vector3 obstacleCell = slope.transform.position + uphill + Vector3.up;
        if (!IsJumpableBlockAtSlopeSide(obstacleCell))
            return false;

        foreach (Vector3 localDir in LocalDirections)
        {
            if (InputPressedForDirection(localDir) && UpdatedDir(localDir) == uphill)
                return true;
        }

        return false;
    }

    private void SetNormalMoveTarget(MoveOptions moveOption, GameObject targetBlock)
    {
        if (HasStandingRoomAboveNormalTarget(targetBlock))
            SetMoveTarget(moveOption, targetBlock);
        else
            ClearMoveTarget(moveOption);
    }

    private bool ShouldChainSwiftSwimImmediatelyAfterStep()
    {
        if (movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return false;

        if (CeilingGrab.isCeilingGrabbing)
            return false;

        if (!isSwiftSwim)
            return false;

        if (Inputs.up_isPressed && HasValidTarget(moveToBlock_SwiftSwimUp))
            return true;

        if (Inputs.down_isPressed && HasValidTarget(moveToBlock_SwiftSwimDown))
            return true;

        return false;
    }

    private bool TryContinueHeldSwiftSwimImmediately()
    {
        if (Map.GameplayInputLocked)
            return false;

        if (movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return false;

        if (CeilingGrab.isCeilingGrabbing)
            return false;

        if (Inputs.up_isPressed && HasValidTarget(moveToBlock_SwiftSwimUp))
        {
            CheckAscend();
            return true;
        }

        if (Inputs.down_isPressed && HasValidTarget(moveToBlock_SwiftSwimDown))
        {
            CheckDescend();
            return true;
        }

        return false;
    }

    private float GetSwiftSwimMovementSpeed()
    {
        if (StatsRoot.stats == null)
            return 2f;

        bool hasFlippers =
            StatsRoot.stats.abilitiesGot_Temporary.Flippers ||
            StatsRoot.stats.abilitiesGot_Permanent.Flippers;

        if (hasFlippers && TryGetStandingInfo(out BlockInfo standingInfo))
            return Mathf.Max(0.01f, standingInfo.GetMovementSpeed() - 1.5f);

        return 2f;
    }

    private bool IsCubeBlock(GameObject obj)
    {
        return TryGetBlockInfo(obj, out BlockInfo info) &&
               info.blockType == BlockType.Cube;
    }

    private bool ShouldFollowHoverBlock(GameObject obj)
    {
        if (obj == null)
            return false;

        if (CeilingGrab.isCeilingGrabbing)
            return false;

        return TryGetBlockInfo(obj, out BlockInfo info) &&
               info.blockType == BlockType.Cube &&
               obj.GetComponent<Block_Hover>() != null;
    }

    private float GetStandingYOffset()
    {
        return (StandingOffsetDir() * heightOverBlock).y;
    }

    private Vector3 WithStandingY(Vector3 currentPlayerPos, Vector3 blockPos)
    {
        return new Vector3(
            currentPlayerPos.x,
            blockPos.y + GetStandingYOffset(),
            currentPlayerPos.z
        );
    }

    private Vector3 GetMoveTargetPosForBlock(GameObject targetBlock)
    {
        if (targetBlock == null)
            return transform.position;

        Vector3 targetPos = targetBlock.transform.position + (StandingOffsetDir() * heightOverBlock);

        if (CeilingGrab.isCeilingGrabbing)
        {
            targetPos = targetBlock.transform.position +
                        (StandingOffsetDir() * (heightOverBlock - Player_BodyHeight.Instance.height_Normal / 2f));
        }

        return targetPos;
    }

    private void StopFollowingCubeBlock()
    {
        cubeBlockBeingFollowed = null;
        cubeBlockYOffset = 0f;
        lastFollowedCubeBlockY = transform.position.y;
        cubeBlockRefreshAccumulatedDistance = 0f;
    }

    private void FollowStandingCubeBlock()
    {
        if (isMoving || movementStates != MovementStates.Still)
            return;

        if (blockStandingOn == null || !ShouldFollowHoverBlock(blockStandingOn))
        {
            StopFollowingCubeBlock();
            return;
        }

        Transform cubeTransform = blockStandingOn.transform;

        if (cubeBlockBeingFollowed != cubeTransform)
        {
            cubeBlockBeingFollowed = cubeTransform;
            cubeBlockYOffset = GetStandingYOffset();
            lastFollowedCubeBlockY = cubeTransform.position.y;
            cubeBlockRefreshAccumulatedDistance = 0f;
        }

        float targetY = cubeTransform.position.y + cubeBlockYOffset;

        transform.position = new Vector3(
            transform.position.x,
            targetY,
            transform.position.z
        );

        float movedDistance = Mathf.Abs(cubeTransform.position.y - lastFollowedCubeBlockY);

        if (movedDistance > 0f)
        {
            cubeBlockRefreshAccumulatedDistance += movedDistance;
            lastFollowedCubeBlockY = cubeTransform.position.y;
        }

        if (cubeBlockRefreshAccumulatedDistance >= cubeBlockRefreshDistance)
        {
            cubeBlockRefreshAccumulatedDistance = 0f;
            RefreshAvailableMovementBlocksSmooth();
        }
    }
    private bool IsLiquidGrapplingBlock(BlockInfo info)
    {
        if (info == null)
            return false;

        return info.blockElement == BlockElement.Water ||
               info.blockElement == BlockElement.Lava ||
               info.blockElement == BlockElement.Quicksand ||
               info.blockElement == BlockElement.SwampWater ||
               info.blockElement == BlockElement.Mud;
    }

    private bool InputHeldOrPressedForDirection(Vector3 localDir)
    {
        if (localDir == Vector3.forward) return Inputs.forward_isPressed || Inputs.forward_isHold;
        if (localDir == Vector3.back) return Inputs.back_isPressed || Inputs.back_isHold;
        if (localDir == Vector3.left) return Inputs.left_isPressed || Inputs.left_isHold;
        if (localDir == Vector3.right) return Inputs.right_isPressed || Inputs.right_isHold;

        return false;
    }

    public bool IsInWaterfall()
    {
        if (HasWaterDirectlyAbove(blockStandingOn))
            return true;

        // The standing-block ray can miss between stacked blocks during a SwiftSwim move.
        return isSwiftSwim && (HasWaterDirectlyAbove(currentMoveStartBlock) ||
                               HasWaterDirectlyAbove(currentMoveTargetBlock));
    }

    private bool HasWaterDirectlyAbove(GameObject block)
    {
        return block != null &&
               PerformMovementRaycast(block.transform.position, Vector3.up, 1f, out GameObject aboveBlock) == RaycastHitObjects.BlockInfo &&
               TryGetBlockInfo(aboveBlock, out BlockInfo aboveInfo) &&
               aboveInfo.blockElement == BlockElement.Water;
    }

    private bool TryContinueHeldHorizontalWaterMovementImmediately()
    {
        if (Map.GameplayInputLocked)
            return false;

        if (movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return false;

        if (CeilingGrab.isCeilingGrabbing)
            return false;

        if (!TryGetStandingInfo(out BlockInfo standingInfo))
            return false;

        if (standingInfo.blockElement != BlockElement.Water || !PlayerHasSwimAbility())
            return false;

        // Only use this smoother chaining in water columns.
        // Normal single-layer water movement stays unchanged.
        if (!HasWaterDirectlyAbove(blockStandingOn))
            return false;

        foreach (var localDir in LocalDirections)
        {
            if (!InputHeldOrPressedForDirection(localDir))
                continue;

            MoveOptions moveOption = GetMoveOptionForDirection(localDir);

            if (!HasValidTarget(moveOption))
                continue;

            if (!TryGetBlockInfo(moveOption.targetBlock, out BlockInfo targetInfo))
                continue;

            if (targetInfo.blockElement != BlockElement.Water)
                continue;

            if (!HasWaterDirectlyAbove(moveOption.targetBlock))
                continue;

            PerformMovement(moveOption, MovementStates.Moving, standingInfo.GetMovementSpeed());
            return true;
        }

        return false;
    }

    private Vector3 GetVerticalAbilityTargetPosition(GameObject targetBlock)
    {
        return new Vector3(
            transform.position.x,
            targetBlock.transform.position.y,
            transform.position.z
        );
    }

    private void PerformVerticalAbilityMovement(MoveOptions option, MovementStates moveState, float movementSpeed)
    {
        if (isMoving || isRespawning || isDrowning || isMovingOnLadder_Up || isMovingOnLadder_Down || !HasValidTarget(option))
            return;

        isMoving = true;

        CacheStepCostForMove(option.targetBlock);

        ClearFallingCarrierBlock();
        ResetDarkenBlocks();

        Vector3 targetPos = GetVerticalAbilityTargetPosition(option.targetBlock);

        StartCoroutine(Move(targetPos, moveState, movementSpeed, option));
    }

    #endregion

    #region Movement Functions

    // Timestamp of the last completed or started move. The visual safety net
    // must never run in the tiny between-moves gap of a held direction.
    private float lastMovementVisualActivityTime = -999f;
    private float nextVisualReconciliationTime;

    public void UpdateAvailableMovementBlocks()
    {
        // Movement targets and costs always update immediately. Only the
        // visuals are deferred while another held move can begin.
        RestoreAllSlopeDisplayOverrides();
        UpdateBlocks();
        ApplySlopeDisplayOverridesToCurrentTargets();
        lastMovementVisualActivityTime = Time.unscaledTime;

        if (isRespawning || isMoving ||
            movementStates == MovementStates.Moving ||
            movementStates == MovementStates.Falling)
        {
            pendingDarkeningRefreshAfterChain = true;
            Action_UpdatedBlocks?.Invoke();
            return;
        }

        if (ShouldChainImmediatelyAfterStep())
        {
            suppressDarkeningWhileChaining = true;
            pendingDarkeningRefreshAfterChain = true;
            // The outgoing move has already hidden its preview. Do not
            // show it again for a single frame just before the next move.
            Action_UpdatedBlocks?.Invoke();
            return;
        }

        suppressDarkeningWhileChaining = false;
        pendingDarkeningRefreshAfterChain = false;
        SyncDarkenedBlocksToCurrentTargets();
        EnsureCurrentTargetNumbersVisible();
        Action_UpdatedBlocks?.Invoke();
    }

    private void EnsureCurrentTargetNumbersVisible()
    {
        if (HideNumbersForInitialSpawn() || isMoving || movementStates == MovementStates.Moving ||
            movementStates == MovementStates.Falling || isRespawning)
            return;

        // Only repair a missing visual. A healthy preview is never hidden,
        // recolored or restarted by this method.
        foreach (GameObject block in BuildCurrentTargetSet())
        {
            if (TryGetBlockInfo(block, out BlockInfo info))
            {
                if (!info.blockIsDark)
                    info.SetDarkenColors();
                else
                    info.EnsureVisibleStepCostDisplay();
            }
        }
    }

    private void LateUpdate()
    {
        UpdateDialoguePreviewFade();
        if (isRespawning || isMoving || movementStates != MovementStates.Still ||
            PM == null || PM.pauseGame)
            return;

        // While input is being held and a next step is available, it is NOT
        // a settled view. No periodic redraws during a walking/swim chain.
        if (ShouldChainImmediatelyAfterStep())
            return;

        if (pendingDarkeningRefreshAfterChain)
        {
            suppressDarkeningWhileChaining = false;
            pendingDarkeningRefreshAfterChain = false;
            RefreshDarkeningNow();
            nextVisualReconciliationTime = Time.unscaledTime + 0.30f;
            return;
        }

        // A low-frequency, *idle-only* safety net still repairs displays
        // hidden by external scripts. Never run within 0.20 seconds of a
        // movement transition, and never re-darken healthy targets.
        if (Time.unscaledTime - lastMovementVisualActivityTime < 0.20f ||
            Time.unscaledTime < nextVisualReconciliationTime)
            return;

        nextVisualReconciliationTime = Time.unscaledTime + 0.30f;
        EnsureCurrentTargetNumbersVisible();
    }

    private void UpdateBlocksAfterCameraRotation()
    {
        if (!IsClimbingLadder && !isMoving)
            UpdateAvailableMovementBlocks();
    }

    public void UpdateBlocks()
    {
        isUpdatingDarkenBlocks = true;

        UpdateBlockStandingOn();

        if (blockStandingOn != null)
        {
            UpdateNormalMovement();

            UpdateSwiftSwimMovement(moveToBlock_SwiftSwimUp, Vector3.up);
            UpdateSwiftSwimMovement(moveToBlock_SwiftSwimDown, Vector3.down);

            UpdateAscendMovement();
            UpdateDescendMovement();

            UpdateDashMovement();
            UpdateJumpMovement();

            FindLadderExitBlock();
        }
        else if (!isMoving || !activeMoveFreeSlopeLanding)
        {
            // The player can briefly be over empty space while gliding from
            // a slope. Do not cancel that committed free landing mid-move.
            StartFallingWithNoBlock();
        }

        isUpdatingDarkenBlocks = false;
    }

    public void UpdateBlockStandingOn()
    {
        UpdateBlockStandingOn(0f);
    }

    private bool UpdateBlockStandingOn(float fallDistance)
    {
        GameObject prev = blockStandingOn;
        Vector3 playerPos = PM.player.transform.position;
        Vector3 rayDir = CeilingGrab.isCeilingGrabbing ? Vector3.up : Vector3.down;

        //If falling with block
        if (IsFallingWithCarrierBlockActive())
        {
            if (TryGetLandingBlockWhileFollowingCarrier(out GameObject landingBlock))
                blockStandingOn = landingBlock;
            else
                blockStandingOn = fallingCarrierBlock;

            if (blockStandingOn_Previous != blockStandingOn && !CeilingGrab.isCeilingGrabbing)
                blockStandingOn_Previous = prev;

            if (prev != blockStandingOn)
                Action_isSwitchingBlocks_Invoke();

            return false;
        }
        else if (isFallingWithCarrierBlock)
        {
            ClearFallingCarrierBlock();
        }

        bool reachesLanding = false;
        blockStandingOn = null;
        if (TryGetBlockUnder(playerPos, rayDir, StandingBlockProbeDistance + fallDistance,
                out GameObject obj, out float hitDistance))
        {
            // The extra range detects blocks reached during this frame's fall.
            // Only publish a distant block once the player can actually land on it.
            reachesLanding = fallDistance > 0f &&
                (playerPos.y - fallDistance <= obj.transform.position.y + heightOverBlock ||
                 hitDistance <= fallDistance + StandingBlockProbeOffset);

            if (fallDistance > 0f && !reachesLanding && hitDistance > StandingBlockProbeDistance)
            {
                Player_BodyHeight bodyHeight = Player_BodyHeight.Instance;
                float targetBodyY = bodyHeight.GetLocalYForHeight(bodyHeight.GetHeightOnBlock(obj, this));
                float bodyHeightChange = targetBodyY - PM.playerBody.transform.localPosition.y;
                reachesLanding = playerPos.y - fallDistance <= obj.transform.position.y + heightOverBlock + bodyHeightChange;
            }

            if (hitDistance <= StandingBlockProbeDistance || reachesLanding)
                blockStandingOn = obj;
        }

        if (blockStandingOn_Previous != blockStandingOn && !CeilingGrab.isCeilingGrabbing)
            blockStandingOn_Previous = prev;

        if (prev != blockStandingOn)
            Action_isSwitchingBlocks_Invoke();

        if (slopeAutoExitInProgress)
        {
            bool leftSourceSlope = blockStandingOn != slopeAutoExitSourceBlock;
            bool reachedTarget = IsNearPosition(transform.position, slopeAutoExitTargetPos + (StandingOffsetDir() * heightOverBlock), 0.15f);

            if (leftSourceSlope || reachedTarget)
            {
                slopeAutoExitInProgress = false;
                slopeAutoExitSourceBlock = null;
            }
        }

        return reachesLanding;
    }

    bool TryGetBlockUnder(Vector3 origin, Vector3 dir, float distance, out GameObject block, out float hitDistance)
    {
        origin -= dir * StandingBlockProbeOffset;

        if (Physics.Raycast(origin, dir, out RaycastHit localHit, distance, Map.player_LayerMask, QueryTriggerInteraction.Ignore))
        {
            if (localHit.transform.TryGetComponent(out BlockInfo _))
            {
                block = localHit.transform.gameObject;
                hitDistance = localHit.distance;
                return true;
            }
        }

        block = null;
        hitDistance = 0f;
        return false;
    }

    void UpdateNormalMovement()
    {
        UpdateNormalMovements(moveToBlock_Forward, UpdatedDir(Vector3.forward));
        UpdateNormalMovements(moveToBlock_Back, UpdatedDir(Vector3.back));
        UpdateNormalMovements(moveToBlock_Left, UpdatedDir(Vector3.left));
        UpdateNormalMovements(moveToBlock_Right, UpdatedDir(Vector3.right));
    }

    void UpdateNormalMovements(MoveOptions moveOption, Vector3 dir)
    {
        if (!TryGetStandingInfo(out BlockInfo standingInfo))
        {
            ClearMoveTarget(moveOption);
            return;
        }

        GameObject outObj1 = null;
        GameObject outObj2 = null;
        Vector3 playerPos = PM.player.transform.position;
        Vector3 rayDir = GroundCheckDir();

        if (standingInfo.blockType == BlockType.Stair)
        {
            Vector3 stairForward = blockStandingOn.transform.forward.normalized;
            Vector3 stairBackward = -stairForward;

            if (dir == stairForward)
            {
                if (PerformMovementRaycast(playerPos, stairForward, 1, out outObj1) == RaycastHitObjects.None &&
                    PerformMovementRaycast(playerPos + (stairForward / 1.5f), rayDir, 1, out outObj2) == RaycastHitObjects.BlockInfo)
                {
                    EvaluateStandardMovementTarget(moveOption, outObj2, blockStandingOn);
                }
                else
                {
                    ClearMoveTarget(moveOption);
                }
            }
            else if (dir == stairBackward)
            {
                if (PerformMovementRaycast(playerPos + Vector3.up, stairBackward, 1, out outObj1) == RaycastHitObjects.None &&
                    PerformMovementRaycast(playerPos + Vector3.up + stairBackward, rayDir, 1, out outObj2) == RaycastHitObjects.BlockInfo)
                {
                    EvaluateStandardMovementTarget(moveOption, outObj2, blockStandingOn);
                }
                else
                {
                    ClearMoveTarget(moveOption);
                }
            }
            else
            {
                if (PerformMovementRaycast(playerPos, dir, 1, out outObj1) == RaycastHitObjects.None &&
                    PerformMovementRaycast(playerPos + dir, rayDir, 1, out outObj2) == RaycastHitObjects.BlockInfo &&
                    TryGetBlockInfo(outObj2, out BlockInfo targetInfo))
                {
                    if (targetInfo.blockType == BlockType.Stair || targetInfo.blockType == BlockType.Slope)
                    {
                        Vector3 forwardCurrent = blockStandingOn.transform.forward;
                        Vector3 forwardTarget = outObj2.transform.forward;

                        forwardCurrent.y = 0;
                        forwardTarget.y = 0;

                        forwardCurrent.Normalize();
                        forwardTarget.Normalize();

                        float dot = Vector3.Dot(forwardCurrent, forwardTarget);

                        if (dot > 0.9f)
                            SetNormalMoveTarget(moveOption, outObj2);
                        else
                            ClearMoveTarget(moveOption);
                    }
                    else
                    {
                        ClearMoveTarget(moveOption);
                    }
                }
                else
                {
                    ClearMoveTarget(moveOption);
                }
            }

            return;
        }

        if (standingInfo.blockType == BlockType.Slope)
        {
            if (Map.GameplayInputLocked && !portalArrivalStepActive)
                return;

            if (slopeAutoExitInProgress && blockStandingOn == slopeAutoExitSourceBlock)
                return;

            Vector3 slopeForward = blockStandingOn.transform.forward.normalized;

            if (dir == slopeForward)
            {
                // A block occupying the lower exit must stop the automatic
                // slide. Do not take the old unconditional fall-back route.
                // Also allow an intended uphill jump over a blocked upper side.
                if (IsSlopeExitBlocked(blockStandingOn) ||
                    WantsJumpAgainstSlopeUpperBlock(blockStandingOn))
                {
                    ClearMoveTarget(moveOption);
                    return;
                }

                if (PerformMovementRaycast(playerPos, slopeForward, 1, out outObj1) == RaycastHitObjects.None &&
                    PerformMovementRaycast(playerPos + (slopeForward / 1.5f), rayDir, 1, out outObj2) == RaycastHitObjects.BlockInfo)
                {
                    if (outObj2 != blockStandingOn && HasStandingRoomAboveNormalTarget(outObj2))
                        SetMoveTarget(moveOption, outObj2);
                    else
                        ClearMoveTarget(moveOption);
                }
                else
                {
                    ClearMoveTarget(moveOption);
                }

                if (moveOption.canMoveTo)
                {
                    if (standingInfo.blockElement == BlockElement.Ice)
                        lastIceGlideDirection = GetMovingDirection(moveOption.targetBlock.transform.position - transform.position);

                    slopeAutoExitInProgress = true;
                    slopeAutoExitSourceBlock = blockStandingOn;
                    slopeAutoExitTargetPos = moveOption.targetBlock.transform.position;

                    slopeLandingIsFree = true;
                    pendingFreeLandingFromSlope = true;

                    if (pendingSlopeFallAfterUphillAttempt && !isPlayingSlopeFallAnimation)
                    {
                        StartCoroutine(StartSlopeFalling_MoveOption(moveOption, standingInfo.GetMovementSpeed()));
                    }
                    else if (!isPlayingSlopeFallAnimation)
                    {
                        PerformMovement(moveOption, MovementStates.Moving, standingInfo.GetMovementSpeed());
                    }
                }
                else
                {
                    Vector3 fallbackTarget = blockStandingOn.transform.position + slopeForward + (Vector3.down * 0.5f);

                    if (standingInfo.blockElement == BlockElement.Ice)
                        lastIceGlideDirection = GetMovingDirection(slopeForward);

                    slopeAutoExitInProgress = true;
                    slopeAutoExitSourceBlock = blockStandingOn;
                    slopeAutoExitTargetPos = fallbackTarget;

                    slopeLandingIsFree = true;
                    pendingFreeLandingFromSlope = true;

                    if (pendingSlopeFallAfterUphillAttempt && !isPlayingSlopeFallAnimation)
                    {
                        StartCoroutine(StartSlopeFalling_Position(fallbackTarget, standingInfo.GetMovementSpeed()));
                    }
                    else if (!isPlayingSlopeFallAnimation)
                    {
                        PerformMovement(fallbackTarget);
                    }
                }
            }

            return;
        }

        if (PerformMovementRaycast(playerPos, dir, 1, out outObj1) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir, rayDir, 1, out outObj2) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj2, out BlockInfo targetInfoCube))
        {
            if (!HasStandingRoomAboveNormalTarget(outObj2))
            {
                ClearMoveTarget(moveOption);
                return;
            }

            if (targetInfoCube.blockElement == BlockElement.Water)
            {
                if (IsBlockedDeepWater(outObj2))
                    ClearMoveTarget(moveOption);
                else
                    SetNormalMoveTarget(moveOption, outObj2);
            }
            else if (IsBlockedPlayerMoveElement(targetInfoCube.blockElement))
            {
                ClearMoveTarget(moveOption);
            }
            else if (targetInfoCube.blockType == BlockType.Stair || targetInfoCube.blockType == BlockType.Slope)
            {
                if (transform.position.y > outObj2.transform.position.y + 0.5f &&
                    Vector3.Dot(outObj2.transform.forward, dir.normalized) > 0.5f &&
                    (targetInfoCube.blockType != BlockType.Slope || !IsSlopeExitBlocked(outObj2)))
                {
                    SetNormalMoveTarget(moveOption, outObj2);
                }
                else
                {
                    ClearMoveTarget(moveOption);
                }
            }
            else
            {
                SetNormalMoveTarget(moveOption, outObj2);
            }

            return;
        }

        if (outObj1 != null && TryGetBlockInfo(outObj1, out BlockInfo blockInfo1))
        {
            // A settled sand slab can cut across the normal horizontal ray.
            // Allow the step up from the level of its supporting block.
            if (!CeilingGrab.isCeilingGrabbing && blockInfo1.blockType == BlockType.Slab &&
                outObj1.TryGetComponent(out Block_SandFalling sandSlab) && sandSlab.LandedSlabSupport &&
                Mathf.Abs(sandSlab.LandedSlabSupport.transform.position.y - standingInfo.transform.position.y) <= 0.05f)
            {
                Vector3 clearanceOrigin = playerPos;
                clearanceOrigin.y = Mathf.Max(playerPos.y, outObj1.transform.position.y + heightOverBlock);
                if (PerformMovementRaycast(clearanceOrigin, dir, 1f, out _) == RaycastHitObjects.None)
                    EvaluateStandardMovementTarget(moveOption, outObj1, blockStandingOn);
                else
                    ClearMoveTarget(moveOption);

                return;
            }

            if (blockInfo1.blockType == BlockType.Stair || blockInfo1.blockType == BlockType.Slope)
            {
                Vector3 stairForward = outObj1.transform.forward;
                Vector3 toPlayer = (transform.position - outObj1.transform.position).normalized;
                float dot = Vector3.Dot(stairForward, toPlayer);

                if (dot > 0.5f)
                    SetNormalMoveTarget(moveOption, outObj1);
                else if (transform.position.y > outObj1.transform.position.y + 0.5f &&
                         Vector3.Dot(stairForward, dir.normalized) > 0.5f &&
                         (blockInfo1.blockType != BlockType.Slope || !IsSlopeExitBlocked(outObj1)))
                    SetNormalMoveTarget(moveOption, outObj1);
                else
                    ClearMoveTarget(moveOption);

                return;
            }

            if (CanStepUpFromSupportedSlab(standingInfo, blockInfo1, playerPos, dir))
            {
                EvaluateStandardMovementTarget(moveOption, outObj1, blockStandingOn);
                return;
            }

            if (PerformMovementRaycast(playerPos + dir, rayDir, 1, out outObj2) == RaycastHitObjects.BlockInfo &&
                TryGetBlockInfo(outObj2, out BlockInfo blockInfo2))
            {
                if (!HasStandingRoomAboveNormalTarget(outObj2))
                {
                    ClearMoveTarget(moveOption);
                    return;
                }

                if (blockInfo1.blockElement == BlockElement.Water && blockInfo2.blockElement == BlockElement.Water)
                {
                    if (IsBlockedDeepWater(outObj2))
                        ClearMoveTarget(moveOption);
                    else
                        SetNormalMoveTarget(moveOption, outObj2);
                }
                else
                {
                    ClearMoveTarget(moveOption);
                }

                return;
            }
        }

        ClearMoveTarget(moveOption);
    }

    private bool CanStepUpFromSupportedSlab(BlockInfo slab, BlockInfo target, Vector3 playerPos, Vector3 dir)
    {
        if (slab.blockType != BlockType.Slab || slab.movementState == MovementStates.Falling ||
            CeilingGrab.isCeilingGrabbing ||
            (target.blockType != BlockType.Cube && target.blockType != BlockType.Slab) ||
            !slab.TryGetComponent(out Collider slabCollider) ||
            !target.TryGetComponent(out Collider targetCollider))
            return false;

        Bounds slabBounds = slabCollider.bounds;
        float rise = targetCollider.bounds.max.y - slabBounds.max.y;
        // Raised slabs have a slightly higher surface than cubes on the same grid level.
        float tolerance = target.blockType == BlockType.Slab ? StandingBlockProbeOffset + 0.1f : StandingBlockProbeOffset;
        if (rise <= 0f || rise > slabBounds.size.y + tolerance)
            return false;

        // Probe just below the slab's bottom so a floating slab cannot serve as a step.
        if (!Physics.Raycast(slabBounds.center, Vector3.down, out RaycastHit supportHit,
                slabBounds.extents.y + StandingBlockProbeOffset, Map.player_LayerMask, QueryTriggerInteraction.Ignore) ||
            !supportHit.collider.TryGetComponent(out BlockInfo support) || support == slab)
            return false;

        Vector3 raisedPlayerPos = playerPos;
        raisedPlayerPos.y = GetMoveTargetPosForBlock(target.gameObject).y;
        return PerformMovementRaycast(playerPos, Vector3.up, Mathf.Max(0f, raisedPlayerPos.y - playerPos.y), out _) == RaycastHitObjects.None &&
               PerformMovementRaycast(raisedPlayerPos, dir, 1f, out _) == RaycastHitObjects.None;
    }

    private void EvaluateStandardMovementTarget(MoveOptions moveOption, GameObject target, GameObject currentStandingBlock)
    {
        if (target == null || !TryGetBlockInfo(target, out BlockInfo info))
        {
            ClearMoveTarget(moveOption);
            return;
        }

        if (!HasStandingRoomAboveNormalTarget(target))
        {
            ClearMoveTarget(moveOption);
            return;
        }

        if (info.blockElement == BlockElement.Water)
        {
            if (IsBlockedDeepWater(target))
                ClearMoveTarget(moveOption);
            else
                SetNormalMoveTarget(moveOption, target);
        }
        else if (IsBlockedPlayerMoveElement(info.blockElement))
        {
            ClearMoveTarget(moveOption);
        }
        else if (target != currentStandingBlock)
        {
            SetNormalMoveTarget(moveOption, target);
        }
        else
        {
            ClearMoveTarget(moveOption);
        }
    }

    void UpdateWaterBlocksForSwiftSwim()
    {
        // Do not set isSwiftSwim=false between water blocks while the same
        // held-button swim is continuing. External components may read this
        // public flag every frame to control an outline/hull shader. Even
        // without a Finished event, a one-frame false can toggle the shader.
        // It is cleared only when the continuous effect actually finishes.
        if (!swiftSwimEffectIsActive)
            isSwiftSwim = false;
    }

    private void StartSwiftSwimEffectIfNeeded()
    {
        if (swiftSwimEffectIsActive)
            return;

        swiftSwimEffectIsActive = true;
        Action_isSwiftSwim?.Invoke();
    }

    private void FinishSwiftSwimEffectIfNeeded()
    {
        // Keep public movement state and the effect event in sync: neither
        // may fall to false at intermediate water-block landings.
        isSwiftSwim = false;

        if (!swiftSwimEffectIsActive)
            return;

        swiftSwimEffectIsActive = false;
        Action_isSwiftSwim_Finished?.Invoke();
    }

    //private void ResetSwiftSwimMovementCost(GameObject obj)
    //{
    //    if (TryGetBlockInfo(obj, out BlockInfo info))
    //    {
    //        info.SetBaseMovementCost(0);
    //    }
    //}

    void UpdateSwiftSwimMovement(MoveOptions swiftSwimOption, Vector3 dir)
    {
        ClearSwiftSwimPreviewCost(swiftSwimOption);

        // SwiftSwim should not be available in CeilingGrab mode.
        // This prevents water blocks above/below the player from showing numbers
        // while ceiling grabbing, even if the player has OxygenTank.
        if (CeilingGrab.isCeilingGrabbing)
        {
            ClearMoveTarget(swiftSwimOption);
            return;
        }

        if (!StatsRoot.stats.abilitiesGot_Temporary.OxygenTank && !StatsRoot.stats.abilitiesGot_Permanent.OxygenTank)
        {
            ClearMoveTarget(swiftSwimOption);
            return;
        }

        if (blockStandingOn == null)
        {
            ClearMoveTarget(swiftSwimOption);
            return;
        }

        if (PerformMovementRaycast(blockStandingOn.transform.position, dir, 1, out GameObject outObj1) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj1, out BlockInfo hitBlock))
        {
            if (hitBlock.blockElement == BlockElement.Water)
            {
                if (dir == Vector3.up)
                {
                    // First: check if a slab is sharing/overlapping the landing water block's own space.
                    // Only count slabs in the same X/Z column as this exact water block.
                    Collider waterCollider = outObj1.GetComponent<Collider>();

                    if (waterCollider != null)
                    {
                        Bounds waterBounds = waterCollider.bounds;

                        Collider[] overlappingWaterSpaceHits = GetMovementOverlapHits(
                            waterBounds.center,
                            waterBounds.extents + new Vector3(0.02f, 0.02f, 0.02f),
                            out int waterSpaceHitCount
                        );

                        for (int i = 0; i < waterSpaceHitCount; i++)
                        {
                            Collider hitCollider = overlappingWaterSpaceHits[i];
                            if (hitCollider == null)
                                continue;

                            BlockInfo overlappingInfo = hitCollider.GetComponentInParent<BlockInfo>();

                            if (overlappingInfo == null)
                                continue;

                            GameObject overlappingBlock = overlappingInfo.gameObject;

                            if (overlappingBlock == outObj1)
                                continue;

                            // Important:
                            // Ignore slabs on adjacent water blocks.
                            // Only the slab in the same X/Z column as this water block should block SwiftSwim.
                            bool sameColumn =
                                Mathf.Abs(overlappingBlock.transform.position.x - outObj1.transform.position.x) < 0.1f &&
                                Mathf.Abs(overlappingBlock.transform.position.z - outObj1.transform.position.z) < 0.1f;

                            if (!sameColumn)
                                continue;

                            if (overlappingInfo.blockType == BlockType.Slab)
                            {
                                ClearMoveTarget(swiftSwimOption);
                                return;
                            }
                        }
                    }

                    bool hasBlockDirectlyAboveLanding = false;
                    bool blockDirectlyAboveLandingIsAllowed = false;

                    // Second: check only the space exactly 1 unit above the landing water block.
                    // Blocks higher than this should not affect SwiftSwim.
                    Vector3 checkCenter = outObj1.transform.position + Vector3.up;
                    Vector3 halfExtents = new Vector3(0.22f, 0.45f, 0.22f);

                    Collider[] hits = Physics.OverlapBox(
                        checkCenter,
                        halfExtents,
                        Quaternion.identity,
                        Map.player_LayerMask,
                        QueryTriggerInteraction.Ignore
                    );

                    foreach (Collider hitCollider in hits)
                    {
                        if (hitCollider == null)
                            continue;

                        BlockInfo blockAboveLandingInfo = hitCollider.GetComponentInParent<BlockInfo>();

                        if (blockAboveLandingInfo == null)
                            continue;

                        GameObject blockAboveLanding = blockAboveLandingInfo.gameObject;

                        if (blockAboveLanding == outObj1)
                            continue;

                        // Ignore blocks that are not in the same X/Z column.
                        bool sameColumn =
                            Mathf.Abs(blockAboveLanding.transform.position.x - outObj1.transform.position.x) < 0.1f &&
                            Mathf.Abs(blockAboveLanding.transform.position.z - outObj1.transform.position.z) < 0.1f;

                        if (!sameColumn)
                            continue;

                        // Only care about blocks whose object position is exactly 1 unit above the water block.
                        if (!Mathf.Approximately(blockAboveLanding.transform.position.y, outObj1.transform.position.y + 1f))
                            continue;

                        hasBlockDirectlyAboveLanding = true;

                        if (blockAboveLandingInfo.blockType == BlockType.Slab ||
                            blockAboveLandingInfo.blockElement == BlockElement.Water ||
                            blockAboveLandingInfo.blockElement == BlockElement.Quicksand ||
                            blockAboveLandingInfo.blockElement == BlockElement.Mud ||
                            blockAboveLandingInfo.blockElement == BlockElement.SwampWater)
                        {
                            blockDirectlyAboveLandingIsAllowed = true;
                        }

                        break;
                    }

                    // Only block SwiftSwim if there is actually a block directly above
                    // and that block is not one of the allowed types/elements.
                    if (hasBlockDirectlyAboveLanding && !blockDirectlyAboveLandingIsAllowed)
                    {
                        ClearMoveTarget(swiftSwimOption);
                        return;
                    }
                }

                if (dir == Vector3.down &&
                    TryGetStandingInfo(out BlockInfo standingInfo) &&
                    standingInfo.blockElement != BlockElement.Water)
                {
                    ClearMoveTarget(swiftSwimOption);
                }
                else
                {
                    SetMoveTarget(swiftSwimOption, outObj1);
                    ApplySwiftSwimPreviewCost(swiftSwimOption);
                }
            }
            else
            {
                ClearMoveTarget(swiftSwimOption);
            }
        }
        else
        {
            ClearMoveTarget(swiftSwimOption);
        }
    }

    void UpdateAscendMovement()
    {
        if (moveToBlock_SwiftSwimUp.canMoveTo)
        {
            ClearMoveTarget(moveToBlock_Ascend);
            return;
        }

        if (!PlayerHasAscendAbility())
        {
            ClearMoveTarget(moveToBlock_Ascend);
            return;
        }

        GameObject outObj1 = null;
        GameObject outObj2 = null;

        Vector3 playerPos = PM.player.transform.position;

        // When standing on a stair, start the ascend ray slightly higher.
        // This prevents the ray from hitting the stair the player is already standing on.
        // Do not do this for slopes.
        if (TryGetStandingInfo(out BlockInfo standingInfo) &&
            standingInfo.blockType == BlockType.Stair)
        {
            playerPos += Vector3.up * 0.5f;
        }

        if (PerformMovementRaycast(
                playerPos,
                Vector3.up,
                ascendDescend_Distance,
                out outObj1) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj1, out BlockInfo firstInfo))
        {
            // Allow Ascend onto stairs and slopes.
            if (firstInfo.blockType == BlockType.Stair ||
                firstInfo.blockType == BlockType.Slope)
            {
                EvaluateStandardMovementTarget(
                    moveToBlock_Ascend,
                    outObj1,
                    blockStandingOn);

                return;
            }

            // Start above a slab's own collider so the clearance check behaves
            // the same as it does for a normal block.
            Vector3 adjustments = firstInfo.blockType == BlockType.Slab
                ? Vector3.up * 0.25f
                : Vector3.zero;

            RaycastHitObjects secondHit = PerformMovementRaycast(
                outObj1.transform.position + adjustments,
                Vector3.up,
                1,
                out outObj2);

            if (secondHit == RaycastHitObjects.None)
            {
                EvaluateStandardMovementTarget(
                    moveToBlock_Ascend,
                    outObj1,
                    blockStandingOn);
            }
            else if (secondHit == RaycastHitObjects.BlockInfo &&
                     TryGetBlockInfo(outObj2, out BlockInfo secondInfo))
            {
                // A slab above another slab leaves enough room to ascend.
                if (firstInfo.blockType == BlockType.Slab &&
                    secondInfo.blockType == BlockType.Slab)
                {
                    SetMoveTarget(moveToBlock_Ascend, outObj1);
                }
                else if (secondInfo.blockElement == BlockElement.Water)
                {
                    if (IsBlockedDeepWater(outObj1))
                        ClearMoveTarget(moveToBlock_Ascend);
                    else
                        SetMoveTarget(moveToBlock_Ascend, outObj1);
                }
                else
                {
                    ClearMoveTarget(moveToBlock_Ascend);
                }
            }
            else
            {
                ClearMoveTarget(moveToBlock_Ascend);
            }
        }
        else
        {
            ClearMoveTarget(moveToBlock_Ascend);
        }
    }

    void UpdateDescendMovement()
    {
        if (moveToBlock_SwiftSwimDown.canMoveTo)
        {
            ClearMoveTarget(moveToBlock_Descend);
            return;
        }

        if (!PlayerHasDescendAbility())
        {
            ClearMoveTarget(moveToBlock_Descend);
            return;
        }

        GameObject outObj1 = null;
        GameObject outObj2 = null;
        Vector3 playerPos = PM.player.transform.position;

        RaycastHitObjects firstHit = PerformMovementRaycast(playerPos + Vector3.down, Vector3.down, ascendDescend_Distance + 0.5f, out outObj1);

        // Only if the normal descend check finds nothing,
        // do one extra 0.5f check for stairs/slopes.
        // This keeps cube descend range unchanged.
        if (firstHit == RaycastHitObjects.None)
        {
            GameObject stairSlopeObj;

            if (PerformMovementRaycast(playerPos + Vector3.down, Vector3.down, ascendDescend_Distance + 1f, out stairSlopeObj) == RaycastHitObjects.BlockInfo &&
                TryGetBlockInfo(stairSlopeObj, out BlockInfo stairSlopeInfo) &&
                (stairSlopeInfo.blockType == BlockType.Stair || stairSlopeInfo.blockType == BlockType.Slope))
            {
                outObj1 = stairSlopeObj;
                firstHit = RaycastHitObjects.BlockInfo;
            }
        }

        if (firstHit == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj1, out BlockInfo firstInfo))
        {
            // Allow Descend onto stairs and slopes.
            if (firstInfo.blockType == BlockType.Stair || firstInfo.blockType == BlockType.Slope)
            {
                EvaluateStandardMovementTarget(moveToBlock_Descend, outObj1, blockStandingOn);
                return;
            }

            if (firstInfo.blockType == BlockType.Slab)
            {
                RaycastHitObjects secondHit = PerformMovementRaycast(outObj1.transform.position + (Vector3.up * 0.25f), Vector3.up, 1, out outObj2);

                if (secondHit == RaycastHitObjects.None)
                {
                    EvaluateStandardMovementTarget(moveToBlock_Descend, outObj1, blockStandingOn);
                }
                else if (secondHit == RaycastHitObjects.BlockInfo && TryGetBlockInfo(outObj2, out BlockInfo secondInfo))
                {
                    if (secondInfo.blockType == BlockType.Slab)
                        SetMoveTarget(moveToBlock_Descend, outObj1);
                    else
                        ClearMoveTarget(moveToBlock_Descend);
                }
                else
                {
                    ClearMoveTarget(moveToBlock_Descend);
                }
            }
            else
            {
                if (PerformMovementRaycast(outObj1.transform.position, Vector3.up, 1, out outObj2) == RaycastHitObjects.None)
                {
                    EvaluateStandardMovementTarget(moveToBlock_Descend, outObj1, blockStandingOn);
                }
                else
                {
                    ClearMoveTarget(moveToBlock_Descend);
                }
            }
        }
        else
        {
            ClearMoveTarget(moveToBlock_Descend);
        }
    }

    void UpdateDashMovement()
    {
        UpdateDashMovements(moveToBlock_Dash_Forward, UpdatedDir(Vector3.forward));
        UpdateDashMovements(moveToBlock_Dash_Back, UpdatedDir(Vector3.back));
        UpdateDashMovements(moveToBlock_Dash_Left, UpdatedDir(Vector3.left));
        UpdateDashMovements(moveToBlock_Dash_Right, UpdatedDir(Vector3.right));
    }

    void UpdateDashMovements(MoveOptions moveOption, Vector3 dir)
    {
        // The player cannot start any movement while a crate is travelling.
        // Clear its cached dash previews too, so an old destination isn't shown.
        if (Block_Moveable.AnyBlockMoving ||
            !PlayerHasDashAbility() || !TryGetStandingInfo(out BlockInfo standingInfo))
        {
            ClearMoveTarget(moveOption);
            return;
        }

        Vector3 playerPos = PM.player.transform.position;
        Vector3 rayDir = GroundCheckDir();

        float correction = standingInfo.blockType == BlockType.Stair ? 0.25f : 0f;

        if (PerformMovementRaycast(playerPos + (Vector3.up * correction), dir, 1, out GameObject outObj1) == RaycastHitObjects.BlockInfo &&
            PerformMovementRaycast(playerPos + dir + (Vector3.up * correction), dir, 1, out GameObject outObj2) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir + dir + (Vector3.up * correction), rayDir, 1, out GameObject outObj3) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj3, out BlockInfo targetInfo))
        {
            if (targetInfo.blockElement == BlockElement.Water)
            {
                if (IsBlockedDeepWater(outObj3))
                    ClearMoveTarget(moveOption);
                else
                    SetMoveTarget(moveOption, outObj3);
            }
            else if (IsBlockedPlayerMoveElement(targetInfo.blockElement))
            {
                ClearMoveTarget(moveOption);
            }
            else if (!HasStandingRoomAboveNormalTarget(outObj3))
            {
                // A block sitting on the landing platform occupies the
                // player's destination even when the supporting tile is valid.
                ClearMoveTarget(moveOption);
            }
            else if (outObj3 != blockStandingOn)
            {
                SetMoveTarget(moveOption, outObj3);
            }
            else
            {
                ClearMoveTarget(moveOption);
            }
        }
        else
        {
            ClearMoveTarget(moveOption);
        }
    }

    void UpdateJumpMovement()
    {
        UpdateJumpMovements(moveToBlock_Jump_Forward, UpdatedDir(Vector3.forward));
        UpdateJumpMovements(moveToBlock_Jump_Back, UpdatedDir(Vector3.back));
        UpdateJumpMovements(moveToBlock_Jump_Left, UpdatedDir(Vector3.left));
        UpdateJumpMovements(moveToBlock_Jump_Right, UpdatedDir(Vector3.right));

        DisableJumpIfWalkIsPossible(moveToBlock_Forward, moveToBlock_Jump_Forward);
        DisableJumpIfWalkIsPossible(moveToBlock_Back, moveToBlock_Jump_Back);
        DisableJumpIfWalkIsPossible(moveToBlock_Left, moveToBlock_Jump_Left);
        DisableJumpIfWalkIsPossible(moveToBlock_Right, moveToBlock_Jump_Right);
    }
    private void DisableJumpIfWalkIsPossible(MoveOptions walkOption, MoveOptions jumpOption)
    {
        if (HasValidTarget(walkOption))
        {
            ClearMoveTarget(jumpOption);
        }
    }

    void UpdateJumpMovements(MoveOptions moveOption, Vector3 dir)
    {
        if (!PlayerHasJumpAbility())
        {
            ClearMoveTarget(moveOption);
            return;
        }

        // A crate at either end of a slope disables walking, not Jump.
        // Keep this exception player-only; movable blocks cannot jump.
        if (TrySetBlockedSlopeJump(moveOption, dir))
            return;

        GameObject finalTarget = null;
        Vector3 playerPos = PM.player.transform.position;
        Vector3 rayDir = GroundCheckDir();

        bool success =
            TryPerformJumpWithCorrection(playerPos, dir, -0.25f, out finalTarget) ||
            TryPerformJumpWithCorrection(playerPos, dir, 0.25f, out finalTarget);

        if (success && TryGetBlockInfo(finalTarget, out BlockInfo info))
        {
            if (info.blockElement == BlockElement.Water)
            {
                bool targetHasWaterAbove =
                    PerformMovementRaycast(finalTarget.transform.position, Vector3.up, 1f, out GameObject aboveWaterObj) == RaycastHitObjects.BlockInfo &&
                    TryGetBlockInfo(aboveWaterObj, out BlockInfo aboveWaterInfo) &&
                    aboveWaterInfo.blockElement == BlockElement.Water;

                if (PlayerCanEnterDeepWater())
                {
                    if (targetHasWaterAbove)
                        SetMoveTarget(moveOption, finalTarget);
                    else
                        ClearMoveTarget(moveOption);
                }
                else if (IsBlockedDeepWater(finalTarget))
                {
                    ClearMoveTarget(moveOption);
                }
                else
                {
                    SetMoveTarget(moveOption, finalTarget);
                }
            }
            else if (IsBlockedPlayerMoveElement(info.blockElement))
            {
                ClearMoveTarget(moveOption);
            }
            else if (info.blockType == BlockType.Stair || info.blockType == BlockType.Slope)
            {
                Vector3 toPlayerFlat = -dir.normalized;
                Vector3 blockForwardFlat = finalTarget.transform.forward;
                blockForwardFlat.y = 0;
                blockForwardFlat.Normalize();

                float dot = Vector3.Dot(blockForwardFlat, toPlayerFlat);

                if (dot < -0.9f)
                    SetMoveTarget(moveOption, finalTarget);
                else
                    ClearMoveTarget(moveOption);
            }
            else if (finalTarget != blockStandingOn)
            {
                SetMoveTarget(moveOption, finalTarget);
            }
            else
            {
                ClearMoveTarget(moveOption);
            }

            return;
        }

        if (PerformMovementRaycast(playerPos, dir, 1, out GameObject outObj_1) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir, rayDir, 1, out GameObject outObj_2) == RaycastHitObjects.BlockInfo &&
            PerformMovementRaycast(playerPos + dir, dir, 1, out GameObject outObj_3) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir + dir, rayDir, 1, out GameObject outObj_4) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj_2, out BlockInfo middleInfo) &&
            (middleInfo.blockType == BlockType.Stair || middleInfo.blockType == BlockType.Slope))
        {
            Vector3 stairForwardFlat = outObj_2.transform.forward;
            stairForwardFlat.y = 0;
            stairForwardFlat.Normalize();

            Vector3 dirFlat = dir;
            dirFlat.y = 0;
            dirFlat.Normalize();

            float dot = Vector3.Dot(stairForwardFlat, dirFlat);

            if (dot > 0.9f)
                ClearMoveTarget(moveOption);
            else
                SetMoveTarget(moveOption, outObj_4);

            return;
        }

        if (PerformMovementRaycast(playerPos, dir, 1, out GameObject outObj_5) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir, rayDir, 1, out GameObject outObj_6) == RaycastHitObjects.BlockInfo &&
            PerformMovementRaycast(playerPos + dir, dir, 1, out GameObject outObj_7) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir + dir, rayDir, 1, out GameObject outObj_8) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj_6, out BlockInfo jumpMiddleInfo))
        {
            if (jumpMiddleInfo.blockElement == BlockElement.Water)
            {
                if (PlayerHasSwimAbility())
                    ClearMoveTarget(moveOption);
                else
                    SetMoveTarget(moveOption, outObj_8);
            }
            else if (jumpMiddleInfo.blockElement == BlockElement.Lava)
            {
                ClearMoveTarget(moveOption);
            }
            else
            {
                ClearMoveTarget(moveOption);
            }

            return;
        }

        if (PerformMovementRaycast(playerPos, dir, 1, out GameObject outObj1) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir, rayDir, 1, out GameObject outObj2) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir, dir, 1, out GameObject outObj3) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj3, out BlockInfo stairInfo))
        {
            if (stairInfo.blockType == BlockType.Stair || stairInfo.blockType == BlockType.Slope)
            {
                Vector3 toPlayerFlat = -dir.normalized;
                Vector3 stairForwardFlat = outObj3.transform.forward;
                stairForwardFlat.y = 0;
                stairForwardFlat.Normalize();

                float dot = Vector3.Dot(stairForwardFlat, toPlayerFlat);

                if (dot > 0.9f)
                    SetMoveTarget(moveOption, outObj3);
                else
                    ClearMoveTarget(moveOption);
            }
            else
            {
                ClearMoveTarget(moveOption);
            }

            return;
        }

        if (PerformMovementRaycast(playerPos, dir, 1, out GameObject outObj4) == RaycastHitObjects.None &&
            PerformMovementRaycast(playerPos + dir, rayDir, 1, out GameObject outObj5) == RaycastHitObjects.BlockInfo &&
            PerformMovementRaycast(playerPos + dir, dir, 1, out GameObject outObj6) == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(outObj6, out BlockInfo stairWaterInfo) &&
            TryGetBlockInfo(outObj5, out BlockInfo betweenInfo))
        {
            if (stairWaterInfo.blockType == BlockType.Stair || stairWaterInfo.blockType == BlockType.Slope)
            {
                if (betweenInfo.blockElement == BlockElement.Water)
                {
                    if (PlayerHasSwimAbility())
                    {
                        ClearMoveTarget(moveOption);
                    }
                    else
                    {
                        Vector3 toPlayerFlat = -dir.normalized;
                        Vector3 stairForwardFlat = outObj6.transform.forward;
                        stairForwardFlat.y = 0;
                        stairForwardFlat.Normalize();

                        float dot = Vector3.Dot(stairForwardFlat, toPlayerFlat);

                        if (dot > 0.9f)
                            SetMoveTarget(moveOption, outObj6);
                        else
                            ClearMoveTarget(moveOption);
                    }
                }
                else if (betweenInfo.blockElement == BlockElement.Lava)
                {
                    ClearMoveTarget(moveOption);
                }
            }
            else
            {
                ClearMoveTarget(moveOption);
            }

            return;
        }

        ClearMoveTarget(moveOption);
    }

    bool TryPerformJumpWithCorrection(Vector3 playerPos, Vector3 dir, float correction, out GameObject targetBlock)
    {
        GameObject o1, o2, o3, o4;
        Vector3 rayDir = GroundCheckDir();

        targetBlock = null;

        RaycastHitObjects hit1 = PerformMovementRaycast(playerPos + (-rayDir * correction), dir, 1, out o1);
        RaycastHitObjects hit2 = PerformMovementRaycast(playerPos + dir + (-rayDir * correction), rayDir, 1, out o2);
        RaycastHitObjects hit3 = PerformMovementRaycast(playerPos + dir + (-rayDir * correction), dir, 1, out o3);
        RaycastHitObjects hit4 = PerformMovementRaycast(playerPos + dir + dir + (-rayDir * correction), rayDir, 1, out o4);

        bool targetIsWater =
            hit4 == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(o4, out BlockInfo targetInfo) &&
            targetInfo.blockElement == BlockElement.Water;

        bool waterAboveTarget =
            hit3 == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(o3, out BlockInfo aboveTargetInfo) &&
            aboveTargetInfo.blockElement == BlockElement.Water;

        bool canJumpIntoWaterfall =
            PlayerCanEnterDeepWater() &&
            targetIsWater &&
            waterAboveTarget;

        if (hit1 == RaycastHitObjects.None &&
            hit2 == RaycastHitObjects.None &&
            (hit3 == RaycastHitObjects.None || canJumpIntoWaterfall) &&
            hit4 == RaycastHitObjects.BlockInfo)
        {
            targetBlock = o4;
            return true;
        }

        if (hit1 == RaycastHitObjects.None &&
            hit2 == RaycastHitObjects.BlockInfo &&
            hit3 == RaycastHitObjects.None &&
            hit4 == RaycastHitObjects.BlockInfo &&
            TryGetBlockInfo(o2, out BlockInfo middleInfo))
        {
            if (middleInfo.blockElement == BlockElement.Water
                || middleInfo.blockElement == BlockElement.Lava)
            {
                targetBlock = o4;
                return true;
            }
        }

        return false;
    }


    void StartGrapplingCharge()
    {
        if (!CanResolveGrapplingCharge())
        {
            CancelGrapplingCharge();
            return;
        }

        grapplingTargetHasBeenSet = true;
        grapplingChargeRoutine = StartCoroutine(ResolveGrapplingCharge());
    }

    bool CanResolveGrapplingCharge()
    {
        return !Map.GameplayInputLocked && !PM.pauseGame && !PM.pauseMovement && !PM.npcInteraction &&
               !Cam.isRotating && !isMoving && !isRespawning && !isDrowning && !zeroStepRespawnStarted &&
               !isMovingOnLadder_Up && !isMovingOnLadder_Down && !CeilingGrab.isCeilingGrabbing &&
               !Anims.IsPickupAnimationPending && PlayerHasGrapplingHookAbility();
    }

    IEnumerator ResolveGrapplingCharge()
    {
        yield return new WaitForSeconds(Anims.abilityChargeTime_GrapplingHook);
        grapplingChargeRoutine = null;

        if (!Inputs.grapplingHook_isPressed || !CanResolveGrapplingCharge())
        {
            CancelGrapplingCharge();
            yield break;
        }

        // Use the current facing when the charge resolves, then keep it for this shot.
        grapplingAimDirection = lookDir.normalized;
        MoveOptions moveOption = moveToBlock_GrapplingHook;
        if (moveOption == null || !TryFindGrapplingTarget(grapplingAimDirection, out BlockInfo target, out Vector3 contactPoint))
            yield break;

        Player_GraplingHook hook = Player_GraplingHook.Instance;
        hook.isGrapplingHooking = true;
        hook.endPoint = contactPoint - grapplingAimDirection * 0.05f;
        SetMoveTarget(moveOption, target.gameObject);
        grapplingTowardsStair = target.blockType == BlockType.Stair || target.blockType == BlockType.Slope;

        hook.redDotSceneObject.transform.SetPositionAndRotation(hook.endPoint, Quaternion.LookRotation(grapplingAimDirection));
        hook.hitEffect.transform.SetPositionAndRotation(hook.endPoint, Quaternion.Euler(-90, 0, 0));
        hook.hitEffect.GetComponentInChildren<HitParticleScript>().particle.Play();
        hook.redDotSceneObject.SetActive(true);
        hook.RunLineReader();

        Action_isGrapplingHooking_RollBack?.Invoke();
        UpdateBlocksOnTheGrapplingWay(moveOption);
    }

    bool TryFindGrapplingTarget(Vector3 direction, out BlockInfo target, out Vector3 contactPoint)
    {
        RaycastHit[] hits = Physics.RaycastAll(transform.position, direction, grapplingLength,
            Map.player_LayerMask, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (!hit.collider)
                continue;

            BlockInfo block = hit.collider.GetComponentInParent<BlockInfo>();
            if (!block || IsLiquidGrapplingBlock(block))
                continue;

            target = block;
            contactPoint = hit.point;
            return Vector3.Distance(transform.position, block.transform.position) > 1.1f;
        }

        target = null;
        contactPoint = Vector3.zero;
        return false;
    }

    public void UpdateGrapplingHookMovement_Release()
    {
        MoveOptions aim = moveToBlock_GrapplingHook;
        if (!Inputs.grapplingHook_isPressed)
            return;

        // Release may launch only the target already shown to the player.
        if (!CanResolveGrapplingCharge() || aim == null || !aim.canMoveTo || !aim.targetBlock ||
            !TryFindGrapplingTarget(grapplingAimDirection, out BlockInfo currentTarget, out _) ||
            currentTarget.gameObject != aim.targetBlock)
        {
            CancelGrapplingCharge();
            return;
        }

        Inputs.grapplingHook_isPressed = false;
        grappleTraversedBlocks.Clear();
        if (blockStandingOn)
            grappleTraversedBlocks.Add(blockStandingOn);

        performGrapplingHooking = true;
        Action_isGrapplingHooking_SendPlayer?.Invoke();
        RunGrapplingHook(grapplingAimDirection);
        ClearGrapplingAim();
        Action_isGrapplingHooking_Finished?.Invoke();
    }

    void UpdateBlocksOnTheGrapplingWay(MoveOptions moveOption)
    {
        if (moveOption == null || moveOption.targetBlock == null)
            return;

        Vector3 playerPos = transform.position;
        Vector3 dir = (moveOption.targetBlock.transform.position - playerPos).normalized;
        float totalDistance = Vector3.Distance(playerPos, moveOption.targetBlock.transform.position);
        int steps = Mathf.FloorToInt(totalDistance);

        for (int i = 1; i <= steps - 1; i++)
        {
            Vector3 samplePos = playerPos + dir * i;

            if (PerformMovementRaycast(samplePos, Vector3.down, 1, out GameObject outObj1) == RaycastHitObjects.BlockInfo)
            {
                grapplingObjects.Add(outObj1);

                if (TryGetBlockInfo(outObj1, out BlockInfo info))
                    info.SetDarkenColors();
            }
        }

        if (grapplingTowardsStair)
        {
            if (PerformMovementRaycast(playerPos + dir * (steps - 1), dir, 1, out GameObject outObj1) == RaycastHitObjects.BlockInfo)
            {
                grapplingObjects.Add(outObj1);

                if (TryGetBlockInfo(outObj1, out BlockInfo info))
                    info.SetDarkenColors();
            }
        }
    }

    void ResetBlocksOnTheGrapplingWay()
    {
        for (int i = grapplingObjects.Count - 1; i >= 0; i--)
        {
            if (TryGetBlockInfo(grapplingObjects[i], out BlockInfo info))
                info.ResetDarkenColor();

            grapplingObjects.RemoveAt(i);
        }
    }


    public void CancelCutsceneGrapplingTarget()
    {
        CancelGrapplingCharge();
        walkAnimationCheck = false;
    }

    internal void CancelGrapplingCharge()
    {
        // Competing input can clear the aim, but cannot interrupt travel.
        if (performGrapplingHooking || isGrapplingHooking ||
            (!Inputs.grapplingHook_isPressed && !grapplingTargetHasBeenSet))
            return;

        ResetGrapplingHookMovementState();
    }

    private void ClearGrapplingAim()
    {
        if (grapplingChargeRoutine != null)
        {
            StopCoroutine(grapplingChargeRoutine);
            grapplingChargeRoutine = null;
        }

        ResetBlocksOnTheGrapplingWay();
        ResetMoveVisual(moveToBlock_GrapplingHook);
        ClearMoveTarget(moveToBlock_GrapplingHook);

        grapplingTargetHasBeenSet = false;
        grapplingAimDirection = Vector3.zero;

        Player_GraplingHook hook = Player_GraplingHook.Instance;
        if (hook)
        {
            hook.isGrapplingHooking = false;
            hook.endPoint = Vector3.zero;
            hook.EndLineRenderer();
        }
    }

    private void ResetGrapplingHookMovementState()
    {
        bool wasCharging = Inputs.grapplingHook_isPressed || grapplingTargetHasBeenSet;
        Inputs.grapplingHook_isPressed = false;
        grapplingTowardsStair = false;
        grappleLandingBlock = null;
        grappleHeightOffsetLandingBlock = null;
        prepaidGrappleLandingBlock = null;
        grappleTraversedBlocks.Clear();
        performGrapplingHooking = false;
        isGrapplingHooking = false;
        ClearGrapplingAim();

        if (wasCharging)
            Action_isGrapplingHooking_Finished?.Invoke();
    }

    private bool TrySpendGrappleTravelSteps()
    {
        // The destination still uses the regular landing sequence.
        if (!TryGetStandingInfo(out BlockInfo standingInfo) || blockStandingOn == grappleLandingBlock ||
            !grappleTraversedBlocks.Add(blockStandingOn))
            return true;

        var stats = StatsRoot.stats;
        bool unlimitedSteps = DataManager.Instance.skinsInfo_Store.activeSkinType == SkinType.SourceBlock;
        int cost = unlimitedSteps ? 0 : standingInfo.GetMovementCost_ForPlayerMove();
        stats.steps_Current = Mathf.Max(0, stats.steps_Current - cost);

        if (standingInfo.TryGetComponent(out Block_Checkpoint checkpoint) && checkpoint.isActiveAndEnabled)
        {
            checkpoint.ActivateDuringGrapple();
            return true;
        }

        StepsHUD.Instance.UpdateStepsDisplay_Walking();
        if (stats.steps_Current > 0 || unlimitedSteps)
            return true;

        transform.position = GetMoveTargetPosForBlock(blockStandingOn);
        RespawnPlayer(stepsExhausted: true);
        return false;
    }

    #endregion

    #region PlayerHasAbility

    public bool PlayerHasSwimAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.Snorkel ||
               stats.abilitiesGot_Permanent.OxygenTank ||
               stats.abilitiesGot_Permanent.Flippers ||
               stats.abilitiesGot_Temporary.Snorkel ||
               stats.abilitiesGot_Temporary.OxygenTank ||
               stats.abilitiesGot_Temporary.Flippers;
    }

    public bool PlayerHasSwiftSwimAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.OxygenTank ||
               stats.abilitiesGot_Temporary.OxygenTank;
    }

    bool PlayerHasDashAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.HandDrill ||
               stats.abilitiesGot_Temporary.HandDrill;
    }

    bool PlayerHasJumpAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.SpringShoes ||
               stats.abilitiesGot_Temporary.SpringShoes;
    }

    bool PlayerHasAscendAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.DrillHelmet ||
               stats.abilitiesGot_Temporary.DrillHelmet;
    }

    bool PlayerHasDescendAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.DrillBoots ||
               stats.abilitiesGot_Temporary.DrillBoots;
    }

    bool PlayerHasGrapplingHookAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.GrapplingHook ||
               stats.abilitiesGot_Temporary.GrapplingHook;
    }

    bool PlayerHasCeilingGrabAbility()
    {
        var stats = StatsRoot.stats;
        return stats.abilitiesGot_Permanent.ClimingGloves ||
               stats.abilitiesGot_Temporary.ClimingGloves;
    }

    bool ShouldDelayAbilityMove(Vector3 desiredDir)
    {
        if (desiredDir != lastTurnedToDir)
            return false;

        return Time.time - lastTurnTime < turnBeforeMoveDelay;
    }

    private bool ShouldDelayDashThroughMoveable(Vector3 desiredDir)
    {
        return desiredDir == lastTurnedToDir &&
               Time.time - lastTurnTime < dashThroughMoveableTurnDelay;
    }

    private bool DashPassesThroughMoveableBlock(Vector3 dir)
    {
        if (!TryGetStandingInfo(out BlockInfo standingInfo))
            return false;

        float correction = standingInfo.blockType == BlockType.Stair ? 0.25f : 0f;
        Vector3 rayStart = PM.player.transform.position + (Vector3.up * correction);

        return PerformMovementRaycast(rayStart, dir, 1, out GameObject passedBlock) == RaycastHitObjects.BlockInfo &&
               passedBlock.GetComponent<Block_Moveable>() != null;
    }

    #endregion

    #region SetBlocks

    internal void SetDialoguePreviewsHidden(MonoBehaviour owner, bool hidden)
    {
        if (hidden)
            dialoguePreviewOwners.Add(owner);
        else
            dialoguePreviewOwners.Remove(owner);
    }

    internal float RegisterBlockPreview(BlockInfo block)
    {
        visibleBlockPreviews.Add(block);
        return dialoguePreviewOpacity;
    }

    internal void UnregisterBlockPreview(BlockInfo block) => visibleBlockPreviews.Remove(block);

    internal void RefreshVisibleBlockCosts()
    {
        foreach (BlockInfo block in visibleBlockPreviews)
        {
            if (block && block.isActiveAndEnabled)
                block.RefreshStepCostDisplay();
        }
    }

    private void UpdateDialoguePreviewFade()
    {
        float target = dialoguePreviewOwners.Count == 0 ? 1f : 0f;
        if (dialoguePreviewOpacity == target)
            return;

        dialoguePreviewOpacity = Mathf.MoveTowards(dialoguePreviewOpacity, target,
            Time.unscaledDeltaTime / DialoguePreviewFadeDuration);
        visibleBlockPreviews.RemoveWhere(block => !block);
        foreach (BlockInfo block in visibleBlockPreviews)
            block.SetPreviewOpacity(dialoguePreviewOpacity);
    }

    // During the very first spawn, movement targets may already be calculated,
    // but their number previews should remain hidden until the spawn has finished.
    private bool HideNumbersForInitialSpawn()
    {
        return Map.levelName == LevelNames.HUB && DataManager.Instance != null &&
               DataManager.Instance.oneTimeRunData_Store != null &&
               !DataManager.Instance.oneTimeRunData_Store.tutorial_PlayerSpawned;
    }

    public void SetDarkenBlocks()
    {
        if (HideNumbersForInitialSpawn() || PlayerSpawnScript.Instance.playerIsSpawning || LoadingIcon.Instance.blackscreenIsFading) return;

        if (isMoving || movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return;

        if (suppressDarkeningWhileChaining)
            return;

        ForEachDarkenMoveOptions(setMoveVisual ??= SetMoveVisual);
    }

    void ResetDarkenBlocks()
    {
        ForEachAllMoveOptions(resetMoveVisual ??= ResetMoveVisual);
    }
    public void ResetDarkenBlocks_External()
    {
        ResetDarkenBlocks();
    }

    public void SetAvailableBlock(GameObject obj)
    {
        if (TryGetBlockInfo(obj, out BlockInfo info))
        {
            if (!info.blockIsDark)
            {
                info.SetDarkenColors();
            }
        }
    }

    public void ResetAvailableBlock(GameObject obj)
    {
        if (TryGetBlockInfo(obj, out BlockInfo info))
            info.ResetDarkenColor();
    }

    // Called when a movable block begins or finishes moving.
    // Unlike player step chaining, an external block relocation must update
    // both cached movement options AND their displayed highlights immediately.
    public void RefreshAfterMoveableBlockChange()
    {
        Physics.SyncTransforms();

        if (isRespawning || isMoving ||
            movementStates == MovementStates.Moving ||
            movementStates == MovementStates.Falling)
        {
            UpdateAvailableMovementBlocks();
            return;
        }

        RestoreAllSlopeDisplayOverrides();
        UpdateBlocks();
        ApplySlopeDisplayOverridesToCurrentTargets();

        suppressDarkeningWhileChaining = false;
        pendingDarkeningRefreshAfterChain = false;
        lastMovementVisualActivityTime = Time.unscaledTime;

        SyncDarkenedBlocksToCurrentTargets();
        EnsureCurrentTargetNumbersVisible();
        Action_UpdatedBlocks?.Invoke();
    }

    public void RefreshAvailableMovementBlocksSmooth()
    {
        if (isRespawning || isMoving ||
            movementStates == MovementStates.Moving || movementStates == MovementStates.Falling)
            return;

        RestoreAllSlopeDisplayOverrides();
        UpdateBlocks();
        ApplySlopeDisplayOverridesToCurrentTargets();

        if (ShouldChainImmediatelyAfterStep())
        {
            suppressDarkeningWhileChaining = true;
            pendingDarkeningRefreshAfterChain = true;
        }
        else
        {
            suppressDarkeningWhileChaining = false;
            pendingDarkeningRefreshAfterChain = false;
            SyncDarkenedBlocksToCurrentTargets();
        }

        Action_UpdatedBlocks?.Invoke();
    }

    void SyncDarkenedBlocksToCurrentTargets()
    {
        if (HideNumbersForInitialSpawn())
        {
            ResetDarkenBlocks();
            foreach (GameObject block in currentlyDarkenedBlocks)
                if (block != null) ResetAvailableBlock(block);
            currentlyDarkenedBlocks.Clear();
            return;
        }

        HashSet<GameObject> newTargets = BuildCurrentTargetSet();

        foreach (var oldBlock in currentlyDarkenedBlocks)
        {
            if (oldBlock != null && !newTargets.Contains(oldBlock))
                ResetAvailableBlock(oldBlock);
        }

        foreach (var newBlock in newTargets)
        {
            if (newBlock == null)
                continue;

            // A movement coroutine can hide a block without clearing it
            // from currentlyDarkenedBlocks. Check its REAL visual state,
            // rather than assuming the cached target list means it is shown.
            if (TryGetBlockInfo(newBlock, out BlockInfo visibleInfo))
            {
                if (!visibleInfo.blockIsDark)
                    visibleInfo.SetDarkenColors();
                else
                    visibleInfo.EnsureVisibleStepCostDisplay();
            }
        }

        currentlyDarkenedBlocks.Clear();
        foreach (var block in newTargets)
        {
            if (block != null)
                currentlyDarkenedBlocks.Add(block);
        }
    }

    HashSet<GameObject> BuildCurrentTargetSet()
    {
        HashSet<GameObject> set = currentPreviewTargets;
        set.Clear();

        AddMoveOptionTarget(set, moveToBlock_Forward);
        AddMoveOptionTarget(set, moveToBlock_Back);
        AddMoveOptionTarget(set, moveToBlock_Left);
        AddMoveOptionTarget(set, moveToBlock_Right);

        AddMoveOptionTarget(set, moveToBlock_Ascend);
        AddMoveOptionTarget(set, moveToBlock_Descend);

        AddMoveOptionTarget(set, moveToBlock_SwiftSwimUp);
        AddMoveOptionTarget(set, moveToBlock_SwiftSwimDown);

        AddMoveOptionTarget(set, moveToBlock_Dash_Forward);
        AddMoveOptionTarget(set, moveToBlock_Dash_Back);
        AddMoveOptionTarget(set, moveToBlock_Dash_Left);
        AddMoveOptionTarget(set, moveToBlock_Dash_Right);

        AddMoveOptionTarget(set, moveToBlock_Jump_Forward);
        AddMoveOptionTarget(set, moveToBlock_Jump_Back);
        AddMoveOptionTarget(set, moveToBlock_Jump_Left);
        AddMoveOptionTarget(set, moveToBlock_Jump_Right);

        AddMoveOptionTarget(set, moveToBlock_GrapplingHook);
        AddMoveOptionTarget(set, moveToCeilingGrabbing);

        AddMoveOptionTarget(set, moveToLadder_Forward);
        AddMoveOptionTarget(set, moveToLadder_Back);
        AddMoveOptionTarget(set, moveToLadder_Left);
        AddMoveOptionTarget(set, moveToLadder_Right);

        return set;
    }

    void AddMoveOptionTarget(HashSet<GameObject> set, MoveOptions moveOption)
    {
        if (moveOption != null && moveOption.canMoveTo && moveOption.targetBlock != null)
            set.Add(moveOption.targetBlock);
    }

    #endregion

    #region Run Abilities

    bool RunSwiftSwimUp()
    {
        if (moveToBlock_SwiftSwimUp.canMoveTo)
        {
            isSwiftSwim = true;

            CacheStepCostForSwiftSwim(moveToBlock_SwiftSwimUp.targetBlock);

            PerformMovement(moveToBlock_SwiftSwimUp, MovementStates.Moving, GetSwiftSwimMovementSpeed());
            StartSwiftSwimEffectIfNeeded();
            return true;
        }

        return false;
    }

    bool RunSwiftSwimDown()
    {
        if (moveToBlock_SwiftSwimDown.canMoveTo)
        {
            isSwiftSwim = true;

            CacheStepCostForSwiftSwim(moveToBlock_SwiftSwimDown.targetBlock);

            PerformMovement(moveToBlock_SwiftSwimDown, MovementStates.Moving, GetSwiftSwimMovementSpeed());
            StartSwiftSwimEffectIfNeeded();
            return true;
        }

        return false;
    }

    private GameObject grappleHeightOffsetLandingBlock;
    private GameObject grappleLandingBlock;
    private GameObject prepaidGrappleLandingBlock;
    private readonly HashSet<GameObject> grappleTraversedBlocks = new();

    private Vector3 CorrectGrappleTargetForHeightOffset(Vector3 originalTarget)
    {
        grappleHeightOffsetLandingBlock = null;

        /*
         * Grappling normally calculates its landing height from the hooked
         * block and assumes that the landing block is exactly one grid unit
         * below it.
         *
         * That assumption is wrong in the parts of the map that use
         * Block_HeightOffset. Normal walking, jumping and dashing use the
         * actual destination block's transform Y, but grappling does not.
         *
         * Find the real uppermost BlockInfo directly below the grapple
         * destination. Only change the grapple Y when that landing block
         * explicitly has Block_HeightOffset, so all existing normal grapple
         * behaviour remains untouched everywhere else.
         */
        float rayStartY = Mathf.Max(
            transform.position.y,
            moveToBlock_GrapplingHook.targetBlock.transform.position.y) + 2f;

        Vector3 rayOrigin = new Vector3(
            originalTarget.x,
            rayStartY,
            originalTarget.z);

        RaycastHit[] landingHits = Physics.RaycastAll(
            rayOrigin,
            Vector3.down,
            8f,
            Map.player_LayerMask,
            QueryTriggerInteraction.Ignore);

        GameObject landingBlock = null;
        float nearestDistance = float.MaxValue;

        foreach (RaycastHit landingHit in landingHits)
        {
            if (landingHit.collider == null)
                continue;

            BlockInfo landingInfo =
                landingHit.collider.GetComponentInParent<BlockInfo>();

            if (landingInfo == null)
                continue;

            if (landingHit.distance >= nearestDistance)
                continue;

            nearestDistance = landingHit.distance;
            landingBlock = landingInfo.gameObject;
        }

        if (landingBlock == null)
            return originalTarget;

        if (!landingBlock.TryGetComponent(
                out Block_HeightOffset _))
        {
            return originalTarget;
        }

        /*
         * NormalMovement adds heightOverBlock after receiving this target.
         * Supplying the actual landing block's transform Y therefore makes
         * grappling finish at exactly the same root height as normal movement.
         *
         * Player_BodyHeight then applies height_Offset to the visual body,
         * exactly as it does for walking, jumping and dashing.
         */
        grappleHeightOffsetLandingBlock = landingBlock;
        originalTarget.y = landingBlock.transform.position.y;

        return originalTarget;
    }

    void RunGrapplingHook(Vector3 direction)
    {
        isGrapplingHooking = true;

        Anims.Trigger_GrapplingHookDraggingAnimation();

        Vector3 grappleMovementTarget;

        if (TryGetBlockInfo(
                moveToBlock_GrapplingHook.targetBlock,
                out BlockInfo info) &&
            (info.blockType == BlockType.Stair ||
             info.blockType == BlockType.Slope))
        {
            Vector3 toPlayer =
                (transform.position -
                 moveToBlock_GrapplingHook.targetBlock.transform.position)
                .normalized;

            bool isFacingPlayer =
                Vector3.Dot(
                    moveToBlock_GrapplingHook.targetBlock.transform.forward,
                    toPlayer) > 0.5f;

            if (isFacingPlayer)
            {
                grappleMovementTarget =
                    moveToBlock_GrapplingHook.targetBlock.transform.position -
                    direction.normalized +
                    Vector3.down +
                    (Vector3.up * 0.95f) +
                    direction;
            }
            else
            {
                grappleMovementTarget =
                    moveToBlock_GrapplingHook.targetBlock.transform.position -
                    direction.normalized +
                    Vector3.down +
                    (Vector3.up * 0.5f);
            }
        }
        else
        {
            grappleMovementTarget =
                moveToBlock_GrapplingHook.targetBlock.transform.position -
                direction.normalized +
                Vector3.down;
        }

        grappleMovementTarget =
            CorrectGrappleTargetForHeightOffset(
                grappleMovementTarget);

        PerformMovement(
            grappleMovementTarget,
            abilitySpeed + grapplingLength);

        MapStatsGathered.ExistingInstance?.RecordGrapplingHook();
        Player_Statistics_Manager.Active?.RecordGrapplingHook();
    }

    void CheckAscend()
    {
        if (!CeilingGrab.isCeilingGrabbing && RunSwiftSwimUp())
            return;

        RunAscend();
    }

    void CheckDescend()
    {
        if (!CeilingGrab.isCeilingGrabbing && RunSwiftSwimDown())
            return;

        RunDescend();
    }

    bool RunAscend()
    {
        if (!HasValidTarget(moveToBlock_Ascend))
            return false;

        if (!CanAfford(moveToBlock_Ascend.targetBlock))
        {
            RespawnAfterUnaffordableMove();
            return false;
        }

        ResetWalkAnimationCheck();

        isAscending = true;
        PlayerCameraOcclusionController.Instance.CameraZoom(true);

        Anims.Trigger_AscendAnimation();

        if (IsStairOrSlope(moveToBlock_Ascend.targetBlock))
            PerformVerticalAbilityMovement(moveToBlock_Ascend, MovementStates.Moving, abilitySpeed);
        else
            PerformMovement(moveToBlock_Ascend, MovementStates.Moving, abilitySpeed);

        Action_isAscending?.Invoke();
        return true;
    }

    bool RunDescend()
    {
        if (!HasValidTarget(moveToBlock_Descend))
            return false;

        if (!CanAfford(moveToBlock_Descend.targetBlock))
        {
            RespawnAfterUnaffordableMove();
            return false;
        }

        ResetWalkAnimationCheck();

        isDescending = true;
        PlayerCameraOcclusionController.Instance.CameraZoom(true);

        Anims.Trigger_DescendAnimation();

        if (IsStairOrSlope(moveToBlock_Descend.targetBlock))
            PerformVerticalAbilityMovement(moveToBlock_Descend, MovementStates.Moving, abilitySpeed);
        else
            PerformMovement(moveToBlock_Descend, MovementStates.Moving, abilitySpeed);

        Action_isDescending?.Invoke();
        return true;
    }

    #endregion

    #region Movement

    public RaycastHitObjects PerformMovementRaycast(Vector3 objPos, Vector3 dir, float distance, out GameObject obj)
    {
        int combinedMask = Map.pickup_LayerMask;

        if (Physics.Raycast(objPos, dir, out hit, distance, combinedMask))
        {
            if (hit.transform.GetComponent<BlockInfo>())
            {
                obj = hit.transform.gameObject;
                return RaycastHitObjects.BlockInfo;
            }

            if (hit.transform.GetComponentInParent<Fence>())
            {
                obj = null;
                return RaycastHitObjects.Fence;
            }

            if (hit.transform.GetComponentInParent<Block_Ladder>() && hit.transform.GetComponent<LadderColliderBlocker>())
            {
                obj = null;
                return RaycastHitObjects.LadderBlocker;
            }

            if (hit.transform.GetComponentInParent<Block_Ladder>() && hit.transform.GetComponent<LadderCollider>())
            {
                obj = hit.transform.parent.gameObject;
                return RaycastHitObjects.Ladder;
            }

            obj = hit.transform.gameObject;
            return RaycastHitObjects.Other;
        }

        obj = null;
        return RaycastHitObjects.None;
    }

    void MovementSetup()
    {
        if (isMoving || Anims.IsPickupAnimationPending || zeroStepRespawnStarted) return;
        if (Block_Moveable.AnyBlockMoving) return;

        if (ShouldBlockMovementInputBecauseOfZeroSteps())
            return;

        RotatePlayerBody_Setup();

        if (TryHandleLadderMovement())
            return;

        if (TryHandleNormalMovement())
            return;

        if (TryHandleDashMovement())
            return;

        if (TryHandleJumpMovement())
            return;

        if (TryHandleVerticalMovement())
            return;
    }

    private bool TryHandleLadderMovement()
    {
        foreach (var localDir in LocalDirections)
        {
            if (!InputPressedForDirection(localDir))
                continue;

            Vector3 worldDir = UpdatedDir(localDir);
            MoveOptions ladderOption = GetLadderOptionForDirection(localDir);

            // Exit_Block_Up behaviour is unchanged.
            if (CheckLaddersToEnter_Up(worldDir) &&
                ladderOption != null &&
                ladderOption.targetBlock &&
                ladderOption.canMoveTo)
            {
                StartCoroutine(
                    PerformLadderMovement_Up(
                        worldDir,
                        GetLadderExitPart_Up(worldDir)));

                return true;
            }

            // Downward ladder movement is also valid when exitBlock_Down is null.
            // In that case, canMoveTo is true, but there is intentionally no
            // target block.
            if (CheckLaddersToEnter_Down(worldDir) &&
                ladderOption != null &&
                ladderOption.canMoveTo)
            {
                StartCoroutine(
                    PerformLadderMovement_Down(
                        worldDir,
                        GetLadderExitPart_Down(worldDir)));

                return true;
            }
        }

        return false;
    }

    private bool TryHandleNormalMovement(Vector3? scriptedDirection = null)
    {
        if (!TryGetStandingInfo(out BlockInfo standingInfo))
            return false;

        foreach (var localDir in LocalDirections)
        {
            if (scriptedDirection.HasValue ? UpdatedDir(localDir) != scriptedDirection.Value : !InputPressedForDirection(localDir))
                continue;

            MoveOptions moveOption = GetMoveOptionForDirection(localDir);
            if (!HasValidTarget(moveOption))
                continue;

            bool tryingToMoveUpIntoSlope =
                TryGetBlockInfo(moveOption.targetBlock, out BlockInfo targetInfo) &&
                targetInfo.blockType == BlockType.Slope &&
                blockStandingOn != null &&
                blockStandingOn.transform.position.y < moveOption.targetBlock.transform.position.y;

            if (tryingToMoveUpIntoSlope)
            {
                if (!isSlopeFalling)
                    StartCoroutine(StartSlopeFalling());

                return true;
            }

            PerformMovement(moveOption, MovementStates.Moving, standingInfo.GetMovementSpeed());
            return true;
        }

        return false;
    }

    internal IEnumerator PerformPortalArrivalStep()
    {
        while (isActiveAndEnabled && isRespawning)
            yield return null;

        if (!isActiveAndEnabled || GetMovementState() != MovementStates.Still)
            yield break;

        Physics.SyncTransforms();
        UpdateLookDir();
        portalArrivalStepActive = true;
        try
        {
            UpdateBlocks();
            // A slope can already have started its normal downhill glide.
            if (!isMoving && GetMovementState() == MovementStates.Still)
                TryHandleNormalMovement(lookingDirection);

            while (isActiveAndEnabled && (isMoving || isRespawning || isSlopeFalling || IsTeleporting ||
                   GetMovementState() == MovementStates.Falling))
                yield return null;
        }
        finally
        {
            portalArrivalStepActive = false;
        }
    }

    private bool TryHandleDashMovement()
    {
        if (!PlayerHasDashAbility())
            return false;

        bool transformsSynced = false;
        foreach (var localDir in LocalDirections)
        {
            //Turn player before movement
            if (!InputPressedForDirection(localDir))
                continue;

            MoveOptions dashOption = GetDashOptionForDirection(localDir);
            Vector3 worldDir = UpdatedDir(localDir);

            // The block may have moved since the cached dash target was made.
            // Recheck occupancy before committing to a dash destination.
            if (!transformsSynced)
            {
                Physics.SyncTransforms();
                transformsSynced = true;
            }
            UpdateDashMovements(dashOption, worldDir);

            if (!HasValidTarget(dashOption))
                continue;

            bool shouldDelayDash =
                DashPassesThroughMoveableBlock(worldDir) &&
                ShouldDelayDashThroughMoveable(worldDir);

            if (!shouldDelayDash)
            {
                return TryRunAbilityMove(
                    dashOption,
                    ref isDashing,
                    () => Anims.Trigger_DashAnimation(),
                    () => Action_isDashing?.Invoke());
            }
        }

        return false;
    }

    private bool TryHandleJumpMovement()
    {
        foreach (var localDir in LocalDirections)
        {
            if (!InputPressedForDirection(localDir))
                continue;

            MoveOptions jumpOption = GetJumpOptionForDirection(localDir);
            if (HasValidTarget(jumpOption))
            {
                return TryRunAbilityMove(
                    jumpOption,
                    ref isJumping,
                    () => Anims.Trigger_JumpAnimation(),
                    () => Action_isJumping?.Invoke());
            }
        }

        return false;
    }

    private bool TryHandleVerticalMovement()
    {
        // SwiftSwim should never run while CeilingGrab is active.
        // Ascend / Descend may still run normally, depending on your abilities.
        if (!CeilingGrab.isCeilingGrabbing)
        {
            if (Inputs.up_isPressed && HasValidTarget(moveToBlock_SwiftSwimUp))
            {
                CheckAscend();
                return true;
            }

            if (Inputs.down_isPressed && HasValidTarget(moveToBlock_SwiftSwimDown))
            {
                CheckDescend();
                return true;
            }
        }

        if (Inputs.up_isPressed && HasValidTarget(moveToBlock_Ascend))
        {
            CheckAscend();
            return true;
        }

        if (Inputs.down_isPressed && HasValidTarget(moveToBlock_Descend))
        {
            CheckDescend();
            return true;
        }

        return false;
    }

    public void PerformMovement(MoveOptions canMoveBlock, MovementStates moveState, float movementSpeed, ref bool isMovingFlag)
    {
        if (isMoving || IsTeleporting || isRespawning || isDrowning || IsClimbingLadder)
            return;

        if (canMoveBlock == null || canMoveBlock.targetBlock == null || !TryGetBlockInfo(canMoveBlock.targetBlock, out BlockInfo _) || StatsRoot.stats == null)
            return;

        if (isMovingFlag)
            return;

        if (CanAfford(canMoveBlock.targetBlock) || Player_Pusher.Instance.playerIsPushed)
        {
            isMovingFlag = true;

            PrepareStepCostForNewMove(canMoveBlock.targetBlock);

            ClearFallingCarrierBlock();
            ResetDarkenBlocks();
            StartCoroutine(Move(canMoveBlock.targetBlock.transform.position, moveState, movementSpeed, canMoveBlock));
        }
        else
        {
            RespawnAfterUnaffordableMove();
        }
    }

    public void PerformMovement(MoveOptions canMoveBlock, MovementStates moveState, float movementSpeed)
    {
        if (isMoving || IsTeleporting || isRespawning || isDrowning || IsClimbingLadder)
            return;

        if (canMoveBlock == null || canMoveBlock.targetBlock == null || !TryGetBlockInfo(canMoveBlock.targetBlock, out BlockInfo _) || StatsRoot.stats == null)
            return;

        bool allowSlopeMove = TryGetStandingInfo(out BlockInfo standingInfo) && standingInfo.blockType == BlockType.Slope;

        if (CanAfford(canMoveBlock.targetBlock) || allowSlopeMove)
        {
            MovingAnimation(canMoveBlock);

            isMoving = true;

            PrepareStepCostForNewMove(canMoveBlock.targetBlock);

            ClearFallingCarrierBlock();
            ResetDarkenBlocks();
            StartCoroutine(Move(canMoveBlock.targetBlock.transform.position, moveState, movementSpeed, canMoveBlock));
        }
        else
        {
            RespawnAfterUnaffordableMove();
        }
    }

    public void PerformMovement(Vector3 targetPos)
    {
        if (isMoving || IsTeleporting || isRespawning || isDrowning || IsClimbingLadder)
            return;

        if (!TryGetStandingInfo(out BlockInfo standingInfo))
            return;

        isMoving = true;

        ClearPendingStepCost();

        ClearFallingCarrierBlock();
        ResetDarkenBlocks();
        StartCoroutine(Move(targetPos, MovementStates.Moving, standingInfo.GetMovementSpeed(), null));
    }

    public void PerformMovement(Vector3 targetPos, float movementSpeed)
    {
        if (isMoving || IsTeleporting || isRespawning || isDrowning || IsClimbingLadder)
            return;

        isMoving = true;

        ClearPendingStepCost();

        ClearFallingCarrierBlock();
        ResetDarkenBlocks();
        StartCoroutine(Move(targetPos, MovementStates.Moving, movementSpeed, null));
    }

    private IEnumerator Move(Vector3 endPos, MovementStates moveState, float movementSpeed, MoveOptions moveOptions)
    {
        isMoving = true;
        lastMovementVisualActivityTime = Time.unscaledTime;
        int thisMoveSerial = ++movementTransactionSerial;
        GameObject thisMoveTargetBlock = moveOptions != null ? moveOptions.targetBlock : null;

        bool thisMoveWasGrappling =
            isGrapplingHooking ||
            performGrapplingHooking;

        currentMoveStartBlock = blockStandingOn;
        currentMoveTargetBlock = thisMoveTargetBlock;
        activeMoveFreeSlopeLanding = pendingFreeLandingFromSlope;
        Vector3 travelStart = transform.position;
        bool wasCeilingClimbing = CeilingGrab.isCeilingGrabbing;
        bool startedInWater = IsWater(blockStandingOn);
        bool wasSwiftSwimSegment = pendingStepCostIsSwiftSwim;

        Action_StepTaken_Early_Invoke();

        if (TryGetStandingInfo(out BlockInfo standingInfo) && standingInfo.blockType == BlockType.Slope)
            hasSlopeGlided = true;

        if (isAscending)
            yield return new WaitForSeconds(Anims.abilityChargeTime_Ascend);
        else if (isDescending)
            yield return new WaitForSeconds(Anims.abilityChargeTime_Descend);
        else if (isDashing)
            yield return new WaitForSeconds(Anims.abilityChargeTime_Dash);
        else if (isJumping)
            yield return new WaitForSeconds(Anims.abilityChargeTime_Jump);

        if (thisMoveTargetBlock != null && thisMoveTargetBlock.GetComponent<Block_Elevator>())
            yield return ElevatorMovement(moveState, movementSpeed, thisMoveTargetBlock);
        else
            yield return NormalMovement(endPos, moveState, movementSpeed);

        if (movementTransactionSerial != thisMoveSerial)
            yield break;

        bool finishedMoveWasSwiftSwim = isSwiftSwim;

        isMoving = false;
        isDashing = false;
        isJumping = false;
        isGrapplingHooking = false;
        isIceGliding = false;

        isAscending = false;
        isDescending = false;

        if (thisMoveWasGrappling &&
            grappleHeightOffsetLandingBlock != null)
        {
            blockStandingOn =
                grappleHeightOffsetLandingBlock;

            if (Player_BodyHeight.Instance != null)
            {
                Player_BodyHeight.Instance
                    .SetPlayerBodyHeight();
            }

            grappleHeightOffsetLandingBlock = null;
        }

        PlayerCameraOcclusionController.Instance.CameraZoom(false);

        // Make the completed landing current before cost and root state are
        // committed, even if Unity has not rendered another Update frame.
        UpdateBlockStandingOn();

        if (thisMoveWasGrappling)
        {
            // A changed landing surface can be a tile already charged in transit.
            prepaidGrappleLandingBlock = grappleTraversedBlocks.Contains(blockStandingOn) ? blockStandingOn : null;
            grappleTraversedBlocks.Clear();
        }

        bool swam = !wasCeilingClimbing && PlayerHasSwimAbility() &&
                    (IsWater(blockStandingOn) || wasSwiftSwimSegment);
        bool ceilingClimbed = wasCeilingClimbing && CeilingGrab.isCeilingGrabbing;
        if (swam || ceilingClimbed)
        {
            Vector3 distance = transform.position - travelStart;
            int spaces = Mathf.RoundToInt(Mathf.Max(Mathf.Abs(distance.x), Mathf.Max(Mathf.Abs(distance.z), Mathf.Abs(distance.y))));
            if (swam && !startedInWater && !wasSwiftSwimSegment)
                spaces = Mathf.Min(spaces, 1);

            Player_Statistics_Manager.Active?.RecordTravel(spaces, swam, ceilingClimbed);
        }

        Action_StepTaken_Invoke();

        // An IceGlide/other late callback can start a NEW move synchronously
        // from Action_StepTaken. Never clear that new move's target or
        // continue the previous move's chain after it has already begun.
        if (movementTransactionSerial != thisMoveSerial)
        {
            // Another callback already started a move. Keep the hull effect
            // only if that new transaction is explicitly a SwiftSwim segment.
            // The public isSwiftSwim flag now remains true throughout a chain,
            // so use the new move's committed cost type instead.
            if (finishedMoveWasSwiftSwim && !pendingStepCostIsSwiftSwim)
                FinishSwiftSwimEffectIfNeeded();
            yield break;
        }

        currentMoveTargetBlock = null;
        currentMoveStartBlock = null;

        if (isDrowning)
        {
            FinishSwiftSwimEffectIfNeeded();
            yield break;
        }

        if (pendingDarkeningRefreshAfterChain &&
            !ShouldChainImmediatelyAfterStep() &&
            movementStates == MovementStates.Still && !isRespawning)
        {
            suppressDarkeningWhileChaining = false;
            pendingDarkeningRefreshAfterChain = false;
            RefreshDarkeningNow();
        }

        // SwiftSwim chaining:
        // If this move was a SwiftSwim move and the player is still holding up/down,
        // immediately start the next SwiftSwim move. This prevents the tiny stop
        // between water blocks in a waterfall.
        if (finishedMoveWasSwiftSwim)
        {
            // Keep the hull effect on only if this really starts a NEW
            // SwiftSwim transaction. The callback can reject an input even
            // when a preview looks valid; do not mistake that for a chain.
            bool continuedSwiftSwim =
                !CeilingGrab.isCeilingGrabbing &&
                movementStates == MovementStates.Still &&
                TryContinueHeldSwiftSwimImmediately() &&
                movementTransactionSerial != thisMoveSerial &&
                isSwiftSwim;

            if (!continuedSwiftSwim)
                FinishSwiftSwimEffectIfNeeded();

            yield break;
        }

        // Horizontal water-column chaining:
        // If the player is swimming horizontally through water that has water directly above it,
        // immediately start the next held horizontal water move.
        // This avoids the visible pause/lag that happens when waiting for the next Update cycle.
        if (!finishedMoveWasSwiftSwim &&
            !CeilingGrab.isCeilingGrabbing &&
            movementStates == MovementStates.Still)
        {
            TryContinueHeldHorizontalWaterMovementImmediately();
        }
    }

    IEnumerator NormalMovement(Vector3 endPos, MovementStates moveState, float movementSpeed)
    {
        previousPosition = transform.position;

        Vector3 startPos = transform.position;
        Vector3 fixedEndPos = endPos + (StandingOffsetDir() * heightOverBlock);

        if (CeilingGrab.isCeilingGrabbing)
        {
            fixedEndPos = endPos +
                          (StandingOffsetDir() * (heightOverBlock - Player_BodyHeight.Instance.height_Normal / 2f));
        }

        GameObject dynamicTargetBlock = currentMoveTargetBlock;
        bool followCubeTarget = ShouldFollowHoverBlock(dynamicTargetBlock);

        movementStates = moveState;

        if (performGrapplingHooking)
        {
            grappleLandingBlock = grappleHeightOffsetLandingBlock;
            if (grappleLandingBlock == null)
                TryGetBlockUnder(fixedEndPos, Vector3.down, StandingBlockProbeDistance, out grappleLandingBlock, out _);
        }

        float elapsed = 0f;
        float duration = MovementDuration(startPos, fixedEndPos, movementSpeed);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            Vector3 currentEndPos = followCubeTarget && dynamicTargetBlock != null
                ? GetMoveTargetPosForBlock(dynamicTargetBlock)
                : fixedEndPos;

            Vector3 nextPosition = Vector3.Lerp(startPos, currentEndPos, t);
            if (performGrapplingHooking)
            {
                // Sample the real route in order, even if a long frame crosses
                // several tiles. Leave the final point to the normal step event.
                Vector3 frameStart = transform.position;
                int segments = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(frameStart, nextPosition) / 0.5f));
                int lastSample = t < 1f ? segments : segments - 1;
                for (int i = 1; i <= lastSample; i++)
                {
                    transform.position = Vector3.Lerp(frameStart, nextPosition, i / (float)segments);
                    UpdateBlockStandingOn();
                    if (isRespawning || !TrySpendGrappleTravelSteps())
                        yield break;
                }
            }

            transform.position = nextPosition;

            yield return null;
        }

        if (followCubeTarget && dynamicTargetBlock != null)
        {
            transform.position = GetMoveTargetPosForBlock(dynamicTargetBlock);

            cubeBlockBeingFollowed = dynamicTargetBlock.transform;
            cubeBlockYOffset = GetStandingYOffset();
            lastFollowedCubeBlockY = dynamicTargetBlock.transform.position.y;
            cubeBlockRefreshAccumulatedDistance = 0f;
        }
        else
        {
            transform.position = fixedEndPos;
            StopFollowingCubeBlock();
        }

        /*
         * Only for a grapple landing on a block that explicitly uses
         * Block_HeightOffset, force the player root to the same Y that
         * ordinary movement would use for that actual landing block.
         */
        if (performGrapplingHooking &&
            grappleHeightOffsetLandingBlock != null)
        {
            Vector3 correctedRootPosition =
                transform.position;

            correctedRootPosition.y =
                grappleHeightOffsetLandingBlock.transform.position.y +
                GetStandingYOffset();

            transform.position =
                correctedRootPosition;

            blockStandingOn =
                grappleHeightOffsetLandingBlock;
        }

        movementStates = MovementStates.Still;
        performGrapplingHooking = false;
        grappleLandingBlock = null;

        isAscending = false;
        isDescending = false;
        PlayerCameraOcclusionController.Instance.CameraZoom(false);
    }

    IEnumerator ElevatorMovement(MovementStates moveState, float movementSpeed, GameObject targetBlock)
    {
        Vector3 rayDir = StandingOffsetDir();
        previousPosition = transform.position;

        Transform targetBlockTransform = targetBlock.transform;
        Vector3 startPos = transform.position;
        Vector3 targetOffset = new Vector3(0f, (rayDir * heightOverBlock).y, 0f);
        Vector3 endPos = targetBlockTransform.position + targetOffset;

        movementStates = moveState;

        float elapsed = 0f;
        float duration = MovementDuration(startPos, endPos, movementSpeed);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            transform.position = Vector3.Lerp(startPos, endPos, t);
            yield return null;
        }

        transform.position = targetBlockTransform.position + targetOffset;

        elevatorBeingFollowed = targetBlockTransform;
        elevatorOffset = targetOffset;

        lastFollowedElevatorPosition = targetBlockTransform.position;
        elevatorRefreshAccumulatedDistance = 0f;

        movementStates = MovementStates.Still;
        performGrapplingHooking = false;

        isAscending = false;
        isDescending = false;
        PlayerCameraOcclusionController.Instance.CameraZoom(false);
    }

    IEnumerator DelayAscendDescendCamera(float waitTime)
    {
        yield return new WaitForSeconds(waitTime);

        isAscending = false;
        isDescending = false;
        PlayerCameraOcclusionController.Instance.CameraZoom(false);
    }

    void MovingAnimation(MoveOptions canMoveBlock)
    {
        // Ascend and Descend already play their own animation. Leave the
        // walking trigger available for the first step after landing.
        if (isAscending || isDescending)
            return;

        if (canMoveBlock == null || canMoveBlock.targetBlock == null || !TryGetBlockInfo(canMoveBlock.targetBlock, out BlockInfo targetInfo))
            return;

        if (TryGetStandingInfo(out BlockInfo standingInfo) &&
            standingInfo.blockType == BlockType.Slope &&
            targetInfo.blockType == BlockType.Slope)
        {
            Anims.Trigger_SlopeDownAnimation();
        }
        else if (TryGetStandingInfo(out standingInfo) && standingInfo.blockType == BlockType.Stair)
        {
            Anims.Trigger_StairSlopeWalkingAnimation();
        }
        else if (targetInfo.blockType == BlockType.Stair || targetInfo.blockType == BlockType.Slope)
        {
            Anims.Trigger_StairSlopeWalkingAnimation();
        }
        else if (canMoveBlock.targetBlock != blockStandingOn &&
                 !walkAnimationCheck &&
                 !isIceGliding &&
                 TryGetStandingInfo(out standingInfo) &&
                 standingInfo.blockType != BlockType.Slope)
        {
            Anims.Trigger_WalkingAnimation();
            walkAnimationCheck = true;
        }
    }

    void WalkButtonIsReleased()
    {
        walkAnimationCheck = false;

        // For a held-button respawn lock, releasing just ONE of several
        // pressed keys must not unlock movement for the remaining keys.
        if (!IsAnyWalkButtonStillHeldOrPressed())
            blockMovementInputUntilReleased = false;

        if (isRespawning)
            return;

        if (pendingDarkeningRefreshAfterChain &&
            !isMoving && movementStates == MovementStates.Still &&
            !ShouldChainImmediatelyAfterStep())
        {
            suppressDarkeningWhileChaining = false;
            pendingDarkeningRefreshAfterChain = false;
            RefreshDarkeningNow();
        }
    }

    private bool ShouldBlockMovementInputBecauseOfZeroSteps()
    {
        if (!blockMovementInputUntilReleased)
            return false;

        if (!IsAnyWalkButtonStillHeldOrPressed())
        {
            blockMovementInputUntilReleased = false;
            return false;
        }

        return true;
    }

    #endregion

    #region Falling

    public void StartFallingWithBlock()
    {
        if (TryGetStandingInfo(out BlockInfo info) &&
            info.movementState == MovementStates.Falling &&
            !CeilingGrab.isCeilingGrabbing)
        {
            ClearSlopeFreeLandingState();
            SetFallingCarrierBlock(blockStandingOn);
            SetMovementState(MovementStates.Falling);
            ResetDarkenBlocks();
        }
    }

    void StartFallingWithNoBlock()
    {
        if (!CeilingGrab.isCeilingGrabbing)
        {
            StopFollowingCubeBlock();
            ClearSlopeFreeLandingState();
            ClearFallingCarrierBlock();
            SetMovementState(MovementStates.Falling);
            ResetDarkenBlocks();
        }
    }

    void PlayerIsFalling(float fallDistance, bool reachesLanding)
    {
        if (IsFallingWithCarrierBlockActive())
        {
            float carrierPlayerY = fallingCarrierBlock.transform.position.y + heightOverBlock;

            if (TryGetPotentialLandingBlockBelowCarrier(out GameObject landingBlock))
            {
                float landedY = landingBlock.transform.position.y + heightOverBlock;

                if (carrierPlayerY <= landedY)
                {
                    ClearFallingCarrierBlock();
                    blockStandingOn = landingBlock;

                    Vector3 landingPosition = new Vector3(
                        transform.position.x,
                        landedY,
                        transform.position.z);

                    TryAdvanceFallLanding(landingPosition, fallDistance, reachesLanding: true);
                    return;
                }

                transform.position = new Vector3(
                    transform.position.x,
                    carrierPlayerY,
                    transform.position.z);

                return;
            }

            transform.position = new Vector3(
                transform.position.x,
                carrierPlayerY,
                transform.position.z);

            return;
        }

        if (blockStandingOn != null)
        {
            Vector3 landingPosition = blockStandingOn.transform.position + Vector3.up * heightOverBlock;
            if (TryAdvanceFallLanding(landingPosition, fallDistance, reachesLanding))
                return;
        }

        transform.position += Vector3.down * fallDistance;
    }

    private bool TryAdvanceFallLanding(Vector3 landingPosition, float fallDistance, bool reachesLanding)
    {
        Player_BodyHeight bodyHeight = Player_BodyHeight.Instance;
        float targetHeight = bodyHeight.GetHeightOnBlock(blockStandingOn, this);
        float bodyHeightChange = bodyHeight.GetLocalYForHeight(targetHeight) - PM.playerBody.transform.localPosition.y;
        bool changesBodyHeight = !Mathf.Approximately(bodyHeightChange, 0f);

        if (!changesBodyHeight && !reachesLanding &&
            Vector3.Distance(blockStandingOn.transform.position, transform.position) >= heightOverBlock + 0.1f)
            return false;

        // Advance the root and the body offset together so the visible body
        // travels the same distance it would during the rest of the fall.
        float remainingDrop = transform.position.y - landingPosition.y - bodyHeightChange;
        if (changesBodyHeight && remainingDrop > fallDistance)
        {
            float progress = fallDistance / remainingDrop;
            Vector3 position = transform.position;
            position.y = Mathf.Lerp(position.y, landingPosition.y, progress);
            transform.position = position;
            bodyHeight.ApplyPlayerBodyHeight(targetHeight, progress);
            return true;
        }

        transform.position = landingPosition;
        bodyHeight.ApplyPlayerBodyHeight(targetHeight);
        EndFalling();
        UpdateAvailableMovementBlocks();
        return true;
    }

    void EndFalling()
    {
        if (TryGetStandingInfo(out BlockInfo info) && info.movementState != MovementStates.Falling)
        {
            ClearFallingCarrierBlock();
            SetMovementState(MovementStates.Still);
            TryStartDrowning();
            Action_LandedFromFalling_Invoke();

            Action_HasLandedFromFalling?.Invoke();
        }
    }

    IEnumerator LateBlockDetection()
    {
        yield return new WaitForSeconds(0.02f);
        UpdateAvailableMovementBlocks();
    }

    #endregion

    #region Teleporting

    internal void TryStartTeleport(BlockInfo destination, Vector3 entryPosition, Action playEffects, Action onEnded)
    {
        if (IsTeleporting || !destination || !destination.gameObject.activeInHierarchy || !Map || Map.GameplayInputLocked ||
            isMoving || isRespawning || isDrowning || IsClimbingLadder || zeroStepRespawnStarted ||
            movementStates != MovementStates.Still)
            return;

        IsTeleporting = true;
        teleportMovementDir = GetMovingDirection(entryPosition - previousPosition);
        StopFollowingElevator();
        StopFollowingCubeBlock();
        SetMovementState(MovementStates.Moving);
        teleportRoutine = StartCoroutine(TeleportTo(destination, playEffects, onEnded));
    }

    private IEnumerator TeleportTo(BlockInfo destination, Action playEffects, Action onEnded)
    {
        playEffects();
        Anims.Trigger_TeleportAnimation();
        yield return new WaitForSeconds(Anims.effectChargeTime_Pickup_Teleport);

        if (!destination || !destination.gameObject.activeInHierarchy)
        {
            SetMovementState(MovementStates.Still);
            IsTeleporting = false;
            teleportRoutine = null;
            onEnded();
            yield break;
        }

        // Commit this landing through the normal step event with a fresh cost
        // snapshot. The entry step has already been settled.
        GameObject target = destination.gameObject;
        currentMoveStartBlock = null;
        currentMoveTargetBlock = null;
        activeMoveFreeSlopeLanding = false;
        ClearSlopeFreeLandingState();
        CacheStepCostForMove(target);

        transform.position = destination.transform.position + Vector3.up * heightOverBlock;
        yield return new WaitForSeconds(0.155f);

        UpdateBlockStandingOn();
        if (blockStandingOn != target)
            ClearPendingStepCost();

        SetMovementState(MovementStates.Still);
        Action_StepTaken_Invoke();
        onEnded();

        IsTeleporting = false;
        teleportRoutine = null;
        if (!isRespawning && !PM.pauseGame && !PM.pauseMovement && movementStates == MovementStates.Still)
            IceGlideMovement(true);
    }

    #endregion

    #region IceGliding

    void RunIceGliding()
    {
        IceGlideMovement(false);
    }

    public void IceGlideMovement(bool canIceGlide)
    {
        if (Map.GameplayInputLocked || Anims.IsPickupAnimationPending || zeroStepRespawnStarted)
            return;

        if (!TryGetStandingInfo(out BlockInfo standingInfo))
            return;

        bool canGlide =
            standingInfo.blockElement == BlockElement.Ice &&
            ((standingInfo.blockType == BlockType.Stair || standingInfo.blockType == BlockType.Slope) ||
             (blockStandingOn.GetComponent<EffectBlockInfo>() && !blockStandingOn.GetComponent<EffectBlockInfo>().effectBlock_Teleporter_isAdded) ||
             canIceGlide);

        if (!canGlide)
        {
            lastIceGlideDirection = Vector3.zero;
            return;
        }

        MoveOptions moveOption = null;
        isIceGliding = true;

        Vector3 movementDir;

        if (canIceGlide)
        {
            movementDir = teleportMovementDir;
        }
        else if (lastIceGlideDirection != Vector3.zero)
        {
            movementDir = lastIceGlideDirection;
        }
        else
        {
            Vector3 movementDelta = transform.position - previousPosition;
            Vector3 horizontalDirection = new Vector3(movementDelta.x, 0, movementDelta.z);
            movementDir = GetMovingDirection(horizontalDirection);
        }

        if (movementDir == Vector3.zero)
        {
            isIceGliding = false;
            lastIceGlideDirection = Vector3.zero;
            return;
        }

        MoveOptions forwardOption = moveToBlock_Forward;
        MoveOptions backOption = moveToBlock_Back;
        MoveOptions leftOption = moveToBlock_Left;
        MoveOptions rightOption = moveToBlock_Right;

        if (movementDir == Vector3.forward && HasValidTarget(forwardOption) && forwardOption.targetBlock != blockStandingOn && IsIce(forwardOption.targetBlock))
            moveOption = forwardOption;
        else if (movementDir == Vector3.back && HasValidTarget(backOption) && backOption.targetBlock != blockStandingOn && IsIce(backOption.targetBlock))
            moveOption = backOption;
        else if (movementDir == Vector3.left && HasValidTarget(leftOption) && leftOption.targetBlock != blockStandingOn && IsIce(leftOption.targetBlock))
            moveOption = leftOption;
        else if (movementDir == Vector3.right && HasValidTarget(rightOption) && rightOption.targetBlock != blockStandingOn && IsIce(rightOption.targetBlock))
            moveOption = rightOption;
        else
        {
            isIceGliding = false;
            lastIceGlideDirection = Vector3.zero;
            return;
        }

        lastIceGlideDirection = movementDir;
        PerformMovement(moveOption, MovementStates.Moving, standingInfo.GetMovementSpeed());
        previousPosition = transform.position;
    }

    public Vector3 GetMovingDirection(Vector3 direction)
    {
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        direction.Normalize();

        float forwardDot = Vector3.Dot(direction, UpdatedDir(Vector3.forward));
        float backDot = Vector3.Dot(direction, UpdatedDir(Vector3.back));
        float leftDot = Vector3.Dot(direction, UpdatedDir(Vector3.left));
        float rightDot = Vector3.Dot(direction, UpdatedDir(Vector3.right));

        float maxDot = Mathf.Max(forwardDot, backDot, leftDot, rightDot);

        if (maxDot == forwardDot) return Vector3.forward;
        if (maxDot == backDot) return Vector3.back;
        if (maxDot == leftDot) return Vector3.left;
        if (maxDot == rightDot) return Vector3.right;

        return Vector3.zero;
    }

    #endregion

    #region Ladder

    void FindLadderExitBlock()
    {
        CheckAvailableLadderExitBlocks(UpdatedDir(Vector3.forward), moveToLadder_Forward);
        CheckAvailableLadderExitBlocks(UpdatedDir(Vector3.back), moveToLadder_Back);
        CheckAvailableLadderExitBlocks(UpdatedDir(Vector3.left), moveToLadder_Left);
        CheckAvailableLadderExitBlocks(UpdatedDir(Vector3.right), moveToLadder_Right);
    }

    void CheckAvailableLadderExitBlocks(
    Vector3 dir,
    MoveOptions moveOptions)
    {
        RaycastHitObjects directHit =
            PerformMovementRaycast(
                transform.position,
                dir,
                1,
                out GameObject outObj1);

        if (directHit == RaycastHitObjects.LadderBlocker ||
            directHit == RaycastHitObjects.Fence)
        {
            ClearMoveTarget(moveOptions);
            return;
        }

        // Exit_Block_Up behaviour is unchanged.
        if (directHit == RaycastHitObjects.Ladder)
        {
            SetMoveTarget(
                moveOptions,
                outObj1.GetComponent<Block_Ladder>().exitBlock_Up);

            outObj1
                .GetComponent<Block_Ladder>()
                .DarkenExitBlock_Up(dir);

            return;
        }

        if (PerformMovementRaycast(
                transform.position + (dir * 0.65f),
                Vector3.down,
                1,
                out outObj1) == RaycastHitObjects.Ladder)
        {
            Block_Ladder ladder =
                outObj1.GetComponent<Block_Ladder>();

            // SetMoveTarget also sets canMoveTo to true.
            // Its target may intentionally be null when the ladder has no
            // Exit_Block_Down.
            SetMoveTarget(
                moveOptions,
                ladder.exitBlock_Down);

            // There is no exit block to darken when the ladder ends in open air.
            if (ladder.exitBlock_Down != null)
            {
                ladder.DarkenExitBlock_Down();
            }

            return;
        }

        ClearMoveTarget(moveOptions);
    }

    bool CheckLaddersToEnter_Up(Vector3 dir)
    {
        return PerformMovementRaycast(transform.position, dir, 1, out GameObject outObj1) == RaycastHitObjects.Ladder;
    }

    bool CheckLaddersToEnter_Down(Vector3 dir)
    {
        return PerformMovementRaycast(transform.position + (dir * 0.65f), Vector3.down, 1, out GameObject outObj1) == RaycastHitObjects.Ladder;
    }

    GameObject GetLadderExitPart_Up(Vector3 dir)
    {
        if (PerformMovementRaycast(transform.position, dir, 1, out GameObject outObj1) == RaycastHitObjects.Ladder)
        {
            ladderToEnterRot = outObj1.transform.rotation;
            return outObj1.GetComponent<Block_Ladder>().lastLadderPart_Up;
        }

        return null;
    }

    GameObject GetLadderExitPart_Down(Vector3 dir)
    {
        if (PerformMovementRaycast(transform.position + (dir * 0.65f), Vector3.down, 1, out GameObject outObj1) == RaycastHitObjects.Ladder)
        {
            ladderToEnterRot = outObj1.transform.rotation;
            return outObj1.GetComponent<Block_Ladder>().lastLadderPart_Down;
        }

        return null;
    }

    IEnumerator PerformLadderMovement_Up(Vector3 dir, GameObject targetPosObj)
    {
        if (targetPosObj == null)
            yield break;

        if (targetPosObj.GetComponent<Block_Ladder>() &&
            targetPosObj.GetComponent<Block_Ladder>().exitBlock_Up &&
            !CanAfford(targetPosObj.GetComponent<Block_Ladder>().exitBlock_Up))
        {
            RespawnAfterUnaffordableMove();
            yield break;
        }

        ResetDarkenBlocks();

        isMovingOnLadder_Up = true;
        Anims.SetLadderAnimation(true);
        ladderClimbPos_Start = transform.position;

        movementStates = MovementStates.Moving;
        PM.pauseGame = true;

        Vector3 startPosition = transform.position;
        Vector3 endPosition = targetPosObj.transform.position + (Vector3.up * heightOverBlock);

        float ladderClimbDuration = Vector3.Distance(startPosition, endPosition) * 0.4f;
        yield return MoveAlongLadder(endPosition, ladderClimbDuration);

        if (PerformMovementRaycast(transform.position + dir, Vector3.down, 1, out GameObject landingBlock) == RaycastHitObjects.BlockInfo)
            endPosition = landingBlock.transform.position + (Vector3.up * heightOverBlock);
        else
        {
            endPosition = startPosition + dir;
            TryGetBlockUnder(endPosition, Vector3.down, StandingBlockProbeDistance, out landingBlock, out _);
        }

        yield return MoveAlongLadder(endPosition, 0.4f, landingBlock);

        ResetLadderTargets();
        UpdateAvailableMovementBlocks();

        isMovingOnLadder_Up = false;
        Anims.SetLadderAnimation(false);
        movementStates = MovementStates.Still;
        PM.pauseGame = Cam.isRotating || Anims.IsPickupAnimationPending;

        FindLadderExitBlock();
        CompleteLadderStep(dir);
    }

    IEnumerator PerformLadderMovement_Down(
    Vector3 dir,
    GameObject targetPosObj)
    {
        if (targetPosObj == null)
            yield break;

        Block_Ladder targetLadder =
            targetPosObj.GetComponent<Block_Ladder>();

        GameObject exitBlockDown =
            targetLadder != null
                ? targetLadder.exitBlock_Down
                : null;

        bool fallFromLadderEnd =
            targetLadder != null &&
            exitBlockDown == null;

        // Only check the movement cost when an Exit_Block_Down exists.
        if (exitBlockDown != null &&
            !CanAfford(exitBlockDown))
        {
            RespawnAfterUnaffordableMove();
            yield break;
        }

        ResetDarkenBlocks();

        isMovingOnLadder_Down = true;
        Anims.SetLadderAnimation(true);
        ladderClimbPos_Start = transform.position;

        movementStates = MovementStates.Moving;
        PM.pauseGame = true;

        // Face the ladder while climbing down.
        float targetY =
            targetPosObj.transform.eulerAngles.y;

        PM.playerBody.transform.SetLocalPositionAndRotation(
            PM.playerBody.transform.localPosition,
            Quaternion.Euler(0, targetY, 0));

        yield return MoveAlongLadder(transform.position + dir, 0.4f);

        Vector3 endPosition = targetPosObj.transform.position;
        float ladderClimbDuration = Vector3.Distance(transform.position, endPosition) * 0.4f;
        yield return MoveAlongLadder(endPosition, ladderClimbDuration, exitBlockDown, blendAtEnd: true);

        ResetLadderTargets();


        if (!fallFromLadderEnd)
        {
            UpdateAvailableMovementBlocks();
        }

        isMovingOnLadder_Down = false;
        Anims.SetLadderAnimation(false);
        PM.pauseGame = Cam.isRotating || Anims.IsPickupAnimationPending;

        if (fallFromLadderEnd)
        {
            // Do not rotate the player here.
            // The player keeps the same rotation used while climbing down.
            StartFallingWithNoBlock();

            Action_StepTaken_Invoke();
            yield break;
        }

        // Only turn away from the ladder when exiting onto Exit_Block_Down.
        targetY =
            targetPosObj.transform.eulerAngles.y + 180f;

        PM.playerBody.transform.SetLocalPositionAndRotation(
            PM.playerBody.transform.localPosition,
            Quaternion.Euler(0, targetY, 0));

        movementStates = MovementStates.Still;

        FindLadderExitBlock();
        CompleteLadderStep(-targetPosObj.transform.forward);
    }

    private IEnumerator MoveAlongLadder(Vector3 endPosition, float duration,
        GameObject landingBlock = null, bool blendAtEnd = false)
    {
        Vector3 startPosition = transform.position;
        Player_BodyHeight bodyHeight = Player_BodyHeight.Instance;
        float startHeight = PM.playerBody.transform.localPosition.y * bodyHeight.GetLocalYForHeight(1f);
        float blendDuration = Mathf.Min(duration, 0.4f);
        float blendStart = blendAtEnd ? duration - blendDuration : 0f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            transform.position = Vector3.Lerp(startPosition, endPosition, elapsed / duration);
            if (elapsed >= blendStart)
            {
                float heightProgress = (elapsed - blendStart) / blendDuration;
                float targetHeight = bodyHeight.GetHeightOnBlock(landingBlock, this);
                bodyHeight.ApplyPlayerBodyHeight(Mathf.Lerp(startHeight, targetHeight, heightProgress));
            }
            yield return null;
        }

        transform.position = endPosition;
        bodyHeight.ApplyPlayerBodyHeight(bodyHeight.GetHeightOnBlock(landingBlock, this));
    }

    private void CompleteLadderStep(Vector3 exitDirection)
    {
        LadderExitDirection = exitDirection;
        try
        {
            Action_StepTaken_Invoke();
        }
        finally
        {
            LadderExitDirection = Vector3.zero;
        }
    }

    void ResetLadderTargets()
    {
        ResetMoveVisual(moveToLadder_Forward);
        ResetMoveVisual(moveToLadder_Back);
        ResetMoveVisual(moveToLadder_Left);
        ResetMoveVisual(moveToLadder_Right);

        ClearMoveTarget(moveToLadder_Forward);
        ClearMoveTarget(moveToLadder_Back);
        ClearMoveTarget(moveToLadder_Left);
        ClearMoveTarget(moveToLadder_Right);
    }

    #endregion

    #region Rotating Player

    bool RotatePlayerBody_Setup()
    {
        turnedThisFrame = false;
        Vector3 directionToFace = Vector3.zero;

        // Match the same movement priority used by MovementSetup:
        // ladders, normal walking, dash, then jump.
        // A pressed direction that cannot move must not override one that can.
        foreach (Vector3 localDir in LocalDirections)
        {
            if (!InputPressedForDirection(localDir)) continue;

            MoveOptions ladder = GetLadderOptionForDirection(localDir);
            if (ladder == null || !ladder.canMoveTo) continue;

            Vector3 worldDir = UpdatedDir(localDir);
            if ((ladder.targetBlock != null && CheckLaddersToEnter_Up(worldDir)) ||
                CheckLaddersToEnter_Down(worldDir))
            {
                directionToFace = localDir;
                break;
            }
        }

        if (directionToFace == Vector3.zero && TryGetStandingInfo(out BlockInfo _))
        {
            foreach (Vector3 localDir in LocalDirections)
            {
                if (InputPressedForDirection(localDir) && HasValidTarget(GetMoveOptionForDirection(localDir)))
                {
                    directionToFace = localDir;
                    break;
                }
            }
        }

        if (directionToFace == Vector3.zero)
        {
            foreach (Vector3 localDir in LocalDirections)
            {
                if (InputPressedForDirection(localDir) && HasValidTarget(GetDashOptionForDirection(localDir)))
                {
                    directionToFace = localDir;
                    break;
                }
            }
        }

        if (directionToFace == Vector3.zero)
        {
            foreach (Vector3 localDir in LocalDirections)
            {
                if (InputPressedForDirection(localDir) && HasValidTarget(GetJumpOptionForDirection(localDir)))
                {
                    directionToFace = localDir;
                    break;
                }
            }
        }

        // No available destination: preserve the original ability to turn in place.
        if (directionToFace == Vector3.zero)
        {
            foreach (Vector3 localDir in LocalDirections)
            {
                if (!InputPressedForDirection(localDir)) continue;
                directionToFace = localDir;
                break;
            }
        }

        if (directionToFace == Vector3.forward)
            turnedThisFrame = RotatePlayerBody(0);
        else if (directionToFace == Vector3.back)
            turnedThisFrame = RotatePlayerBody(180);
        else if (directionToFace == Vector3.left)
            turnedThisFrame = RotatePlayerBody(-90);
        else if (directionToFace == Vector3.right)
            turnedThisFrame = RotatePlayerBody(90);

        if (turnedThisFrame)
            lastTurnTime = Time.time;

        return turnedThisFrame;
    }

    // Scripted paths bypass Move's step cost, pickup and ability transactions.
    internal Vector3 CutsceneForward
    {
        get
        {
            var forward = Vector3.ProjectOnPlane(PM.playerBody.transform.forward, Vector3.up).normalized;
            // Keep cardinal grid steps exact without rounding a custom facing to a different angle.
            if (Mathf.Abs(forward.x) < 0.00001f) forward.x = 0f;
            if (Mathf.Abs(forward.z) < 0.00001f) forward.z = 0f;
            return forward;
        }
    }

    internal void FaceCutsceneDirection(Vector3 direction)
    {
        PM.playerBody.transform.rotation = Quaternion.LookRotation(direction);
        Cam.directionFacing = lastTurnedToDir = lookDir = lookingDirection = lookingDirection_Old = direction;
    }

    internal const float DefaultWalkSpeed = 5f;

    internal BlockInfo GetCutsceneGroundBlock()
    {
        // A scripted spawn can leave blockStandingOn pointing to the pre-cutscene tile.
        return TryGetBlockUnder(transform.position, Vector3.down, StandingBlockProbeDistance, out var block, out _) &&
            TryGetBlockInfo(block, out var info) ? info : null;
    }

    internal float GetCutsceneWalkSpeed(out BlockInfo groundBlock)
    {
        groundBlock = GetCutsceneGroundBlock();
        if (groundBlock)
        {
            float speed = groundBlock.GetMovementSpeed();
            if (speed > 0f && !float.IsInfinity(speed)) return speed;
        }
        return DefaultWalkSpeed;
    }

    internal void AnimateCutsceneStep()
    {
        // The author may spawn us away from the previous standing block.
        Anims.playerAnimator.SetTrigger(AnimationManager.Instance.walk);
    }

    public bool RotatePlayerBody(float rotationValue)
    {
        Transform playerBody = PM.playerBody.transform;

        float rotZ = CeilingGrab.isCeilingGrabbing ? -180f : 0f;

        float baseRotation = GetBaseCameraRotation(Cam.cameraRotationState);
        float finalYRotation = NormalizeAngle(baseRotation + rotationValue);
        Quaternion newRotation = Quaternion.Euler(0, finalYRotation, rotZ);

        if (Quaternion.Angle(playerBody.rotation, newRotation) < 0.01f)
            return false;

        playerBody.SetPositionAndRotation(playerBody.position, newRotation);

        Vector3 newFacingDir = GetFacingDirection(finalYRotation);

        Cam.directionFacing = newFacingDir;
        lastTurnedToDir = newFacingDir;

        // Important: update these immediately before notifying listeners.
        lookDir = newFacingDir;
        lookingDirection = newFacingDir;
        lookingDirection_Old = lookingDirection;

        Action_BodyRotated_Invoke();
        return true;
    }

    float GetBaseCameraRotation(CameraRotationState state)
    {
        switch (state)
        {
            case CameraRotationState.Forward: return 0f;
            case CameraRotationState.Backward: return 180f;
            case CameraRotationState.Left: return 90f;
            case CameraRotationState.Right: return -90f;
            default: return 0f;
        }
    }

    Vector3 GetFacingDirection(float yRotation)
    {
        int angle = Mathf.RoundToInt(NormalizeAngle(yRotation));

        switch (angle)
        {
            case 0:
            case 360: return Vector3.forward;
            case 90: return Vector3.right;
            case 180: return Vector3.back;
            case 270: return Vector3.left;
            default: return Vector3.zero;
        }
    }

    float NormalizeAngle(float angle)
    {
        angle %= 360f;
        if (angle < 0f) angle += 360f;
        return angle;
    }

    public bool JustTurnedToward(Vector3 dir)
    {
        return turnedThisFrame && lookDir == dir;
    }

    public bool IsInTurnAbilityDelay(Vector3 dir)
    {
        return lookDir == dir && Time.time - lastTurnTime < turnBeforeMoveDelay;
    }

    #endregion

    #region LookDir
    public void UpdateLookDir()
    {
        float yRotation = Mathf.Round(PM.playerBody.transform.rotation.eulerAngles.y) % 360f;

        if (yRotation < 0f)
            yRotation += 360f;

        switch ((int)yRotation)
        {
            case 0:
            case 360:
                lookDir = Vector3.forward;
                break;
            case 90:
                lookDir = Vector3.right;
                break;
            case 180:
                lookDir = Vector3.back;
                break;
            case 270:
                lookDir = Vector3.left;
                break;
            default:
                lookDir = Vector3.forward;
                break;
        }

        lookingDirection = lookDir;
        lookingDirection_Old = lookingDirection;
    }

    public Vector3 UpdatedDir(Vector3 direction)
    {
        switch (Cam.cameraRotationState)
        {
            case CameraRotationState.Forward:
                if (direction == Vector3.forward) return Vector3.forward;
                if (direction == Vector3.back) return Vector3.back;
                if (direction == Vector3.left) return Vector3.left;
                if (direction == Vector3.right) return Vector3.right;
                break;

            case CameraRotationState.Backward:
                if (direction == Vector3.back) return Vector3.forward;
                if (direction == Vector3.forward) return Vector3.back;
                if (direction == Vector3.right) return Vector3.left;
                if (direction == Vector3.left) return Vector3.right;
                break;

            case CameraRotationState.Left:
                if (direction == Vector3.left) return Vector3.forward;
                if (direction == Vector3.right) return Vector3.back;
                if (direction == Vector3.back) return Vector3.left;
                if (direction == Vector3.forward) return Vector3.right;
                break;

            case CameraRotationState.Right:
                if (direction == Vector3.right) return Vector3.forward;
                if (direction == Vector3.left) return Vector3.back;
                if (direction == Vector3.forward) return Vector3.left;
                if (direction == Vector3.back) return Vector3.right;
                break;
        }

        return Vector3.forward;
    }

    #endregion

    #region Take A Step

    // One committed destination -> one settled step cost. This method is
    // invoked once for each completed Action_StepTaken event.
    public void TakeAStep()
    {
        GameObject prepaidLanding = prepaidGrappleLandingBlock;
        prepaidGrappleLandingBlock = null;

        // Prefer the committed destination over a transient physics raycast.
        // During ladders and position-only moves there is no target snapshot,
        // so the normal standing-block detection remains the fallback.
        BlockInfo standingInfo;
        if (!TryGetBlockInfo(currentMoveTargetBlock, out standingInfo) &&
            !TryGetStandingInfo(out standingInfo))
        {
            activeMoveFreeSlopeLanding = false;
            ClearPendingStepCost();
            PublishSettledStep();
            Action_StepTaken_Late_Invoke();
            return;
        }

        UpdateWaterBlocksForSwiftSwim();

        bool freeLandingForThisMove = activeMoveFreeSlopeLanding;
        activeMoveFreeSlopeLanding = false;

        bool standingOnSlope = standingInfo.blockType == BlockType.Slope;
        if (standingOnSlope)
        {
            // Keep existing free slope traversal, but NEVER carry the
            // pending cost over to the following movement.
            hasSlopeGlided = true;
            isSlopeGliding = true;
            ClearPendingStepCost();
        }
        else
        {
            // A downhill glide into quicksand must be free even if the
            // temporary slope flag was cleared by an earlier physics update.
            bool downhillSlopeToQuicksand =
                TryGetBlockInfo(currentMoveStartBlock, out BlockInfo startInfo) &&
                startInfo.blockType == BlockType.Slope &&
                standingInfo.GetComponent<Block_Quicksand>() != null &&
                Vector3.Dot(
                    standingInfo.transform.position - currentMoveStartBlock.transform.position,
                    GetSlopeDownhillDirection(currentMoveStartBlock)) > 0.5f;

            bool useFreeLanding = pendingFreeLandingFromSlope || freeLandingForThisMove || downhillSlopeToQuicksand ||
                standingInfo.gameObject == prepaidLanding;
            pendingFreeLandingFromSlope = false;
            slopeLandingIsFree = false;

            if (!useFreeLanding)
            {
                bool standingInUnswimmableWater =
                    standingInfo.blockElement == BlockElement.Water &&
                    !PlayerHasSwimAbility();

                if (!standingInUnswimmableWater &&
                    DataManager.Instance.skinsInfo_Store.activeSkinType != SkinType.SourceBlock)
                {
                    int stepCost = ConsumePendingStepCost(standingInfo);
                    StatsRoot.stats.steps_Current -= stepCost;
                }
                else
                {
                    ClearPendingStepCost();
                }

                if (CeilingGrab.isCeilingGrabbing)
                    MapStatsGathered.ExistingInstance?.RecordCeilingStep();
            }
            else
            {
                ClearPendingStepCost();
            }

            hasSlopeGlided = false;
            isSlopeGliding = false;
        }

        if (StatsRoot.stats.steps_Current <= 0)
        {
            StatsRoot.stats.steps_Current = 0;
            blockMovementInputUntilReleased = true;

            // Roots and movement previews must see the UPDATED balance.
            PublishSettledStep();

            if (!zeroStepRespawnStarted)
            {
                zeroStepRespawnStarted = true;
                HandleZeroStepsAfterLanding();
            }
            else
            {
                Action_StepTaken_Late_Invoke();
            }
            return;
        }

        // Resolve hazards at the landing before another move can be chained.
        TryStartDrowning();
        PublishSettledStep();
        Action_StepTaken_Late_Invoke();
    }

    private void PublishSettledStep()
    {
        // Root activation is synchronous here, before any late callback
        // (such as IceGlide) is allowed to start another move.
        Action_StepSettledBeforeChaining?.Invoke();

        // Always refresh using the NEW step balance and the final root costs.
        UpdateAvailableMovementBlocks();
    }

    private void HandleZeroStepsAfterLanding()
    {
        Action_StepTaken_Late_Invoke();

        if (IsStandingOnCheckpoint())
        {
            zeroStepRespawnStarted = false;
            blockMovementInputUntilReleased = false;

            FillStepsToMax();
            UpdateAvailableMovementBlocks();
            return;
        }

        if (IsStandingOnGoal())
        {
            zeroStepRespawnStarted = false;
            blockMovementInputUntilReleased = false;
            return;
        }

        StartCoroutine(ResolveZeroStepsAfterPickup(GetPickupOnStandingBlock()));
    }
    private bool IsRespawnDelayingItemPickup(Interactable_Pickup pickup)
    {
        if (pickup == null)
            return false;

        return pickup.itemReceived == Items.Essence ||
               pickup.itemReceived == Items.Footprint ||
               pickup.itemReceived == Items.Skin;
    }
    private IEnumerator ResolveZeroStepsAfterPickup(Interactable_Pickup pickup)
    {
        // Let the landing's physics trigger start the pickup even if the
        // step event ran before the trigger callback.
        yield return new WaitForFixedUpdate();
        yield return null;

        float delay = zeroStepRespawnDelay;
        if (PopUpManager.Instance.ability_Active || (pickup != null && pickup.abilityReceived != Abilities.None))
            delay += abilityRespawnExtraDelay;
        else if (Anims.IsPickupAnimationPending || IsRespawnDelayingItemPickup(pickup))
            delay = Mathf.Max(0f, delay - pickupRespawnDelayReduction);

        while (Anims.IsPickupAnimationPending || PopUpManager.Instance.ability_Active || delay > 0f)
        {
            yield return null;
            if (!Anims.IsPickupAnimationPending && !PopUpManager.Instance.ability_Active)
                delay -= Time.deltaTime;
        }

        if (StatsRoot.stats.steps_Current > 0 || IsStandingOnCheckpoint() || IsStandingOnGoal())
        {
            zeroStepRespawnStarted = false;
            blockMovementInputUntilReleased = false;
            yield break;
        }

        RespawnPlayer(stepsExhausted: true);
    }
    private bool IsStandingOnCheckpoint()
    {
        return blockStandingOn != null &&
               blockStandingOn.GetComponent<Block_Checkpoint>() != null;
    }

    private void FillStepsToMax()
    {
        if (StatsRoot.stats == null)
            return;

        StatsRoot.RestoreMissingSteps();

        if (StepsHUD.Instance != null)
            StepsHUD.Instance.stepCounter = StatsRoot.stats.steps_Current;
    }
    private Interactable_Pickup GetPickupAtPlayerPosition()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            0.45f,
            ~0,
            QueryTriggerInteraction.Collide
        );

        foreach (Collider hit in hits)
        {
            Interactable_Pickup pickup = hit.GetComponentInParent<Interactable_Pickup>();

            if (pickup != null)
                return pickup;
        }

        return null;
    }
    private Interactable_Pickup GetPickupOnStandingBlock()
    {
        Collider[] hits = Physics.OverlapSphere(
            transform.position,
            0.45f,
            ~0,
            QueryTriggerInteraction.Collide
        );

        foreach (Collider hit in hits)
        {
            Interactable_Pickup pickup = hit.GetComponentInParent<Interactable_Pickup>();

            if (pickup != null)
                return pickup;
        }

        return null;
    }

    private bool IsStandingOnGoal()
    {
        Interactable_Pickup pickup = GetPickupOnStandingBlock();

        return pickup != null && pickup.goal;
    }

    private bool IsStandingOnRespawnDelayingPickup()
    {
        Interactable_Pickup pickup = GetPickupOnStandingBlock();

        if (pickup == null)
            return false;

        if (pickup.goal)
            return false;

        return IsRespawnDelayingItemPickup(pickup);
    }

    #endregion

    #region Drowning

    IEnumerator StartDrowning()
    {
        PlayerManager.Instance.PauseMovement();

        ResetGrapplingHookMovementState();

        yield return new WaitForSeconds(0.15f);

        Player_Animations.Instance.Trigger_DrowningAnimation();

        yield return new WaitForSeconds(2.35f);

        RespawnPlayer();
    }
    IEnumerator StartSlopeFalling()
    {
        if (isSlopeFalling)
            yield break;

        isSlopeFalling = true;
        PlayerManager.Instance.PauseMovement();

        //yield return new WaitForSeconds(0.1f);

        Player_Animations.Instance.Trigger_SlopeFallingAnimation();

        yield return new WaitForSeconds(2f);

        PlayerManager.Instance.UnpauseMovement();
        isSlopeFalling = false;
    }
    IEnumerator StartSlopeFalling_MoveOption(MoveOptions moveOption, float movementSpeed)
    {
        if (isPlayingSlopeFallAnimation)
            yield break;

        isPlayingSlopeFallAnimation = true;
        PlayerManager.Instance.PauseGame();

        //yield return new WaitForSeconds(0.1f);

        Player_Animations.Instance.Trigger_SlopeFallingAnimation();

        yield return new WaitForSeconds(2f);

        PlayerManager.Instance.UnpauseGame();

        pendingSlopeFallAfterUphillAttempt = false;
        isPlayingSlopeFallAnimation = false;

        if (moveOption != null && moveOption.targetBlock != null)
            PerformMovement(moveOption, MovementStates.Moving, movementSpeed);
    }

    IEnumerator StartSlopeFalling_Position(Vector3 targetPos, float movementSpeed)
    {
        if (isPlayingSlopeFallAnimation)
            yield break;

        isPlayingSlopeFallAnimation = true;
        PlayerManager.Instance.PauseGame();

        //yield return new WaitForSeconds(0.1f);

        Player_Animations.Instance.Trigger_SlopeFallingAnimation();

        yield return new WaitForSeconds(2f);

        PlayerManager.Instance.UnpauseGame();

        pendingSlopeFallAfterUphillAttempt = false;
        isPlayingSlopeFallAnimation = false;

        PerformMovement(targetPos, movementSpeed);
    }

    #endregion

    #region Other
    void CancelSlopeIfFalling()
    {
        if (movementStates == MovementStates.Falling && (isSlopeGliding || hasSlopeGlided))
        {
            isSlopeGliding = false;
            hasSlopeGlided = false;

            slopeLandingIsFree = false;
            pendingFreeLandingFromSlope = false;
        }
    }

    private void RespawnAfterUnaffordableMove()
    {
        RespawnPlayer(stepsExhausted: StatsRoot.stats.steps_Current <= 0);
    }

    public void RespawnPlayer()
    {
        RespawnPlayer(stepsExhausted: false);
    }

    private void RespawnPlayer(bool stepsExhausted)
    {
        // Guard SYNCHRONOUSLY, before starting a coroutine. Multiple input,
        // SFX, drowning or step callbacks can request respawn in one frame.
        var map = Map;
        if (isRespawning || !map)
            return;

        isRespawning = true;

        if (isRespawningFirstTime)
        {
            Player_Statistics_Manager.Active?.RecordRespawn(stepsExhausted);
            MapStatsGathered.ExistingInstance?.RecordRespawn();
        }

        // A respawn interrupts even an unfinished SwiftSwim segment.
        // Reset the external effect once rather than leaving its hull on.
        FinishSwiftSwimEffectIfNeeded();

        // Capture the last checkpoint at the instant respawn was requested.
        // MapManager owns checkpoint updates; Movement must not replace this
        // with its previousPosition or the most recently stood-on tile.
        Vector3 checkpointPosition = map.playerStartPos;
        int facingOffset = !isRespawningFirstTime && map.HasPortalHubSpawn ? 0 : 180;
        Quaternion checkpointRotation = GetRespawnPlayerDirection(0, facingOffset, 0);

        // Cancel any movement, falling/ability and delayed zero-step coroutines
        // BEFORE the teleport. Otherwise an older Move() can write a more
        // recent position AFTER Resetplayer has placed us at the checkpoint.
        ++movementTransactionSerial;
        StopAllCoroutines();
        teleportRoutine = null;
        IsTeleporting = false;
        isMoving = false;
        if (IsClimbingLadder)
            Anims.SetLadderAnimation(false);
        isMovingOnLadder_Up = false;
        isMovingOnLadder_Down = false;
        activeMoveFreeSlopeLanding = false;
        currentMoveStartBlock = null;
        currentMoveTargetBlock = null;
        isDashing = false;
        isJumping = false;
        isGrapplingHooking = false;
        isIceGliding = false;
        isSwiftSwim = false;
        performGrapplingHooking = false;

        elevatorBeingFollowed = null;
        elevatorOffset = Vector3.zero;
        StopFollowingCubeBlock();
        ClearFallingCarrierBlock();

        suppressDarkeningWhileChaining = false;
        pendingDarkeningRefreshAfterChain = false;
        lastMovementVisualActivityTime = Time.unscaledTime;

        if (StepsHUD.Instance != null && StatsRoot != null && StatsRoot.stats != null)
            StepsHUD.Instance.stepCounter = StatsRoot.stats.steps_Current;

        StartCoroutine(Resetplayer(0.01f, checkpointPosition, checkpointRotation));
    }

    private IEnumerator Resetplayer(float waitTime, Vector3 checkpointPosition, Quaternion checkpointRotation)
    {
        zeroStepRespawnStarted = false;
        // If physical movement is still held, do not start another move after
        // the reset. The input handlers will clear their pressed states below.
        blockMovementInputUntilReleased = true;

        Inputs.forward_isPressed = false;
        Inputs.back_isPressed = false;
        Inputs.left_isPressed = false;
        Inputs.right_isPressed = false;
        Inputs.up_isPressed = false;
        Inputs.down_isPressed = false;
        pendingFreeLandingFromSlope = false;
        ClearPendingStepCost();
        ClearAllSwiftSwimPreviewCosts();

        Inputs.forward_isHold = false;
        Inputs.back_isHold = false;
        Inputs.left_isHold = false;
        Inputs.right_isHold = false;

        Inputs.cameraX_isPressed = false;
        Inputs.cameraY_isPressed = false;

        isSlopeGliding = false;
        hasSlopeGlided = false;
        slopeLandingIsFree = false;
        lastIceGlideDirection = Vector3.zero;

        slopeAutoExitInProgress = false;
        slopeAutoExitSourceBlock = null;
        slopeAutoExitTargetPos = Vector3.zero;

        isAscending = false;
        isDescending = false;
        PlayerCameraOcclusionController.Instance.CameraZoom(false);

        StopFollowingCubeBlock();
        ClearFallingCarrierBlock();
        SetMovementState(MovementStates.Moving);

        if (!SFX_Respawn.Instance.isRespawning)
            RespawnPlayerByHolding_Action();

        RespawnPlayerEarly_Action();

        yield return new WaitForSeconds(waitTime);

        transform.position = checkpointPosition;
        PM.playerBody.transform.SetPositionAndRotation(checkpointPosition, checkpointRotation);
        PM.playerBody.transform.SetLocalPositionAndRotation(
            new Vector3(PM.playerBody.transform.localPosition.x, Player_BodyHeight.Instance.height_Normal, PM.playerBody.transform.localPosition.z),
            PM.playerBody.transform.localRotation);

        CeilingGrab.ResetCeilingGrab();

        // The first reset places the player at the starting checkpoint during scene load.
        if (isRespawningFirstTime)
            SFX_Respawn.Instance.PlayRespawnSound();

        yield return new WaitForSeconds(waitTime);

        int stepsBeforeRefill = Mathf.Max(0, StatsRoot.stats.steps_Current);
        StatsRoot.RefillStepsToMax();
        Player_Statistics_Manager.Active?.RecordStepRefill(StatsRoot.stats.steps_Current - stepsBeforeRefill);
        Cam.SetRespawnCameraRotation();
        RespawnPlayer_Action();

        yield return new WaitForSeconds(waitTime * 30f);

        // PlayerManager selects the HUB spawn point after save data is loaded.
        // The initial respawn may have captured the old position before that.
        if (!isRespawningFirstTime && Map.levelName == LevelNames.HUB)
            checkpointPosition = Map.playerStartPos;

        // Explicitly enforce the checkpoint again, before publishing
        // respawn completion; no older coroutine can move the root now.
        transform.position = checkpointPosition;
        previousPosition = checkpointPosition;
        elevatorBeingFollowed = null;
        elevatorOffset = Vector3.zero;
        lastFollowedElevatorPosition = checkpointPosition;
        elevatorRefreshAccumulatedDistance = 0f;

        SetMovementState(MovementStates.Still);
        RespawnPlayerLate_Action();

        bool keepPauseMenuOpen = PauseMenuManager.Instance != null &&
            PauseMenuManager.Instance.isActive;

        isRespawning = false;
        isDrowning = false;
        isSlopeFalling = false;
        pendingSlopeFallAfterUphillAttempt = false;
        isPlayingSlopeFallAnimation = false;
        isRespawningFirstTime = true;

        // No StopAllCoroutines here: the preceding cancellation occurred at
        // respawn entry. Finishing the reset must not cancel a new operation.
        if (keepPauseMenuOpen)
            PlayerManager.Instance.PauseGame();
        else
            PlayerManager.Instance.UnpauseGame();

        PlayerManager.Instance.UnpauseMovement();
        UpdateAvailableMovementBlocks();
    }

    public Quaternion GetRespawnPlayerDirection(int corr_X, int corr_Y, int corr_Z)
    {
        switch (Map.playerStartRot)
        {
            case MovementDirection.None:
            case MovementDirection.Forward:
                return Quaternion.Euler(0 + corr_X, 0 + corr_Y, 0 + corr_Z);

            case MovementDirection.Backward:
                return Quaternion.Euler(0 + corr_X, 180 + corr_Y, 0 + corr_Z);

            case MovementDirection.Left:
                return Quaternion.Euler(0 + corr_X, -90 + corr_Y, 0 + corr_Z);

            case MovementDirection.Right:
                return Quaternion.Euler(0 + corr_X, 90 + corr_Y, 0 + corr_Z);

            default:
                return Quaternion.Euler(0 + corr_X, 0 + corr_Y, 0 + corr_Z);
        }
    }

    void CheckIfSwimming()
    {
        if (!swiftSwimEffectIsActive && TryGetStandingInfo(out BlockInfo info) &&
            info.blockElement == BlockElement.Water &&
            PlayerHasSwimAbility())
        {
            MapStatsGathered.ExistingInstance?.RecordSwimStep();
        }
    }

    public void SetMovementState(MovementStates state)
    {
        movementStates = state;
    }

    public MovementStates GetMovementState()
    {
        return movementStates;
    }

    #endregion

    #region Actions

    public void Action_StepTaken_Early_Invoke()
    {
        Action_StepTaken_Early?.Invoke();
    }

    public void Action_StepTaken_Invoke()
    {
        Action_StepTaken?.Invoke();
    }

    public void Action_StepTaken_Late_Invoke()
    {
        Action_StepTaken_Late?.Invoke();
    }

    public void Action_BodyRotated_Invoke()
    {
        Action_BodyRotated?.Invoke();
    }

    public void Action_isSwitchingBlocks_Invoke()
    {
        Action_isSwitchingBlocks?.Invoke();
    }

    public void Action_LandedFromFalling_Invoke()
    {
        Action_LandedFromFalling?.Invoke();
    }

    public void RespawnPlayerByHolding_Action()
    {
        Action_RespawnPlayerByHolding?.Invoke();
    }

    public void RespawnPlayerEarly_Action()
    {
        Action_RespawnPlayerEarly?.Invoke();
    }

    public void RespawnPlayer_Action()
    {
        Action_RespawnPlayer?.Invoke();
    }

    public void RespawnPlayerLate_Action()
    {
        Action_RespawnPlayerLate?.Invoke();
    }

    public void RespawnToSavePos_Action()
    {
        // ResetDarkenColor removes the preview from the set.
        previewsToReset.AddRange(visibleBlockPreviews);
        foreach (BlockInfo block in previewsToReset)
        {
            if (block && block.isActiveAndEnabled)
                block.ResetDarkenColor();
        }
        previewsToReset.Clear();
        Action_RespawnToSavePos?.Invoke();
    }

    public void Action_isDashing_Finished_Invoke()
    {
        Action_isDashing_Finished?.Invoke();
    }

    public void Action_isJumping_Finished_Invoke()
    {
        Action_isJumping_Finished?.Invoke();
    }

    public void Action_isAscending_Finished_Invoke()
    {
        Action_isAscending_Finished?.Invoke();
    }

    public void Action_isDescending_Finished_Invoke()
    {
        Action_isDescending_Finished?.Invoke();
    }

    public void Action_isGrapplingHooking_Invoke()
    {
        Action_isGrapplingHooking?.Invoke();
    }

    public void Action_PickupAnimation_Complete_Invoke()
    {
        Action_PickupAnimation_Complete?.Invoke();
    }

    #endregion
}

[Serializable]
public class MoveOptions
{
    public bool canMoveTo;
    public GameObject targetBlock;
}

public enum RaycastHitObjects
{
    None,
    BlockInfo,
    Other,
    Ladder,
    LadderBlocker,
    Fence,
}

public enum MovementStates
{
    Still,
    Moving,
    Falling,
    Ability
}

public enum MovementDirection
{
    None,
    Forward,
    Backward,
    Left,
    Right
}
