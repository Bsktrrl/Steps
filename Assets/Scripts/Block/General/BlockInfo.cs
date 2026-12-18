using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BlockInfo : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private const float CheckerTint = 0.92f;
    private static readonly List<Material> materialSlots = new List<Material>(1);
    private static MaterialPropertyBlock temporaryHighlight;
    private static readonly HashSet<BlockInfo> enabledBlocks = new HashSet<BlockInfo>();

    [Header("Stats")]
    public BlockType blockType;
    public BlockElement blockElement;

    [HideInInspector] public int movementCost_Temp;
    [HideInInspector] public int movementCost_Temp_Base;

    [HideInInspector] public bool movementCost_OverrideActive;
    [HideInInspector] public int movementCost_OverrideValue;

    [HideInInspector] public bool movementCost_DisplayOverrideActive;
    [HideInInspector] public int movementCost_DisplayOverrideValue;

    public int movementCost;
    public float movementSpeed;

    private Block_Water water;
    private Block_Quicksand quicksand;
    private bool waterUsesCheckpointStats;

    private bool UsesWaterMovementStats => water && water.isActiveAndEnabled && !waterUsesCheckpointStats;

    public MovementStates movementState;

    [Header("StepCost Color")]
    public Color stepCostText_Color;
    public Color stepCostText_ColorUnder;

    [Header("Starting Position")]
    [HideInInspector] public Vector3 startPos;

    [Header("Material Rendering")]
    List<Renderer> objectRenderers = new List<Renderer>();
    [HideInInspector] public List<MaterialPropertyBlock> propertyBlocks = new List<MaterialPropertyBlock>();

    [HideInInspector] public bool colorTint_isActive;
    bool color_isAboutToBeDarkened;
    float previewOpacity = 1f;

    [HideInInspector] public float tintValue = 0.95f;

    [HideInInspector] NumberDisplay numberDisplay;
    private bool numberDisplayResolved;

    bool finishedSetup;

    [HideInInspector] public bool blockIsDark;

    public Vector3Int GridPosition => Vector3Int.RoundToInt(transform.position);

    // Root cost is independent of short-lived preview and ability overrides.
    // An owner set also prevents one RootBlock from clearing another's roots.
    private HashSet<Block_Root> rootMovementCostSources;

    public bool HasRootMovementCostSource(Block_Root source)
    {
        return source != null && rootMovementCostSources?.Contains(source) == true;
    }

    public bool HasRootMovementCostOverride()
    {
        return rootMovementCostSources != null && rootMovementCostSources.Count > 0;
    }

    public void AddRootMovementCostSource(Block_Root source)
    {
        if (source == null || !(rootMovementCostSources ??= new HashSet<Block_Root>()).Add(source))
            return;

        RefreshStepCostDisplay();
    }

    public void RemoveRootMovementCostSource(Block_Root source)
    {
        if (source == null || rootMovementCostSources?.Remove(source) != true)
            return;

        RefreshStepCostDisplay();
    }



    //--------------------


    private void Awake()
    {
        startPos = transform.position;
        TryGetComponent(out water);
        TryGetComponent(out quicksand);
        waterUsesCheckpointStats = water && TryGetComponent<Block_Checkpoint>(out _);
    }
    private void Start()
    {
        tintValue = CheckerTint;
        //tintValue = 0.4f;

        movementCost_Temp_Base = movementCost;
        movementCost_Temp = movementCost_Temp_Base;

        SetObjectRenderer();

        //ResetDarkenColor();
        TintBlock_CheckerPattern();

        finishedSetup = true;

        blockIsDark = false;
    }

    public float GetMovementSpeed()
    {
        if (UsesWaterMovementStats)
            return PlayerHasFlippers() ? 6f : 2.75f;

        if (blockElement != BlockElement.Quicksand && !quicksand)
            return movementSpeed;

        Player_Quicksand playerQuicksand = Player_Quicksand.Instance;
        int stage = playerQuicksand && playerQuicksand.isInQuicksand
            ? Mathf.Clamp(playerQuicksand.quicksandCounter, 0, 5)
            : 0;
        return movementSpeed * (1f - 0.14f * stage);
    }


    //--------------------


    private void OnEnable()
    {
        if (enabledBlocks.Add(this) && enabledBlocks.Count == 1)
            Movement.Action_RespawnPlayer += ResetEnabledBlocks;
    }

    private void OnDisable()
    {
        if (enabledBlocks.Remove(this) && enabledBlocks.Count == 0)
            Movement.Action_RespawnPlayer -= ResetEnabledBlocks;
    }

    private static void ResetEnabledBlocks()
    {
        foreach (BlockInfo block in enabledBlocks)
            block.ResetBlock();
    }


    //--------------------


    void SetObjectRenderer()
    {
        //Set objectRenderers
        Transform blockTransform = transform;
        int childCount = blockTransform.childCount;
        for (int i = 0; i < childCount; i++)
        {
            if (blockTransform.GetChild(i).TryGetComponent(out MeshRenderer childRenderer))
            {
                objectRenderers.Add(childRenderer);
            }
        }
    }
    void SetPropertyBlock()
    {
        BlockManager manager = BlockManager.ExistingInstance;
        // Teleporter renderers can receive their own tint after this block starts.
        if (manager && (manager.gameObject.scene != gameObject.scene || TryGetComponent<Block_Teleport>(out _)))
            manager = null;

        Color tint = ResetBlockColorTint();
        for (int i = 0; i < objectRenderers.Count; i++)
        {
            Renderer renderer = objectRenderers[i];
            if (manager && TryApplySharedTerrainTint(renderer, manager, tint))
            {
                // A null entry uses its shared tint when the highlight is cleared.
                propertyBlocks.Add(null);
                continue;
            }

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            propertyBlocks.Add(block);
        }
    }

    private static bool TryApplySharedTerrainTint(Renderer renderer, BlockManager manager, Color tint)
    {
        if (renderer.HasPropertyBlock())
            return false;

        renderer.GetSharedMaterials(materialSlots);
        if (materialSlots.Count == 0)
            return false;

        // A renderer-wide tint applies to every slot, so validate them all before replacing any.
        for (int i = 0; i < materialSlots.Count; i++)
        {
            Material material = materialSlots[i];
            if (!material || !material.HasColor(BaseColorId))
            {
                materialSlots.Clear();
                return false;
            }
        }

        for (int i = 0; i < materialSlots.Count; i++)
            materialSlots[i] = manager.GetTerrainTint(materialSlots[i], BaseColorId, tint);

        if (materialSlots.Count == 1)
            renderer.sharedMaterial = materialSlots[0];
        else
            renderer.SetSharedMaterials(materialSlots);

        materialSlots.Clear();
        return true;
    }

    internal static void ApplyEnclosedCubeTints(Transform[] cubes, UnityEngine.SceneManagement.Scene scene)
    {
        BlockManager manager = BlockManager.ExistingInstance;
        if (manager && manager.gameObject.scene != scene)
            manager = null;

        MaterialPropertyBlock properties = null;
        foreach (Transform cube in cubes)
        {
            if (!cube)
                continue;

            Color tint = IsCheckerTinted(cube.position) ? Color.white * CheckerTint : Color.white;
            for (int i = 0; i < cube.childCount; i++)
            {
                if (!cube.GetChild(i).TryGetComponent(out MeshRenderer renderer) ||
                    (manager && TryApplySharedTerrainTint(renderer, manager, tint)))
                    continue;

                properties ??= new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                properties.SetColor(BaseColorId, tint);
                renderer.SetPropertyBlock(properties);
            }
        }
    }

    //--------------------


    void CheckDarkeningWhenPlayerIsOnElevator()
    {
        //if (blockIsDark)
        //{
        //    if (Movement.Instance.blockStandingOn)
        //    {
        //        if (Movement.Instance.blockStandingOn.GetComponent<Block_Elevator>()
        //        || Movement.Instance.blockStandingOn.GetComponent<Block_Elevator_StepOn>())
        //        {
        //            if ((gameObject == PlayerManager.Instance.block_Vertical_InFront.block && PlayerManager.Instance.canMove_Forward)
        //                || (gameObject == PlayerManager.Instance.block_Vertical_InBack.block && PlayerManager.Instance.canMove_Back)
        //                || (gameObject == PlayerManager.Instance.block_Vertical_ToTheLeft.block && PlayerManager.Instance.canMove_Left)
        //                || (gameObject == PlayerManager.Instance.block_Vertical_ToTheRight.block && PlayerManager.Instance.canMove_Right))
        //            {
        //                //SetDarkenColors();
        //            }
        //            else if ((gameObject == Player_Jumping.Instance.jumpTarget_Forward && Player_Jumping.Instance.canJump_Forward)
        //                     || (gameObject == Player_Jumping.Instance.jumpTarget_Back && Player_Jumping.Instance.canJump_Back)
        //                     || (gameObject == Player_Jumping.Instance.jumpTarget_Left && Player_Jumping.Instance.canJump_Left)
        //                     || (gameObject == Player_Jumping.Instance.jumpTarget_Right && Player_Jumping.Instance.canJump_Right))
        //            {
        //                //SetDarkenColors();
        //            }
        //            else
        //            {
        //                ResetDarkenColor();
        //            }
        //        }
        //    }
        //}
    }


    //--------------------


    public void SetDarkenColors()
    {
        if (blockIsDark) return;

        ApplyTemporaryMovementCostModifiers();

        Movement movement = Movement.ExistingInstance;
        previewOpacity = movement ? movement.RegisterBlockPreview(this) : 1f;
        color_isAboutToBeDarkened = true;
        UpdateBlock_Darken();
        color_isAboutToBeDarkened = false;
    }

    public void ResetDarkenColor()
    {
        if (!blockIsDark) return;

        Movement movement = Movement.ExistingInstance;
        if (movement)
            movement.UnregisterBlockPreview(this);
        ResetTemporaryMovementCostModifiers();

        Color restoredColor = ResetBlockColorTint();
        for (int i = 0; i < propertyBlocks.Count; i++)
        {
            MaterialPropertyBlock properties = propertyBlocks[i];
            properties?.SetColor(BaseColorId, restoredColor);
            objectRenderers[i].SetPropertyBlock(properties);
        }

        if (numberDisplay)
        {
            numberDisplay.HideNumber();
        }

        blockIsDark = false;
    }


    //--------------------


    void TintBlock_CheckerPattern()
    {
        colorTint_isActive = IsCheckerTinted(transform.position);

        SetPropertyBlock();
        UpdateBlock_Darken();
    }

    private static bool IsCheckerTinted(Vector3 position)
    {
        return (Mathf.RoundToInt(position.x) + Mathf.RoundToInt(position.z)) % 2 == 0;
    }
    void UpdateBlock_Darken()
    {
        if (blockIsDark) return;

        ApplyPreviewTint(GetBlockColorTint());

        if (TryGetComponent(out Block_Snow snow))
        {
            snow.ChangeStepCounterPosition();
        }

        if (finishedSetup)
        {
            // The number prefab starts hidden, so only find it when this block needs a preview.
            if (!numberDisplayResolved)
            {
                numberDisplay = GetComponentInChildren<NumberDisplay>();
                numberDisplayResolved = true;
            }

            if (numberDisplay)
            {
                numberDisplay.SetPreviewOpacity(previewOpacity);
                numberDisplay.ShowNumber();
            }
        }

        blockIsDark = true;
    }

    internal void SetPreviewOpacity(float opacity)
    {
        previewOpacity = opacity;
        ApplyPreviewTint(GetPreviewTint());
        if (numberDisplay)
            numberDisplay.SetPreviewOpacity(opacity);
    }

    private void ApplyPreviewTint(Color finalColor)
    {
        for (int i = 0; i < propertyBlocks.Count; i++)
        {
            MaterialPropertyBlock properties = propertyBlocks[i];
            if (properties == null)
            {
                if (!color_isAboutToBeDarkened && !blockIsDark)
                    continue;
                properties = temporaryHighlight ??= new MaterialPropertyBlock();
            }
            properties.SetColor(BaseColorId, finalColor);
            objectRenderers[i].SetPropertyBlock(properties);
        }
    }

    public Color GetBlockColorTint()
    {
        return color_isAboutToBeDarkened ? GetPreviewTint() : ResetBlockColorTint();
    }

    private Color GetPreviewTint()
    {
        Color normalColor = ResetBlockColorTint();
        return Color.Lerp(normalColor, normalColor * BlockManager.Instance.materialDarkeningValue, previewOpacity);
    }
    Color ResetBlockColorTint()
    {
        if (colorTint_isActive)
        {
            return Color.white * tintValue;
        }
        else
        {
            return Color.white;
        }
    }


    //--------------------


    public Vector3 GetFacingDirection()
    {
        return transform.TransformDirection(Vector3.left); // local -X
    }


    //--------------------


    public bool HasMushroomCircleBuff()
    {
        return Player_MushroomCircle.ExistingInstance is { activeMushroomCircle: true };
    }

    public int GetCurrentStepCostModifier()
    {
        int modifier = 0;

        // Mud increases cost by +1
        if (Player_Mud.ExistingInstance?.isInMud == true)
        {
            modifier += 1;
        }

        // MushroomCircle reduces cost by -1
        if (HasMushroomCircleBuff())
        {
            modifier -= 1;
        }

        return modifier;
    }

    public int GetMovementCost_WithTemporaryEffects()
    {
        // Rooted destinations must remain free regardless of other temporary
        // cost overrides (e.g., SwiftSwim previews being rebuilt).
        if (HasRootMovementCostOverride())
            return 0;

        if (movementCost_OverrideActive)
        {
            return movementCost_OverrideValue;
        }

        // Quicksand uses the quicksand counter as the actual step cost,
        // not only as the displayed number.
        if (quicksand && Player_Quicksand.ExistingInstance is { isInQuicksand: true } playerQuicksand)
        {
            return playerQuicksand.quicksandCounter;
        }

        if (blockElement == BlockElement.Water && PlayerHasFlippers())
        {
            return 0;
        }

        // SwampWater makes reachable adjacent blocks cost 0.
        if (Player_SwampWater.ExistingInstance?.isInSwampWater == true)
        {
            return 0;
        }

        return movementCost_Temp_Base + GetCurrentStepCostModifier();
    }

    public int GetMovementCost_ForPlayerMove()
    {
        ApplyTemporaryMovementCostModifiers();
        return movementCost_Temp;
    }

    public int GetBaseMovementCostForPlayer()
    {
        if (HasRootMovementCostOverride())
            return 0;

        if (UsesWaterMovementStats)
            return PlayerHasFlippers() ? 0 : 2;

        return movementCost;
    }

    public void ApplyTemporaryMovementCostModifiers()
    {
        movementCost_Temp = GetMovementCost_WithTemporaryEffects();
    }

    public void ResetTemporaryMovementCostModifiers()
    {
        if (HasRootMovementCostOverride())
        {
            movementCost_Temp = 0;
            return;
        }

        if (movementCost_OverrideActive)
        {
            movementCost_Temp = movementCost_OverrideValue;
            return;
        }

        movementCost_Temp = movementCost_Temp_Base;
    }

    // Repairs a number that another movement preview hid while leaving the block marked dark.
    public void EnsureVisibleStepCostDisplay()
    {
        if (!finishedSetup || !blockIsDark || numberDisplay == null) return;
        if (!numberDisplay.IsNumberVisible)
            numberDisplay.ShowNumber();
    }

    public void RefreshStepCostDisplay()
    {
        if (!finishedSetup) return;

        ApplyTemporaryMovementCostModifiers();

        if (blockIsDark && numberDisplay != null)
        {
            numberDisplay.ShowNumber();
        }
    }
    public void SetBaseMovementCost(int newCost)
    {
        movementCost = newCost;
        movementCost_Temp_Base = newCost;
        movementCost_Temp = GetMovementCost_WithTemporaryEffects();
    }

    public void SetTemporaryMovementCostOverride(int newCost)
    {
        movementCost_OverrideActive = true;
        movementCost_OverrideValue = newCost;

        movementCost_Temp = HasRootMovementCostOverride() ? 0 : newCost;

        if (blockIsDark && numberDisplay != null)
        {
            numberDisplay.ShowNumber();
        }
    }

    public void ClearTemporaryMovementCostOverride()
    {
        movementCost_OverrideActive = false;
        movementCost_OverrideValue = 0;

        ApplyTemporaryMovementCostModifiers();

        if (blockIsDark && numberDisplay != null)
        {
            numberDisplay.ShowNumber();
        }
    }

    bool PlayerHasFlippers()
    {
        var stats = PlayerStats.ExistingInstance?.stats;
        return stats?.abilitiesGot_Temporary?.Flippers == true ||
               stats?.abilitiesGot_Permanent?.Flippers == true;
    }

    public int GetMovementCost_ForDisplay()
    {
        if (movementCost_DisplayOverrideActive)
            return movementCost_DisplayOverrideValue;

        ApplyTemporaryMovementCostModifiers();
        return movementCost_Temp;
    }

    public void SetDisplayMovementCostOverride(int newCost)
    {
        movementCost_DisplayOverrideActive = true;
        movementCost_DisplayOverrideValue = newCost;

        if (blockIsDark && numberDisplay != null)
        {
            numberDisplay.ShowNumber();
        }
    }

    public void ClearDisplayMovementCostOverride()
    {
        movementCost_DisplayOverrideActive = false;
        movementCost_DisplayOverrideValue = 0;

        if (blockIsDark && numberDisplay != null)
        {
            numberDisplay.ShowNumber();
        }
    }


    //--------------------


    void ResetBlock()
    {
        if (transform.position != startPos && !GetComponent<Block_SwitchTarget>())
        {
            transform.position = startPos;
        }
    }
}

[Serializable]
public class RootBlockLineInfo
{
    public GameObject block;
    public int originalMovemetCost;

    public BlockType blockType;
    public Vector3 facingDir;

    public bool stopContinuationFromThisBlock;

    public bool triggerTeleportEffectWhenRootActivates;
    public bool teleportEffectHasTriggered;
}
