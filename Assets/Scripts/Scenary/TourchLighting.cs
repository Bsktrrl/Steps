using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TourchLighting : MonoBehaviour
{
    [SerializeField] bool flameIsOut;
    [SerializeField] GameObject flame;
    [SerializeField] AudioClip ignitionSound;
    [Tooltip("Optional permanent ID within this scene. Useful for movable torches or torches sharing a position.")]
    [SerializeField] string saveId;

    private bool startsOut;
    private bool pendingSave;
    private string saveKey;
    private AudioSource fireLoop;
    private AudioSource ignition;
    private Vector3 fullScale;
    private Coroutine reveal;
    private readonly List<(Transform particle, Vector3 scale)> localParticles = new();

    private void Awake()
    {
        startsOut = flameIsOut;
        Vector3 position = transform.position;
        saveKey = gameObject.scene.path + "|" + (string.IsNullOrEmpty(saveId)
            ? System.FormattableString.Invariant($"{position.x:R},{position.y:R},{position.z:R}")
            : saveId);
        if (!flame)
        {
            Transform effect = transform.Find("Effect_FireMedium") ?? transform.Find("Effect_Fire");
            if (effect) flame = effect.gameObject;
        }
        fireLoop = GetComponent<AudioSource>();
        if (startsOut && fireLoop) fireLoop.playOnAwake = false;
        if (flame)
        {
            fullScale = flame.transform.localScale;
            foreach (var system in flame.GetComponentsInChildren<ParticleSystem>(true))
                if (system.transform != flame.transform && system.main.scalingMode == ParticleSystemScalingMode.Local)
                    localParticles.Add((system.transform, system.transform.localScale));
        }
        if (startsOut) SetLit(false);
    }

    private void OnEnable()
    {
        DataManager.Action_dataHasLoaded += Restore;
        DataPersistanceManager.Action_NewGame += ResetTorch;
        Restore();
        if (startsOut && !flameIsOut && fireLoop && fireLoop.isActiveAndEnabled && !fireLoop.isPlaying)
            fireLoop.Play();
    }

    private void OnDisable()
    {
        DataManager.Action_dataHasLoaded -= Restore;
        DataPersistanceManager.Action_NewGame -= ResetTorch;
        FinishReveal();
    }

    private void Restore()
    {
        var data = DataManager.ExistingInstance;
        if (!data || !data.dataHasLoaded_Check) return;
        if (pendingSave) SaveActivation(data);
        bool lit = !startsOut || data.oneTimeRunData_Store?.litTorches?.Contains(saveKey) == true;
        if (lit == flameIsOut) SetLit(lit);
    }

    private void ResetTorch()
    {
        pendingSave = false;
        FinishReveal();
        SetLit(!startsOut);
    }

    private void SetLit(bool lit)
    {
        flameIsOut = !lit;
        if (flame) flame.SetActive(lit);
        if (fireLoop)
        {
            if (lit && fireLoop.isActiveAndEnabled && !fireLoop.isPlaying) fireLoop.Play();
            if (!lit) fireLoop.Stop();
        }
    }

    public void ActivateFlame()
    {
        if (!isActiveAndEnabled || !flameIsOut) return;
        if (!flame)
        {
            Debug.LogWarning("Assign the flame effect to light this torch.", this);
            return;
        }

        pendingSave = true;
        var data = DataManager.ExistingInstance;
        if (data && data.dataHasLoaded_Check) SaveActivation(data);

        SetScale(0f);
        SetLit(true);
        if (ignitionSound)
        {
            if (!ignition)
            {
                ignition = flame.AddComponent<AudioSource>();
                ignition.playOnAwake = false;
                ignition.spatialBlend = 1f;
                if (fireLoop)
                {
                    ignition.outputAudioMixerGroup = fireLoop.outputAudioMixerGroup;
                    ignition.minDistance = fireLoop.minDistance;
                    ignition.maxDistance = fireLoop.maxDistance;
                    ignition.rolloffMode = fireLoop.rolloffMode;
                }
            }
            ignition.PlayOneShot(ignitionSound);
        }
        reveal = StartCoroutine(GrowFlame());
        var cutscene = CutSceneManager.ExistingInstance;
        if (cutscene && cutscene.IsInvokingFunctionCall)
            cutscene.WaitForFunctionCompletion(() => !this || reveal == null);
    }

    private void SaveActivation(DataManager data)
    {
        var progress = data.oneTimeRunData_Store ??= new OneTimeRunData();
        progress.litTorches ??= new List<string>();
        if (!progress.litTorches.Contains(saveKey))
        {
            progress.litTorches.Add(saveKey);
            if (DataPersistanceManager.instance) DataPersistanceManager.instance.SaveGame();
        }
        pendingSave = false;
    }

    private IEnumerator GrowFlame()
    {
        // Match the player's ignition overshoot and settle.
        for (float t = 0f; t < 0.5f; t += Time.deltaTime)
        {
            SetScale(t < 0.3f ? Mathf.SmoothStep(0f, 1.25f, t / 0.3f)
                : Mathf.SmoothStep(1.25f, 1f, (t - 0.3f) / 0.2f));
            yield return null;
        }
        SetScale(1f);
        reveal = null;
    }

    private void FinishReveal()
    {
        if (reveal == null) return;
        StopCoroutine(reveal);
        reveal = null;
        if (flame) SetScale(1f);
    }

    private void SetScale(float scale)
    {
        flame.transform.localScale = fullScale * scale;
        // Local-mode particle sizes ignore parent scale.
        foreach (var entry in localParticles)
            entry.particle.localScale = entry.scale * scale;
    }
}
