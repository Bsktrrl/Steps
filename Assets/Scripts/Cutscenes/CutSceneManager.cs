using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

public class CutSceneManager : Singleton<CutSceneManager>, ISceneSingleton
{
    [Tooltip("Allow completed cutscenes to be triggered again without clearing saved progress.")]
    public bool bypassCompletedCutscenes;
    public List<CutScenes> cutScenesList = new List<CutScenes>();


    [Min(0)] public float fadeSeconds = 0.45f;
    [Range(0, 0.25f)] public float letterboxHeight = 0.09f;
    public static bool Playing => Instance && Instance.running;
    public static event Action<CutscenesTriggerPoints> CutsceneCompleted;

    private bool running, cameraOwned, movedPlayer;
    public Unity.Cinemachine.CinemachineCamera cutsceneCamera;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup soundOutput;
    private AudioSettingsManager audioSettings;
    private EnviromentalSound_3D environment;
    private FreeCam.TransformHome listenerHome;
    private AudioSource cutsceneSound;
    private Player_StepSound playerStepSound;
    private double soundEndTime;
    private float listenerVolume;
    private bool fadingAudio;
    private int cameraOverride = -1;
    private Unity.Cinemachine.CinemachineBrain brain;
    private HoleShaderOnOffScript cameraCutout;
    private RenderHiderOnContact cameraBlockHider;
    private Canvas overlay;
    private UnityEngine.UI.Image black;
    private Interactable_NPC speaker;
    private Movement player;
    private readonly List<GameObject> runtimeEntities = new();
    private readonly Dictionary<GameObject, (bool wasActive, bool keepActive)> openingActors = new();
    private readonly HashSet<GameObject> enabledActorParents = new();

    internal bool ControlsOpeningActor(GameObject actor) => running && openingActors.ContainsKey(actor);

    internal bool HasOpeningPose(CutscenesTriggerPoints key, GameObject actor)
    {
        var scene = FindScene(key);
        if (scene == null) return false;
        foreach (var pose in scene.entitySpawnList)
        {
            int slot = pose.moveableEntity - 1;
            if (slot >= 0 && slot < scene.moveableEntitiesInCutScene.Count &&
                scene.moveableEntitiesInCutScene[slot] == actor)
                return true;
        }
        return false;
    }
    private readonly HashSet<AbilityStand> entryStands = new();
    private StepsDisplay stepsDisplay;
    private Player_AbilityButtonDisplay abilityDisplay;
    private RectTransform dialogueRoot;
    private RectTransform dialogueOffset;
    private int dialogueEndRow;
    private CutScenes current;
    private readonly HashSet<CutScenes> failed = new();
    private readonly List<IEnumerator> tracks = new();
    private List<Func<bool>> functionCompletionChecks;
    private readonly List<Func<bool>> shotChecks = new();
    private bool allowCameraCut;
    private readonly List<IEnumerator> movementTracks = new();
    private bool Moving => movementTracks.Exists(tracks.Contains);

#if UNITY_EDITOR
    // Observe the real scheduler without introducing another clock or invoking listeners.
    const string StudioKey="Steps.Studio.Test.";
    public static bool StudioTesting => !string.IsNullOrEmpty(UnityEditor.SessionState.GetString(StudioKey+"scene",""));
    public static bool StudioSpawnTest => UnityEditor.SessionState.GetBool(StudioKey+"spawn",false);

    [UnityEditor.InitializeOnLoadMethod]
    static void RegisterStudioCleanup()
    {
        UnityEditor.EditorApplication.playModeStateChanged-=StudioState;
        UnityEditor.EditorApplication.playModeStateChanged+=StudioState;
        if(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) ClearStudioTest();
    }

    static void StudioState(UnityEditor.PlayModeStateChange state)
    {
        if(state==UnityEditor.PlayModeStateChange.EnteredEditMode) ClearStudioTest();
    }

    static void ClearStudioTest()
    {
        UnityEditor.SessionState.EraseString(StudioKey+"scene");
        UnityEditor.SessionState.EraseBool(StudioKey+"spawn");
        UnityEditor.SessionState.EraseInt(StudioKey+"index");
    }

    public void TestInStudio(int index)
    {
        var test=cutScenesList[index];
        bool spawn=test.cutsceneSegmentList.Any(s=>s.functionCall_List.Any(c=>
            Enumerable.Range(0,c.functionToActivate.GetPersistentEventCount()).Any(i=>
                c.functionToActivate.GetPersistentTarget(i) is PlayerSpawnIntroCutscene &&
                c.functionToActivate.GetPersistentMethodName(i)==nameof(PlayerSpawnIntroCutscene.StartPlayerSpawnCutscene) &&
                c.functionToActivate.GetPersistentListenerState(i)!=UnityEventCallState.Off)));
        UnityEditor.SessionState.SetString(StudioKey+"scene",gameObject.scene.path);
        UnityEditor.SessionState.SetInt(StudioKey+"index",index);
        UnityEditor.SessionState.SetBool(StudioKey+"spawn",spawn);
        try
        {
            UnityEditor.EditorApplication.EnterPlaymode();
            UnityEditor.EditorApplication.delayCall+=()=>
            {
                if(!UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) ClearStudioTest();
            };
        }
        catch {ClearStudioTest(); throw;}
    }

