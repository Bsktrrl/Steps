using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CutScenesTrigger : MonoBehaviour
{
    [SerializeField] CutscenesTriggerPoints cutscenesTriggerPoints;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !Player_CeilingGrab.Instance.isCeilingGrabbing && !Player_CeilingGrab.Instance.isCeilingRotation && DataManager.Instance.dataHasLoaded_Check)
        {
            CutSceneManager.Instance?.StartCutscene(cutscenesTriggerPoints);
        }
    }
}

public enum CutscenesTriggerPoints
{
    None,

    Tutorial_GlueplantShowcase,
    RegionCompletion_Rivergreen,
    RegionCompletion_Sandlands,
    RegionCompletion_Frostfields,
    RegionCompletion_Firevein,
    RegionCompletion_Witchmire,
    RegionCompletion_Mertalworks,

    Story_Floriel_Ending_Good,
    Story_Floriel_Ending_Bad,
    Story_Archie_Ending_Good,
    Story_Archie_Ending_Bad,
    Story_Aisa_Ending_Good,
    Story_Aisa_Ending_Bad,
    Story_Granith_Ending_Good,
    Story_Granith_Ending_Bad,
    Story_Mossy_Ending_Good,
    Story_Mossy_Ending_Bad,

    Ending_StepellierDefeated,

    Ending_PlayerSettle,
    HUB_Test = 1000,
    [InspectorName("First Scene Entry")] FirstSceneEntry = 1001,
}
