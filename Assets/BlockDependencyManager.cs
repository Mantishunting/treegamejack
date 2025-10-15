// Filename: BlockDependencyManager.cs
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Manages block placement order, neighbor relationships, and insertion/shift operations.
/// </summary>
public class BlockDependencyManager : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("How close to block edge must click be to register as border click (in world units)")]
    public float borderDetectionThreshold = 0.1f;

    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private GroupManager groupManager;

[Header("Tree Structure (New System)")]
[SerializeField] private BlockDependencyTracker dependencyTracker;

    // Global placement order counter
    private int nextPlacementNumber = 1;


    void Awake()
    {
        if (gridManager == null) gridManager = GetComponent<GridManager>();
        if (gridManager == null)
        {
            Debug.LogError("[BlockDependencyManager] GridManager not found!", this);
            enabled = false;
            return;
        }

        if (groupManager == null)
        {
            Debug.LogWarning("[BlockDependencyManager] GroupManager not found. Phase 1 handling may fail.", this);
        }

    }

    [ContextMenu("Debug: Print TreeStructure")]
    private void DebugPrintTreeStructure()
    {
        if (dependencyTracker != null)
        {
            dependencyTracker.DebugPrintTree();
        }
    }
    /// <summary>
    /// Called by GridManager after a block is successfully placed.
    /// Assigns placement order and records initial neighbors.
    /// Can optionally provide a specific order (for inserted blocks).
    /// </summary>
public void OnBlockPlaced(Vector2Int position, BlockInfo newBlock, string customOrder = null)
{
    // Assign placement order
    if (customOrder != null)
    {
        newBlock.PlacementOrder = customOrder;
    }
    else
    {
        newBlock.PlacementOrder = nextPlacementNumber.ToString();
        nextPlacementNumber++;
    }

    // Create a TEMPORARY dictionary to find neighbors for this moment only.
    var localNeighbors = new Dictionary<Direction, string>();

    // Check all 4 cardinal directions
    Vector2Int[] offsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
    Direction[] directions = { Direction.Up, Direction.Right, Direction.Down, Direction.Left };

    for (int i = 0; i < 4; i++)
    {
        Vector2Int neighborPos = position + offsets[i];
        if (gridManager.blocksOnGrid.TryGetValue(neighborPos, out BlockInfo neighborBlock))
        {
            localNeighbors[directions[i]] = neighborBlock.PlacementOrder;
        }
    }
    
    // Feed the temporary neighbor data to the tracker
    if (dependencyTracker != null)
    {
        dependencyTracker.OnBlockPlaced(position, newBlock.PlacementOrder, localNeighbors);
    }
}

