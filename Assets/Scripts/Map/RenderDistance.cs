using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Optional, scene-local render distance for the player's physical camera.</summary>
[DisallowMultipleComponent]
public sealed class RenderDistance : MonoBehaviour
{
    [Range(10f, 150f)]
    [Tooltip("Full diameter in blocks. A diameter of 60 draws up to 30 blocks from the camera.")]
    public float diameter = 60f;

    [Tooltip("Fade distant scenery into the scene's sky or fog colors.")]
    public bool edgeFog = true;

    [Range(0, 100), InspectorName("Fog Blend (%)")]
    [Tooltip("Percentage of the radius used for fading. 0 disables the fade, 25 fades the outer quarter, and 100 starts at the camera.")]
    public int fogBlendPercent = 25;

    [SerializeField, HideInInspector] private Shader fogShader;

    private Camera target;
    private UniversalAdditionalCameraData cameraData;
    private bool originalSpherical;
    private float[] originalDistances;
    private readonly float[] distances = new float[32];
    private int exemptLayers;
    private float appliedRadius;
    private FogPass fogPass;

    private void OnEnable()
    {
        // Walls and scenery also use Default. Keep the player and interface independent of terrain.
        exemptLayers = LayerMask.GetMask("UI", "Display", "Player", "PlayerRenderer",
            "Player_Front", "Player_Back", "Player_Left", "Player_Right");
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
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
            target = camera;
            originalSpherical = camera.layerCullSpherical;
            originalDistances = camera.layerCullDistances;
            camera.TryGetComponent(out cameraData);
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
            float fadeStart = radius * (1f - Mathf.Min(fogBlendPercent, 100) / 100f);
            fogPass.SetRange(fadeStart, radius);
            cameraData.scriptableRenderer.EnqueuePass(fogPass);
        }
    }

    private void RestoreCamera()
    {
        if (target)
        {
            target.layerCullDistances = originalDistances;
            target.layerCullSpherical = originalSpherical;
        }
        target = null;
        cameraData = null;
        appliedRadius = 0f;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RestoreCamera();
        fogPass?.Dispose();
        fogPass = null;
    }

    // Blend straight into the camera target without a color copy or a renderer asset change.
    private sealed class FogPass : ScriptableRenderPass
    {
        private static readonly int FogRange = Shader.PropertyToID("_FogRange");
        private readonly Material material;

        public FogPass(Shader shader)
        {
            material = CoreUtils.CreateEngineMaterial(shader);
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

        public void SetRange(float start, float end) =>
            material.SetVector(FogRange, new Vector4(start, end, 0f, 0f));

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
