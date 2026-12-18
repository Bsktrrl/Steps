using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public struct VideoSettings
{
    public enum Quality { Low, Medium, High, Ultra }

    public Quality quality;
    public int diameter, fogBlend;
    public float lodBias;
    public int shadowDistance, shadowCascades, lightDistance, lightFade;

    // Keep the original preset values on the track, with finer steps at short distances.
    private static readonly int[] Diameters = { 10, 20, 30, 45, 60, 75, 90, 105, 120, 135, 150 };
    private static readonly int[] Percentages = { 0, 5, 10, 15, 20, 25, 40, 55, 70, 85, 100 };
    private static readonly float[] Biases = { 0.5f, 1f, 1.5f, 2f, 2.5f, 3f, 4f, 5f, 6f, 8f, 10f };
    private static readonly int[] Shadows = { 0, 5, 10, 15, 18, 25, 30, 40, 50, 60, 75 };
    private static readonly int[] Lights = { 1, 5, 10, 15, 20, 25, 30, 35, 45, 60, 75 };

    // Keep this JSON key so existing saves retain custom fog. Nonzero means the
    // sliders were already migrated. Only shadowCascades determines the marker.
    [SerializeField] private int cascadeTickPlusOne;

    private VideoSettings(Quality quality, int diameter, float lod, int shadows, int cascades, int lights)
    {
        this.quality = quality;
        this.diameter = diameter;
        fogBlend = 25;
        lodBias = lod;
        shadowDistance = shadows;
        cascadeTickPlusOne = cascades;
        shadowCascades = cascades;
        lightDistance = lights;
        lightFade = 25;
    }

    public static VideoSettings Preset(Quality quality) => quality switch
    {
        Quality.Low => new VideoSettings(Quality.Low, 60, 1f, 10, 1, 10),
        Quality.Medium => new VideoSettings(Quality.Medium, 75, 1.5f, 15, 2, 15),
        Quality.Ultra => new VideoSettings(Quality.Ultra, 150, 10f, 30, 4, 45),
        _ => new VideoSettings(Quality.High, 90, 2f, 18, 2, 20)
    };

    private static int Nearest(int[] values, int value)
    {
        int i = 0;
        while (i < 10 && value > (values[i] + values[i + 1]) * 0.5f)
            i++;
        return i;
    }

    internal VideoSettings OnTicks()
    {
        if (diameter == 0 || (uint)quality > (uint)Quality.Ultra)
            return Preset(Quality.High);
        shadowCascades = Mathf.Clamp(shadowCascades, 1, 4);
        if (cascadeTickPlusOne != 0)
        {
            cascadeTickPlusOne = shadowCascades;
            return this;
        }

        // Upgrade old presets, while keeping customized values at the closest tick.
        int oldFog = quality == Quality.Low ? 20 : quality == Quality.Medium ? 15 : 10;
        if (fogBlend == oldFog)
            fogBlend = 25;
        diameter = Diameters[Nearest(Diameters, diameter)];
        fogBlend = Percentages[Nearest(Percentages, fogBlend)];
        int bias = 0;
        while (bias < 10 && lodBias > (Biases[bias] + Biases[bias + 1]) * 0.5f)
            bias++;
        lodBias = Biases[bias];
        shadowDistance = Shadows[Nearest(Shadows, shadowDistance)];
        cascadeTickPlusOne = shadowCascades;
        lightDistance = Lights[Nearest(Lights, lightDistance)];
        lightFade = Percentages[Nearest(Percentages, lightFade)];
        return this;
    }

    internal int Tick(SettingState row) => row switch
    {
        SettingState.Video_Diameter => Array.IndexOf(Diameters, diameter),
        SettingState.Video_FogBlend => Array.IndexOf(Percentages, fogBlend),
        SettingState.Video_LODBias => Array.IndexOf(Biases, lodBias),
        SettingState.Video_ShadowDistance => Array.IndexOf(Shadows, shadowDistance),
        SettingState.Video_ShadowCascades => shadowCascades - 1,
        SettingState.Video_LightDistance => Array.IndexOf(Lights, lightDistance),
        SettingState.Video_LightFade => Array.IndexOf(Percentages, lightFade),
        _ => 0
    };

    internal static int LastTick(SettingState row) => row == SettingState.Video_ShadowCascades ? 3 : 10;

    internal void Step(SettingState row, int direction)
    {
        int tick = Mathf.Clamp(Tick(row) + direction, 0, LastTick(row));
        switch (row)
        {
            case SettingState.Video_Quality:
                this = Preset((Quality)(((int)quality + direction + 4) % 4));
                break;
            case SettingState.Video_Diameter: diameter = Diameters[tick]; break;
            case SettingState.Video_FogBlend: fogBlend = Percentages[tick]; break;
            case SettingState.Video_LODBias: lodBias = Biases[tick]; break;
            case SettingState.Video_ShadowDistance: shadowDistance = Shadows[tick]; break;
            case SettingState.Video_ShadowCascades:
                shadowCascades = tick + 1;
                cascadeTickPlusOne = shadowCascades;
                break;
            case SettingState.Video_LightDistance: lightDistance = Lights[tick]; break;
            case SettingState.Video_LightFade: lightFade = Percentages[tick]; break;
        }
    }
}

