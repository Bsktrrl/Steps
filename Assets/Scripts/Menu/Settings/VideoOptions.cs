using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

[Serializable]
public struct VideoSettings
{
    public enum Quality { Low, Medium, High, Ultra }

    public Quality quality;
    public int diameter, fogBlend;
    public float lodBias;
    public int shadowDistance, shadowCascades, lightDistance, lightFade;
    public GraphicsLevels graphics;

    // Keep the original preset values on the track, with finer steps at short distances.
    private static readonly int[] Diameters = { 10, 20, 30, 45, 60, 70, 80, 90, 105, 120, 150 };
    private static readonly int[] FogPercentages = { 0, 5, 10, 15, 20, 30, 40, 55, 70, 85, 100 };
    private static readonly int[] Percentages = { 0, 5, 10, 15, 20, 25, 40, 55, 70, 85, 100 };
    private static readonly float[] Biases = { 0.5f, 1f, 1.5f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 10f };
    private static readonly int[] Shadows = { 0, 5, 10, 15, 18, 25, 30, 40, 50, 60, 75 };
    private static readonly int[] Lights = { 1, 5, 10, 15, 20, 25, 30, 35, 45, 60, 75 };

    // Keep this JSON key so existing saves retain custom fog. Nonzero means the
    // sliders were already migrated. Only shadowCascades determines the marker.
    [SerializeField] private int cascadeTickPlusOne;

    private VideoSettings(Quality quality, int diameter, float lod, int shadows, int cascades, int lights)
    {
        this.quality = quality;
        this.diameter = diameter;
        fogBlend = 30;
        lodBias = lod;
        shadowDistance = shadows;
        cascadeTickPlusOne = cascades;
        shadowCascades = cascades;
        lightDistance = lights;
        lightFade = 25;
        graphics = GraphicsLevels.Preset(quality);
    }

    public static VideoSettings Preset(Quality quality) => quality switch
    {
        Quality.Low => new VideoSettings(Quality.Low, 60, 4f, 10, 1, 10),
        Quality.Medium => new VideoSettings(Quality.Medium, 70, 5f, 15, 2, 15),
        Quality.Ultra => new VideoSettings(Quality.Ultra, 90, 7f, 30, 4, 45),
        _ => new VideoSettings(Quality.High, 80, 6f, 18, 2, 20)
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
        if ((uint)quality > (uint)Quality.Ultra || Equals(default(VideoSettings)))
            return Preset(Quality.High);
        // Visibility is preset-only. Old saves can still contain manual slider values.
        var preset = Preset(quality);
        if (diameter == 0 && cascadeTickPlusOne == 0 && lodBias == 0)
            return preset;
        diameter = preset.diameter;
        fogBlend = preset.fogBlend;
        graphics = graphics.Validated(quality);
        // The previous 2.5 tick was retired to make room for 7.
        int bias = 0;
        while (bias < 10 && lodBias > (Biases[bias] + Biases[bias + 1]) * 0.5f)
            bias++;
        lodBias = Biases[bias];
        shadowCascades = Mathf.Clamp(shadowCascades, 1, 4);
        if (cascadeTickPlusOne != 0)
        {
            cascadeTickPlusOne = shadowCascades;
            return this;
        }

        // Upgrade old presets, while keeping customized values at the closest tick.
        shadowDistance = Shadows[Nearest(Shadows, shadowDistance)];
        cascadeTickPlusOne = shadowCascades;
        lightDistance = Lights[Nearest(Lights, lightDistance)];
        lightFade = Percentages[Nearest(Percentages, lightFade)];
        return this;
    }

    internal int Tick(SettingState row) => row switch
    {
        SettingState.Video_Diameter => Array.IndexOf(Diameters, diameter),
        SettingState.Video_FogBlend => Array.IndexOf(FogPercentages, fogBlend),
        SettingState.Video_LODBias => Array.IndexOf(Biases, lodBias),
        SettingState.Video_ShadowDistance => Array.IndexOf(Shadows, shadowDistance),
        SettingState.Video_ShadowCascades => shadowCascades - 1,
        SettingState.Video_LightDistance => Array.IndexOf(Lights, lightDistance),
        SettingState.Video_LightFade => Array.IndexOf(Percentages, lightFade),
        SettingState.Video_RenderScale => graphics.scale,
        SettingState.Video_AntiAliasing => graphics.aa,
        SettingState.Video_ShadowQuality => graphics.shadows,
        SettingState.Video_PostProcessing => graphics.post,
        SettingState.Video_Particles => graphics.particles,
        SettingState.Video_Textures => graphics.textures,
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
            case SettingState.Video_FogBlend: fogBlend = FogPercentages[tick]; break;
            case SettingState.Video_LODBias: lodBias = Biases[tick]; break;
            case SettingState.Video_ShadowDistance: shadowDistance = Shadows[tick]; break;
            case SettingState.Video_ShadowCascades:
                shadowCascades = tick + 1;
                cascadeTickPlusOne = shadowCascades;
                break;
            case SettingState.Video_LightDistance: lightDistance = Lights[tick]; break;
            case SettingState.Video_LightFade: lightFade = Percentages[tick]; break;
            case SettingState.Video_RenderScale: graphics.scale = tick; break;
            case SettingState.Video_AntiAliasing: graphics.aa = tick; break;
            case SettingState.Video_ShadowQuality: graphics.shadows = tick; break;
            case SettingState.Video_PostProcessing: graphics.post = tick; break;
            case SettingState.Video_Particles: graphics.particles = tick; break;
            case SettingState.Video_Textures: graphics.textures = tick; break;
        }
    }
}

