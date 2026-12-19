using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Optional, scene-local render distance for the player's physical camera.</summary>
[DisallowMultipleComponent]
public sealed class RenderDistance : MonoBehaviour
{
    [Header("Render Distance")]
    [Range(10f, 150f)]
    [Tooltip("Full diameter in blocks. A diameter of 90 draws up to 45 blocks from the camera.")]
    public float diameter = 90f;

    [Tooltip("Fade distant scenery into the scene's sky or fog colors.")]
    public bool edgeFog = true;

    [Range(0, 100), InspectorName("Fog Blend (%)")]
    [Tooltip("Percentage of the radius used for fading. 0 disables the fade, 25 fades the outer quarter, and 100 starts at the camera.")]
    public int fogBlendPercent = 25;

    [Range(0f, 0.5f)]
    [Tooltip("Seconds for the fog to ease into walking steps. Zero follows the camera immediately. Freecam bypasses smoothing.")]
    public float walkingFogSmoothTime = 0.16f;

    [Header("Level of Detail")]
    [InspectorName("Enable LOD Override")]
    public bool enableLODOverride = true;

    [Range(0.5f, 10f), InspectorName("LOD Bias")]
    [Tooltip("Lower values switch to simpler meshes sooner. The current Ultra preset uses 7.")]
    public float lodBias = 2f;

    [Header("Shadows")]
    public bool enableShadowOverride = true;

    [Range(0f, 75f)]
    [Tooltip("Maximum real-time shadow distance from the camera in blocks. Zero disables real-time shadows.")]
    public float shadowDistance = 18f;

    [Range(1, 4)]
    public int shadowCascades = 2;

    [Header("Real-time Point Lights")]
    public bool enableLightDistance = true;

    [Range(1f, 75f)]
    [Tooltip("Distance in blocks from the camera to the light source, independent of the render diameter.")]
    public float lightDistance = 20f;

    [Range(0, 100), InspectorName("Light Fade (%)")]
    [Tooltip("Outer percentage of the light distance used for fading. Zero gives a hard cutoff.")]
    public int lightFadePercent = 25;

    [SerializeField, HideInInspector] private Shader fogShader;

    private Camera target;
    private UniversalAdditionalCameraData cameraData;
    private bool originalSpherical;
    private float[] originalDistances;
    private readonly float[] distances = new float[32];
    private int exemptLayers;
    private float appliedRadius;
    private bool isHub;
    private SettingData appliedSettings;
    private VideoSettings.Quality appliedQuality;
    private FogPass fogPass;
    private Vector3 fogCenter;
    private Vector3 fogVelocity;
    private bool hasFogCenter;

    private float? previousLODBias;
    private UniversalRenderPipelineAsset shadowPipeline;
    private float previousShadowDistance;
    private int previousShadowCascades;
    private List<Light> pointLights;
    private readonly List<Light> hiddenLights = new List<Light>();
    private readonly List<(Light light, float intensity)> fadedLights = new List<(Light, float)>();

    private void OnEnable()
    {
        var map = GetComponentInParent<MapManager>();
        isHub = map && map.levelName == LevelNames.HUB;
        // Walls and scenery also use Default. Keep the player and interface independent of terrain.
        // Lightning trails are placed about 1,000 units away on TransparentFX.
        exemptLayers = LayerMask.GetMask("TransparentFX", "UI", "Display", "Player", "PlayerRenderer",
            "Player_Front", "Player_Back", "Player_Left", "Player_Right");
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        RenderPipelineManager.endCameraRendering += AfterCamera;
        DataManager.Action_dataHasLoaded += LoadVideoSettings;
        VideoOptions.SettingsChanged += LoadVideoSettings;
        LoadVideoSettings();
    }

    private void LoadVideoSettings()
    {
        // Only the HUB uses the player's visibility settings. Never write the
        // fixed distance back to the save when the player visits another level.
        edgeFog = isHub;
        var data = DataManager.ExistingInstance;
        appliedSettings = data && data.gameObject.scene == gameObject.scene ? data.settingData_StoreList : null;
        var saved = appliedSettings?.video ?? default;
        appliedQuality = saved.quality;
        var video = saved.OnTicks();
        diameter = isHub ? video.diameter : 150f;
        fogBlendPercent = isHub ? video.fogBlend : 0;
        if (appliedSettings == null || saved.Equals(default(VideoSettings))) return;
        lodBias = video.lodBias;
        shadowDistance = video.shadowDistance;
        shadowCascades = video.shadowCascades;
        lightDistance = video.lightDistance;
        lightFadePercent = video.lightFade;
    }

