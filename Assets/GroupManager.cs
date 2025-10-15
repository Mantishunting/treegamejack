// Filename: GroupManager.cs
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

[RequireComponent(typeof(GridManager))]
[RequireComponent(typeof(LineRenderer))]
public class GroupManager : MonoBehaviour
{
    [Header("Transformation Rules")]
    [SerializeField] private int minLeafGroupSize = 4;
    [SerializeField] private int minWaterGroupSize = 6;
    [Tooltip("Food generated per interval by a Phase 1 Leaf group.")]
    [SerializeField] private float phase1LeafGroupFoodRate = 15f;

    [Header("Visuals")]
    [SerializeField] private Color phase1ColorTint = new Color(0.8f, 0.8f, 0.8f, 1f);
    [SerializeField] private Material borderMaterial;
    [SerializeField] private float borderWidth = 0.05f;

    private GridManager gridManager;
    private Transform borderParent;
    private Dictionary<int, LineRenderer> groupBorders = new Dictionary<int, LineRenderer>();

    void Awake()
    {
        gridManager = GetComponent<GridManager>();
        if (gridManager == null) {
            Debug.LogError("[GroupManager] Requires GridManager component on the same GameObject! Disabling.", this);
            enabled = false;
            return;
        }
        borderParent = transform.Find("GroupBorders");
        if (borderParent == null) {
            borderParent = new GameObject("GroupBorders").transform;
            borderParent.SetParent(transform);
            borderParent.localPosition = Vector3.zero;
            Debug.Log("[GroupManager] Created 'GroupBorders' child GameObject.");
        }
    }

    public void CheckForPhaseTransformation(Vector2Int placedPosition, BlockType placedType) {
        if (placedType == BlockType.None || gridManager == null) return;

        List<Vector2Int> groupToTransform = null;

        if (placedType == BlockType.Wood) {
            groupToTransform = FindCompletedWoodSquare(placedPosition);
            if (groupToTransform != null) {
                Debug.Log($"[GroupManager] Found completed {groupToTransform.Count}-block Wood square involving {placedPosition}.");
            }
        } else if (placedType == BlockType.Leaf || placedType == BlockType.Water) {
            List<Vector2Int> connectedGroup = FindConnectedGroup(placedPosition, placedType);
            if (connectedGroup != null && CheckMinSizeCriteria(connectedGroup, placedType)) {
                groupToTransform = connectedGroup;
                bool isRootGroupCheck = false;
                if(placedType == BlockType.Water && gridManager.blocksOnGrid.TryGetValue(placedPosition, out var startBlock)) {
                    isRootGroupCheck = startBlock.isRoot;
                }
                Debug.Log($"[GroupManager] Found valid {(isRootGroupCheck ? "Root" : placedType.ToString())} group of size {connectedGroup.Count} at {placedPosition}.");
            }
        }

        if (groupToTransform != null && groupToTransform.Count > 0) {
            TransformGroup(groupToTransform, placedType);
        }
    }

    public void BreakGroupToPhase0(Phase1GroupInfo groupInfo)
    {
        if (groupInfo == null)
        {
            Debug.LogWarning("[GroupManager] BreakGroupToPhase0 called with null groupInfo");
            return;
        }

        Debug.Log($"[GroupManager] Breaking Phase 1 group {groupInfo.GroupId} ({groupInfo.Type}) back to Phase 0");

        float phase0LeafRate = gridManager.Phase0LeafFoodRate;

        foreach (Vector2Int memberPos in groupInfo.MemberPositions)
        {
            if (gridManager.blocksOnGrid.TryGetValue(memberPos, out BlockInfo blockInfo))
            {
                blockInfo.Phase = 0;
                blockInfo.GroupInfo = null;
                
                if (blockInfo.Type == BlockType.Leaf)
                {
                    blockInfo.FoodGenerationRate = phase0LeafRate;
                }
                else
                {
                    blockInfo.FoodGenerationRate = 0f;
                }
                
                if (blockInfo.Instance != null)
                {
                    SpriteRenderer renderer = blockInfo.Instance.GetComponent<SpriteRenderer>();
                    if (renderer != null)
                    {
                        Color originalColor = gridManager.GetBlockColor(blockInfo.Type);
                        renderer.color = originalColor;
                    }
                    
                    string rootSuffix = blockInfo.isRoot ? "_Root" : "";
                    blockInfo.Instance.name = $"{blockInfo.Type}_Block_{memberPos.x}_{memberPos.y}_Phase{0}{rootSuffix}";
                }
            }
            else
            {
                Debug.LogWarning($"[GroupManager] Block at {memberPos} not found in grid during group break");
            }
        }

        if (groupBorders.TryGetValue(groupInfo.GroupId, out LineRenderer borderLine))
        {
            if (borderLine != null)
            {
                Destroy(borderLine.gameObject);
            }
            groupBorders.Remove(groupInfo.GroupId);
        }

        foreach (GameObject segment in groupInfo.BorderSegments)
        {
            if (segment != null)
            {
                Destroy(segment);
            }
        }
        groupInfo.BorderSegments.Clear();

        Debug.Log($"[GroupManager] Phase 1 group {groupInfo.GroupId} successfully broken to Phase 0");
    }

