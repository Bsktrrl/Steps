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
        public float contrastAdaptiveSharpening;
    }
    private FullScreenPassRendererFeature depthOfField;
    private Material originalMaterial, blurMaterial;
    private bool originalActive;
    private int originalMipLimit;
    private AnisotropicFiltering originalFiltering;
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
                fields.m_TaaSettings.quality = Mathf.Min(4, levels.aa - 5);
                fields.m_TaaSettings.contrastAdaptiveSharpening = levels.aa == 10 ? 0.6f : 0f;
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(fields), camera);
                camera.resetHistory = true;
            }
        }

        if (!applied)
        {
            originalMipLimit = QualitySettings.globalTextureMipmapLimit;
            originalFiltering = QualitySettings.anisotropicFiltering;
            var menu = MenuManager.ExistingInstance;
            if (menu && menu.videoMenuParent && menu.videoMenuParent.TryGetComponent(out VideoOptions options))
                depthOfField = options.depthOfField;
            if (depthOfField && depthOfField.passMaterial)
            {
                originalActive = depthOfField.isActive;
                originalMaterial = depthOfField.passMaterial;
                blurMaterial = new Material(originalMaterial) { hideFlags = HideFlags.DontSave };
                depthOfField.passMaterial = blurMaterial;
            }
        }

        // Keep gameplay overlays, fog and occlusion independent from cosmetic blur.
        if (blurMaterial && (!applied || previous.post != levels.post))
        {
            depthOfField.SetActive(levels.post > 0);
            blurMaterial.SetFloat("_BlurOffset", originalMaterial.GetFloat("_BlurOffset") * levels.post / 10f);
        }

        if (!applied || previous.textures != levels.textures)
        {
            if (QualitySettings.globalTextureMipmapLimit != levels.MipLimit)
                QualitySettings.globalTextureMipmapLimit = levels.MipLimit;
            QualitySettings.anisotropicFiltering = levels.Anisotropy == 1
                ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable;
            Texture.SetGlobalAnisotropicFilteringLimits(levels.Anisotropy, levels.Anisotropy);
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
        if (depthOfField && depthOfField.passMaterial == blurMaterial && originalMaterial)
        {
            depthOfField.passMaterial = originalMaterial;
            depthOfField.SetActive(originalActive);
        }
        if (blurMaterial) Object.Destroy(blurMaterial);
        if (pipeline && QualitySettings.renderPipeline == pipeline)
            QualitySettings.renderPipeline = previousOverride;
        if (pipeline) Object.Destroy(pipeline);
        if (QualitySettings.globalTextureMipmapLimit != originalMipLimit)
            QualitySettings.globalTextureMipmapLimit = originalMipLimit;
        Texture.SetGlobalAnisotropicFilteringLimits(1, 16);
        QualitySettings.anisotropicFiltering = originalFiltering;
        applied = false;
    }
}

