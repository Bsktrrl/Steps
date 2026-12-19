using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class CutSceneManager : Singleton<CutSceneManager>
{
    public List<CutScenes> cutScenesList = new List<CutScenes>();


    public void StartCutscene(CutscenesTriggerPoints trigger)
    {
        //Perform the cutscene in its entirity, based on the order of segments
        //Don't start a new segment before the last is finished and/or the player continues from a dialogue segment

        //For scripts to run a function, use "onActivate?.Invoke();"
    }
}

[Serializable]
public class CutScenes
{
    public CutscenesTriggerPoints TriggerPoint_ToStartCutscene;
    public TextAsset cutsceneDocument_ToUseInCutscene;

    public List<GameObject> moveableEntitiesInCutScene;

    public List<CutSceneSegment> cutsceneSegmentList = new List<CutSceneSegment>();
}

[Serializable]
public class CutSceneSegment
{
    [Header("Camera")]
    public CutSceneCameraMovement cutSceneCameraMovement;

    [Header("Movement")]
    List<CharacterMovement> characterMovementList = new List<CharacterMovement>();

    [Header("Dialogue")]
    public CutsceneDialogue cutsceneDialogue;

    [Header("Script")]
    public List<FunctionCall> functionCall_List = new List<FunctionCall>();
}

[Serializable]
public class CutSceneCameraMovement
{
    public float waitTime_Camera;
    public bool startCameraPosRotFromLast;
    public float cameraSpeed;
    public CutSceneCamera cutsceneCameraStart;
    public CutSceneCamera cutsceneCameraEnd;
}

[Serializable]
public class CutSceneCamera
{
    public Vector3 cameraPos;
    public Vector3 cameraRot;
}

[Serializable]
public class CharacterMovement
{
    public int moveableEntity;
    public float waitTime_Movement;
    public Vector3 spawnLocation;
    public CharacterMovementDirections characterMovement;
    public CharacterTurnDirections characterTurn;
}

[Serializable]
public class CutsceneDialogue
{
    public float waitTime_Dialogue;
    public int dialogueSegmentNo;
}

[Serializable]
public class FunctionCall
{
    public float waitTime_Script;
    public UnityEvent functionToActivate = new UnityEvent();
}


public enum CharacterMovementDirections
{
    None,

    Forward,
    Backward,
    Left,
    Right,
}

public enum CharacterTurnDirections
{
    None,

    Forward,
    Backward,
    Left,
    Right,
}