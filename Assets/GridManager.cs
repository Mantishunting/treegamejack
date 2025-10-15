// Filename: GridManager.cs
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

[RequireComponent(typeof(GroupManager))]
[RequireComponent(typeof(BlockDependencyManager))] // +++ ADDED +++
public class GridManager : MonoBehaviour
{
    [Header("Grid Settings")]
    [SerializeField] private float cellSize = 1f;
    public float CellSize => cellSize;

    [SerializeField] private int visibleGridSize = 15;
    [SerializeField] private GameObject gridCellPrefab;

    [Header("Block Settings")]
    [SerializeField] private GameObject blockPrefab;
    [SerializeField] private int leafPlacementRadius = 3;
    [SerializeField] private int phase1WoodBonusRadius = 1;
    [Tooltip("Food generated per interval by a single Phase 0 Leaf block.")]
    [SerializeField] private float phase0LeafFoodRate = 10f;

    // +++ ADDED: Public getter for Phase 0 leaf rate +++
    public float Phase0LeafFoodRate => phase0LeafFoodRate;

    public Dictionary<Vector2Int, BlockInfo> blocksOnGrid { get; private set; } = new Dictionary<Vector2Int, BlockInfo>();

    [Header("Block Colors")]
    [SerializeField] private Color woodColor = new Color(1f, 0.6f, 0f);
    [SerializeField] private Color leafColor = new Color(0.2f, 0.8f, 0.2f);
    [SerializeField] private Color waterColor = new Color(0.2f, 0.5f, 1f);
    [SerializeField] private Color defaultColor = Color.white;
    [SerializeField] private Color phase1ColorTint = new Color(0.8f, 0.8f, 0.8f, 1f);

    private GroupManager groupManager;
    private BlockDependencyManager dependencyManager; // +++ ADDED +++
    private GameObject[,] gridCells;

    void Awake()
    {
        groupManager = GetComponent<GroupManager>();
        if (groupManager == null) {
            Debug.LogError("[GridManager] Requires GroupManager component! Disabling.", this);
            enabled = false;
        }

        // +++ ADDED: Get dependency manager +++
        dependencyManager = GetComponent<BlockDependencyManager>();
        if (dependencyManager == null) {
            Debug.LogError("[GridManager] Requires BlockDependencyManager component! Disabling.", this);
            enabled = false;
        }
    }

    void Start()
    {
        PlaceInitialBlock();
    }

    private void PlaceInitialBlock() {
        if (!blocksOnGrid.ContainsKey(Vector2Int.zero)) {
            BlockInfo initialBlock = PlaceBlockInternal(Vector2Int.zero, BlockType.Wood, 0f);
            if (initialBlock == null) { Debug.LogError("[GridManager] Failed to place initial block!"); }
            else {
                Debug.Log($"[GridManager] Placed initial {initialBlock.Type} block at (0,0).");
                // +++ ADDED: Notify dependency manager +++
                if (dependencyManager != null) {
                    dependencyManager.OnBlockPlaced(Vector2Int.zero, initialBlock);
                }
            }
        }
    }

    public bool PlaceBlock(Vector2Int position, BlockType type, float costPaid = 0f) {
        if (!IsValidPlacement(position, type)) return false;
        BlockInfo newBlockInfo = PlaceBlockInternal(position, type, costPaid);
        if (newBlockInfo == null) return false;

        Debug.Log($"[GridManager] Successfully placed {type} block (Phase {newBlockInfo.Phase}, IsRoot: {newBlockInfo.isRoot}) at {position}.");

        // +++ ADDED: Notify dependency manager +++
        if (dependencyManager != null) {
            dependencyManager.OnBlockPlaced(position, newBlockInfo);
        }

        if (groupManager != null) groupManager.CheckForPhaseTransformation(position, type);
        else Debug.LogError("[GridManager] GroupManager reference is null!", this);
        return true;
    }

