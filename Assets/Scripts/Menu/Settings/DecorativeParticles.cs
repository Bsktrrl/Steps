using UnityEngine;

/// <summary>Opt in only decorative emitters. Bursts and gameplay effects keep authored counts.</summary>
[DisallowMultipleComponent]
public sealed class DecorativeParticles : MonoBehaviour
{
    private ParticleSystem[] systems;
    private Vector2[] rates;
    private int density = 100;

    private void Awake()
    {
        systems = GetComponentsInChildren<ParticleSystem>(true);
        rates = new Vector2[systems.Length];
        for (int i = 0; i < systems.Length; i++)
        {
            var emission = systems[i].emission;
            rates[i] = new Vector2(emission.rateOverTimeMultiplier, emission.rateOverDistanceMultiplier);
        }
    }

    private void OnEnable()
    {
        DataManager.Action_dataHasLoaded += Refresh;
        VideoOptions.SettingsChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        DataManager.Action_dataHasLoaded -= Refresh;
        VideoOptions.SettingsChanged -= Refresh;
    }

    private void Refresh()
    {
        var data = DataManager.ExistingInstance;
        if (!data || data.settingData_StoreList == null) return;
        int percent = data.settingData_StoreList.video.OnTicks().graphics.ParticlePercent;
        if (percent == density) return;
        density = percent;
        for (int i = 0; i < systems.Length; i++)
        {
            if (!systems[i]) continue;
            var emission = systems[i].emission;
            emission.rateOverTimeMultiplier = rates[i].x * (percent * 0.01f);
            emission.rateOverDistanceMultiplier = rates[i].y * (percent * 0.01f);
        }
    }
}

