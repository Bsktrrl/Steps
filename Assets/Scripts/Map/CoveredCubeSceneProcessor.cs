#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// Work on Unity's build copy so that editing the level never strips a prefab or scene asset.
public sealed class CoveredCubeSceneProcessor : IProcessSceneWithReport
{
    private sealed class Cube
    {
        public BlockInfo Info;
        public BoxCollider Collider;
        public Rigidbody Body;
        public EffectBlockInfo Effects;
        public int Layer;
    }

    private static readonly Vector3Int[] Sides =
    {
        Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right,
        new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
    };

    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (report != null && scene.IsValid())
            ProcessLevel(scene);
    }

    private static void ProcessLevel(Scene scene)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        MapManager map = null;
        foreach (GameObject root in roots)
        {
            // A moveable block can carry ordinary terrain. Leave that scene's terrain intact.
            if (root.GetComponentInChildren<Block_Moveable>(true))
                return;

            if (!map)
                map = root.GetComponentInChildren<MapManager>();
        }

        if (!map)
            return;

        var grid = new Dictionary<Vector3Int, Cube>();
        var partialBlocks = new HashSet<Vector3Int>();
        var blocks = new List<BlockInfo>();
        var components = new List<Component>();
        var staticParents = new Dictionary<Transform, bool>();
        foreach (GameObject root in roots)
        {
            root.GetComponentsInChildren(false, blocks);
            foreach (BlockInfo block in blocks)
            {
                Vector3 position = block.transform.position;
                Vector3Int cell = block.GridPosition;
                if ((position - (Vector3)cell).sqrMagnitude > 0.000001f)
                {
                    if ((block.blockType == BlockType.Slab || block.blockType == BlockType.Slope || block.blockType == BlockType.Stair) &&
                        Mathf.Abs(position.x - cell.x) < 0.001f && Mathf.Abs(position.z - cell.z) < 0.001f)
                        partialBlocks.Add(new Vector3Int(cell.x, Mathf.FloorToInt(position.y), cell.z));
                    continue;
                }

                // Overlapping blocks make this cell ambiguous even if one of them is a plain cube.
                if (grid.ContainsKey(cell))
                    grid[cell] = null;
                else
                    grid.Add(cell, ReadPlainCube(block, components, staticParents));
            }
        }

        foreach (Vector3Int cell in partialBlocks)
            grid.Remove(cell);

        var covered = new List<Vector3Int>();
        foreach (var entry in grid)
        {
            if (entry.Value != null && IsSolidNeighbor(grid, entry.Key + Vector3Int.up, entry.Value))
                covered.Add(entry.Key);
        }

        if (covered.Count == 0)
            return;

        HashSet<Transform> referenced = FindReferencedObjects(roots, scene, components);
        // Keep referenced blocks and groups out of the shell test too. Scripts may change their state.
        var referencedCells = new List<Vector3Int>();
        foreach (var entry in grid)
        {
            if (entry.Value != null && HasReferencedParent(entry.Value.Info.transform, referenced))
                referencedCells.Add(entry.Key);
        }
        foreach (Vector3Int cell in referencedCells)
            grid[cell] = null;

        var enclosed = new List<Transform>();
        int coveredCount = 0;
        foreach (Vector3Int cell in covered)
        {
            Cube cube = grid[cell];
            if (cube == null || !IsSolidNeighbor(grid, cell + Vector3Int.up, cube))
                continue;

            bool fullyEnclosed = true;
            foreach (Vector3Int side in Sides)
            {
                if (IsSolidNeighbor(grid, cell + side, cube))
                    continue;
                fullyEnclosed = false;
                break;
            }

            if (!fullyEnclosed && !cube.Body && !cube.Effects)
                continue;

            if (fullyEnclosed)
            {
                enclosed.Add(cube.Info.transform);
                Object.DestroyImmediate(cube.Collider);
                Object.DestroyImmediate(cube.Info);
            }

            if (cube.Body)
                Object.DestroyImmediate(cube.Body);
            if (cube.Effects)
                Object.DestroyImmediate(cube.Effects);
            coveredCount++;
        }

        map.SetEnclosedCubes(enclosed.ToArray());
        Debug.Log($"{scene.name}: trimmed {coveredCount} covered terrain cubes, including {enclosed.Count} enclosed cubes.");
    }

    private static Cube ReadPlainCube(BlockInfo block, List<Component> components, Dictionary<Transform, bool> staticParents)
    {
        if (!block.enabled || !block.gameObject.isStatic || block.blockType != BlockType.Cube ||
            block.blockElement == BlockElement.Ice || !HasStaticParents(block.transform.parent, staticParents) ||
            !block.TryGetComponent(out BoxCollider box) || !box.enabled || box.isTrigger || box.includeLayers.value != 0 || box.excludeLayers.value != 0 ||
            box.center != Vector3.zero || box.size != Vector3.one || block.transform.lossyScale != Vector3.one ||
            Quaternion.Angle(block.transform.rotation, Quaternion.Euler(0f, Mathf.Round(block.transform.eulerAngles.y / 90f) * 90f, 0f)) > 0.05f)
            return null;

        if (block.TryGetComponent(out Rigidbody body) &&
            (!body.isKinematic || !body.detectCollisions || body.includeLayers.value != 0 || body.excludeLayers.value != 0))
            return null;

        block.GetComponentsInChildren(true, components);
        foreach (Component component in components)
        {
            if (!component || (component != block && component != box && component != body &&
                !(component is Transform || component is MeshRenderer || component is MeshFilter ||
                  component is LODGroup || component is SkinnedMeshRenderer || component is NumberDisplay ||
                  (component is EffectBlockInfo && component.gameObject == block.gameObject))))
                return null;
        }

        block.TryGetComponent(out EffectBlockInfo effects);
        if (effects && (effects.effectBlock_SpawnPoint_isAdded || effects.effectBlock_Teleporter_isAdded ||
                        effects.effectBlock_MushroomCircle_isAdded))
            return null;

        return new Cube { Info = block, Collider = box, Body = body, Effects = effects, Layer = block.gameObject.layer };
    }

    private static bool HasStaticParents(Transform parent, Dictionary<Transform, bool> staticParents)
    {
        if (!parent)
            return true;
        if (staticParents.TryGetValue(parent, out bool isStatic))
            return isStatic;

        // Parent groups may be transforms only. Any controller, animation or collider excludes the branch.
        isStatic = parent.GetComponents<Component>().Length == 1 && HasStaticParents(parent.parent, staticParents);
        staticParents.Add(parent, isStatic);
        return isStatic;
    }

    private static bool IsSolidNeighbor(Dictionary<Vector3Int, Cube> grid, Vector3Int cell, Cube cube)
    {
        return grid.TryGetValue(cell, out Cube neighbor) && neighbor != null &&
            neighbor.Layer == cube.Layer;
    }

    private static HashSet<Transform> FindReferencedObjects(GameObject[] roots, Scene scene, List<Component> components)
    {
        var references = new HashSet<Transform>();
        foreach (GameObject root in roots)
        {
            root.GetComponentsInChildren(true, components);
            foreach (Component component in components)
            {
                if (!component || component is Transform || component is Renderer || component is MeshFilter ||
                    component is LODGroup || component is Collider || component is Rigidbody ||
                    component is BlockInfo || component is EffectBlockInfo || component is NumberDisplay)
                    continue;

                using var serialized = new SerializedObject(component);
                using SerializedProperty property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.name == "m_GameObject")
                        continue;

                    Object target = property.objectReferenceValue;
                    Transform targetTransform = target is GameObject go ? go.transform : (target as Component)?.transform;
                    if (!targetTransform || targetTransform.gameObject.scene != scene || targetTransform == component.transform)
                        continue;

                    references.Add(targetTransform);
                    BlockInfo parentBlock = targetTransform.GetComponentInParent<BlockInfo>(true);
                    if (parentBlock)
                        references.Add(parentBlock.transform);
                }
            }
        }
        return references;
    }

    private static bool HasReferencedParent(Transform target, HashSet<Transform> references)
    {
        for (Transform current = target; current; current = current.parent)
        {
            if (references.Contains(current))
                return true;
        }
        return false;
    }
}
#endif