    /// <summary>
    /// +++ ADDED: Special placement for inserted blocks with custom order +++
    /// </summary>
    public bool PlaceInsertedBlock(Vector2Int position, BlockType type, float costPaid, string customOrder)
{
    // Inserted blocks don't use normal placement validation - space was already cleared by shift
    BlockInfo newBlockInfo = PlaceBlockInternal(position, type, costPaid);
    if (newBlockInfo == null) return false;
    
    Debug.Log($"[GridManager] Successfully placed inserted {type} block at {position} with order '{customOrder}'");
    
    // Notify dependency manager with custom order
    if (dependencyManager != null) {
        dependencyManager.OnBlockPlaced(position, newBlockInfo, customOrder);
    }
    
    // Check for transformations after insertion
    // This allows blocks that were broken during shift to reform into new groups
    if (groupManager != null) 
    {
        // Check a larger radius around the inserted position for potential new groups
        HashSet<Vector2Int> affectedArea = new HashSet<Vector2Int> { position };
        StartCoroutine(CheckTransformationsAfterDelay(affectedArea, 8, 0.5f));
        Debug.Log($"[GridManager] Scheduled transformation check after insertion at {position}");
    }
    else 
    {
        Debug.LogError("[GridManager] GroupManager reference is null!", this);
    }
    
    return true;
}

    private BlockInfo PlaceBlockInternal(Vector2Int position, BlockType type, float costPaid) {
        if (blockPrefab == null) { Debug.LogError("[GridManager] Block Prefab not assigned!", this); return null; }
        if (blocksOnGrid.ContainsKey(position)) { Debug.LogError($"[GridManager] PlaceBlockInternal Error: Cell {position} already occupied!", this); return null; }

        Vector3 worldPos = new Vector3(position.x * cellSize, position.y * cellSize, 0);
        GameObject blockObject = Instantiate(blockPrefab, worldPos, Quaternion.identity, transform);
        blockObject.name = $"{type}_Block_{position.x}_{position.y}_Phase{0}";
        BlockInfo newBlockInfo = new BlockInfo(blockObject, type, position);

        newBlockInfo.OriginalPlacementCost = costPaid;

        if (newBlockInfo.Type == BlockType.Leaf && newBlockInfo.Phase == 0) {
            newBlockInfo.FoodGenerationRate = phase0LeafFoodRate;
        }
        if (newBlockInfo.Type == BlockType.Water && position.y < 0) {
            newBlockInfo.isRoot = true;
            blockObject.name += "_Root";
        }

        SpriteRenderer renderer = blockObject.GetComponent<SpriteRenderer>();
        if (renderer != null) {
            renderer.color = GetBlockColor(type);
        } else {
            Debug.LogWarning($"[GridManager] Block prefab '{blockPrefab.name}' is missing a SpriteRenderer.", blockPrefab);
        }

        blocksOnGrid[position] = newBlockInfo;
        return newBlockInfo;
    }

    public bool OverrideBlock(Vector2Int position, BlockType newType, float costPaid)
    {
        if (!blocksOnGrid.TryGetValue(position, out BlockInfo existingBlock))
        {
            Debug.LogError($"[GridManager] OverrideBlock called but no block exists at {position}");
            return false;
        }

        Debug.Log($"[GridManager] Overriding {existingBlock.Type} (Phase {existingBlock.Phase}) at {position} with {newType}");

        int searchRadius = (existingBlock.Phase == 0) ? 3 : 8;
        HashSet<Vector2Int> affectedArea = new HashSet<Vector2Int>();

        if (existingBlock.Phase == 1 && existingBlock.GroupInfo != null)
        {
            Phase1GroupInfo groupToBreak = existingBlock.GroupInfo;

            foreach (Vector2Int memberPos in groupToBreak.MemberPositions)
            {
                affectedArea.Add(memberPos);
            }

            if (groupManager != null)
            {
                groupManager.BreakGroupToPhase0(groupToBreak);
            }
        }
        else
        {
            affectedArea.Add(position);
        }

        // Store old block for dependency transfer
        BlockInfo oldBlock = existingBlock;

        if (existingBlock.Instance != null)
        {
            Destroy(existingBlock.Instance);
        }

        blocksOnGrid.Remove(position);

        BlockInfo newBlock = PlaceBlockInternal(position, newType, costPaid);
        if (newBlock == null)
        {
            Debug.LogError($"[GridManager] Failed to place new block during override at {position}");
            return false;
        }

        // +++ ADDED: Notify dependency manager about override +++
        if (dependencyManager != null)
            {
                dependencyManager.OnBlockOverridden(position, newBlock, oldBlock);
            }

            StartCoroutine(CheckTransformationsAfterDelay(affectedArea, searchRadius, 1.0f));

        return true;
    }

