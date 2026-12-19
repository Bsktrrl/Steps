using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HUBTutorial_Trigger : MonoBehaviour
{
    [SerializeField] TutorialParts tutorialSegementIndex;

    private void OnTriggerEnter(Collider other)
    {
        if (CutSceneManager.Playing) return;
        if (other.CompareTag("Player") && !Player_CeilingGrab.Instance.isCeilingGrabbing && !Player_CeilingGrab.Instance.isCeilingRotation && DataManager.Instance.dataHasLoaded_Check)
        {
            HUBTutorial.Instance.StartTutorial(tutorialSegementIndex);
        }
    }
}

public enum TutorialParts
{
    None,

    Start,
    Corner,
    Skin_1,
    Glueplant, // Keep the saved value for the existing Glueplant tutorial.
    Skin_2,
    Skin_3,
}