    public int StudioSegment { get; private set; } = -1;
    public float StudioStart { get; private set; }
    public CutScenes StudioScene => running ? current : null;
    private readonly Dictionary<IEnumerator, string> studioLabels = new();
    private readonly Dictionary<IEnumerator,object> studioKeys=new();
    private readonly Dictionary<object,string> studioWaits=new();
    public string StudioHold {get; private set;}
    public IEnumerable<string> StudioPending
    {
        get
        {
            foreach (var task in tracks)
                if (studioLabels.TryGetValue(task, out string label))
                    yield return studioKeys.TryGetValue(task,out var key) && studioWaits.TryGetValue(key,out var reason)
                        ? label+"    •    "+reason : label;
            if (shotChecks.Count > 0) yield return "Camera effects";
        }
    }
#endif

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void LabelTrack(IEnumerator task, string label, object key=null)
    {
#if UNITY_EDITOR
        studioLabels[task] = label;
        if(key!=null) studioKeys[task]=key;
#endif
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void Waiting(object key,string reason)
    {
#if UNITY_EDITOR
        studioWaits[key]=reason;
#endif
    }

    internal void WaitForShot(Func<bool> complete)
    {
        if (allowCameraCut && IsInvokingFunctionCall) shotChecks.Add(complete);
        else WaitForFunctionCompletion(complete);
    }
    internal bool IsInvokingFunctionCall => functionCompletionChecks != null;

    private void Awake() => RegisterSceneInstance();
    private void OnEnable()
    {
        if (!RegisterSceneInstance()) enabled = false;
    }
    private void OnDisable()
    {
        StopAllCoroutines();
        if (running) Release();
        UnregisterSceneInstance();
    }

    private static GameData Save => DataPersistanceManager.instance ? DataPersistanceManager.instance.gameData : null;

    [Tooltip("Optional key used by QueueSelectedCutscene from a UnityEvent, even in another level.")]
    public CutscenesTriggerPoints triggerToQueue;
    public void QueueSelectedCutscene() => QueueCutscene(triggerToQueue);

    private bool BlockedBySave(CutscenesTriggerPoints trigger) =>
        !bypassCompletedCutscenes && Save?.HasCompletedCutscene(trigger) == true;

    public void QueueCutscene(CutscenesTriggerPoints trigger)
    {
        if (trigger is CutscenesTriggerPoints.None or CutscenesTriggerPoints.FirstSceneEntry ||
            Save == null || BlockedBySave(trigger)) return;
        Save.SetCutscenePending(trigger, allowReplay: bypassCompletedCutscenes);
        DataPersistanceManager.instance.SaveGame();
    }

    private void Update()
    {
        if (running || cutScenesList.Count == 0 || Save?.cutsceneFlags == null) return;
        for (int i = 0; i < Save.cutsceneFlags.Count; i++)
        {
            var flag = Save.cutsceneFlags[i];
            if (flag == null || !flag.pending || flag.trigger == CutscenesTriggerPoints.FirstSceneEntry) continue;
            if (BlockedBySave(flag.trigger))
            {
                flag.pending = false;
                DataPersistanceManager.instance.SaveGame();
                continue;
            }
            var scene = FindScene(flag.trigger);
            if (scene == null || failed.Contains(scene)) continue;
            StartCutscene(flag.trigger);
            return;
        }
    }

    private CutScenes FindScene(CutscenesTriggerPoints key) =>
        key == CutscenesTriggerPoints.None ? null :
        cutScenesList.Find(s => s != null && s.TriggerPoint_ToStartCutscene == key);

    public void StartCutscene(CutscenesTriggerPoints trigger)
    {
        if (trigger == CutscenesTriggerPoints.FirstSceneEntry ||
            running || !isActiveAndEnabled || !DataManager.Instance.dataHasLoaded_Check ||
            BlockedBySave(trigger) ||
            !MapManager.Instance || MapManager.Instance.GameplayInputLocked ||
            PlayerManager.Instance.pauseGame || PlayerManager.Instance.npcInteraction ||
            Player_KeyInputs.Instance.freeCam_isPressed || Time.timeScale <= 0) return;
        if (PauseMenuManager.ExistingInstance && PauseMenuManager.ExistingInstance.isActive) return;
        current = FindScene(trigger);
        if (current == null) return;
        var spawnedPlayer = MapManager.SpawnedPlayer;
        if (!spawnedPlayer || !spawnedPlayer.TryGetComponent(out player)) return;
        if (!player || player.isRespawning || Player_CeilingGrab.Instance.isCeilingGrabbing ||
            Player_CeilingGrab.Instance.isCeilingRotation) return;
        brain = CameraController.Instance.CM_Brain;
        if (!brain || !brain.isActiveAndEnabled || !cutsceneCamera)
        {
            Debug.LogError("Assign the Cutscene Camera on MapInfo and check the player Cinemachine Brain.", this);
            return;
        }
        running = true;
        StartCoroutine(Run());
    }

    internal bool TryStartOnEntry(MapManager map)
    {
        var save = Save;
        if (!isActiveAndEnabled || running || gameObject.scene != map.gameObject.scene ||
            save == null || !MapManager.SpawnedPlayer ||
            !MapManager.SpawnedPlayer.TryGetComponent(out player)) return false;

        var scene = FindEntryCutscene(map.mapInfo_ToSave, save);
#if UNITY_EDITOR
        if(StudioTesting)
        {
            int selected=UnityEditor.SessionState.GetInt(StudioKey+"index",-1);
            if(gameObject.scene.path!=UnityEditor.SessionState.GetString(StudioKey+"scene","") ||
                selected<0 || selected>=cutScenesList.Count) return false;
            scene=cutScenesList[selected];
            UnityEditor.SessionState.SetInt(StudioKey+"index",-1);
        }
#endif
        if (scene == null) return false;

        brain = CameraController.ExistingInstance?.CM_Brain;
        if (!brain || !brain.isActiveAndEnabled || !cutsceneCamera) return false;
        current = scene;
        running = true;
        StartCoroutine(Run(map));
        return running;
    }

    private CutScenes FindEntryCutscene(Map_SaveInfo progress, GameData save)
    {
        if (progress != null && (bypassCompletedCutscenes || !progress.firstEntryCutsceneCompleted))
        {
            var firstEntry = FindScene(CutscenesTriggerPoints.FirstSceneEntry);
            if (firstEntry != null && !failed.Contains(firstEntry)) return firstEntry;
        }

        if (save.cutsceneFlags == null) return null;
        foreach (var flag in save.cutsceneFlags)
        {
            if (flag == null || !flag.pending || flag.trigger == CutscenesTriggerPoints.FirstSceneEntry ||
                BlockedBySave(flag.trigger)) continue;
            var scene = FindScene(flag.trigger);
            if (scene != null && !failed.Contains(scene)) return scene;
        }
        return null;
    }

    // Drive each track once per frame. A failed event or destroyed actor must never strand input.
    private IEnumerator Run(MapManager entryMap = null)
    {
        var save = Save;
        var key = current.TriggerPoint_ToStartCutscene;
        var sequence = Sequence(entryMap);
        bool complete = false;
        try
        {
            while (sequence.MoveNext()) yield return sequence.Current;
            complete = true;
        }
        finally
        {
            if (!complete) failed.Add(current);
            Release();
        }
        if (save != null && save == Save)
        {
            if (key == CutscenesTriggerPoints.FirstSceneEntry)
            {
                entryMap.mapInfo_ToSave.firstEntryCutsceneCompleted = true;
                entryMap.SaveMapInfo();
            }
            else
            {
                save.CompleteCutscene(key);
            }
            DataPersistanceManager.instance.SaveGame();
            CutsceneCompleted?.Invoke(key);
        }
    }

    private IEnumerator Sequence(MapManager entryMap)
    {
        ValidateScene(current, validateDialogue: false);
        // Build a fresh runtime list without modifying the authored prefab or scene.
        runtimeEntities.Clear();
        runtimeEntities.Add(player.gameObject);
        runtimeEntities.AddRange(current.moveableEntitiesInCutScene);
        PrepareDialogue();
        Player_KeyInputs.Instance.ClearCutsceneInput();
        if (entryMap)
        {
            CreateOverlay();
            listenerVolume = AudioListener.volume;
            fadingAudio = true;
            if (audioSettings) audioSettings.PrepareMasterVolumeFadeUp();
            SetFade(1f);
            // The opaque cutscene canvas now covers spawn and portal arrival.
            yield return entryMap.PrepareCutsceneArrival();
        }
        float settleDeadline = Time.unscaledTime + 15f;
        while (player.isMoving || player.GetMovementState() != MovementStates.Still ||
               CameraController.Instance.isRotating || Player_Animations.Instance.IsPickupAnimationPending)
        {
            if (Time.unscaledTime > settleDeadline)
                throw new InvalidOperationException("The player did not settle before the cutscene.");
            yield return null;
        }
        player.SetDialoguePreviewsHidden(this, true);
        if (!entryMap)
        {
            CreateOverlay();
            foreach (var frame in Fade(0, 1)) yield return frame;
        }

        var root = MapManager.SpawnedPlayer ? MapManager.SpawnedPlayer : player.gameObject;
        playerStepSound = root.GetComponentInChildren<Player_StepSound>();
        stepsDisplay = root.GetComponentInChildren<StepsDisplay>(true);
        abilityDisplay = root.GetComponentInChildren<Player_AbilityButtonDisplay>(true);
        if (stepsDisplay) stepsDisplay.SetCutsceneHidden(true);
        if (abilityDisplay) abilityDisplay.SetCutsceneHidden(true);
        if (entryMap) PrepareEntryStands();
        if (speaker)
        {
            dialogueRoot = DialogueManager.Instance.dialogueCanvas.GetComponent<RectTransform>();
            if (dialogueRoot)
            {
                // Dialogue_Open and Dialogue_Idle animate the root's anchored Y.
                // Keep its animation local to a full-size, unanimated parent.
                dialogueOffset = new GameObject("Cutscene Dialogue Offset", typeof(RectTransform))
                    .GetComponent<RectTransform>();
                dialogueOffset.SetParent(dialogueRoot.parent, false);
                dialogueOffset.SetSiblingIndex(dialogueRoot.GetSiblingIndex());
                dialogueOffset.anchorMin = Vector2.zero;
                dialogueOffset.anchorMax = Vector2.one;
                dialogueOffset.sizeDelta = Vector2.zero;
                dialogueOffset.anchoredPosition = Vector2.up * 100f;
                dialogueRoot.SetParent(dialogueOffset, false);
            }
        }
        cutsceneCamera.transform.SetPositionAndRotation(brain.transform.position, brain.transform.rotation);
        cutsceneCamera.enabled = true;
        cameraOwned = true;
        cameraCutout = root.GetComponentInChildren<HoleShaderOnOffScript>(true);
        cameraBlockHider = root.GetComponentInChildren<RenderHiderOnContact>(true);
        if (cameraCutout) cameraCutout.SetCutsceneCameraActive(true);
        if (cameraBlockHider) cameraBlockHider.SetCutsceneCameraActive(true);
        cameraOverride = brain.SetCameraOverride(-1, 100, null, cutsceneCamera, 1f, Time.deltaTime);
        var top = Panel(1 - letterboxHeight, 1);
        var bottom = Panel(0, letterboxHeight);
        var firstSegment = current.cutsceneSegmentList[0];
        var first = firstSegment.cutSceneCameraMovement;
        var openingOrbit = StudioShot.OrbitFor(firstSegment);
        if (!openingOrbit && HasCamera(first) && !first.startCameraPosRotFromLast)
            SetPose(first.cutsceneCameraStart);
        var listener = root.GetComponentInChildren<AudioListener>();
        if (listener)
        {
            listenerHome = new FreeCam.TransformHome(listener.transform);
            listener.transform.SetParent(cutsceneCamera.transform, false);
            listener.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        environment = root.GetComponentInChildren<EnviromentalSound_3D>();
        if (environment) environment.SetCutsceneListener(cutsceneCamera.transform);
        // Place actors under black, independently of their movement tracks.
        foreach (var spawn in current.entitySpawnList)
        {
            var actor = Actor(spawn.moveableEntity);
            ApplySpawnPose(actor, spawn);
            if (actor == player.gameObject) movedPlayer = true;
            else
            {
                bool wasActive = openingActors.TryGetValue(actor, out var previous) ? previous.wasActive : actor.activeSelf;
                openingActors[actor] = (wasActive, spawn.keepActiveAfterCutscene);
            }
        }
        foreach (var actor in openingActors.Keys) ActivateOpeningActor(actor);
        foreach (var actor in runtimeEntities)
            if (actor && !actor.activeSelf) actor.SetActive(true);
        if (openingOrbit)
        {
            var subject = openingOrbit.TargetObject(root.GetComponent<PlayerManager>()?.playerBody);
            if (subject)
            {
                var pivot = new Pose(subject.transform.position, subject.transform.rotation);
                var opening = openingOrbit.Evaluate(Pose.identity, Pose.identity, pivot, 0f);
                cutsceneCamera.transform.SetPositionAndRotation(opening.position, opening.rotation);
            }
        }
        if (entryMap) yield return null; // Let Cinemachine evaluate the opening pose under black.
        foreach (var frame in Fade(1, 0)) yield return frame;

        dialogueEndRow = 0;
        foreach (var segment in current.cutsceneSegmentList)
        {
            float start = Time.time;
            movementTracks.Clear();
#if UNITY_EDITOR
            studioLabels.Clear(); studioKeys.Clear(); studioWaits.Clear(); StudioHold=null;
            StudioSegment = current.cutsceneSegmentList.IndexOf(segment);
            StudioStart = start;
#endif
            var camera = segment.cutSceneCameraMovement;
            allowCameraCut = camera != null && camera.advanceWhenCameraLast;
            IEnumerator cameraTrack = null;
            // Resolve before starting concurrent dialogue, even for delayed camera moves.
            if (camera != null && !StudioShot.OrbitFor(segment) &&
                (HasCamera(camera) || camera.waitTime_Camera > 0f || camera.endDelay > 0f))
            {
                cameraTrack = CameraTrack(camera, camera.EndForRow(dialogueEndRow), start);
                tracks.Add(cameraTrack);
                LabelTrack(cameraTrack, "Camera",camera);
            }
            dialogueEndRow = 0;
            var actors = new HashSet<GameObject>();
            foreach (var move in segment.characterMovementList)
            {
                var actor = Actor(move.moveableEntity);
                if (!actors.Add(actor)) continue;
                var path = Path(segment, actor, start);
                movementTracks.Add(path);
                tracks.Add(path);
                LabelTrack(path, "Movement   /   " + actor.name,actor);
            }
            var dialogue = segment.cutsceneDialogue;
            IEnumerator dialogueTrack = null;
            if (speaker && dialogue != null && dialogue.CanStart(speaker.dialogueInfo.dialogueSegments))
            {
                dialogueTrack = Dialogue(dialogue, start);
                tracks.Add(dialogueTrack);
                LabelTrack(dialogueTrack, "Dialogue   /   " + dialogue.speakerName,dialogue);
            }
            if (segment.sound != null && (segment.sound.clip || segment.sound.waitForStop > 0f ||
                segment.sound.waitForCompletion))
            {
                var sound = PlaySound(segment.sound, start);
                tracks.Add(sound);
                LabelTrack(sound, "Sound",segment.sound);
            }
            foreach (var call in segment.functionCall_List)
            {
                var task = InvokeAt(call, start, dialogueTrack);
                tracks.Add(task);
                LabelTrack(task, $"Action {segment.functionCall_List.IndexOf(call)+1:00}   /   " +
                    (call.functionToActivate?.GetPersistentEventCount() > 0 ? call.functionToActivate.GetPersistentMethodName(0) : "Delay"),call);
            }
            // Studio shots layer on top of the base pose. Their light, animation and
            // other cues remain ordinary function waits, even on a shortened shot.
            float? cutAt = null;
            while (true)
            {
                AdvanceTracks(tracks);
                shotChecks.RemoveAll(done => done());
                if (tracks.Count == 0 && shotChecks.Count == 0) break;
                if (allowCameraCut && (tracks.Count == 0 ||
                    (tracks.Count == 1 && tracks[0] == cameraTrack)))
                {
                    cutAt ??= Time.time + CutSceneCameraMovement.CutDelay;
                    if (Time.time >= cutAt.Value)
                    {
                        tracks.Clear();
                        shotChecks.Clear();
                        var shot = StudioShot.Find(segment);
                        if (shot) shot.ClearFade();
                        break;
                    }
                }
                yield return null;
            }
            allowCameraCut = false;
#if UNITY_EDITOR
            StudioHold="Minimum segment length";
#endif
            if (segment.minimumDuration > 0f)
                while (Time.time < start + segment.minimumDuration) yield return null;
#if UNITY_EDITOR
            StudioHold=cutAt.HasValue?"Camera cut delay":"Wait after all tracks";
#endif
            if (cutAt.HasValue)
            {
                while (Time.time < cutAt.Value) yield return null;
                continue;
            }

            float nextSegmentAt = Time.time + segment.waitTimeAfter;
            while (Time.time < nextSegmentAt) yield return null;
        }

#if UNITY_EDITOR
        StudioSegment = -1;
        studioLabels.Clear(); studioKeys.Clear(); studioWaits.Clear(); StudioHold=null;
#endif
        foreach (var frame in Fade(0, 1)) yield return frame;
        RestoreOpeningActorVisibility(completed: true);
        top.enabled = bottom.enabled = false;
        RestoreAudio();
        var controller = CameraController.ExistingInstance;
        if (cameraOwned && controller && player)
        {
            var finalCamera = current.cutsceneSegmentList.Last().cutSceneCameraMovement;
            controller.FacePlayerAfterCutscene(player.CutsceneForward,
                finalCamera?.gameplayCameraHeading ?? MovementDirection.None);
        }
        RestoreCamera();
        RestoreInterface();
        yield return null;
        foreach (var frame in Fade(1, 0)) yield return frame;
    }

    internal static bool AdvanceTracks(List<IEnumerator> active)
    {
        for (int i = 0; i < active.Count; )
        {
            if (active[i].MoveNext()) i++;
            else active.RemoveAt(i);
        }
        return active.Count > 0;
    }

    private void RestoreCamera()
    {
        if (!cameraOwned) return;
        cameraOwned = false;
        if (brain)
        {
            var controller = CameraController.ExistingInstance;
            if (controller && controller.CM_Player) controller.CM_Player.PreviousStateIsValid = false;
            if (cameraOverride >= 0) brain.ReleaseCameraOverride(cameraOverride);
        }
        cameraOverride = -1;
        if (cutsceneCamera) cutsceneCamera.enabled = false;
        if (cameraCutout) cameraCutout.SetCutsceneCameraActive(false);
        if (cameraBlockHider) cameraBlockHider.SetCutsceneCameraActive(false);
        cameraCutout = null;
        cameraBlockHider = null;
    }

    // Recovery has already saved the reward. Keep its visual reveal on the authored cue.
    private void PrepareEntryStands()
    {
        foreach (var segment in current.cutsceneSegmentList)
        foreach (var call in segment.functionCall_List)
        {
            var evt = call.functionToActivate;
            if (evt == null) continue;
            for (int i = 0; i < evt.GetPersistentEventCount(); i++)
            {
                if (evt.GetPersistentTarget(i) is AbilityStand stand && stand &&
                    evt.GetPersistentMethodName(i) == nameof(AbilityStand.RevealAbility) &&
                    evt.GetPersistentListenerState(i) != UnityEventCallState.Off && entryStands.Add(stand))
                    stand.PrepareEntryReveal();
            }
        }
    }

    internal void RecordStandReveal(IEnumerable<Abilities> abilities)
    {
        var data = DataManager.ExistingInstance;
        if (!data || !abilityDisplay || entryStands.Count == 0) return;
        foreach (var ability in abilities)
            if (data.recoveredAbilities.Remove(ability)) abilityDisplay.MarkNewReward(ability);
    }

    private void RestoreInterface()
    {
        if (dialogueOffset)
        {
            if (dialogueRoot && dialogueRoot.parent == dialogueOffset)
            {
                int index = dialogueOffset.GetSiblingIndex();
                dialogueRoot.SetParent(dialogueOffset.parent, false);
                dialogueRoot.SetSiblingIndex(index);
            }
            Destroy(dialogueOffset.gameObject);
            dialogueOffset = null;
        }
        dialogueRoot = null;
        foreach (var stand in entryStands)
            if (stand) stand.SetAbilityVisibility();
        entryStands.Clear();
        if (stepsDisplay) stepsDisplay.SetCutsceneHidden(false);
        if (abilityDisplay) abilityDisplay.SetCutsceneHidden(false);
        stepsDisplay = null;
        abilityDisplay = null;
    }

    private void Release()
    {
        running = false;
        RestoreOpeningActorVisibility(completed: false);
        allowCameraCut = false;
        shotChecks.Clear();
        tracks.Clear();
        movementTracks.Clear();
#if UNITY_EDITOR
        StudioSegment = -1;
        studioLabels.Clear(); studioKeys.Clear(); studioWaits.Clear(); StudioHold=null;
#endif
        runtimeEntities.Clear();
        if (overlay) Destroy(overlay.gameObject);
        FinishAudioFade();
        RestoreAudio();
        RestoreCamera();
        RestoreInterface();
        if (speaker)
        {
            if (DialogueManager.ExistingInstance) DialogueManager.ExistingInstance.CloseCutsceneDialogue(speaker);
            speaker.gameObject.SetActive(false);
            Destroy(speaker.gameObject);
            speaker = null;
        }
        if (player)
        {
            player.SetDialoguePreviewsHidden(this, false);
            if (movedPlayer && player.isActiveAndEnabled && gameObject.scene.isLoaded)
            {
                Physics.SyncTransforms();
                player.UpdateBlocks();
                PlayerManager.Instance.RefreshHorizontalLookTarget();
            }
        }
        movedPlayer = false;
    }

    private UnityEngine.UI.Image Panel(float bottom, float top)
    {
        var image = new GameObject("Black", typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        var rect = image.rectTransform;
        rect.SetParent(overlay.transform, false);
        rect.anchorMin = new Vector2(0, bottom);
        rect.anchorMax = new Vector2(1, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        image.raycastTarget = false;
        image.color = Color.black;
        return image;
    }

    private void CreateOverlay()
    {
        overlay = new GameObject("Cutscene overlay", typeof(Canvas)).GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 32767;
        black = Panel(0, 1);
        audioSettings = FindFirstObjectByType<AudioSettingsManager>();
    }

    private IEnumerable Fade(float from, float to)
    {
        if (!fadingAudio)
        {
            listenerVolume = AudioListener.volume;
            fadingAudio = true;
            if (audioSettings) audioSettings.PrepareMasterVolumeFadeDown();
        }
        for (float t = 0; t < fadeSeconds; t += Time.unscaledDeltaTime)
        {
            SetFade(Mathf.SmoothStep(from, to, t / fadeSeconds));
            yield return null;
        }
        SetFade(to);
        if (to == 0f) FinishAudioFade();
        yield return null;
    }

    private void SetFade(float opacity)
    {
        black.color = new Color(0, 0, 0, opacity);
        // Split the gain between the mixer and the listener so unrouted sources also go silent.
        float gain = Mathf.Sqrt(1f - opacity);
        if (audioSettings) audioSettings.FadeMasterVolumeUp(gain);
        AudioListener.volume = listenerVolume * gain;
    }

    private void FinishAudioFade()
    {
        if (!fadingAudio) return;
        fadingAudio = false;
        AudioListener.volume = listenerVolume;
        if (audioSettings) audioSettings.FinishMasterVolumeFadeUp();
    }

    private void RestoreAudio()
    {
        if (playerStepSound) playerStepSound.StopCutsceneSteps();
        playerStepSound = null;
        if (cutsceneSound)
        {
            cutsceneSound.Stop();
            Destroy(cutsceneSound);
            cutsceneSound = null;
        }
        listenerHome.Restore();
        listenerHome = default;
        if (environment) environment.SetCutsceneListener(null);
        environment = null;
    }

    private IEnumerator PlaySound(CutsceneSound sound, float start)
    {
        if (sound.clip)
        {
            // Keep the previous clip audible until the replacement is due.
            Waiting(sound,"Start delay");
            while (Time.time < start + sound.waitTime) yield return null;
            if (!cutsceneSound)
            {
                cutsceneSound = gameObject.AddComponent<AudioSource>();
                cutsceneSound.playOnAwake = false;
                cutsceneSound.spatialBlend = 0f;
                cutsceneSound.outputAudioMixerGroup = soundOutput;
            }
            cutsceneSound.Stop();
            cutsceneSound.clip = sound.clip;
            cutsceneSound.volume = Mathf.Pow(10f, sound.gainDb / 20f);
            if (sound.Offset > 0f) cutsceneSound.time = sound.Offset;
            cutsceneSound.Play();
            soundEndTime = AudioSettings.dspTime + (sound.clip.length - sound.Offset);
        }
        else if (!cutsceneSound || !cutsceneSound.isPlaying)
            yield break;

        // Without a clip this runs immediately on segment entry. Never extend an earlier stop.
        if (sound.waitForStop > 0f)
        {
            double stop = AudioSettings.dspTime + sound.waitForStop;
            if (stop < soundEndTime)
            {
                cutsceneSound.SetScheduledEndTime(stop);
                soundEndTime = stop;
            }
        }
        Waiting(sound,"Waiting for clip to finish");
        if (sound.waitForCompletion || sound.waitForStop > 0f)
            while (cutsceneSound && cutsceneSound.isPlaying) yield return null;
    }

    private static bool HasCamera(CutSceneCameraMovement c) => c != null &&
        (c.Travels || c.startCameraPosRotFromLast || c.cutsceneCameraStart?.cameraPos != Vector3.zero ||
         c.cutsceneCameraStart?.cameraRot != Vector3.zero);

    private void SetPose(CutSceneCamera pose) =>
        cutsceneCamera.transform.SetPositionAndRotation(pose.cameraPos, Quaternion.Euler(pose.cameraRot));

    private IEnumerator CameraTrack(CutSceneCameraMovement c, CutSceneCamera target, float start)
    {
        bool hasCamera = HasCamera(c);
        if (hasCamera && !c.startCameraPosRotFromLast) SetPose(c.cutsceneCameraStart);
        Waiting(c,"Holding opening pose");
        while (Time.time < start + c.waitTime_Camera) yield return null;
        if (hasCamera && c.Travels)
        {
            Waiting(c,"Travelling");
            var motion = MoveCamera(c, target);
            while (motion.MoveNext()) yield return null;
        }
        Waiting(c,"End hold");
        float releaseAt = Time.time + c.endDelay;
        while (Time.time < releaseAt) yield return null;
    }

    private IEnumerator MoveCamera(CutSceneCameraMovement c, CutSceneCamera target)
    {
        var pos = cutsceneCamera.transform.position;
        var rot = cutsceneCamera.transform.rotation;
        var end = Quaternion.Euler(target.cameraRot);
        float distance = Vector3.Distance(pos, target.cameraPos);
        float duration = c.travelSeconds > 0f ? c.travelSeconds : (distance > 0 ? distance : Quaternion.Angle(rot, end)) / c.cameraSpeed;
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            float progress = c.Progress(t / duration);
            cutsceneCamera.transform.SetPositionAndRotation(Vector3.Lerp(pos, target.cameraPos, progress),
                Quaternion.Slerp(rot, end, progress));
            yield return null;
        }
        SetPose(target);
    }

    private GameObject Actor(int index)
    {
        if (index < 0 || index >= runtimeEntities.Count || !runtimeEntities[index])
            throw new InvalidOperationException($"Missing cutscene entity {index}");
        return runtimeEntities[index];
    }

    internal static Vector3 LocalDirection(Vector3 forward, CharacterMovementDirections action)
    {
        return action switch
        {
            CharacterMovementDirections.Forward => forward,
            CharacterMovementDirections.Backward or CharacterMovementDirections.TurnAround => -forward,
            CharacterMovementDirections.Left or CharacterMovementDirections.TurnLeft =>
                new Vector3(-forward.z, 0f, forward.x),
            CharacterMovementDirections.Right or CharacterMovementDirections.TurnRight =>
                new Vector3(forward.z, 0f, -forward.x),
            _ => Vector3.zero
        };
    }

    private void ApplySpawnPose(GameObject actor, CutsceneEntitySpawn spawn)
    {
        if (spawn.placeAtOrigin || spawn.spawnLocation != Vector3.zero) actor.transform.position = spawn.spawnLocation;
        var direction = WorldDirection(spawn.spawnRotation);
        if (direction == Vector3.zero) return;
        if (actor == player.gameObject) player.FaceCutsceneDirection(direction);
        else actor.transform.rotation = Quaternion.LookRotation(direction);
    }

    private void ActivateOpeningActor(GameObject actor)
    {
        actor.SetActive(true);
        for (var parent = actor.transform.parent; parent && !actor.activeInHierarchy; parent = parent.parent)
        {
            if (parent.gameObject.activeSelf) continue;
            enabledActorParents.Add(parent.gameObject);
            parent.gameObject.SetActive(true);
        }
    }

    private void RestoreOpeningActorVisibility(bool completed)
    {
        foreach (var pair in openingActors)
        {
            if (!pair.Key) continue;
            if (completed && pair.Value.keepActive) ActivateOpeningActor(pair.Key);
            else pair.Key.SetActive(!completed && pair.Value.wasActive);
        }
        foreach (var parent in enabledActorParents)
        {
            if (!parent) continue;
            bool needed = completed && openingActors.Any(pair =>
                pair.Key && pair.Value.keepActive && pair.Key.transform.IsChildOf(parent.transform));
            if (!needed) parent.SetActive(false);
        }
        openingActors.Clear();
        enabledActorParents.Clear();
    }

    internal static Vector3 WorldDirection(MovementDirection facing) => facing switch
    {
        MovementDirection.Forward => Vector3.forward,
        MovementDirection.Backward => Vector3.back,
        MovementDirection.Left => Vector3.left,
        MovementDirection.Right => Vector3.right,
        _ => Vector3.zero
    };

    private IEnumerator Path(CutSceneSegment segment, GameObject actor, float start)
    {
        var movement = actor.GetComponent<Movement>();
        void Face(Vector3 dir)
        {
            if (movement) movement.FaceCutsceneDirection(dir);
            else actor.transform.rotation = Quaternion.LookRotation(dir);
        }
        foreach (var move in segment.characterMovementList)
        {
            if (Actor(move.moveableEntity) != actor) continue;
            Waiting(actor,"Start delay");
            while (Time.time < start + move.waitTime_Movement) yield return null;
            if (movement == player) movedPlayer = true;
            foreach (var step in move.characterMovement)
            {
                if (step == CharacterMovementDirections.None) continue;
                Waiting(actor,step.ToString());
                // Read the current body facing, including turns made between steps.
                var forward = movement ? movement.CutsceneForward :
                    Vector3.ProjectOnPlane(actor.transform.forward, Vector3.up).normalized;
                if (forward == Vector3.zero) continue;
                var direction = LocalDirection(forward, step);
                if (step != CharacterMovementDirections.Forward) Face(direction);
                if (step is CharacterMovementDirections.TurnLeft or CharacterMovementDirections.TurnRight
                    or CharacterMovementDirections.TurnAround)
                {
                    float next = Time.time + move.turnWait;
                    while (Time.time < next) yield return null;
                    continue;
                }
                BlockInfo startBlock = null;
                float speed = movement ? movement.GetCutsceneWalkSpeed(out startBlock) : Movement.DefaultWalkSpeed;
                speed *= move.Pace;
                if (movement) movement.AnimateCutsceneStep();
                var destination = actor.transform.position + direction;
                // Show the landing frame before the next action can turn or start another step.
                do
                {
                    actor.transform.position = Vector3.MoveTowards(actor.transform.position, destination, speed * Time.deltaTime);
                    yield return null;
                }
                while (actor.transform.position != destination);
                actor.transform.position = destination;
                if (movement && movement == player && playerStepSound)
                    playerStepSound.PlayCutsceneStep(startBlock, movement.GetCutsceneGroundBlock());
                Waiting(actor,"Step hold");
                float resumeAt = Time.time + move.stepWait;
                while (Time.time < resumeAt) yield return null;
            }
        }
    }

    // Call from a UnityEvent listener that starts asynchronous work.
    public void WaitForFunctionCompletion(Func<bool> isComplete)
    {
        if (isComplete == null) throw new ArgumentNullException(nameof(isComplete));
        if (functionCompletionChecks == null)
            throw new InvalidOperationException("Register completion while the cutscene function is being invoked.");
        functionCompletionChecks.Add(isComplete);
    }

    private IEnumerator InvokeAt(FunctionCall call, float start, IEnumerator dialogueTrack)
    {
        if ((call.waitForDialogue && dialogueTrack != null) || (call.waitForMovement && movementTracks.Count > 0))
        {
            while ((call.waitForDialogue && tracks.Contains(dialogueTrack)) || (call.waitForMovement && Moving))
            {
                Waiting(call,call.waitForMovement && Moving ?
                    (call.waitForDialogue && tracks.Contains(dialogueTrack)?"Movement and dialogue":"Movement"):"Dialogue");
                yield return null;
            }
            start = Time.time;
        }
        Waiting(call,"Delay");
        while (Time.time < start + call.waitTime_Script) yield return null;
        var completionChecks = new List<Func<bool>>();
        functionCompletionChecks = completionChecks;
        try
        {
            call.functionToActivate?.Invoke();
        }
        finally
        {
            functionCompletionChecks = null;
        }

        Waiting(call,"Registered operation");
        while (completionChecks.Count > 0)
        {
            completionChecks.RemoveAll(isComplete => isComplete());
            if (completionChecks.Count > 0) yield return null;
        }
        if (call.holdAfterCall > 0f)
        {
            Waiting(call,"Hold after completion");
            float end = Time.time + call.holdAfterCall;
            while (Time.time < end) yield return null;
        }
    }

    [ContextMenu("Validate cutscenes")]
    private void ValidateAll()
    {
        var keys = new HashSet<CutscenesTriggerPoints>();
        foreach (var scene in cutScenesList)
        {
            if (!keys.Add(scene.TriggerPoint_ToStartCutscene))
                throw new InvalidOperationException($"Duplicate cutscene key {scene.TriggerPoint_ToStartCutscene}");
            ValidateScene(scene);
        }
        Debug.Log($"Validated {keys.Count} cutscene definitions.", this);
    }

    internal static void ValidateScene(CutScenes scene, bool validateDialogue = true)
    {
        var key = scene.TriggerPoint_ToStartCutscene;
        if (key == CutscenesTriggerPoints.None || scene.cutsceneSegmentList.Count == 0)
            throw new InvalidOperationException($"Cutscene {key} needs a trigger key and at least one segment.");
        string[] lines = null;
        foreach (var segment in scene.cutsceneSegmentList)
        {
            foreach (var entry in segment.characterMovementList)
            {
                int index = entry.moveableEntity;
                if (index == 0) continue; // The player is instantiated at runtime.
                if (index < 0 || index > scene.moveableEntitiesInCutScene.Count ||
                    !scene.moveableEntitiesInCutScene[index - 1])
                    throw new InvalidOperationException($"{key} has no entity at slot {index}.");
            }
            if (!validateDialogue || !scene.cutsceneDocument_ToUseInCutscene ||
                segment.cutsceneDialogue == null || segment.cutsceneDialogue.speakerName == NPCs.None) continue;
            lines ??= scene.cutsceneDocument_ToUseInCutscene.text.TrimEnd('\r', '\n').Split('\n');
            ValidateRows(lines, segment.cutsceneDialogue.dialogueSegmentNo + 1);
        }
    }

    internal static void ValidateRows(string[] lines, int row)
    {
        if (row < 1 || row >= lines.Length)
            throw new InvalidOperationException($"No dialogue at index {row}.");
        bool ended = false;
        for (int i = 0; i < lines.Length; i++)
        {
            var cells = lines[i].Split(';');
            if (cells.Length != 63)
                throw new InvalidOperationException($"CSV row {i + 1} needs 63 columns including M and N.");
            if (i < row || ended) continue;
            if (i == row && string.IsNullOrWhiteSpace(cells[4]))
                throw new InvalidOperationException($"Missing E marker at dialogue index {row}.");
            ended = !string.IsNullOrWhiteSpace(cells[5]);
        }
        if (!ended) throw new InvalidOperationException($"Missing F marker after dialogue index {row}.");
    }

    private void PrepareDialogue()
    {
        var sheet = current.cutsceneDocument_ToUseInCutscene;
        if (!sheet) return;
        foreach (var segment in current.cutsceneSegmentList)
        {
            if (segment.cutsceneDialogue == null || segment.cutsceneDialogue.speakerName == NPCs.None ||
                segment.cutsceneDialogue.dialogueSegmentNo < 0) continue;

            var host = new GameObject("Cutscene dialogue");
            host.SetActive(false);
            var reader = host.AddComponent<Interactable_NPC>();
            if (reader.LoadCutscene(sheet))
            {
                speaker = reader;
                host.SetActive(true);
            }
            else Destroy(host);
            return;
        }
    }

    private IEnumerator Dialogue(CutsceneDialogue line, float start)
    {
        if (line.waitForMovement && movementTracks.Count > 0)
        {
            Waiting(line,"Movement");
            while (Moving) yield return null;
            start = Time.time;
        }
        Waiting(line,"Start delay");
        while (Time.time < start + line.waitTime_Dialogue) yield return null;
        Waiting(line,"Reading or awaiting input");
        var actor = line.actor;
        if (actor && (!actor.isActiveAndEnabled || !actor.anim || !actor.anim.isActiveAndEnabled))
            Debug.LogWarning($"Cutscene dialogue {line.dialogueSegmentNo}: {actor.name} needs an active scene NPC and Animator for dialogue animations.", actor);
        // A prefab asset can provide a name, but must never receive runtime interaction state.
        bool hasActor = actor && actor.gameObject.scene.IsValid();
        var name = actor && actor.characterName != NPCs.None ? actor.characterName : line.speakerName;
        speaker.ShowCutsceneRow(line.dialogueSegmentNo, name,
            hasActor ? actor : null);
        while (speaker && speaker.isInteracting)
        {
            if (hasActor && !actor) throw new InvalidOperationException("Cutscene actor was destroyed during dialogue.");
            yield return null;
        }
        if (!speaker || speaker.InvalidCutsceneLink) throw new InvalidOperationException("Cutscene dialogue interrupted.");
        dialogueEndRow = DialogueManager.Instance.currentSegement + 1;
        DialogueManager.Instance.CloseCutsceneDialogue(speaker);
    }
}

[Serializable]
public class CutsceneFlag
{
    public CutscenesTriggerPoints trigger;
    public bool pending;
}

[Serializable]
public class CutScenes
{
    public CutscenesTriggerPoints TriggerPoint_ToStartCutscene;
    public TextAsset cutsceneDocument_ToUseInCutscene;

    [Tooltip("The player is added automatically at runtime as entity 0. Element 0 here is entity 1, Element 1 is entity 2, and so on.")]
    public List<GameObject> moveableEntitiesInCutScene = new();

    [Tooltip("Actor positions and rotations to apply while the opening screen is black.")]
    public List<CutsceneEntitySpawn> entitySpawnList = new();

    public List<CutSceneSegment> cutsceneSegmentList = new List<CutSceneSegment>();
}

[Serializable]
public class CutSceneSegment
{
    [Min(0f), Tooltip("Seconds to wait after every operation in this segment has finished.")]
    public float waitTimeAfter;
    [HideInInspector] public string studioId;
    [Min(0f), Tooltip("Minimum time on screen, including parallel tracks, before the final wait.")]
    public float minimumDuration;

    [Header("Camera")]
    public CutSceneCameraMovement cutSceneCameraMovement = new();

    [Header("Movement")]
    public List<CharacterMovement> characterMovementList = new List<CharacterMovement>();

    [Header("Dialogue")]
    public CutsceneDialogue cutsceneDialogue = new();

    [Header("Sound")]
    public CutsceneSound sound = new();

    [Header("Functions")]
    [Tooltip("Add one entry per timing. Each entry has its own delay and dialogue wait.")]
    public List<FunctionCall> functionCall_List = new List<FunctionCall>();
}

[Serializable]
public class CutsceneSound
{
    [Tooltip("Replaces the current cutscene sound when playback starts. Leave empty to keep it playing.")]
    public AudioClip clip;
    [Min(0f)] public float startOffset;
    [Range(-60f, 0f)] public float gainDb;
    public float Offset => clip ? Mathf.Clamp(startOffset, 0f, Mathf.Max(0f, clip.length - .01f)) : 0f;
    [Min(0f), Tooltip("Delay before starting a new clip. Ignored if Clip is empty.")] public float waitTime;
    [Min(0f), Tooltip("Stop after this many seconds from clip start, or from segment start if Clip is empty. The segment waits for that stop. Zero schedules no stop.")] public float waitForStop;
    [Tooltip("Wait until playback ends even without a scheduled stop. Leave off for audio that should continue across segments.")]
    public bool waitForCompletion;
}

[Serializable]
public class CutSceneCameraMovement
{
    [Tooltip("World direction for the gameplay camera when this is the final segment. None faces the player.")]
    public MovementDirection gameplayCameraHeading;
    [Tooltip("Hold this segment's starting camera pose before movement begins.")]
    public float waitTime_Camera;
    [Min(0f), Tooltip("Hold the final camera pose before the camera track completes. Other segment tracks keep running.")]
    public float endDelay;
    public const float CutDelay = 0.5f;
    [Tooltip("Once only the camera remains, advance after 0.5 seconds and skip the remaining camera and segment waits.")]
    public bool advanceWhenCameraLast;
    [Tooltip("Accelerate smoothly from rest.")] public bool smoothStart;
    [Tooltip("Slow smoothly to a stop at the destination.")] public bool smoothEnd;
    public bool startCameraPosRotFromLast;
    [Tooltip("Blocks per second, or degrees per second for a pure turn. Zero holds the start pose.")] public float cameraSpeed;
    [Min(0f), Tooltip("Base move duration in seconds. Zero uses Speed.")] public float travelSeconds;
    public bool useCustomEase;
    public AnimationCurve ease = AnimationCurve.Linear(0, 0, 1, 1);
    public bool Travels => travelSeconds > 0f || cameraSpeed > 0f;
    public CutSceneCamera cutsceneCameraStart = new();
    public CutSceneCamera cutsceneCameraEnd = new();
    [Tooltip("Optional destinations keyed by the previous segment's final dialogue index (column A).")]
    public List<CutSceneCameraBranch> dialogueEndOverrides = new();

    public float Progress(float t)
    {
        if (useCustomEase && ease != null && ease.length >= 2)
            return Mathf.Clamp01(ease.Evaluate(t));
        // Cubic Hermite interpolation. Each toggle zeros one endpoint's velocity.
        // Both together give the same smoothstep curve as the screen fade.
        float progress = t;
        if (smoothStart) progress -= t * (1f - t) * (1f - t);
        if (smoothEnd) progress += t * t * (1f - t);
        return progress;
    }

    internal CutSceneCamera EndForRow(int row)
    {
        if (row > 0 && dialogueEndOverrides != null)
            foreach (var branch in dialogueEndOverrides)
                if (branch != null && branch.dialogueRow == row && branch.destination != null)
                    return branch.destination;
        return cutsceneCameraEnd;
    }
}

[Serializable]
public class CutSceneCameraBranch
{
    [Min(1)] public int dialogueRow = 1;
    public CutSceneCamera destination = new();
}

[Serializable]
public class CutSceneCamera
{
    public Vector3 cameraPos;
    public Vector3 cameraRot;
}

[Serializable]
public class CharacterMovement
{
    [Min(0), Tooltip("0 = spawned player, 1 = first Inspector entity, 2 = second Inspector entity, etc.")]
    public int moveableEntity;
    [Tooltip("Delay before actions begin.")]
    public float waitTime_Movement;
    [Min(0f), Tooltip("Seconds to pause after each one-block step, including the final step. Turns in place are immediate.")]
    public float stepWait;
    [Min(0f)] public float turnWait;
    [Min(0f), Tooltip("Zero preserves the actor's regular walk speed.")] public float speedMultiplier;
    public float Pace => speedMultiplier > 0f ? Mathf.Clamp(speedMultiplier, .1f, 5f) : 1f;
    [Tooltip("Actions are relative to the current facing. Left turns and walks one block. Turn Left only rotates.")]
    public List<CharacterMovementDirections> characterMovement = new();
}

[Serializable]
public class CutsceneEntitySpawn
{
    [Min(0), Tooltip("0 = spawned player, 1 = first Inspector entity, 2 = second Inspector entity, etc.")]
    public int moveableEntity;
    [Tooltip("World position. Zero keeps the actor's current position.")]
    public Vector3 spawnLocation;
    public bool placeAtOrigin;
    [Tooltip("World facing. None keeps the actor's current facing.")]
    public MovementDirection spawnRotation;
    [Tooltip("Keep this actor active after the cutscene. Applies to scene actors only.")]
    public bool keepActiveAfterCutscene;
}

[Serializable]
public class CutsceneDialogue
{
    public float waitTime_Dialogue;
    public bool waitForMovement;
    [Min(0), Tooltip("Zero-based dialogue row. 0 is the first data row below the CSV header.")]
    public int dialogueSegmentNo;
    [Tooltip("Select a speaker to enable dialogue. Provides the display name when Actor has no name.")]
    public NPCs speakerName;
    [Tooltip("Drag the speaking NPC from the scene here. Its character name, color and Animator take priority over Speaker Name.")]
    public Interactable_NPC actor;

    internal bool CanStart(IReadOnlyList<DialogueSegment> rows)
    {
        int index = dialogueSegmentNo;
        if (speakerName == NPCs.None || index < 0 || index >= rows.Count || !rows[index].firstSegment ||
            !rows[index].languageDialogueList.Any(text => !string.IsNullOrWhiteSpace(text)))
            return false;

        // E marks a valid entry point. Once started, only F ends the dialogue.
        for (int i = index; i < rows.Count; i++)
            if (rows[i].lastSegment) return true;

        return false;
    }
}

[Serializable]
public class FunctionCall
{
    public enum RehearsalEffect { Automatic, ShowObject, HideObject, EnableLight, DisableLight, PlayAnimation }

    [Min(0f), Tooltip("Delay in seconds for this action. It starts with the segment unless Wait For Dialogue is enabled.")]
    public float waitTime_Script;
    [Tooltip("Start this call's delay after the player closes this segment's dialogue.")]
    public bool waitForDialogue;
    public bool waitForMovement;
    [Min(0f)] public float holdAfterCall;
    [Tooltip("Synchronous listeners finish on return. Listeners that start asynchronous work can register a completion check with CutSceneManager.")]
    public UnityEvent functionToActivate = new UnityEvent();
    public RehearsalEffect rehearsalEffect;
    public GameObject rehearsalTarget;
    public AnimationClip rehearsalClip;
}


public enum CharacterMovementDirections
{
    None = 0,
    Forward = 1,
    Backward = 2,
    Left = 3,
    Right = 4,
    TurnLeft = 5,
    TurnRight = 6,
    TurnAround = 7,
}