    private IEnumerator CheckTransformationsAfterDelay(HashSet<Vector2Int> centerPositions, int radius, float delay)
    {
        yield return new WaitForSeconds(delay);

        if (groupManager == null) yield break;

        Debug.Log($"[GridManager] Checking for transformations in radius {radius} around {centerPositions.Count} positions");

        HashSet<Vector2Int> searchArea = new HashSet<Vector2Int>();
        foreach (Vector2Int center in centerPositions)
        {
            for (int x = -radius; x <= radius; x++)
            {
                for (int y = -radius; y <= radius; y++)
                {
                    searchArea.Add(center + new Vector2Int(x, y));
                }
            }
        }

        HashSet<Vector2Int> checkedPositions = new HashSet<Vector2Int>();
        foreach (Vector2Int pos in searchArea)
        {
            if (checkedPositions.Contains(pos)) continue;
            if (!blocksOnGrid.TryGetValue(pos, out BlockInfo blockInfo)) continue;
            if (blockInfo.Phase != 0) continue;

            checkedPositions.Add(pos);
            groupManager.CheckForPhaseTransformation(pos, blockInfo.Type);
        }

        Debug.Log($"[GridManager] Transformation check complete. Checked {checkedPositions.Count} positions.");
    }

    public bool PlaceGeneratedBlock(Vector2Int position, BlockType type) {
        if (blockPrefab == null) return false;
        if (blocksOnGrid.ContainsKey(position)) return false;
        if (type == BlockType.None) return false;

        Vector3 worldPos = new Vector3(position.x * cellSize, position.y * cellSize, 0);
        GameObject blockObject = Instantiate(blockPrefab, worldPos, Quaternion.identity, transform);
        blockObject.name = $"{type}_Generated_{position.x}_{position.y}";
        BlockInfo newBlockInfo = new BlockInfo(blockObject, type, position);

        if ((type == BlockType.Water || type == BlockType.Aquifer) && position.y < 0) {
            newBlockInfo.isRoot = true;
            blockObject.name += "_Root";
        }

        SpriteRenderer renderer = blockObject.GetComponent<SpriteRenderer>();
        if (renderer != null) renderer.color = GetBlockColor(type);
        else Debug.LogWarning($"[GridManager] Generated block prefab missing SpriteRenderer.", blockPrefab);

        blocksOnGrid[position] = newBlockInfo;

        // +++ ADDED: Notify dependency manager for generated blocks too +++
        if (dependencyManager != null)
        {
            dependencyManager.OnBlockPlaced(position, newBlockInfo);
        }

        return true;
    }

public bool IsValidPlacement(Vector2Int position, BlockType type) {
    if (blocksOnGrid.ContainsKey(position)) { return false; }

    if (blocksOnGrid.Count == 0) {
        return (position == Vector2Int.zero && type == BlockType.Wood);
    }

    if (position.y < 0)
    {
        if (type != BlockType.Water) return false;
        if (!IsAdjacentToBlockAtOrBelowZero(position)) return false;
        return true;
    }
    else
    {
        switch (type) {
            case BlockType.Wood:
                return IsAdjacentToWood(position); // Must be adjacent to wood

            case BlockType.Leaf:
                // Must be adjacent to SOMETHING
                bool isAdjacent = IsAdjacentToAnyBlock(position);
                
                // Special case: Adjacent to Phase 1 Water is always valid
                if (IsAdjacentToPhase1Water(position)) {
                    return true;
                }
                
                // Otherwise: Must be both adjacent AND within wood range
                if (isAdjacent && IsWithinWoodSquareRadius(position)) {
                    return true;
                }
                return false;

            case BlockType.Water:
                return (IsAdjacentToWood(position) || IsAdjacentToWater(position)); // Must be adjacent

            case BlockType.Aquifer: return false;
            case BlockType.None: return false;
            default:
                Debug.LogError($"[IsValidPlacement] Unhandled BlockType: {type}");
                return false;
        }
    }
}