public sealed class VideoOptions : MonoBehaviour
{
    internal static event Action SettingsChanged;

    [SerializeField] private Image qualityImage;
    [SerializeField] private Sprite[] qualitySprites;
    [SerializeField] private TMP_Text qualityLabel;
    [SerializeField] private RectTransform[] markers;
    [SerializeField] private TMP_Text[] values;

    private void OnEnable()
    {
        Menu_KeyInputs.Action_MenuSettingsNavigationLeft_isPressed += Left;
        Menu_KeyInputs.Action_MenuSettingsNavigationRight_isPressed += Right;
        DataManager.Action_dataHasLoaded += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        Menu_KeyInputs.Action_MenuSettingsNavigationLeft_isPressed -= Left;
        Menu_KeyInputs.Action_MenuSettingsNavigationRight_isPressed -= Right;
        DataManager.Action_dataHasLoaded -= Refresh;
    }

    private void Left() => Adjust(-1);
    private void Right() => Adjust(1);

    private void Adjust(int direction)
    {
        var row = SettingsManager.Instance.settingState;
        if (row < SettingState.Video_Quality || row > SettingState.Video_LightFade)
            return;

        var data = DataManager.Instance.settingData_StoreList;
        var video = data.video.OnTicks();
        video.Step(row, direction);
        if (video.Equals(data.video))
            return;

        data.video = video;
        Refresh();
        SettingsChanged?.Invoke();
        if (DataPersistanceManager.instance)
            DataPersistanceManager.instance.SaveSettings();
    }

    private void Refresh()
    {
        var data = DataManager.ExistingInstance;
        if (!data || data.settingData_StoreList == null)
            return;

        var video = data.settingData_StoreList.video.OnTicks();
        qualityImage.sprite = qualitySprites[(int)video.quality];
        qualityLabel.text = video.quality + (video.Equals(VideoSettings.Preset(video.quality)) ? "" : " *");
        SetSlider(SettingState.Video_Diameter, video.diameter);
        SetSlider(SettingState.Video_FogBlend, video.fogBlend, "%");
        SetSlider(SettingState.Video_LODBias, video.lodBias);
        SetSlider(SettingState.Video_ShadowDistance, video.shadowDistance);
        SetSlider(SettingState.Video_ShadowCascades, video.shadowCascades);
        SetSlider(SettingState.Video_LightDistance, video.lightDistance);
        SetSlider(SettingState.Video_LightFade, video.lightFade, "%");

        void SetSlider(SettingState row, float value, string suffix = "")
        {
            int index = row - SettingState.Video_Diameter;
            var marker = markers[index];
            float x = Mathf.Lerp(-257.5f, 257.5f, video.Tick(row) / (float)VideoSettings.LastTick(row));
            marker.anchoredPosition = new Vector2(x, marker.anchoredPosition.y);
            values[index].text = value.ToString("0.#") + suffix;
        }
    }
}