public sealed class VideoOptions : MonoBehaviour, IScrollHandler
{
    internal static event Action SettingsChanged;

    [SerializeField] private Image qualityImage;
    [SerializeField] private Sprite[] qualitySprites;
    [SerializeField] private TMP_Text qualityLabel;
    [SerializeField] private RectTransform[] markers;
    [SerializeField] private TMP_Text[] values;
    [SerializeField] private GridLayoutGroup list;
    [SerializeField] internal FullScreenPassRendererFeature depthOfField;
    private float scrollTarget;
    private float scrollVelocity;
    private RectTransform Content => (RectTransform)list.transform;
    private float Stride => list.cellSize.y + list.spacing.y;
    private float Height => ((RectTransform)transform).rect.height;
    private float Limit => Mathf.Max(0, Content.rect.height - Height);

    public void OnScroll(PointerEventData eventData)
    {
        scrollTarget = Mathf.Clamp(scrollTarget - eventData.scrollDelta.y * Stride, 0, Limit);
        eventData.Use();
    }

    internal void Reveal(Transform row)
    {
        if (!list || row.parent != list.transform) return;
        float top = row.GetSiblingIndex() * Stride;
        float bottom = top + list.padding.vertical + list.cellSize.y;
        scrollTarget = Mathf.Clamp(Mathf.Clamp(scrollTarget, bottom - Height, top), 0, Limit);
    }

    private void LateUpdate()
    {
        var position = Content.anchoredPosition;
        if (position.y == scrollTarget) return;
        position.y = Mathf.SmoothDamp(position.y, scrollTarget, ref scrollVelocity,
            0.09f, Mathf.Infinity, Time.unscaledDeltaTime);
        if (Mathf.Abs(position.y - scrollTarget) < 0.1f)
        {
            position.y = scrollTarget;
            scrollVelocity = 0;
        }
        Content.anchoredPosition = position;
    }

    private void OnEnable()
    {
        scrollVelocity = scrollTarget = 0f;
        Content.anchoredPosition = Vector2.zero;
        Menu_KeyInputs.Action_MenuSettingsNavigationLeft_isPressed += Left;
        Menu_KeyInputs.Action_MenuSettingsNavigationRight_isPressed += Right;
        DataManager.Action_dataHasLoaded += Refresh;
        SettingsManager.Action_SetNewLanguage += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        Menu_KeyInputs.Action_MenuSettingsNavigationLeft_isPressed -= Left;
        Menu_KeyInputs.Action_MenuSettingsNavigationRight_isPressed -= Right;
        DataManager.Action_dataHasLoaded -= Refresh;
        SettingsManager.Action_SetNewLanguage -= Refresh;
    }

    private void Left() => Adjust(-1);
    private void Right() => Adjust(1);

    private void Adjust(int direction)
    {
        var row = SettingsManager.Instance.settingState;
        if (row < SettingState.Video_Quality || row > SettingState.Video_Textures ||
            row is SettingState.Video_Diameter or SettingState.Video_FogBlend)
            return;

        if (EventSystem.current && EventSystem.current.currentSelectedGameObject)
            Reveal(EventSystem.current.currentSelectedGameObject.transform);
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
        string label = data.settingData_StoreList.currentLanguage == Languages.Norwegian
            ? video.quality switch
            {
                VideoSettings.Quality.Low => "Lav",
                VideoSettings.Quality.Medium => "Middels",
                VideoSettings.Quality.High => "Høy",
                _ => "Ultra"
            }
            : video.quality.ToString();
        qualityLabel.text = label + (video.Equals(VideoSettings.Preset(video.quality)) ? "" : " *");
        SetSlider(SettingState.Video_Diameter, video.diameter);
        SetSlider(SettingState.Video_FogBlend, video.fogBlend, "%");
        SetSlider(SettingState.Video_LODBias, video.lodBias);
        SetSlider(SettingState.Video_ShadowDistance, video.shadowDistance);
        SetSlider(SettingState.Video_ShadowCascades, video.shadowCascades);
        SetSlider(SettingState.Video_LightDistance, video.lightDistance);
        SetSlider(SettingState.Video_LightFade, video.lightFade, "%");
        var graphics = video.graphics;
        SetSlider(SettingState.Video_RenderScale, graphics.ScalePercent, "%");
        SetText(SettingState.Video_AntiAliasing, graphics.AALabel);
        SetText(SettingState.Video_ShadowQuality, graphics.ShadowLabel);
        SetText(SettingState.Video_PostProcessing, graphics.post == 0 ? "Off" : graphics.post * 10 + "%");
        SetSlider(SettingState.Video_Particles, graphics.ParticlePercent, "%");
        SetText(SettingState.Video_Textures, graphics.TextureLabel);

        void SetSlider(SettingState row, float value, string suffix = "") =>
            SetText(row, value.ToString("0.#") + suffix);

        void SetText(SettingState row, string label)
        {
            int index = row - SettingState.Video_Diameter;
            var marker = markers[index];
            float x = Mathf.Lerp(-257.5f, 257.5f, video.Tick(row) / (float)VideoSettings.LastTick(row));
            marker.anchoredPosition = new Vector2(x, marker.anchoredPosition.y);
            values[index].text = label;
        }
    }
}