    private List<Vector2Int> FindCompletedWoodSquare(Vector2Int placedPos)
    {
        for (int offsetX = -2; offsetX <= 0; offsetX++) {
            for (int offsetY = -2; offsetY <= 0; offsetY++) {
                Vector2Int topLeft = placedPos + new Vector2Int(offsetX, offsetY);
                List<Vector2Int> potentialSquare = new List<Vector2Int>(9);
                bool possibleSquare = true;
                for (int x = 0; x < 3; x++) {
                    for (int y = 0; y < 3; y++) {
                        Vector2Int cellPos = topLeft + new Vector2Int(x, y);
                        if (gridManager.blocksOnGrid.TryGetValue(cellPos, out BlockInfo info) && info.Type == BlockType.Wood && info.Phase == 0) {
                            potentialSquare.Add(cellPos);
                        } else {
                            possibleSquare = false;
                            break;
                        }
                    }
                    if (!possibleSquare) break;
                }
                if (possibleSquare && potentialSquare.Count == 9) {
                    return potentialSquare;
                }
            }
        }

        for (int offsetX = -1; offsetX <= 0; offsetX++) {
            for (int offsetY = -1; offsetY <= 0; offsetY++) {
                Vector2Int topLeft = placedPos + new Vector2Int(offsetX, offsetY);
                List<Vector2Int> potentialSquare = new List<Vector2Int>(4);
                bool possibleSquare = true;
                for (int x = 0; x < 2; x++) {
                    for (int y = 0; y < 2; y++) {
                        Vector2Int cellPos = topLeft + new Vector2Int(x, y);
                        if (gridManager.blocksOnGrid.TryGetValue(cellPos, out BlockInfo info) && info.Type == BlockType.Wood && info.Phase == 0) {
                            potentialSquare.Add(cellPos);
                        } else {
                            possibleSquare = false;
                            break;
                        }
                    }
                    if (!possibleSquare) break;
                }
                if (possibleSquare && potentialSquare.Count == 4) {
                    return potentialSquare;
                }
            }
        }

        return null;
    }

    private List<Vector2Int> FindConnectedGroup(Vector2Int startPos, BlockType targetType) {
        List<Vector2Int> connectedGroup = new List<Vector2Int>();
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        HashSet<Vector2Int> visited = new HashSet<Vector2Int>();
        Dictionary<Vector2Int, BlockInfo> blocks = gridManager.blocksOnGrid;

        if (!blocks.TryGetValue(startPos, out BlockInfo startBlockInfo) || startBlockInfo.Type != targetType || startBlockInfo.Phase != 0) {
            return connectedGroup;
        }
        bool requireRootStatus = startBlockInfo.isRoot;

        queue.Enqueue(startPos);
        visited.Add(startPos);
        Vector2Int[] neighborOffsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        while (queue.Count > 0) {
            Vector2Int currentPos = queue.Dequeue();
            connectedGroup.Add(currentPos);

            foreach (Vector2Int offset in neighborOffsets) {
                Vector2Int neighborPos = currentPos + offset;
                if (visited.Contains(neighborPos)) continue;

                if (blocks.TryGetValue(neighborPos, out BlockInfo neighborInfo)
                    && neighborInfo.Type == targetType
                    && neighborInfo.Phase == 0
                    && neighborInfo.isRoot == requireRootStatus)
                {
                    visited.Add(neighborPos);
                    queue.Enqueue(neighborPos);
                }
            }
        }
        return connectedGroup;
    }

    private bool CheckMinSizeCriteria(List<Vector2Int> group, BlockType type) {
        if (group == null || group.Count == 0) return false;
        int groupSize = group.Count;
        switch (type) {
            case BlockType.Leaf:
                return groupSize >= minLeafGroupSize;
            case BlockType.Water:
                return groupSize >= minWaterGroupSize;
            default:
                return false;
        }
    }

