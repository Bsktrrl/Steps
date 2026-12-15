using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NPCManager : Singleton<NPCManager>
{
    public static event Action Action_DialogueIsFinished;

    public CharatersData charatersData;


    //--------------------


    public void LoadData()
    {
        charatersData = DataManager.Instance.charatersData_Store ??= new CharatersData();
        charatersData.floriel_Data = EnsureNpcData(charatersData.floriel_Data);
        charatersData.granith_Data = EnsureNpcData(charatersData.granith_Data);
        charatersData.archie_Data = EnsureNpcData(charatersData.archie_Data);
        charatersData.aisa_Data = EnsureNpcData(charatersData.aisa_Data);
        charatersData.mossy_Data = EnsureNpcData(charatersData.mossy_Data);
        charatersData.larry_Data = EnsureNpcData(charatersData.larry_Data);
        charatersData.stepellier_Data = EnsureNpcData(charatersData.stepellier_Data);
    }

    private static NPCData EnsureNpcData(NPCData data)
    {
        data ??= new NPCData();
        data.dialogueStatList ??= new List<DialogueStat>();
        data.dialogueStatList.RemoveAll(stat => stat == null);
        return data;
    }

    public void SaveData()
    {
        if (charatersData == null)
            LoadData();

        DataManager.Instance.charatersData_Store = charatersData;

        DataPersistanceManager.instance.SaveGame();
    }


    //--------------------


    public void SetDialogueFinished(NPCs npc, int dialogueNumber)
    {
        if (charatersData == null)
            LoadData();

        switch (npc)
        {
            case NPCs.None:
                break;

            case NPCs.Floriel:
                switch (dialogueNumber)
                {
                    case 1:
                        if (charatersData != null && charatersData.floriel_Data != null)
                            charatersData.floriel_Data.level_1_DialogueFinished = true;
                        break;
                    case 2:
                        if (charatersData != null && charatersData.floriel_Data != null)
                            charatersData.floriel_Data.level_2_DialogueFinished = true;
                        break;
                    case 3:
                        if (charatersData != null && charatersData.floriel_Data != null)
                            charatersData.floriel_Data.level_3_DialogueFinished = true;
                        break;
                    case 4:
                        if (charatersData != null && charatersData.floriel_Data != null)
                            charatersData.floriel_Data.level_4_DialogueFinished = true;
                        break;
                    case 5:
                        if (charatersData != null && charatersData.floriel_Data != null)
                            charatersData.floriel_Data.level_5_DialogueFinished = true;
                        break;

                    default:
                        break;
                }
                break;
            case NPCs.Granith:
                switch (dialogueNumber)
                {
                    case 1:
                        if (charatersData != null && charatersData.granith_Data != null)
                            charatersData.granith_Data.level_1_DialogueFinished = true;
                        break;
                    case 2:
                        if (charatersData != null && charatersData.granith_Data != null)
                            charatersData.granith_Data.level_2_DialogueFinished = true;
                        break;
                    case 3:
                        if (charatersData != null && charatersData.granith_Data != null)
                            charatersData.granith_Data.level_3_DialogueFinished = true;
                        break;
                    case 4:
                        if (charatersData != null && charatersData.granith_Data != null)
                            charatersData.granith_Data.level_4_DialogueFinished = true;
                        break;
                    case 5:
                        if (charatersData != null && charatersData.granith_Data != null)
                            charatersData.granith_Data.level_5_DialogueFinished = true;
                        break;

                    default:
                        break;
                }
                break;
            case NPCs.Archie:
                switch (dialogueNumber)
                {
                    case 1:
                        if (charatersData != null && charatersData.archie_Data != null)
                            charatersData.archie_Data.level_1_DialogueFinished = true;
                        break;
                    case 2:
                        if (charatersData != null && charatersData.archie_Data != null)
                            charatersData.archie_Data.level_2_DialogueFinished = true;
                        break;
                    case 3:
                        if (charatersData != null && charatersData.archie_Data != null)
                            charatersData.archie_Data.level_3_DialogueFinished = true;
                        break;
                    case 4:
                        if (charatersData != null && charatersData.archie_Data != null)
                            charatersData.archie_Data.level_4_DialogueFinished = true;
                        break;
                    case 5:
                        if (charatersData != null && charatersData.archie_Data != null)
                            charatersData.archie_Data.level_5_DialogueFinished = true;
                        break;

                    default:
                        break;
                }
                break;
            case NPCs.Aisa:
                switch (dialogueNumber)
                {
                    case 1:
                        if (charatersData != null && charatersData.aisa_Data != null)
                            charatersData.aisa_Data.level_1_DialogueFinished = true;
                        break;
                    case 2:
                        if (charatersData != null && charatersData.aisa_Data != null)
                            charatersData.aisa_Data.level_2_DialogueFinished = true;
                        break;
                    case 3:
                        if (charatersData != null && charatersData.aisa_Data != null)
                            charatersData.aisa_Data.level_3_DialogueFinished = true;
                        break;
                    case 4:
                        if (charatersData != null && charatersData.aisa_Data != null)
                            charatersData.aisa_Data.level_4_DialogueFinished = true;
                        break;
                    case 5:
                        if (charatersData != null && charatersData.aisa_Data != null)
                            charatersData.aisa_Data.level_5_DialogueFinished = true;
                        break;

                    default:
                        break;
                }
                break;
            case NPCs.Mossy:
                switch (dialogueNumber)
                {
                    case 1:
                        if (charatersData != null && charatersData.mossy_Data != null)
                            charatersData.mossy_Data.level_1_DialogueFinished = true;
                        break;
                    case 2:
                        if (charatersData != null && charatersData.mossy_Data != null)
                            charatersData.mossy_Data.level_2_DialogueFinished = true;
                        break;
                    case 3:
                        if (charatersData != null && charatersData.mossy_Data != null)
                            charatersData.mossy_Data.level_3_DialogueFinished = true;
                        break;
                    case 4:
                        if (charatersData != null && charatersData.mossy_Data != null)
                            charatersData.mossy_Data.level_4_DialogueFinished = true;
                        break;
                    case 5:
                        if (charatersData != null && charatersData.mossy_Data != null)
                            charatersData.mossy_Data.level_5_DialogueFinished = true;
                        break;

                    default:
                        break;
                }
                break;
            case NPCs.Larry:
                switch (dialogueNumber)
                {
                    case 1:
                        if (charatersData != null && charatersData.larry_Data != null)
                            charatersData.larry_Data.level_1_DialogueFinished = true;
                        break;
                    case 2:
                        if (charatersData != null && charatersData.larry_Data != null)
                            charatersData.larry_Data.level_2_DialogueFinished = true;
                        break;
                    case 3:
                        if (charatersData != null && charatersData.larry_Data != null)
                            charatersData.larry_Data.level_3_DialogueFinished = true;
                        break;
                    case 4:
                        if (charatersData != null && charatersData.larry_Data != null)
                            charatersData.larry_Data.level_4_DialogueFinished = true;
                        break;
                    case 5:
                        if (charatersData != null && charatersData.larry_Data != null)
                            charatersData.larry_Data.level_5_DialogueFinished = true;
                        break;

                    default:
                        break;
                }
                break;
            case NPCs.Stepellier:
                switch (dialogueNumber)
                {
                    case 1:
                        if (charatersData != null && charatersData.stepellier_Data != null)
                            charatersData.stepellier_Data.level_1_DialogueFinished = true;
                        break;
                    case 2:
                        if (charatersData != null && charatersData.stepellier_Data != null)
                            charatersData.stepellier_Data.level_2_DialogueFinished = true;
                        break;
                    case 3:
                        if (charatersData != null && charatersData.stepellier_Data != null)
                            charatersData.stepellier_Data.level_3_DialogueFinished = true;
                        break;
                    case 4:
                        if (charatersData != null && charatersData.stepellier_Data != null)
                            charatersData.stepellier_Data.level_4_DialogueFinished = true;
                        break;
                    case 5:
                        if (charatersData != null && charatersData.stepellier_Data != null)
                            charatersData.stepellier_Data.level_5_DialogueFinished = true;
                        break;

                    default:
                        break;
                }
                break;

            default:
                break;
        }

        Action_DialogueIsFinished?.Invoke();

        CheckIfGettingHat();

        SaveData();
    }

    public void UpdateStatsGathered(int index, DialogueInfo dialogueInfo)
    {
        var segments = dialogueInfo?.dialogueSegments;
        if (segments == null || index < 0 || index >= segments.Count)
            return;

        var rewards = segments[index]?.statToGet;
        if (rewards == null || rewards.Count == 0)
            return;

        LoadData();

        foreach (DialogueStat reward in rewards)
        {
            if (reward == null || reward.value <= 0)
                continue;

            NPCData record = reward.character switch
            {
                NPCs.Floriel => charatersData.floriel_Data,
                NPCs.Granith => charatersData.granith_Data,
                NPCs.Archie => charatersData.archie_Data,
                NPCs.Aisa => charatersData.aisa_Data,
                NPCs.Mossy => charatersData.mossy_Data,
                NPCs.Larry => charatersData.larry_Data,
                NPCs.Stepellier => charatersData.stepellier_Data,
                _ => null
            };
            if (record == null)
                continue;

            List<DialogueStat> savedStats = record.dialogueStatList ??= new List<DialogueStat>();
            if (!savedStats.Exists(saved => saved?.character == reward.character && saved.value == reward.value))
                savedStats.Add(new DialogueStat { character = reward.character, value = reward.value });
        }
    }



    //--------------------


    public void CheckIfGettingHat()
    {
        //Floríel
        GetHat(DataManager.Instance.charatersData_Store.floriel_Data.level_5_DialogueFinished,
            DataManager.Instance.charatersData_Store.floriel_Data.endingValue,
            DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region1_Version,
            ref DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region1);

        //Archie
        GetHat(DataManager.Instance.charatersData_Store.archie_Data.level_5_DialogueFinished,
            DataManager.Instance.charatersData_Store.archie_Data.endingValue,
            DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region2_Version,
            ref DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region2);

        //Aisa
        GetHat(DataManager.Instance.charatersData_Store.aisa_Data.level_5_DialogueFinished,
            DataManager.Instance.charatersData_Store.aisa_Data.endingValue,
            DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region3_Version,
            ref DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region3);

        //Granith
        GetHat(DataManager.Instance.charatersData_Store.granith_Data.level_5_DialogueFinished,
            DataManager.Instance.charatersData_Store.granith_Data.endingValue,
            DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region4_Version,
            ref DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region4);

        //Mossy
        GetHat(DataManager.Instance.charatersData_Store.mossy_Data.level_5_DialogueFinished,
            DataManager.Instance.charatersData_Store.mossy_Data.endingValue,
            DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region5_Version,
            ref DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region5);

        //Larry
        GetHat(DataManager.Instance.charatersData_Store.larry_Data.level_5_DialogueFinished,
            DataManager.Instance.charatersData_Store.larry_Data.endingValue,
            DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region6_Version,
            ref DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region6);
    }
    void GetHat(bool requirement, int endingValue, bool hatVersion, ref WardrobeHatState wardrobeState)
    {
        //print("1. UpdateHats | WardrobeState: " + wardrobeState + " | DataManager" + DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region1.ToString());
        if (wardrobeState == WardrobeHatState.Available || wardrobeState == WardrobeHatState.Selected) return;

        if (requirement)
        {
            //print("2. UpdateHats | WardrobeState: " + wardrobeState + " | DataManager" + DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region1.ToString());

            if (endingValue >= 0)
            {
                hatVersion = true;
                wardrobeState = WardrobeHatState.Available;

                //print("3. UpdateHats | WardrobeState: " + wardrobeState + " | DataManager" + DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region1.ToString());
            }
            else
            {
                hatVersion = false;
                wardrobeState = WardrobeHatState.Available;

                //print("4. UpdateHats | WardrobeState: " + wardrobeState + " | DataManager" + DataManager.Instance.skinsInfo_Store.skinHatInfo.hat_Region1.ToString());
            }


        }
    }
}

[Serializable]
public class CharatersData
{
    [Header("Characters")]
    public NPCData floriel_Data;
    public NPCData granith_Data;
    public NPCData archie_Data;
    public NPCData aisa_Data;
    public NPCData mossy_Data;
    public NPCData larry_Data;

    public NPCData stepellier_Data;
}

[Serializable]
public class NPCData
{
    [Header("Level dialogue completions")]
    public bool level_1_DialogueFinished;
    public bool level_2_DialogueFinished;
    public bool level_3_DialogueFinished;
    public bool level_4_DialogueFinished;
    public bool level_5_DialogueFinished;

    [Header("Ending Value")]
    public int endingValue;

    [Header("Stats Aquired To Start Dialogue")]
    public List<DialogueStat> dialogueStatList = new List<DialogueStat>();
}