    private bool IsAdjacentToBlockAtOrBelowZero(Vector2Int position) {
        Vector2Int[] adjacentOffsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        foreach (Vector2Int offset in adjacentOffsets) {
            Vector2Int neighborPos = position + offset;
            if (blocksOnGrid.ContainsKey(neighborPos) && neighborPos.y <= 0) {
                return true;
            }
        }
        return false;
    }

    private bool IsWithinWoodSquareRadius(Vector2Int position) {
        int expandedRadius = leafPlacementRadius + phase1WoodBonusRadius;
        foreach (var pair in blocksOnGrid) {
            if (pair.Value.Type == BlockType.Wood) {
                int dist = Mathf.Max(Mathf.Abs(position.x - pair.Key.x), Mathf.Abs(position.y - pair.Key.y));
                int requiredRadius = (pair.Value.Phase == 1) ? expandedRadius : leafPlacementRadius;
                if (dist > 0 && dist <= requiredRadius) {
                    return true;
                }
            }
        }
        return false;
    }

    private bool IsAdjacentToWood(Vector2Int position) {
        Vector2Int[] adjacentOffsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        foreach (Vector2Int offset in adjacentOffsets) {
            if (blocksOnGrid.TryGetValue(position + offset, out BlockInfo adjacentBlock) && adjacentBlock.Type == BlockType.Wood) {
                return true;
            }
        }
        return false;
    }

    private bool IsAdjacentToWater(Vector2Int position) {
        Vector2Int[] adjacentOffsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        foreach (Vector2Int offset in adjacentOffsets) {
            if (blocksOnGrid.TryGetValue(position + offset, out BlockInfo adjacentBlock) && adjacentBlock.Type == BlockType.Water) {
                return true;
            }
        }
        return false;
    }

    private bool IsAdjacentToPhase1Water(Vector2Int position) {
        Vector2Int[] adjacentOffsets = {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left,
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 1)
        };
        foreach (Vector2Int offset in adjacentOffsets) {
            Vector2Int neighborPos = position + offset;
            if (blocksOnGrid.TryGetValue(neighborPos, out BlockInfo adjacentBlock) &&
                adjacentBlock.Phase == 1 &&
                adjacentBlock.GroupInfo != null &&
                adjacentBlock.GroupInfo.Type == BlockType.Water)
            {
                return true;
            }
        }
        return false;
    }
    private bool IsAdjacentToAnyBlock(Vector2Int position) {
    Vector2Int[] adjacentOffsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
    foreach (Vector2Int offset in adjacentOffsets) {
        if (blocksOnGrid.ContainsKey(position + offset)) {
            return true;
        }
    }
    return false;
}
       

    public Color GetBlockColor(BlockType type)
{
    switch (type)
    {
        case BlockType.Wood: return woodColor;
        case BlockType.Leaf: return leafColor;
        case BlockType.Water: return waterColor;
        case BlockType.Aquifer: return waterColor;
        default:
            Debug.LogWarning($"[GridManager] GetBlockColor called with unhandled type: {type}. Returning default color.");
            return defaultColor;
    }
}
}