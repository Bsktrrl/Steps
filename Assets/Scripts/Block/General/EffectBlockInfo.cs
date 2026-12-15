using UnityEngine;

#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[ExecuteAlways]
public class EffectBlockInfo : MonoBehaviour
{
    [Header("Editor behavior")]
    [Tooltip("If true, removes duplicates so only 1 per type remains (Editor only).")]
    [SerializeField] private bool removeDuplicatesInEditor = true;

    [Header("Is Added (synced from children)")]
    public bool effectBlock_SpawnPoint_isAdded;
    public bool effectBlock_Teleporter_isAdded;
    [SerializeField] private bool effectBlock_Moveable_isAdded;
    public bool effectBlock_MushroomCircle_isAdded;

    private void Awake()
    {
        if (Application.IsPlaying(gameObject))
            ApplyMovementCostFromComponents();
    }

    private void OnEnable()
    {
        RefreshEffectInfo();
    }

    private void OnTransformChildrenChanged()
    {
        RefreshEffectInfo();
    }

    private void RefreshEffectInfo()
    {
        if (Application.IsPlaying(gameObject))
        {
            SyncIsAddedFlagsFromChildren(ReadEffectTypes());
            return;
        }
#if UNITY_EDITOR
        QueueEditorRefresh();
#endif
    }

    private void ApplyMovementCostFromComponents()
    {
        if (!TryGetComponent(out Block_Teleport _) || !TryGetComponent(out BlockInfo info))
            return;
        if (info.movementCost == 0 && info.movementCost_Temp == 0)
            return;

        info.movementCost = 0;
        info.movementCost_Temp = 0;
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
            RecordEditorChanges(info);
#endif
    }

    private static int EffectBit(EffectVisualType type)
    {
        return 1 << (int)type;
    }

    private int ReadEffectTypes()
    {
        int types = 0;
        Transform parent = transform;
        for (int i = 0; i < parent.childCount; i++)
        {
            if (parent.GetChild(i).TryGetComponent(out EffectVisualMarker marker))
                types |= EffectBit(marker.type);
        }
        return types;
    }

    private void SyncIsAddedFlagsFromChildren(int types)
    {
        bool spawnPoint = (types & EffectBit(EffectVisualType.SpawnPoint)) != 0;
        bool teleporter = (types & EffectBit(EffectVisualType.Teleporter)) != 0;
        bool moveable = (types & EffectBit(EffectVisualType.Moveable)) != 0;
        bool mushroomCircle = (types & EffectBit(EffectVisualType.MushroomCircle)) != 0;
        if (effectBlock_SpawnPoint_isAdded == spawnPoint && effectBlock_Teleporter_isAdded == teleporter &&
            effectBlock_Moveable_isAdded == moveable && effectBlock_MushroomCircle_isAdded == mushroomCircle)
            return;

        effectBlock_SpawnPoint_isAdded = spawnPoint;
        effectBlock_Teleporter_isAdded = teleporter;
        effectBlock_Moveable_isAdded = moveable;
        effectBlock_MushroomCircle_isAdded = mushroomCircle;
#if UNITY_EDITOR
        if (!Application.IsPlaying(gameObject))
            RecordEditorChanges(this);
#endif
    }

#if UNITY_EDITOR
    private static readonly HashSet<EffectBlockInfo> pendingRefreshes = new HashSet<EffectBlockInfo>();
    private static readonly List<EffectBlockInfo> refreshBatch = new List<EffectBlockInfo>();

    [InitializeOnLoadMethod]
    private static void InstallEditorRefresh()
    {
        EditorApplication.update += ProcessEditorRefreshes;
        ObjectChangeEvents.changesPublished += QueueChangedBlocks;
    }