/// <summary>
/// Called when a block is overridden. New block inherits old block's position in dependency graph.
/// </summary>
public void OnBlockOverridden(Vector2Int position, BlockInfo newBlock, BlockInfo oldBlock)
{
    // New block inherits the old block's placement order
    // This keeps the tree structure intact - the override doesn't change dependency relationships
    OnBlockPlaced(position, newBlock, oldBlock.PlacementOrder);
    
    Debug.Log($"[BlockDependencyManager] Block at {position} inherited order '{oldBlock.PlacementOrder}' from overridden block");
}

    /// <summary>
    /// Attempts to detect a border click and insert a block if valid.
    /// Returns true if insertion was successful and outputs the position where block should be placed.
    /// </summary>
    public bool TryInsertAtBorder(Vector2 worldClickPos, BlockType typeToInsert, float cellSize, out Vector2Int insertPosition, out string newBlockOrder)
    {
        insertPosition = Vector2Int.zero;
        newBlockOrder = null;

        // Null check
        if (gridManager == null)
        {
            Debug.LogError("[BlockDependencyManager] GridManager is null!");
            return false;
        }

        // Find which grid cell was clicked
        Vector2Int clickedCell = new Vector2Int(
            Mathf.RoundToInt(worldClickPos.x / cellSize),
            Mathf.RoundToInt(worldClickPos.y / cellSize)
        );

        // Check if there's a block at clicked position
        if (!gridManager.blocksOnGrid.TryGetValue(clickedCell, out BlockInfo clickedBlock))
        {
            return false; // No block at clicked position
        }

        // Calculate local position within the cell (0,0 = center)
        Vector2 cellCenter = new Vector2(clickedCell.x * cellSize, clickedCell.y * cellSize);
        Vector2 localPos = worldClickPos - cellCenter;

        // Check each border (excluding corners)
        BorderClickResult borderResult = DetectBorderClick(localPos, cellSize, clickedCell);

        if (!borderResult.isValid)
        {
            return false; // Not clicking on a valid border
        }

        // Execute the insertion
        return ExecuteInsertion(borderResult, typeToInsert, out insertPosition, out newBlockOrder);
    }

    /// <summary>
    /// Detects if click is on a border between two blocks.
    /// </summary>
    private BorderClickResult DetectBorderClick(Vector2 localPos, float cellSize, Vector2Int clickedCell)
    {
        BorderClickResult result = new BorderClickResult { isValid = false };
        float halfCell = cellSize * 0.5f;

        // Check proximity to each edge (exclude corners)
        bool nearTop = Mathf.Abs(localPos.y - halfCell) < borderDetectionThreshold && Mathf.Abs(localPos.x) < (halfCell - borderDetectionThreshold);
        bool nearBottom = Mathf.Abs(localPos.y + halfCell) < borderDetectionThreshold && Mathf.Abs(localPos.x) < (halfCell - borderDetectionThreshold);
        bool nearRight = Mathf.Abs(localPos.x - halfCell) < borderDetectionThreshold && Mathf.Abs(localPos.y) < (halfCell - borderDetectionThreshold);
        bool nearLeft = Mathf.Abs(localPos.x + halfCell) < borderDetectionThreshold && Mathf.Abs(localPos.y) < (halfCell - borderDetectionThreshold);

        if (!nearTop && !nearBottom && !nearRight && !nearLeft)
        {
            return result; // Not near any border
        }

        // Determine which border and check for neighbor
        Vector2Int neighborPos = clickedCell;
        Direction direction = Direction.Up;

        if (nearTop) { neighborPos = clickedCell + Vector2Int.up; direction = Direction.Up; }
        else if (nearBottom) { neighborPos = clickedCell + Vector2Int.down; direction = Direction.Down; }
        else if (nearRight) { neighborPos = clickedCell + Vector2Int.right; direction = Direction.Right; }
        else if (nearLeft) { neighborPos = clickedCell + Vector2Int.left; direction = Direction.Left; }

        // Check if there's actually a neighbor on the other side of this border
        if (!gridManager.blocksOnGrid.TryGetValue(neighborPos, out BlockInfo neighborBlock))
        {
            return result; // No neighbor on other side of border
        }

        // Get placement orders (handle Phase 1 groups)
        string clickedOrder = GetEffectiveOrder(clickedCell);
        string neighborOrder = GetEffectiveOrder(neighborPos);

        if (clickedOrder == null || neighborOrder == null)
        {
            Debug.LogWarning("[BlockDependencyManager] Could not determine order for border blocks");
            return result;
        }

        // Determine which is older/younger
        int comparison = CompareVersionStrings(clickedOrder, neighborOrder);

        if (comparison < 0) // clicked is older
        {
            result.olderBlockPos = clickedCell;
            result.youngerBlockPos = neighborPos;
            result.shiftDirection = direction;
        }
        else if (comparison > 0) // neighbor is older
        {
            result.olderBlockPos = neighborPos;
            result.youngerBlockPos = clickedCell;
            result.shiftDirection = GetOppositeDirection(direction);
        }
        else
        {
            // When orders are equal (e.g., after override), insertion cannot be performed
            Debug.LogWarning($"[BlockDependencyManager] Blocks at {clickedCell} and {neighborPos} have same order '{clickedOrder}' - insertion not possible at this border");
            return result;
        }

        result.isValid = true;
        result.insertPosition = result.youngerBlockPos; // Insert at younger block's position after it shifts
        return result;
    }

    /// <summary>
    /// Gets the effective order for a block or Phase 1 group (oldest member).
    /// </summary>
    private string GetEffectiveOrder(Vector2Int position)
    {
        if (!gridManager.blocksOnGrid.TryGetValue(position, out BlockInfo blockInfo))
            return null;

        if (blockInfo.Phase == 0)
        {
            return blockInfo.PlacementOrder;
        }
        else if (blockInfo.Phase == 1 && blockInfo.GroupInfo != null)
        {
            // Find oldest member of the group
            string oldestOrder = null;
            foreach (Vector2Int memberPos in blockInfo.GroupInfo.MemberPositions)
            {
                if (gridManager.blocksOnGrid.TryGetValue(memberPos, out BlockInfo memberBlock))
                {
                    if (oldestOrder == null || CompareVersionStrings(memberBlock.PlacementOrder, oldestOrder) < 0)
                    {
                        oldestOrder = memberBlock.PlacementOrder;
                    }
                }
            }
            return oldestOrder;
        }

        return blockInfo.PlacementOrder; // Fallback
    }

    /// <summary>
    /// Executes the insertion: shift younger blocks, insert new block, handle collisions.
    /// Returns the position where new block should be placed and its order.
    /// </summary>
    private bool ExecuteInsertion(BorderClickResult border, BlockType typeToInsert, out Vector2Int finalInsertPosition, out string newBlockOrder)
    {
        // The insertion position is where the younger block currently is (before shift)
        finalInsertPosition = border.youngerBlockPos;
        newBlockOrder = null;

        Debug.Log($"[BlockDependencyManager] Executing insertion: Older={border.olderBlockPos}, Younger={border.youngerBlockPos}, Direction={border.shiftDirection}");

        // Step 1: Collect all blocks that need to shift
        HashSet<Vector2Int> blocksToShift = CollectShiftChain(border.youngerBlockPos, border.shiftDirection);

        if (blocksToShift.Count == 0)
        {
            Debug.LogWarning("[BlockDependencyManager] No blocks to shift");
            return false;
        }

        Debug.Log($"[BlockDependencyManager] Collected {blocksToShift.Count} blocks to shift");

        // Step 2: Check for collisions and prepare deletion list
        Vector2Int shiftOffset = GetDirectionOffset(border.shiftDirection);
        HashSet<Vector2Int> collisionPositions = new HashSet<Vector2Int>();

        foreach (Vector2Int blockPos in blocksToShift)
        {
            Vector2Int newPos = blockPos + shiftOffset;
            if (gridManager.blocksOnGrid.ContainsKey(newPos) && !blocksToShift.Contains(newPos))
            {
                collisionPositions.Add(newPos);
            }
        }

        // Step 3: Delete colliding blocks and their dependents
        if (collisionPositions.Count > 0)
        {
            Debug.Log($"[BlockDependencyManager] Found {collisionPositions.Count} collisions, deleting blocks");
            DeleteBlocksAndDependents(collisionPositions);
        }

        // Step 4: Shift all blocks
        ShiftBlocks(blocksToShift, shiftOffset);

        // Step 4.5: Verify the insertion position is now clear
        if (gridManager.blocksOnGrid.ContainsKey(finalInsertPosition))
        {
            Debug.LogError($"[BlockDependencyManager] CRITICAL: Insertion position {finalInsertPosition} is still occupied after shift!");
            if (gridManager.blocksOnGrid.TryGetValue(finalInsertPosition, out BlockInfo blocker))
            {
                Debug.LogError($"[BlockDependencyManager] Blocking block: Type={blocker.Type}, Order={blocker.PlacementOrder}, Phase={blocker.Phase}");
            }
            return false;
        }

        // Step 5: Generate new placement order for inserted block
        string olderOrder = GetEffectiveOrder(border.olderBlockPos);
        string youngerOrder = GetEffectiveOrder(border.youngerBlockPos + shiftOffset); // Younger block has shifted
        newBlockOrder = GenerateMidpointOrder(olderOrder, youngerOrder);

        Debug.Log($"[BlockDependencyManager] Insertion position: {finalInsertPosition}, New block order: '{newBlockOrder}' (between '{olderOrder}' and '{youngerOrder}')");


        if (dependencyTracker != null && youngerOrder != null)
        {
            // The younger block was shifted. The new block is now its parent.
            // The direction from the younger block TO the new parent is the OPPOSITE of the shift direction.
            Direction directionToNewParent = GetOppositeDirection(border.shiftDirection);
            dependencyTracker.OnBlockInsertedBetween(youngerOrder, newBlockOrder, directionToNewParent);
        }


        // The space is now clear, BlockPlacer will handle actual placement
        return true;
    }