    private void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        // Cinemachine moves this same camera during free flight, blends and teleports.
        if (camera.cameraType != CameraType.Game || camera.gameObject.scene != gameObject.scene ||
            !camera.CompareTag("MainCamera"))
            return;

        if (target != camera)
        {
            RestoreCamera();
            LoadVideoSettings();
            target = camera;
            originalSpherical = camera.layerCullSpherical;
            originalDistances = camera.layerCullDistances;
            camera.TryGetComponent(out cameraData);
        }

        // The player and its saved settings can arrive after the first camera frame.
        if (isHub)
        {
            var data = DataManager.ExistingInstance;
            if (data && data.gameObject.scene == gameObject.scene &&
                (data.settingData_StoreList != appliedSettings ||
                 (appliedSettings != null && appliedSettings.video.quality != appliedQuality)))
                LoadVideoSettings();
        }

        float radius = Mathf.Clamp(diameter, 10f, 150f) * 0.5f;
        if (radius != appliedRadius)
        {
            // Unity culls renderer bounds natively. No block traversal or per-renderer state changes.
            for (int i = 0; i < distances.Length; i++)
            {
                float previous = originalDistances[i];
                bool exempt = (exemptLayers & (1 << i)) != 0;
                distances[i] = exempt || (previous > 0f && previous < radius) ? previous : radius;
            }
            camera.layerCullSpherical = true;
            camera.layerCullDistances = distances;
            appliedRadius = radius;
        }

        if (edgeFog && fogBlendPercent > 0 && cameraData && fogShader && fogShader.isSupported)
        {
            fogPass ??= new FogPass(fogShader);
            // Keep the visible part of the damped sphere inside native camera culling.
            float margin = Mathf.Min(1f, radius * 0.05f);
            Vector2 range = FogRange(radius, margin, fogBlendPercent);
            Vector3 offset = UpdateFogCenter(camera.transform.position, margin);
            fogPass.SetRange(range.x, range.y, offset);
            cameraData.scriptableRenderer.EnqueuePass(fogPass);
        }
        else
            hasFogCenter = false;

        // URP reads these shared settings after beginCameraRendering, before culling.
        if (enableLODOverride)
        {
            previousLODBias = QualitySettings.lodBias;
            QualitySettings.lodBias = Mathf.Clamp(lodBias, 0.5f, 10f);
        }

        if (enableShadowOverride && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)
        {
            shadowPipeline = pipeline;
            previousShadowDistance = pipeline.shadowDistance;
            previousShadowCascades = pipeline.shadowCascadeCount;
            pipeline.shadowDistance = Mathf.Clamp(shadowDistance, 0f, 75f);
            pipeline.shadowCascadeCount = Mathf.Clamp(shadowCascades, 1, 4);
        }

