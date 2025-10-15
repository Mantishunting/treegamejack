// Filename: TreeStructure.cs
using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Pure data structure tracking parent-child relationships between blocks.
/// Tracks which block connects to which and their cardinal direction relationships.
/// </summary>
public class TreeStructure
{


    /// <summary>
    /// Represents a single node in the tree structure.
    /// </summary>
    public class TreeNode
    {
        public string Order;                                    // "1", "2", "4.1", "4.1.4.1.1.1.3.1", etc.
        public Vector2Int Position;                             // Current grid coordinates
        public string ParentOrder;                              // Order of parent block (null if root)
        public Direction? ParentDirection;                      // Which direction parent is in (null if root)
        public Dictionary<Direction, string> ChildOrders;       // Direction → child's order

        public TreeNode(string order, Vector2Int position)
        {
            Order = order;
            Position = position;
            ParentOrder = null;
            ParentDirection = null;
            ChildOrders = new Dictionary<Direction, string>();
        }

        public bool IsRoot => ParentOrder == null;
        public bool HasChildren => ChildOrders.Count > 0;
    }

    // Quick lookup maps
    private Dictionary<string, TreeNode> nodesByOrder;          // order → node
    private Dictionary<Vector2Int, string> ordersByPosition;    // position → order

    public TreeStructure()
    {
        nodesByOrder = new Dictionary<string, TreeNode>();
        ordersByPosition = new Dictionary<Vector2Int, string>();
    }

    /// <summary>
    /// Adds a new node to the tree.
    /// </summary>
    public void AddNode(string order, Vector2Int position, string parentOrder = null, Direction? parentDirection = null)
    {
        if (nodesByOrder.ContainsKey(order))
        {
            Debug.LogWarning($"[TreeStructure] Node with order '{order}' already exists. Skipping.");
            return;
        }

        TreeNode node = new TreeNode(order, position);
        node.ParentOrder = parentOrder;
        node.ParentDirection = parentDirection;

        // Add to lookup maps
        nodesByOrder[order] = node;
        ordersByPosition[position] = order;

        // Update parent's children list
        if (parentOrder != null && parentDirection.HasValue)
        {
            if (nodesByOrder.TryGetValue(parentOrder, out TreeNode parentNode))
            {
                Direction childDirection = GetOppositeDirection(parentDirection.Value);
                parentNode.ChildOrders[childDirection] = order;
                Debug.Log($"[TreeStructure] Added '{order}' at {position} as child of '{parentOrder}' (parent is {parentDirection.Value}, child is {childDirection})");
            }
            else
            {
                Debug.LogWarning($"[TreeStructure] Parent '{parentOrder}' not found for node '{order}'");
            }
        }
        else
        {
            Debug.Log($"[TreeStructure] Added root node '{order}' at {position}");
        }
    }

    /// <summary>
    /// Removes a node from the tree (does not cascade to children - caller handles that).
    /// </summary>
    public void RemoveNode(string order)
    {
        if (!nodesByOrder.TryGetValue(order, out TreeNode node))
        {
            Debug.LogWarning($"[TreeStructure] Cannot remove node '{order}' - not found");
            return;
        }

        // Remove from parent's children list
        if (node.ParentOrder != null)
        {
            if (nodesByOrder.TryGetValue(node.ParentOrder, out TreeNode parentNode))
            {
                Direction childDir = GetOppositeDirection(node.ParentDirection.Value);
                parentNode.ChildOrders.Remove(childDir);
            }
        }

        // Remove from lookup maps
        ordersByPosition.Remove(node.Position);
        nodesByOrder.Remove(order);

        Debug.Log($"[TreeStructure] Removed node '{order}' from position {node.Position}");
    }

    /// <summary>
    /// Updates a node's position after it has been moved.
    /// Direction relationships remain the same (no rotation).
    /// </summary>
    public void UpdateNodePosition(string order, Vector2Int newPosition)
    {
        if (!nodesByOrder.TryGetValue(order, out TreeNode node))
        {
            Debug.LogWarning($"[TreeStructure] Cannot update position for '{order}' - not found");
            return;
        }

        // Remove old position mapping
        ordersByPosition.Remove(node.Position);

        // Update position
        Vector2Int oldPosition = node.Position;
        node.Position = newPosition;

        // Add new position mapping
        ordersByPosition[newPosition] = order;

        Debug.Log($"[TreeStructure] Updated '{order}' position: {oldPosition} → {newPosition}");
    }

