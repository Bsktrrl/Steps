using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class Player_StepSound : Singleton<Player_StepSound>
{
    [Header("General")]
    [SerializeField] private int audioSourcePoolSize = 10;
    [SerializeField] private float stepSound_Volume = 0.25f;
    [SerializeField] private Vector2 randomVolumeRange = new Vector2(0.9f, 4.1f);
    [SerializeField] private Vector2 randomPitchRange = new Vector2(0.85f, 1.15f);

    [Header("Block Sounds")]
    [SerializeField] private List<BlockStepSoundSet> blockSounds = new List<BlockStepSoundSet>();

    [Header("Block Sounds With Same Element Variant")]
    [SerializeField]
    private List<BlockStepSoundSet_WithSameElementVariant> blockSounds_WithSameElementVariant =
        new List<BlockStepSoundSet_WithSameElementVariant>();

    private readonly List<AudioSource> stepSound_AudioSources = new List<AudioSource>();
    private readonly List<AudioSource> cutsceneStepSources = new List<AudioSource>();

    private readonly Dictionary<BlockElement, BlockStepSoundSet> soundLookup =
        new Dictionary<BlockElement, BlockStepSoundSet>();

    private readonly Dictionary<BlockElement, BlockStepSoundSet_WithSameElementVariant> sameElementVariantLookup =
        new Dictionary<BlockElement, BlockStepSoundSet_WithSameElementVariant>();

    private int nextSourceIndex = 0;
    private int nextCutsceneSourceIndex;

    private BlockElement stepStartedOnElement = BlockElement.None;
    private GameObject stepStartedOnBlock = null;

    private bool sameElementMoveSoundWasPlayedEarly = false;

  

    private void Start()
    {
        BuildLookup();
        CreateAudioSourcePool(stepSound_AudioSources, spatial: false);
    }


    private void OnEnable()
    {
        Movement.Action_StepTaken_Early += CacheStepStartBlock;
        Movement.Action_StepTaken_Early += TryPlaySameElementMoveSoundEarly;

        Movement.Action_StepTaken += MakeStepSound;
        Movement.Action_HasLandedFromFalling += MakeStepSound;

        Player_CeilingGrab.Action_isCeilingGrabbing += MakeStepSound;
        Player_CeilingGrab.Action_isCeilingGrabbing_Finished += MakeStepSound;
    }

    private void OnDisable()
    {
        Movement.Action_StepTaken_Early -= CacheStepStartBlock;
        Movement.Action_StepTaken_Early -= TryPlaySameElementMoveSoundEarly;

        Movement.Action_StepTaken -= MakeStepSound;
        Movement.Action_HasLandedFromFalling -= MakeStepSound;

        Player_CeilingGrab.Action_isCeilingGrabbing -= MakeStepSound;
        Player_CeilingGrab.Action_isCeilingGrabbing_Finished -= MakeStepSound;
    }


    private void CacheStepStartBlock()
    {
        sameElementMoveSoundWasPlayedEarly = false;

        stepStartedOnElement = BlockElement.None;
        stepStartedOnBlock = Movement.Instance.blockStandingOn;

        if (stepStartedOnBlock == null)
            return;

        if (!stepStartedOnBlock.TryGetComponent<BlockInfo>(out BlockInfo blockInfo))
            return;

        stepStartedOnElement = blockInfo.blockElement;
    }

    private void TryPlaySameElementMoveSoundEarly()
    {
        //if (Player_Animations.Instance.isWalkGliding_Delay)
        //    return;

        GameObject startBlock = Movement.Instance.blockStandingOn;
        GameObject targetBlock = Movement.Instance.currentMoveTargetBlock;

        if (startBlock == null || targetBlock == null)
            return;

        if (startBlock == targetBlock)
            return;

        if (!startBlock.TryGetComponent<BlockInfo>(out BlockInfo startBlockInfo))
            return;

        if (!targetBlock.TryGetComponent<BlockInfo>(out BlockInfo targetBlockInfo))
            return;

        BlockElement startElement = startBlockInfo.blockElement;
        BlockElement targetElement = targetBlockInfo.blockElement;

        if (startElement == BlockElement.None || targetElement == BlockElement.None)
            return;

        if (startElement != targetElement)
            return;

        if (!sameElementVariantLookup.TryGetValue(targetElement, out BlockStepSoundSet_WithSameElementVariant variantSoundSet))
            return;

        if (!HasClips(variantSoundSet.moveOn_SameElement_Clips))
            return;

        PlayStepSound(
            variantSoundSet.moveOn_SameElement_Clips,
            variantSoundSet.outputMixerGroup
        );

        sameElementMoveSoundWasPlayedEarly = true;
    }


    private void BuildLookup()
    {
        soundLookup.Clear();
        sameElementVariantLookup.Clear();

        for (int i = 0; i < blockSounds.Count; i++)
        {
            BlockStepSoundSet set = blockSounds[i];

            if (set == null)
                continue;

            if (set.blockElement == BlockElement.None)
                continue;

            if (set.stepOn_Clips == null || set.stepOn_Clips.Length == 0)
                continue;

            soundLookup[set.blockElement] = set;
        }

        for (int i = 0; i < blockSounds_WithSameElementVariant.Count; i++)
        {
            BlockStepSoundSet_WithSameElementVariant set = blockSounds_WithSameElementVariant[i];

            if (set == null)
                continue;

            if (set.blockElement == BlockElement.None)
                continue;

            if (!HasClips(set.stepOn_Clips) && !HasClips(set.moveOn_SameElement_Clips))
                continue;

            sameElementVariantLookup[set.blockElement] = set;
        }
    }

    private void CreateAudioSourcePool(List<AudioSource> sources, bool spatial)
    {
        for (int i = 0; i < audioSourcePoolSize; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            source.volume = 1f;
            if (spatial)
            {
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 2f;
                source.maxDistance = 20f;
            }

            sources.Add(source);
        }
    }


    public void MakeStepSound()
    {
        if (sameElementMoveSoundWasPlayedEarly)
        {
            ClearCachedStepStartBlock();
            sameElementMoveSoundWasPlayedEarly = false;
            return;
        }

        //if (Player_Animations.Instance.isWalkGliding_Delay)
        //    return;

        GameObject currentBlock = Movement.Instance.blockStandingOn;
        if (currentBlock == null)
            return;

        if (!currentBlock.TryGetComponent<BlockInfo>(out BlockInfo currentBlockInfo))
            return;

        BlockElement currentElement = currentBlockInfo.blockElement;

        if (currentElement == BlockElement.None)
            return;

        if (PlaySurfaceStep(currentElement, GetPreviousBlockElement(), stepStartedOnBlock != currentBlock, spatial: false))
            ClearCachedStepStartBlock();
    }

    internal void PlayCutsceneStep(BlockInfo startBlock, BlockInfo landingBlock)
    {
        if (!isActiveAndEnabled || !landingBlock || landingBlock.blockElement == BlockElement.None)
            return;

        PlaySurfaceStep(landingBlock.blockElement, startBlock ? startBlock.blockElement : BlockElement.None,
            startBlock != landingBlock, spatial: true);
    }

    internal void StopCutsceneSteps()
    {
        foreach (var source in cutsceneStepSources)
            source.Stop();
    }

    private bool PlaySurfaceStep(BlockElement currentElement, BlockElement previousElement, bool changedBlock, bool spatial)
    {
        AudioClip[] clipsToPlay;
        AudioMixerGroup mixerGroupToUse;

        if (sameElementVariantLookup.TryGetValue(currentElement, out BlockStepSoundSet_WithSameElementVariant variantSoundSet))
        {
            bool movedFromSameElement = previousElement == currentElement && changedBlock;

            clipsToPlay = movedFromSameElement
                ? variantSoundSet.moveOn_SameElement_Clips
                : variantSoundSet.stepOn_Clips;

            if (!HasClips(clipsToPlay))
                clipsToPlay = variantSoundSet.stepOn_Clips;

            mixerGroupToUse = variantSoundSet.outputMixerGroup;
        }
        else
        {
            BlockStepSoundSet soundSet = GetSoundSet(currentElement);
            if (soundSet == null)
                return false;

            clipsToPlay = soundSet.stepOn_Clips;
            mixerGroupToUse = soundSet.outputMixerGroup;
        }

        PlayStepSound(clipsToPlay, mixerGroupToUse, spatial);
        return true;
    }

    private void PlayStepSound(AudioClip[] clips, AudioMixerGroup outputMixerGroup, bool spatial = false)
    {
        AudioClip clipToPlay = GetRandomClip(clips);
        if (clipToPlay == null)
            return;

        if (spatial && cutsceneStepSources.Count == 0)
            CreateAudioSourcePool(cutsceneStepSources, spatial: true);

        AudioSource source = spatial
            ? FindAudioSource(cutsceneStepSources, ref nextCutsceneSourceIndex)
            : FindAudioSource(stepSound_AudioSources, ref nextSourceIndex);
        if (source == null)
            return;

        float randomVolume = UnityEngine.Random.Range(randomVolumeRange.x, randomVolumeRange.y);
        float randomPitch = UnityEngine.Random.Range(randomPitchRange.x, randomPitchRange.y);

        source.pitch = randomPitch;
        source.volume = stepSound_Volume * randomVolume;
        source.outputAudioMixerGroup = outputMixerGroup;

        source.PlayOneShot(clipToPlay);
    }

    private void ClearCachedStepStartBlock()
    {
        stepStartedOnElement = BlockElement.None;
        stepStartedOnBlock = null;
    }

    private BlockElement GetPreviousBlockElement()
    {
        if (stepStartedOnElement != BlockElement.None)
            return stepStartedOnElement;

        GameObject previousBlock = Movement.Instance.blockStandingOn_Previous;

        if (previousBlock == null)
            return BlockElement.None;

        if (!previousBlock.TryGetComponent<BlockInfo>(out BlockInfo previousBlockInfo))
            return BlockElement.None;

        return previousBlockInfo.blockElement;
    }

    private BlockStepSoundSet GetSoundSet(BlockElement element)
    {
        if (!soundLookup.TryGetValue(element, out BlockStepSoundSet soundSet))
            return null;

        return soundSet;
    }

    private AudioClip GetRandomClip(AudioClip[] clips)
    {
        if (!HasClips(clips))
            return null;

        int index = UnityEngine.Random.Range(0, clips.Length);
        return clips[index];
    }

    private bool HasClips(AudioClip[] clips)
    {
        return clips != null && clips.Length > 0;
    }

    private static AudioSource FindAudioSource(List<AudioSource> sources, ref int nextIndex)
    {
        int sourceCount = sources.Count;
        if (sourceCount == 0)
            return null;

        for (int i = 0; i < sourceCount; i++)
        {
            int index = (nextIndex + i) % sourceCount;

            if (!sources[index].isPlaying)
            {
                nextIndex = (index + 1) % sourceCount;
                return sources[index];
            }
        }

        AudioSource fallback = sources[nextIndex];
        nextIndex = (nextIndex + 1) % sourceCount;
        return fallback;
    }
}


[Serializable]
public class BlockStepSoundSet
{
    public BlockElement blockElement;

    [Header("Audio")]
    public AudioMixerGroup outputMixerGroup;
    public AudioClip[] stepOn_Clips;
}


[Serializable]
public class BlockStepSoundSet_WithSameElementVariant
{
    public BlockElement blockElement;

    [Header("Audio")]
    public AudioMixerGroup outputMixerGroup;

    [Header("Different Element Into This Element")]
    public AudioClip[] stepOn_Clips;

    [Header("Same Element Into Same Element")]
    public AudioClip[] moveOn_SameElement_Clips;
}