    private void TransformGroup(List<Vector2Int> groupPositions, BlockType type) {
        Debug.Log($"[GroupManager] Transforming {type} group (size {groupPositions.Count}).");
        if (groupPositions == null || groupPositions.Count == 0) {
            Debug.LogError("[GroupManager] TransformGroup called with empty or null group list!");
            return;
        }

        foreach (Vector2Int pos in groupPositions) {
            if (!gridManager.blocksOnGrid.TryGetValue(pos, out BlockInfo blockInfoCheck) || blockInfoCheck.Phase != 0 || blockInfoCheck.Type != type) {
                Debug.LogError($"[GroupManager] TransformGroup Error: Group list contains invalid block at {pos}. Aborting transformation.", blockInfoCheck?.Instance);
                return;
            }
        }

        Phase1GroupInfo newGroupInfo = new Phase1GroupInfo(groupPositions, type);
        Debug.Log($"[GroupManager] Created Phase1GroupInfo ID: {newGroupInfo.GroupId}, Type: {type}");

        if (newGroupInfo.Type == BlockType.Leaf) {
            newGroupInfo.FoodGenerationRate = phase1LeafGroupFoodRate;
            Debug.Log($"[GroupManager] Set FoodGenerationRate={newGroupInfo.FoodGenerationRate} for Leaf group {newGroupInfo.GroupId}");
        }
        else if (newGroupInfo.Type == BlockType.Water) {
            if (gridManager.blocksOnGrid.TryGetValue(groupPositions[0], out BlockInfo firstBlock) && firstBlock.isRoot) {
                newGroupInfo.SetAsRootGroup();
                Debug.Log($"[GroupManager] Set IsRootGroup=true for Water group {newGroupInfo.GroupId}");
            }
        }

        foreach (Vector2Int pos in groupPositions) {
            if (gridManager.blocksOnGrid.TryGetValue(pos, out BlockInfo blockInfo)) {
                blockInfo.Phase = 1;
                blockInfo.GroupInfo = newGroupInfo;
                blockInfo.FoodGenerationRate = 0f;

                if (blockInfo.Instance != null) {
                    string groupSuffix = newGroupInfo.IsRootGroup ? "_RootGrp" : "_Grp";
                    blockInfo.Instance.name = $"{type}_Block_{pos.x}_{pos.y}_Phase{1}{groupSuffix}{newGroupInfo.GroupId}";
                }

                SpriteRenderer renderer = blockInfo.Instance?.GetComponent<SpriteRenderer>();
                if (renderer != null) {
                    Color originalColor = gridManager.GetBlockColor(type);
                    renderer.color = originalColor * phase1ColorTint;
                }
            }
        }

        CreateGroupBorder(newGroupInfo);

        Debug.Log($"[GroupManager] Transformation complete. Phase 1 {type} group created (ID: {newGroupInfo.GroupId}, IsRoot: {newGroupInfo.IsRootGroup}).");
    }

    /// <summary>
    /// Creates or updates the visual border for a Phase 1 group.
    /// Public so BlockDependencyManager can update borders after shifts.
    /// </summary>
    public void CreateGroupBorder(Phase1GroupInfo groupInfo) {
        if (borderMaterial == null) { Debug.LogWarning("[GroupManager] Border Material not assigned.", this); return; }
        if (borderParent == null) { Debug.LogError("[GroupManager] Border Parent transform is null.", this); return; }

        HashSet<Vector2Int> groupPositionsSet = new HashSet<Vector2Int>(groupInfo.MemberPositions);
        List<Vector3> perimeterVertices = BorderCalculator.CalculatePerimeterVertices(groupPositionsSet, gridManager.CellSize);

        if (perimeterVertices == null || perimeterVertices.Count < 3) {
            Debug.LogWarning($"[GroupManager] Invalid perimeter calculated for Group {groupInfo.GroupId}. Border not created/updated.");
            return;
        }

        LineRenderer lineRenderer;
        string borderObjName = $"GroupBorder_Line_{(groupInfo.IsRootGroup ? "Root_" : "")}Grp{groupInfo.GroupId}";

        if (groupBorders.TryGetValue(groupInfo.GroupId, out lineRenderer) && lineRenderer != null) {
            lineRenderer.gameObject.name = borderObjName;
        } else {
            GameObject groupBorderObj = new GameObject(borderObjName);
            groupBorderObj.transform.SetParent(borderParent);
            groupBorderObj.transform.localPosition = Vector3.zero;
            lineRenderer = groupBorderObj.AddComponent<LineRenderer>();
            groupBorders[groupInfo.GroupId] = lineRenderer;
        }

        lineRenderer.material = borderMaterial;
        lineRenderer.startWidth = borderWidth;
        lineRenderer.endWidth = borderWidth;
        lineRenderer.startColor = Color.white;
        lineRenderer.endColor = Color.white;
        lineRenderer.useWorldSpace = true;
        lineRenderer.loop = true;
        lineRenderer.positionCount = perimeterVertices.Count;
        lineRenderer.SetPositions(perimeterVertices.ToArray());
    }
}