    /// <summary>
    /// Changes a node's parent. Used when inserting a block between parent and child.
    /// </summary>
    public void UpdateParent(string childOrder, string newParentOrder, Direction newParentDirection)
    {
        if (!nodesByOrder.TryGetValue(childOrder, out TreeNode childNode))
        {
            Debug.LogWarning($"[TreeStructure] Cannot update parent for '{childOrder}' - child not found");
            return;
        }

        if (!nodesByOrder.TryGetValue(newParentOrder, out TreeNode newParentNode))
        {
            Debug.LogWarning($"[TreeStructure] Cannot update parent for '{childOrder}' - new parent '{newParentOrder}' not found");
            return;
        }

        // Remove from old parent's children
        if (childNode.ParentOrder != null && childNode.ParentDirection.HasValue)
        {
            if (nodesByOrder.TryGetValue(childNode.ParentOrder, out TreeNode oldParentNode))
            {
                Direction childDir = GetOppositeDirection(childNode.ParentDirection.Value);
                oldParentNode.ChildOrders.Remove(childDir);
            }
        }

        // Update child's parent
        childNode.ParentOrder = newParentOrder;
        childNode.ParentDirection = newParentDirection;

        // Add to new parent's children
        Direction newChildDir = GetOppositeDirection(newParentDirection);
        newParentNode.ChildOrders[newChildDir] = childOrder;

        Debug.Log($"[TreeStructure] Updated parent of '{childOrder}': now child of '{newParentOrder}' (direction: {newParentDirection})");
    }

    /// <summary>
    /// Gets all descendants of a node recursively (children, grandchildren, etc.).
    /// Returns in breadth-first order.
    /// </summary>
    public List<string> GetAllDescendants(string order)
    {
        List<string> descendants = new List<string>();
        Queue<string> toProcess = new Queue<string>();
        HashSet<string> visited = new HashSet<string>();

        if (!nodesByOrder.ContainsKey(order))
        {
            Debug.LogWarning($"[TreeStructure] Cannot get descendants of '{order}' - not found");
            return descendants;
        }

        toProcess.Enqueue(order);
        visited.Add(order);

        while (toProcess.Count > 0)
        {
            string currentOrder = toProcess.Dequeue();
            
            if (!nodesByOrder.TryGetValue(currentOrder, out TreeNode currentNode))
                continue;

            // Process all children
            foreach (string childOrder in currentNode.ChildOrders.Values)
            {
                if (!visited.Contains(childOrder))
                {
                    visited.Add(childOrder);
                    descendants.Add(childOrder);
                    toProcess.Enqueue(childOrder);
                }
            }
        }

        return descendants;
    }

    /// <summary>
    /// Gets a node by its order string.
    /// </summary>
    public TreeNode GetNode(string order)
    {
        nodesByOrder.TryGetValue(order, out TreeNode node);
        return node;
    }

    /// <summary>
    /// Gets the order of the block at a specific position.
    /// </summary>
    public string GetOrderAtPosition(Vector2Int position)
    {
        ordersByPosition.TryGetValue(position, out string order);
        return order;
    }

    /// <summary>
    /// Gets the position of a block by its order.
    /// </summary>
    public Vector2Int? GetPositionOfOrder(string order)
    {
        if (nodesByOrder.TryGetValue(order, out TreeNode node))
        {
            return node.Position;
        }
        return null;
    }

    /// <summary>
    /// Checks if a node exists in the tree.
    /// </summary>
    public bool HasNode(string order)
    {
        return nodesByOrder.ContainsKey(order);
    }

    /// <summary>
    /// Gets the total number of nodes in the tree.
    /// </summary>
    public int NodeCount => nodesByOrder.Count;

    /// <summary>
    /// Gets all node orders (for debugging/iteration).
    /// </summary>
    public IEnumerable<string> AllOrders => nodesByOrder.Keys;

    /// <summary>
    /// Returns the opposite direction.
    /// </summary>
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

    /// <summary>
    /// Debug print of the entire tree structure.
    /// </summary>
    public void DebugPrintTree()
    {
        Debug.Log($"[TreeStructure] Tree contains {nodesByOrder.Count} nodes:");
        foreach (var kvp in nodesByOrder)
        {
            TreeNode node = kvp.Value;
            string parentInfo = node.ParentOrder != null ? $"{node.ParentOrder} ({node.ParentDirection})" : "ROOT";
            string childrenInfo = node.ChildOrders.Count > 0 ? string.Join(", ", node.ChildOrders) : "none";
            Debug.Log($"  '{node.Order}' at {node.Position} | Parent: {parentInfo} | Children: {childrenInfo}");
        }
    }
}