        if (enableLightDistance)
            ApplyLightDistance(camera.transform.position);
    }

    internal static Vector2 FogRange(float radius, float margin, int blendPercent)
    {
        float end = radius - margin;
        float start = end * (1f - Mathf.Min(blendPercent, 100) / 100f);
        return new Vector2(start, end);
    }

    private Vector3 UpdateFogCenter(Vector3 position, float margin)
    {
        var freeCam = FreeCam.ExistingInstance;
        if (!hasFogCenter || walkingFogSmoothTime <= 0f || (freeCam && freeCam._isActive) ||
            (position - fogCenter).sqrMagnitude > 9f)
        {
            fogCenter = position;
            fogVelocity = Vector3.zero;
            hasFogCenter = true;
            return Vector3.zero;
        }

        fogCenter = Vector3.SmoothDamp(fogCenter, position, ref fogVelocity,
            walkingFogSmoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        Vector3 offset = Vector3.ClampMagnitude(fogCenter - position, margin);
        fogCenter = position + offset;
        return offset;
    }

    /// <summary>Call after spawning new lights. Inactive scene lights are already cached.</summary>
    public void RefreshLights()
    {
        pointLights ??= new List<Light>();
        pointLights.Clear();
        var scene = gameObject.scene;
        foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light.gameObject.scene != scene || light.type != LightType.Point)
                continue;
            // Use the actual bake result in both Editor and player. The HUB has lights
            // marked Baked that still render in real time until lightmaps are generated.
            var bakeType = light.bakingOutput.lightmapBakeType;
            if (bakeType == LightmapBakeType.Baked || bakeType == LightmapBakeType.Mixed)
                continue;

            pointLights.Add(light);
        }
    }

    private void ApplyLightDistance(Vector3 cameraPosition)
    {
        if (pointLights == null)
            RefreshLights();

        float limit = Mathf.Clamp(lightDistance, 1f, 75f);
        float start = limit * (1f - Mathf.Clamp(lightFadePercent, 0, 100) / 100f);
        float limitSquared = limit * limit;
        float startSquared = start * start;
        foreach (Light light in pointLights)
        {
            if (!light || !light.isActiveAndEnabled)
                continue;

            float squared = (light.transform.position - cameraPosition).sqrMagnitude;
            if (squared >= limitSquared)
            {
                hiddenLights.Add(light);
                light.enabled = false;
            }
            else if (squared > startSquared)
            {
                float intensity = light.intensity;
                fadedLights.Add((light, intensity));
                float t = (Mathf.Sqrt(squared) - start) / (limit - start);
                light.intensity = Mathf.SmoothStep(intensity, 0f, t);
            }
        }
    }

    private void AfterCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera == target)
            RestoreOverrides();
    }

    private void RestoreOverrides()
    {
        if (previousLODBias.HasValue)
        {
            QualitySettings.lodBias = previousLODBias.Value;
            previousLODBias = null;
        }
        if (shadowPipeline)
        {
            shadowPipeline.shadowDistance = previousShadowDistance;
            shadowPipeline.shadowCascadeCount = previousShadowCascades;
            shadowPipeline = null;
        }

        // Fire and portal scripts read the current intensity to drive their next animation step.
        foreach (var (light, intensity) in fadedLights)
            if (light) light.intensity = intensity;
        fadedLights.Clear();
        foreach (Light light in hiddenLights)
            if (light) light.enabled = true;
        hiddenLights.Clear();
    }

    private void RestoreCamera()
    {
        RestoreOverrides();
        if (target)
        {
            target.layerCullDistances = originalDistances;
            target.layerCullSpherical = originalSpherical;
        }
        target = null;
        cameraData = null;
        appliedRadius = 0f;
        hasFogCenter = false;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
        DataManager.Action_dataHasLoaded -= LoadVideoSettings;
        VideoOptions.SettingsChanged -= LoadVideoSettings;
        RestoreCamera();
        pointLights = null;
        fogPass?.Dispose();
        fogPass = null;
    }

    // Blend straight into the camera target without a color copy or a renderer asset change.
    private sealed class FogPass : ScriptableRenderPass
    {
        private static readonly int FogRange = Shader.PropertyToID("_FogRange");
        private static readonly int FogOffset = Shader.PropertyToID("_FogOffset");
        private readonly Material material;

        public FogPass(Shader shader)
        {
            material = CoreUtils.CreateEngineMaterial(shader);
            // Run before CustomRendererFeature captures color for depth of field (+2).
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents + 1;
            ConfigureInput(ScriptableRenderPassInput.Depth);

            // Match the palette of Steps' gradient skyboxes without rendering a second sky.
            Material sky = RenderSettings.skybox;
            Color SkyColor(string property) =>
                sky && sky.HasColor(property) ? sky.GetColor(property) : RenderSettings.fogColor;
            material.SetColor("_Zenith", SkyColor("_Color1"));
            material.SetColor("_Horizon", SkyColor("_Color2"));
            material.SetColor("_Nadir", SkyColor("_Color3"));
        }

        public void SetRange(float start, float end, Vector3 offset)
        {
            material.SetVector(FogRange, new Vector4(start, end, 0f, 0f));
            material.SetVector(FogOffset, offset);
        }

        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (!material)
                return;

            CommandBuffer cmd = CommandBufferPool.Get("Render Distance Fog");
            CoreUtils.DrawFullScreen(cmd, material);
            context.ExecuteCommandBuffer(cmd);
            CommandBufferPool.Release(cmd);
        }

        public void Dispose() => CoreUtils.Destroy(material);
    }
}