    private static void QueueChangedBlocks(ref ObjectChangeEventStream stream)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        for (int i = 0; i < stream.length; i++)
        {
            if (stream.GetEventType(i) != ObjectChangeKind.ChangeGameObjectStructure)
                continue;

            stream.GetChangeGameObjectStructureEvent(i, out ChangeGameObjectStructureEventArgs change);
            if (EditorUtility.InstanceIDToObject(change.instanceId) is GameObject changed &&
                changed.TryGetComponent(out EffectBlockInfo block))
                block.QueueEditorRefresh();
        }
    }

    private void OnValidate()
    {
        QueueEditorRefresh();
    }

    private void QueueEditorRefresh()
    {
        // OnValidate can run on Unity's loading thread.
        lock (pendingRefreshes)
            pendingRefreshes.Add(this);
    }

    private static void ProcessEditorRefreshes()
    {
        lock (pendingRefreshes)
        {
            if (pendingRefreshes.Count == 0)
                return;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                refreshBatch.AddRange(pendingRefreshes);
            pendingRefreshes.Clear();
        }

        EffectBlockManager[] managers = null;
        foreach (EffectBlockInfo block in refreshBatch)
        {
            if (block && block.gameObject.scene.isLoaded)
                block.EditorRefresh(ref managers);
        }
        refreshBatch.Clear();
    }

    private void EditorRefresh(ref EffectBlockManager[] managers)
    {
        ApplyMovementCostFromComponents();
        if (!TryGetComponent(out BlockInfo info) || (info.blockType != BlockType.Cube && info.blockType != BlockType.Slab))
        {
            SyncIsAddedFlagsFromChildren(ReadEffectTypes());
            return;
        }

        int types = ReadEditorEffects();
        int missing = RequiredEffectTypes() & ~types;
        if (missing != 0)
        {
            managers ??= Resources.FindObjectsOfTypeAll<EffectBlockManager>();
            EffectBlockManager manager = FindManagerForScene(managers);
            if (manager)
            {
                EnsureVisual(manager.effectBlock_SpawnPoint_Prefab, EffectVisualType.SpawnPoint, missing);
                EnsureVisual(manager.effectBlock_RefillSteps_Prefab, EffectVisualType.RefillSteps, missing);
                EnsureVisual(manager.effectBlock_Pusher_Prefab, EffectVisualType.Pusher, missing);
                EnsureVisual(manager.effectBlock_Teleporter_Prefab, EffectVisualType.Teleporter, missing);
                EnsureVisual(manager.effectBlock_Moveable_Prefab, EffectVisualType.Moveable, missing);
                EnsureVisual(manager.effectBlock_MushroomCircle_Prefab, EffectVisualType.MushroomCircle, missing);
                types = ReadEffectTypes();
            }
        }

        SyncIsAddedFlagsFromChildren(types);
    }

    private int RequiredEffectTypes()
    {
        int types = 0;
        if (TryGetComponent(out Block_Checkpoint _))
            types |= EffectBit(EffectVisualType.SpawnPoint);
        if (TryGetComponent(out Block_RefillSteps _))
            types |= EffectBit(EffectVisualType.RefillSteps);
        if (TryGetComponent(out Block_Pusher _))
            types |= EffectBit(EffectVisualType.Pusher);
        if (TryGetComponent(out Block_Teleport _))
            types |= EffectBit(EffectVisualType.Teleporter);
        if (TryGetComponent(out Block_Moveable _))
            types |= EffectBit(EffectVisualType.Moveable);
        if (TryGetComponent(out Block_MushroomCircle _))
            types |= EffectBit(EffectVisualType.MushroomCircle);
        return types;
    }

    private void EnsureVisual(GameObject prefab, EffectVisualType type, int missing)
    {
        if (!prefab || (missing & EffectBit(type)) == 0)
            return;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, transform);
        if (!instance)
            return;

        Undo.RegisterCreatedObjectUndo(instance, $"Create {type} effect visual");
        if (!instance.TryGetComponent(out EffectVisualMarker marker))
            marker = Undo.AddComponent<EffectVisualMarker>(instance);
        if (marker.type != type)
        {
            Undo.RecordObject(marker, "Set block effect type");
            marker.type = type;
            RecordEditorChanges(marker);
        }
        instance.transform.SetAsLastSibling();
    }

    private int ReadEditorEffects()
    {
        int types = 0;
        Transform parent = transform;
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            if (!child.TryGetComponent(out EffectVisualMarker marker))
                continue;

            int type = EffectBit(marker.type);
            if (removeDuplicatesInEditor && (types & type) != 0)
                Undo.DestroyObjectImmediate(child.gameObject);
            types |= type;
        }
        return types;
    }

    private EffectBlockManager FindManagerForScene(EffectBlockManager[] managers)
    {
        EffectBlockManager fallback = null;
        foreach (EffectBlockManager manager in managers)
        {
            if (!manager)
                continue;
            if (manager.gameObject.scene == gameObject.scene)
                return manager;
            if (!fallback || (!fallback.gameObject.scene.IsValid() && manager.gameObject.scene.isLoaded))
                fallback = manager;
        }
        return fallback;
    }

    private void RecordEditorChanges(Component changed)
    {
        if (!gameObject.scene.isLoaded)
            return;

        EditorUtility.SetDirty(changed);
        PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif
}
