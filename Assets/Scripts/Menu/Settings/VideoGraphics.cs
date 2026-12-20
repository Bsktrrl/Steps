using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Scene lifetime, independent of the Video tab and the optional RenderDistance component.</summary>
internal sealed class VideoGraphics
{
    private RenderPipelineAsset previousOverride;
    private UniversalRenderPipelineAsset pipeline;
    private UniversalAdditionalCameraData camera;
    private AntialiasingMode previousAA;
    private AntialiasingQuality previousAAQuality;
    private CameraFields previousTemporal;

    // URP 14 serializes temporal quality on the camera but exposes it only internally.
    [System.Serializable]
    private class CameraFields
    {
        public TemporalFields m_TaaSettings = new TemporalFields();
    }

    [System.Serializable]
    private class TemporalFields
    {
        public int quality;
        public float frameInfluence = 0.1f;
        public float contrastAdaptiveSharpening;
    }
    private GraphicsLevels previous;
    private bool applied;

    internal void Apply()
    {
        var data = DataManager.ExistingInstance;
        if (!data || data.settingData_StoreList == null) return;
        var levels = data.settingData_StoreList.video.OnTicks().graphics;
        if (applied && levels.Equals(previous)) return;

        if (!pipeline && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset source)
        {
            previousOverride = QualitySettings.renderPipeline;
            pipeline = Object.Instantiate(source);
            pipeline.hideFlags = HideFlags.DontSave;
            QualitySettings.renderPipeline = pipeline;
        }

        if (pipeline)
        {
            pipeline.renderScale = levels.ScalePercent * 0.01f;
            if (!applied || previous.shadows != levels.shadows)
            {
                // URP 14 exposes these settings with internal setters. Patch only the
                // serialized shadow fields of the runtime copy, never the project asset.
                string soft = levels.Softness > 0 ? "true" : "false";
                JsonUtility.FromJsonOverwrite("{\"m_MainLightShadowmapResolution\":" + levels.ShadowSize +
                    ",\"m_SoftShadowsSupported\":" + soft +
                    ",\"m_SoftShadowQuality\":" + Mathf.Max(1, levels.Softness) + "}", pipeline);
            }
        }

        if (!camera && Camera.main && Camera.main.TryGetComponent(out camera))
        {
            previousAA = camera.antialiasing;
            previousAAQuality = camera.antialiasingQuality;
        }
        if (camera && (!applied || previous.aa != levels.aa))
        {
            camera.antialiasing = levels.aa switch
            {
                0 => AntialiasingMode.None,
                1 => AntialiasingMode.FastApproximateAntialiasing,
                <= 4 => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                _ => AntialiasingMode.TemporalAntiAliasing
            };
            if (levels.aa <= 4)
                camera.antialiasingQuality = (AntialiasingQuality)Mathf.Max(0, levels.aa - 2);
            else
            {
                previousTemporal ??= JsonUtility.FromJson<CameraFields>(JsonUtility.ToJson(camera));
                var fields = new CameraFields();
                fields.m_TaaSettings.quality = levels.TAAQuality;
                float originalFrameInfluence = previousTemporal.m_TaaSettings.frameInfluence;
                fields.m_TaaSettings.frameInfluence = levels.PrioritizeTAAMotion
                    ? Mathf.Lerp(originalFrameInfluence, 1f, 0.15f)
                    : originalFrameInfluence;
                fields.m_TaaSettings.contrastAdaptiveSharpening = 0f;
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(fields), camera);
                camera.resetHistory = true;
            }
        }

        previous = levels;
        applied = true;
    }

    internal void Restore()
    {
        if (!applied) return;
        if (camera)
        {
            camera.antialiasing = previousAA;
            camera.antialiasingQuality = previousAAQuality;
            if (previousTemporal != null)
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(previousTemporal), camera);
        }
        previousTemporal = null;
        if (pipeline && QualitySettings.renderPipeline == pipeline)
            QualitySettings.renderPipeline = previousOverride;
        if (pipeline) Object.Destroy(pipeline);
        applied = false;
    }
}

