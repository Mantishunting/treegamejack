// Filename: BlockDependencyTracker.cs
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Manages the TreeStructure for actual game blocks.
/// This is the clean interface between the game and the tree data structure.
/// </summary>
public class BlockDependencyTracker : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    
    [Header("Debug")]
    [SerializeField] private bool enableDebugLogs = false;
    
    private TreeStructure tree;
    
    void Awake()
    {
        tree = new TreeStructure();
        
        if (gridManager == null)
        {
            gridManager = GetComponent<GridManager>();
        }
        
        if (gridManager == null)
        {
            Debug.LogError("[BlockDependencyTracker] GridManager not found!", this);
            enabled = false;
            return;
        }
        
        Debug.Log("[BlockDependencyTracker] Initialized with new TreeStructure");
    }
    
    /// <summary>
    /// Called when a block is placed. Adds it to the tree with correct parent.
    /// </summary>
    public void OnBlockPlaced(Vector2Int position, string order, Dictionary<Direction, string> neighbors)
    {
        if (tree == null) return;
        
        // Find parent: the neighbor with the closest lower order
        string parentOrder = null;
        Direction? parentDirection = null;
        
        foreach (var neighborEntry in neighbors)
        {
            if (neighborEntry.Value != null)
            {
                // Check if this neighbor is older (potential parent)
                if (BlockOrderUtility.CompareVersionStrings(neighborEntry.Value, order) < 0)
                {
                    // Is this the closest older neighbor?
                    if (parentOrder == null || BlockOrderUtility.CompareVersionStrings(neighborEntry.Value, parentOrder) > 0)
                    {
                        parentOrder = neighborEntry.Value;
                        parentDirection = neighborEntry.Key;
                    }
                }
            }
        }
        
        tree.AddNode(order, position, parentOrder, parentDirection);
        
        if (enableDebugLogs)
        {
            Debug.Log($"[BlockDependencyTracker] Added '{order}' at {position}. Parent: {parentOrder ?? "ROOT"} ({parentDirection?.ToString() ?? "N/A"})");
        }
    }
    
    /// <summary>
    /// Called when a block moves to a new position. Updates tree positions only.
    /// </summary>
    public void OnBlockMoved(string order, Vector2Int newPosition)
    {
        if (tree == null) return;
        
        tree.UpdateNodePosition(order, newPosition);
        
        if (enableDebugLogs)
        {
            Debug.Log($"[BlockDependencyTracker] Updated '{order}' position to {newPosition}");
        }
    }
    
    /// <summary>
    /// Called when a new block is inserted between parent and child.
    /// Updates the child's parent pointer.
    /// </summary>
    public void OnBlockInsertedBetween(string childOrder, string newParentOrder, Direction newParentDirection)
    {
        if (tree == null) return;
        
        tree.UpdateParent(childOrder, newParentOrder, newParentDirection);
        
        if (enableDebugLogs)
        {
            Debug.Log($"[BlockDependencyTracker] Updated '{childOrder}' parent to '{newParentOrder}' ({newParentDirection})");
        }
    }
    
    /// <summary>
    /// Called when a block is deleted. Removes it from tree.
    /// </summary>
    public void OnBlockDeleted(string order)
    {
        if (tree == null) return;
        
        tree.RemoveNode(order);
        
        if (enableDebugLogs)
        {
            Debug.Log($"[BlockDependencyTracker] Removed '{order}' from tree");
        }
    }
    
    /// <summary>
    /// Gets all descendants of a block (children, grandchildren, etc.)
    /// Returns their orders in breadth-first order.
    /// </summary>
    public List<string> GetAllDescendants(string order)
    {
        if (tree == null) return new List<string>();
        
        return tree.GetAllDescendants(order);
    }
    
    /// <summary>
    /// Gets all descendants by position.
    /// </summary>
    public List<string> GetAllDescendants(Vector2Int position)
    {
        if (tree == null) return new List<string>();
        
        string order = tree.GetOrderAtPosition(position);
        if (order == null) return new List<string>();
        
        return tree.GetAllDescendants(order);
    }
    
    /// <summary>
    /// Deletes a block and all its descendants recursively.
    /// Returns all positions that should be deleted.
    /// </summary>
    public HashSet<Vector2Int> GetDependentPositions(Vector2Int position)
    {
        HashSet<Vector2Int> positions = new HashSet<Vector2Int> { position };
        
        if (tree == null) return positions;
        
        // Get this block's order
        string order = tree.GetOrderAtPosition(position);
        if (order == null) return positions;
        
        // Get all descendants
        List<string> descendants = tree.GetAllDescendants(order);
        
        // Convert orders to positions
        foreach (string descendantOrder in descendants)
        {
            Vector2Int? pos = tree.GetPositionOfOrder(descendantOrder);
            if (pos.HasValue)
            {
                positions.Add(pos.Value);
            }
        }
        
        if (enableDebugLogs)
        {
            Debug.Log($"[BlockDependencyTracker] Block at {position} has {descendants.Count} dependents");
        }
        
        return positions;
    }
    
    /// <summary>
    /// Gets the current position of a block by its order.
    /// </summary>
    public Vector2Int? GetPosition(string order)
    {
        if (tree == null) return null;
        return tree.GetPositionOfOrder(order);
    }
    
    /// <summary>
    /// Gets the order of a block at a position.
    /// </summary>
    public string GetOrder(Vector2Int position)
    {
        if (tree == null) return null;
        return tree.GetOrderAtPosition(position);
    }
    
    /// <summary>
    /// Gets the parent order of a block.
    /// </summary>
    public string GetParentOrder(string order)
    {
        if (tree == null) return null;
        
        TreeStructure.TreeNode node = tree.GetNode(order);
        return node?.ParentOrder;
    }
    
    /// <summary>
    /// Gets information about a node in the tree.
    /// </summary>
    public TreeStructure.TreeNode GetNode(string order)
    {
        if (tree == null) return null;
        return tree.GetNode(order);
    }
    
    /// <summary>
    /// Gets the total number of blocks being tracked.
    /// </summary>
    public int GetBlockCount()
    {
        if (tree == null) return 0;
        return tree.NodeCount;
    }
    
    /// <summary>
    /// Debug method to print the entire tree structure.
    /// </summary>
    [ContextMenu("Debug: Print Tree")]
    public void DebugPrintTree()
    {
        if (tree != null)
        {
            tree.DebugPrintTree();
        }
        else
        {
            Debug.LogWarning("[BlockDependencyTracker] Tree is null");
        }
    }
    
    /// <summary>
    /// Validates the tree by checking if all positions match GridManager.
    /// </summary>
    [ContextMenu("Debug: Validate Tree")]
    public void DebugValidateTree()
    {
        if (tree == null || gridManager == null)
        {
            Debug.LogWarning("[BlockDependencyTracker] Cannot validate - tree or gridManager is null");
            return;
        }
        
        Debug.Log("=== Validating TreeStructure ===");
        
        int matches = 0;
        int mismatches = 0;
        int missingInGrid = 0;
        int missingInTree = 0;
        
        // Check all nodes in tree
        foreach (string order in tree.AllOrders)
        {
            Vector2Int? treePos = tree.GetPositionOfOrder(order);
            if (!treePos.HasValue) continue;
            
            if (gridManager.blocksOnGrid.TryGetValue(treePos.Value, out BlockInfo blockInfo))
            {
                if (blockInfo.PlacementOrder == order)
                {
                    matches++;
                }
                else
                {
                    mismatches++;
                    Debug.LogWarning($"  MISMATCH at {treePos.Value}: Tree says '{order}', Grid says '{blockInfo.PlacementOrder}'");
                }
            }
            else
            {
                missingInGrid++;
                Debug.LogWarning($"  Tree has '{order}' at {treePos.Value} but Grid doesn't have a block there");
            }
        }
        
        // Check all blocks in grid
        foreach (var kvp in gridManager.blocksOnGrid)
        {
            Vector2Int pos = kvp.Key;
            BlockInfo blockInfo = kvp.Value;
            string order = blockInfo.PlacementOrder;
            
            if (order != null)
            {
                Vector2Int? treePos = tree.GetPositionOfOrder(order);
                if (treePos == null || treePos.Value != pos)
                {
                    missingInTree++;
                    Debug.LogWarning($"  Grid has '{order}' at {pos} but Tree doesn't track it correctly");
                }
            }
        }
        
        Debug.Log($"=== Validation Complete ===");
        Debug.Log($"Matches: {matches} | Mismatches: {mismatches} | Missing in Grid: {missingInGrid} | Missing in Tree: {missingInTree}");
        
        if (mismatches == 0 && missingInGrid == 0 && missingInTree == 0)
        {
            Debug.Log("✓ Tree is perfectly synchronized with Grid!");
        }
    }
}