/// <summary>
/// Collects all blocks in the shift chain (younger block + ALL its younger dependents).
/// </summary>
private HashSet<Vector2Int> CollectShiftChain(Vector2Int startPos, Direction shiftDir)
{
    // --- DELETE THE OLD METHOD CONTENTS AND REPLACE WITH THIS ---

    HashSet<Vector2Int> chain = new HashSet<Vector2Int>();
    if (dependencyTracker == null)
    {
        Debug.LogError("[BlockDependencyManager] DependencyTracker is null! Cannot collect shift chain.");
        return chain;
    }

    // Get the order of the block that starts the shift
    string startOrder = dependencyTracker.GetOrder(startPos);
    if (startOrder == null)
    {
        Debug.LogWarning($"[BlockDependencyManager] Could not find order for starting block at {startPos}");
        // Fallback to at least include the starting block if it exists
        if (gridManager.blocksOnGrid.ContainsKey(startPos))
        {
            chain.Add(startPos);
        }
        return chain;
    }

    // The chain always includes the starting block itself
    chain.Add(startPos);

    // Get all descendants from the reliable tree structure
    List<string> descendantOrders = dependencyTracker.GetAllDescendants(startOrder);

    // Convert their orders back to their current positions
    foreach (string order in descendantOrders)
    {
        Vector2Int? pos = dependencyTracker.GetPosition(order);
        if (pos.HasValue)
        {
            chain.Add(pos.Value);
        }
    }

    // Handle Phase 1 groups: ensure all members of any affected group are included
    HashSet<Phase1GroupInfo> affectedGroups = new HashSet<Phase1GroupInfo>();
    foreach (Vector2Int posInChain in chain)
    {
        if (gridManager.blocksOnGrid.TryGetValue(posInChain, out BlockInfo block) && block.GroupInfo != null)
        {
            affectedGroups.Add(block.GroupInfo);
        }
    }

    foreach (Phase1GroupInfo group in affectedGroups)
    {
        foreach (Vector2Int memberPos in group.MemberPositions)
        {
            chain.Add(memberPos);
        }
    }

    return chain;
}

    /// <summary>
    /// Shifts all blocks in the set by the given offset.
    /// Updates Phase 1 group positions and borders.
    /// </summary>
    private void ShiftBlocks(HashSet<Vector2Int> positions, Vector2Int offset)
    {
        // Track which Phase 1 groups were affected
        HashSet<Phase1GroupInfo> affectedGroups = new HashSet<Phase1GroupInfo>();

        // Create temporary storage for moved blocks
        Dictionary<Vector2Int, BlockInfo> tempStorage = new Dictionary<Vector2Int, BlockInfo>();

        // Remove from grid and store
        foreach (Vector2Int pos in positions)
        {
            if (gridManager.blocksOnGrid.TryGetValue(pos, out BlockInfo blockInfo))
            {
                tempStorage[pos] = blockInfo;
                gridManager.blocksOnGrid.Remove(pos);
                
                // Track Phase 1 groups
                if (blockInfo.Phase == 1 && blockInfo.GroupInfo != null)
                {
                    affectedGroups.Add(blockInfo.GroupInfo);
                }
            }
        }

        // Move GameObjects and re-add to grid at new positions
        foreach (var pair in tempStorage)
        {
            Vector2Int oldPos = pair.Key;
            Vector2Int newPos = oldPos + offset;
            BlockInfo blockInfo = pair.Value;

            // Move GameObject
            if (blockInfo.Instance != null)
            {
                Vector3 worldPos = new Vector3(newPos.x * gridManager.CellSize, newPos.y * gridManager.CellSize, blockInfo.Instance.transform.position.z);
                blockInfo.Instance.transform.position = worldPos;
            }

            // Update BlockInfo occupied cells
            blockInfo.OccupiedCells.Clear();
            blockInfo.OccupiedCells.Add(newPos);

            // Re-add to grid at new position
            gridManager.blocksOnGrid[newPos] = blockInfo;
        }

        // Update Phase 1 group positions and recreate borders
        foreach (Phase1GroupInfo groupInfo in affectedGroups)
        {
            // Update MemberPositions list
            List<Vector2Int> newMemberPositions = new List<Vector2Int>();
            foreach (Vector2Int oldMemberPos in groupInfo.MemberPositions)
            {
                newMemberPositions.Add(oldMemberPos + offset);
            }
            // Use the UpdateMemberPositions method to respect encapsulation
            groupInfo.UpdateMemberPositions(newMemberPositions);

            // Recreate the border at new position
            if (groupManager != null)
            {
                groupManager.CreateGroupBorder(groupInfo);
                Debug.Log($"[BlockDependencyManager] Updated border for Phase 1 group {groupInfo.GroupId} after shift");
            }
        }

        Debug.Log($"[BlockDependencyManager] Shifted {positions.Count} blocks by offset {offset}. Updated {affectedGroups.Count} Phase 1 group borders.");

        // +++ NEW: Update TreeStructure positions after shift +++
        foreach (var pair in tempStorage)
        {
            Vector2Int oldPos = pair.Key;
            Vector2Int newPos = oldPos + offset;
            BlockInfo blockInfo = pair.Value;
            
            if (blockInfo.PlacementOrder != null && dependencyTracker != null)
            {
                dependencyTracker.OnBlockMoved(blockInfo.PlacementOrder, newPos);
            }
        }
        
        Debug.Log($"[BlockDependencyManager] Updated {tempStorage.Count} positions in TreeStructure");
    }

    /// <summary>
    /// Deletes blocks and all their dependents recursively.
    /// Also breaks Phase 1 groups that lose members.
    /// </summary>
    private void DeleteBlocksAndDependents(HashSet<Vector2Int> positionsToDelete)
    {
        // ==========================================================
        // ============ THIS IS THE NEW, CORRECTED LOGIC ============
        // ==========================================================
        HashSet<Vector2Int> allToDelete = new HashSet<Vector2Int>();
        if (dependencyTracker != null)
        {
            foreach (Vector2Int pos in positionsToDelete)
            {
                // This single line gets the block itself AND all its descendants from the tree
                HashSet<Vector2Int> dependents = dependencyTracker.GetDependentPositions(pos);
                allToDelete.UnionWith(dependents);
            }
        }
        else
        {
            Debug.LogError("[BlockDependencyManager] DependencyTracker is null! Cannot delete dependents.");
            // As a fallback, just delete the initial blocks if the tracker is missing
            allToDelete.UnionWith(positionsToDelete);
        }
        
        // ==========================================================
        // =================== END OF NEW LOGIC =====================
        // ==========================================================


        // Collect Phase 1 groups that will lose members
        HashSet<Phase1GroupInfo> groupsToBreak = new HashSet<Phase1GroupInfo>();
        foreach (Vector2Int pos in allToDelete)
        {
            if (gridManager.blocksOnGrid.TryGetValue(pos, out BlockInfo blockInfo))
            {
                if (blockInfo.Phase == 1 && blockInfo.GroupInfo != null)
                {
                    groupsToBreak.Add(blockInfo.GroupInfo);
                }
            }
        }

        // Break all affected Phase 1 groups BEFORE deleting individual blocks
        foreach (Phase1GroupInfo groupInfo in groupsToBreak)
        {
            if (groupManager != null)
            {
                Debug.LogWarning($"[BlockDependencyManager] Breaking Phase 1 group {groupInfo.GroupId} due to member deletion");
                groupManager.BreakGroupToPhase0(groupInfo);
            }
        }

        // Now delete all marked blocks
        foreach (Vector2Int pos in allToDelete)
        {
            if (gridManager.blocksOnGrid.TryGetValue(pos, out BlockInfo blockInfo))
            {
                // Before destroying, get the order for tracker update
                string orderToDelete = blockInfo.PlacementOrder;

                if (blockInfo.Instance != null)
                {
                    Destroy(blockInfo.Instance);
                }
                gridManager.blocksOnGrid.Remove(pos);
                Debug.Log($"[BlockDependencyManager] Deleted block at {pos} (order: {orderToDelete})");

                // Update the tracker AFTER the block is conceptually gone
                if (dependencyTracker != null && orderToDelete != null)
                {
                    dependencyTracker.OnBlockDeleted(orderToDelete);
                }
            }
        }
        
        // We moved the tracker update logic into the loop above to ensure we capture the order
        // before the BlockInfo is gone. This original block is now redundant.
        /*
        // +++ NEW: Remove from TreeStructure +++
        foreach (Vector2Int pos in allToDelete)
        {
            if (dependencyTracker != null)
            {
                string order = dependencyTracker.GetOrder(pos);
                if (order != null)
                {
                    dependencyTracker.OnBlockDeleted(order);
                }
            }
        }
        */
        
        Debug.Log($"[BlockDependencyManager] Removed {allToDelete.Count} nodes from TreeStructure");
    }        
    

    // ============= UTILITY METHODS =============

    /// <summary>
    /// Compares two version strings. Returns -1 if a < b, 0 if equal, 1 if a > b.
    /// </summary>
    public static int CompareVersionStrings(string a, string b)
    {
        if (a == b) return 0;
        if (a == null) return -1;
        if (b == null) return 1;

        string[] aParts = a.Split('.');
        string[] bParts = b.Split('.');
        int maxLength = Mathf.Max(aParts.Length, bParts.Length);

        for (int i = 0; i < maxLength; i++)
        {
            int aVal = (i < aParts.Length) ? int.Parse(aParts[i]) : 0;
            int bVal = (i < bParts.Length) ? int.Parse(bParts[i]) : 0;

            if (aVal < bVal) return -1;
            if (aVal > bVal) return 1;
        }

        return 0;
    }

    /// <summary>
    /// Generates a midpoint version string between two orders.
    /// Tries to find actual midpoint when possible, otherwise appends sub-version.
    /// </summary>
    public static string GenerateMidpointOrder(string olderOrder, string youngerOrder)
    {
        if (olderOrder == null || youngerOrder == null)
        {
            Debug.LogError("[BlockDependencyManager] Cannot generate midpoint with null orders");
            return "1.1"; // Fallback
        }

        string[] olderParts = olderOrder.Split('.');
        string[] youngerParts = youngerOrder.Split('.');
        
        int maxLength = Mathf.Max(olderParts.Length, youngerParts.Length);
        
        // Try to find a gap we can insert into
        for (int i = 0; i < maxLength; i++)
        {
            int olderVal = (i < olderParts.Length) ? int.Parse(olderParts[i]) : 0;
            int youngerVal = (i < youngerParts.Length) ? int.Parse(youngerParts[i]) : 0;
            
            // If there's a gap of 2 or more, we can insert in the middle
            if (youngerVal - olderVal >= 2)
            {
                // Build result up to this point
                System.Text.StringBuilder result = new System.Text.StringBuilder();
                for (int j = 0; j < i; j++)
                {
                    if (j > 0) result.Append('.');
                    result.Append(olderParts[j]);
                }
                if (i > 0) result.Append('.');
                
                // Insert midpoint value
                int midVal = olderVal + ((youngerVal - olderVal) / 2);
                result.Append(midVal);
                
                return result.ToString();
            }
            else if (youngerVal - olderVal == 1)
            {
                // Gap of 1 - need to go deeper
                // Continue to next level
                continue;
            }
            else if (youngerVal == olderVal)
            {
                // Same value at this level, continue deeper
                continue;
            }
        }
        
        // No gap found - append .1 to older order
        // This happens when orders are like "1.1" and "1.2" (gap of 1)
        // Result: "1.1.1"
        return olderOrder + ".1";
    }

    private Direction GetOppositeDirection(Direction dir)
    {
        switch (dir)
        {
            case Direction.Up: return Direction.Down;
            case Direction.Down: return Direction.Up;
            case Direction.Left: return Direction.Right;
            case Direction.Right: return Direction.Left;
            default: return Direction.Up;
        }
    }

    private Vector2Int GetDirectionOffset(Direction dir)
    {
        switch (dir)
        {
            case Direction.Up: return Vector2Int.up;
            case Direction.Down: return Vector2Int.down;
            case Direction.Left: return Vector2Int.left;
            case Direction.Right: return Vector2Int.right;
            default: return Vector2Int.zero;
        }
    }

    public struct BorderClickResult
    {
        public bool isValid;
        public Vector2Int olderBlockPos;
        public Vector2Int youngerBlockPos;
        public Direction shiftDirection;
        public Vector2Int insertPosition;
    }
}