using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

public class GlueplantStandManager : Singleton<GlueplantStandManager>
{
    [SerializeField] CutscenesTriggerPoints cutsceneOnCompletion = CutscenesTriggerPoints.None;
    [Header("Metalworks Level 1")]
    [Tooltip("Wait for the player to dismiss the demo thank-you message after filling the last stand.")]
    [SerializeField] bool showDemoCompletionMessage = true;
    [SerializeField] Canvas demoCompletionPopup;

    internal bool TryPlaceGlueplant(int standNumber)
    {
        MapManager map = MapManager.Instance;
        if (!map || map.IsCompletingLevel || map.mapInfo_ToSave == null)
            return false;

        StandStats stats = DataManager.Instance.glueplantStandStats_Store?.GetForLevel(map.levelName);
        if (stats == null || !StandStats.IsValidStandNumber(standNumber) || stats.IsTaken(standNumber))
            return false;

        bool completed = stats.CountTaken == StandStats.StandsPerLevel - 1;
        if (completed && !map.TryBeginLevelCompletion())
            return false;

        stats.TryPlace(standNumber);
        if (completed)
        {
            if (!map.mapInfo_ToSave.isCompleted && DataPersistanceManager.instance)
                DataPersistanceManager.instance.gameData?.SetCutscenePending(cutsceneOnCompletion);
            map.mapInfo_ToSave.isCompleted = true;
            Player_Statistics_Manager.Active?.RecordLevelCompletion();
        }

        map.SaveMapInfo();

        if (completed)
        {
            PlayerManager.Instance.PauseGame();
            map.StartCoroutine(GlueplantExitLevel(1.5f));
        }

        return true;
    }

    IEnumerator GlueplantExitLevel(float waitTime)
    {
        yield return new WaitForSeconds(0.15f);

        PlayPickupSound();

        //PlayGlueplantEffect
        if (gameObject.GetComponent<PickupAndSmokeScript>() && gameObject.GetComponent<PickupAndSmokeScript>().gatherEffectObject)
        {
            gameObject.GetComponent<PickupAndSmokeScript>().gatherEffectObject.SetActive(true);
            gameObject.GetComponent<PickupAndSmokeScript>().gatherEffectObject.GetComponent<ParticleSystem>().Play();

            yield return new WaitForSeconds(0.05f);

            gameObject.GetComponent<PickupAndSmokeScript>().glueplantObject.SetActive(false);
        }

        yield return new WaitForSeconds(waitTime);

        if (showDemoCompletionMessage && MapManager.Instance.levelName == LevelNames.Metalworks_Lv1)
            yield return ShowDemoMessage();

        MapManager.Instance.FadeInBlackScreen();

        yield return new WaitForSeconds(1f);

        PlayerManager.Instance.FinishLevelExit();
    }

    private IEnumerator ShowDemoMessage()
    {
        Canvas popup = Instantiate(demoCompletionPopup);
        var panel = popup.GetComponentInChildren<CanvasGroup>();
        var label = popup.GetComponentInChildren<TextMeshProUGUI>();
        bool norwegian = DataManager.Instance.settingData_StoreList.currentLanguage == Languages.Norwegian;
        label.text = norwegian
            ? "Takk for at du har spilt demoen av Steps\n<size=60%>Trykk på en knapp for å fortsette</size>"
            : "Thank you for playing the demo of Steps\n<size=60%>Press a button to continue</size>";

        try
        {
            yield return FadePanel(panel, 0f, 1f, 0.35f);
            bool dismissed = false;
            using (InputSystem.onAnyButtonPress.CallOnce(_ => dismissed = true))
            {
                while (!dismissed) yield return null;
            }
            yield return FadePanel(panel, 1f, 0f, 0.75f);
        }
        finally
        {
            if (popup) Destroy(popup.gameObject);
        }
    }

    private static IEnumerator FadePanel(CanvasGroup panel, float from, float to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            panel.alpha = Mathf.SmoothStep(from, to, elapsed / duration);
            yield return null;
        }
        panel.alpha = to;
    }

    void PlayPickupSound()
    {
        AudioSource audioSource = GetComponent<AudioSource>();

        if (audioSource == null || audioSource.clip == null || !gameObject.activeInHierarchy)
            return;

        audioSource.PlayOneShot(audioSource.clip);
    }
}
