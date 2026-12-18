using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player_MushroomCircle : Singleton<Player_MushroomCircle>
{
    public static event Action Action_StartMushroomCircle;
    public static event Action Action_EndMushroomCircle;
    public static event Action Action_UpdateMushroomCircle;

    int freeStepCost_Max = 3;

    public int freeStepsCounter;

    public bool activeMushroomCircle;


    //--------------------


    private void OnEnable()
    {
        Movement.Action_StepTaken_Late += CheckForMushroomCircle;
        Movement.Action_RespawnPlayer += ResetMushroomCircle;
    }
    private void OnDisable()
    {
        Movement.Action_StepTaken_Late -= CheckForMushroomCircle;
        Movement.Action_RespawnPlayer -= ResetMushroomCircle;
    }


    //--------------------


    void CheckForMushroomCircle()
    {
        Movement movement = Movement.Instance;
        GameObject standingOn = movement.blockStandingOn;
        if (standingOn && standingOn.TryGetComponent(out BlockInfo block) && block.blockElement == BlockElement.MushroomCircle)
        {
            freeStepsCounter = freeStepCost_Max;
            activeMushroomCircle = true;
            movement.RefreshVisibleBlockCosts();
            Action_StartMushroomCircle?.Invoke();
        }
        else
        {
            //Update FreeStep Counter
            if (freeStepsCounter > 1)
            {
                freeStepsCounter -= 1;
                movement.RefreshVisibleBlockCosts();
                Action_UpdateMushroomCircle?.Invoke();
            }
            else
            {
                ResetMushroomCircle();
            }
        }

    }


    //--------------------


    void ResetMushroomCircle()
    {
        if (!activeMushroomCircle && freeStepsCounter <= 0)
            return;

        freeStepsCounter = 0;
        activeMushroomCircle = false;
        Movement.ExistingInstance?.RefreshVisibleBlockCosts();
        Action_EndMushroomCircle?.Invoke();
    }
}
