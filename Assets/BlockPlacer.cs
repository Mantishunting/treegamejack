// Filename: BlockPlacer.cs
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class BlockPlacer : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private float cellSize = 1f;
    [SerializeField] private GameObject placementIndicator;
    [Tooltip("Allow replacing existing blocks by clicking on them")]
    [SerializeField] private bool allowBlockReplacement = true; // +++ ADDED +++
    [SerializeField] private bool allowNormalPlacement = true;

    [Header("Placement Costs (Food)")]
    [SerializeField] private float leafCost = 1f;
    [SerializeField] private float woodCost = 5f;
    [SerializeField] private float waterCost = 10f;
    [Tooltip("Multiplier applied to the cost multiplier after each placement (e.g., 1.01 = 1% increase per block).")]
    [SerializeField] private float costIncreaseFactor = 1.01f;

    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private ResourceManager resourceManager;
    [SerializeField] private BlockDependencyManager dependencyManager;

    private BlockType currentBlockType = BlockType.Leaf;
    private Vector2Int lastHoveredCell = new Vector2Int(int.MinValue, int.MinValue);
    private GameObject indicatorInstance;
    private float currentPlacementCostMultiplier = 1.0f;
    private bool isDraggingToPlace = false;
    
    private bool isOverReplaceableBlock = false;
    private float flickerTimer = 0f;
    private bool flickerState = false;
    private const float FLICKER_INTERVAL = 0.1f;

    void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) { Debug.LogError("[BlockPlacer] Main Camera not found!", this); enabled = false; return; }

        if (gridManager == null) gridManager = FindObjectOfType<GridManager>();
        if (gridManager == null) { Debug.LogError("[BlockPlacer] GridManager not found!", this); enabled = false; return; }
        else { this.cellSize = gridManager.CellSize; }

        if (resourceManager == null) resourceManager = FindObjectOfType<ResourceManager>();
        if (resourceManager == null) { Debug.LogError("[BlockPlacer] ResourceManager not found! Costs disabled.", this); }
        
        if (dependencyManager == null) dependencyManager = FindObjectOfType<BlockDependencyManager>();
        if (dependencyManager == null) { Debug.LogWarning("[BlockPlacer] BlockDependencyManager not found! Insertion disabled.", this); }
    }

    void Start()
    {
        if (gridManager == null || mainCamera == null) { enabled = false; return; }

        if (placementIndicator != null) {
            indicatorInstance = Instantiate(placementIndicator, Vector3.one * 1000f, Quaternion.identity);
            indicatorInstance.name = "PlacementIndicator_Instance";
            indicatorInstance.transform.localScale = new Vector3(this.cellSize, this.cellSize, 1f);
            indicatorInstance.SetActive(false);
        } else { Debug.LogWarning("[BlockPlacer] Placement Indicator prefab NOT assigned.", this); }

        Debug.Log($"[BlockPlacer] Initial Cost Multiplier: {currentPlacementCostMultiplier:F3}");
    }

    void Update()
    {
        if (gridManager == null || mainCamera == null) return;

        Vector2Int currentGridPos = GetMouseGridPosition();
        Vector2 worldMousePos = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        bool isPointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        isOverReplaceableBlock = IsReplaceableBlock(currentGridPos);
        
        if (isOverReplaceableBlock) {
            flickerTimer += Time.deltaTime;
            if (flickerTimer >= FLICKER_INTERVAL) {
                flickerTimer = 0f;
                flickerState = !flickerState;
            }
        }

        HandleIndicator(currentGridPos, isPointerOverUI);

        if (Input.GetMouseButtonDown(0) && !isPointerOverUI)
        {
            // Try insertion first (border click)
            if (dependencyManager != null)
            {
                Vector2Int insertPosition;
                string newBlockOrder;
                bool isBorderClick = dependencyManager.TryInsertAtBorder(worldMousePos, currentBlockType, cellSize, out insertPosition, out newBlockOrder);
                
                if (isBorderClick)
                {
                    Debug.Log($"[BlockPlacer] Border click detected, attempting insertion at {insertPosition} with order '{newBlockOrder}'");
                    
                    float insertCost = GetCurrentBlockCost(currentBlockType);
                    bool hasEnoughFood = (resourceManager == null) || (resourceManager.CurrentFood >= insertCost);
                    
                    if (!hasEnoughFood)
                    {
                        Debug.LogWarning($"[BlockPlacer] Cannot insert - not enough food. Cost: {insertCost:F2}");
                        return;
                    }
                    
                    bool insertSuccess = PlaceInsertedBlock(insertPosition, newBlockOrder, insertCost);
                    
                    if (insertSuccess)
                    {
                        Debug.Log($"[BlockPlacer] Insertion successful at {insertPosition}");
                    }
                    else
                    {
                        Debug.LogWarning($"[BlockPlacer] Insertion failed at {insertPosition}");
                    }
                    
                    isDraggingToPlace = false;
                    return;
                }
            }
            
            // Normal placement/override (not a border click)
            bool success = TryPlaceOrOverrideBlock(currentGridPos);
            if (success)
            {
                isDraggingToPlace = true;
                lastHoveredCell = currentGridPos;
                HandleIndicator(currentGridPos, isPointerOverUI);
            } else {
                isDraggingToPlace = false;
            }
        }
        else if (Input.GetMouseButton(0) && isDraggingToPlace)
        {
            if (currentGridPos != lastHoveredCell)
            {
                if (!isPointerOverUI) {
                    TryPlaceOrOverrideBlock(currentGridPos);
                    HandleIndicator(currentGridPos, isPointerOverUI);
                }
                lastHoveredCell = currentGridPos;
            }
        }
        else if (Input.GetMouseButtonUp(0))
        {
            isDraggingToPlace = false;
        }

        if (!isDraggingToPlace && currentGridPos != lastHoveredCell)
        {
             lastHoveredCell = currentGridPos;
        }
    }

    private bool IsReplaceableBlock(Vector2Int gridPos)
    {
        if (gridPos.y < 0) return false;
        if (!gridManager.blocksOnGrid.TryGetValue(gridPos, out BlockInfo blockInfo)) return false;
        if (blockInfo.Type == BlockType.Aquifer) return false;
        return true;
    }

    private void HandleIndicator(Vector2Int gridPos, bool isOverUI)
    {
        if (indicatorInstance == null) return;

        if (isOverUI) {
            if (indicatorInstance.activeSelf) indicatorInstance.SetActive(false);
        } else {
            if (!indicatorInstance.activeSelf) indicatorInstance.SetActive(true);

            indicatorInstance.transform.position = new Vector3(gridPos.x * this.cellSize, gridPos.y * this.cellSize, -0.1f);

            bool isValidPlacement = gridManager.IsValidPlacement(gridPos, currentBlockType);
            float currentCost = GetCurrentBlockCost(currentBlockType);
            bool hasEnoughFood = (resourceManager == null) || (resourceManager.CurrentFood >= currentCost);

            SpriteRenderer indicatorRenderer = indicatorInstance.GetComponent<SpriteRenderer>();
            if (indicatorRenderer != null) {
                if (isOverReplaceableBlock) {
                    indicatorRenderer.color = flickerState ? new Color(0, 0, 0, 0.5f) : new Color(0.5f, 0.5f, 0.5f, 0.5f);
                } else {
                    bool canPlace = isValidPlacement && hasEnoughFood;
                    indicatorRenderer.color = canPlace ? new Color(0, 1, 0, 0.5f) : new Color(1, 0, 0, 0.5f);
                }
            }
        }
    }

    private bool TryPlaceOrOverrideBlock(Vector2Int gridPos)
    {
        if (gridManager.blocksOnGrid.TryGetValue(gridPos, out BlockInfo existingBlock))
        {
            // +++ ADDED CHECK +++
            if (!allowBlockReplacement)
            {
                Debug.Log("[BlockPlacer] Block replacement is disabled");
                return false;
            }
            
            if (gridPos.y >= 0 && existingBlock.Type != BlockType.Aquifer)
            {
                return TryOverrideBlock(gridPos, existingBlock);
            }
            else
            {
                return false;
            }
        }
        else
        {
            return TryPlaceBlockAt(gridPos);
        }
    }

    private bool TryOverrideBlock(Vector2Int gridPos, BlockInfo existingBlock)
    {
        float currentCost = GetCurrentBlockCost(currentBlockType);
        bool hasEnoughFood = (resourceManager == null) || (resourceManager.CurrentFood >= currentCost);

        if (!hasEnoughFood)
        {
            Debug.LogWarning($"[BlockPlacer] Cannot override at {gridPos}. Cost: {currentCost:F2}, Available: {(resourceManager != null ? resourceManager.CurrentFood : -1f)}");
            return false;
        }

        float refundAmount = existingBlock.OriginalPlacementCost;
        if (resourceManager != null && refundAmount > 0)
        {
            resourceManager.RefundFood(refundAmount);
            Debug.Log($"[BlockPlacer] Refunded {refundAmount:F2} food for overriding {existingBlock.Type} at {gridPos}");
        }

        bool overrideSuccess = gridManager.OverrideBlock(gridPos, currentBlockType, currentCost);

        if (overrideSuccess)
        {
            if (resourceManager != null)
            {
                bool spent = resourceManager.SpendFood(currentCost);
                if (!spent)
                {
                    Debug.LogError($"[BlockPlacer] Override succeeded but failed to spend food!");
                    return false;
                }
            }

            float oldMultiplier = currentPlacementCostMultiplier;
            currentPlacementCostMultiplier *= costIncreaseFactor;
            Debug.Log($"[BlockPlacer] Cost Multiplier Increased: {oldMultiplier:F3} -> {currentPlacementCostMultiplier:F3}");
            return true;
        }

        return false;
    }

private bool TryPlaceBlockAt(Vector2Int gridPos)
{
    // +++ NEW: Check if normal placement is allowed +++
    if (!allowNormalPlacement)
    {
        Debug.Log("[BlockPlacer] Normal placement is disabled");
        return false;
    }
    
    // Original code continues below unchanged
    float actualCostToPlace = GetCurrentBlockCost(currentBlockType);
    bool hasEnoughFood = (resourceManager == null) || (resourceManager.CurrentFood >= actualCostToPlace);

    if (hasEnoughFood)
    {
        bool placedSuccessfully = gridManager.PlaceBlock(gridPos, currentBlockType, actualCostToPlace);

        if (placedSuccessfully)
        {
            if (resourceManager != null) {
                bool spent = resourceManager.SpendFood(actualCostToPlace);
                if (!spent) {
                     Debug.LogError($"[BlockPlacer] Placed block at {gridPos} but FAILED to spend food cost ({actualCostToPlace:F2})!");
                     return false;
                } else {
                     float oldMultiplier = currentPlacementCostMultiplier;
                     currentPlacementCostMultiplier *= costIncreaseFactor;
                     Debug.Log($"[BlockPlacer] Cost Multiplier Increased: {oldMultiplier:F3} -> {currentPlacementCostMultiplier:F3}");
                     return true;
                }
            } else {
                return true;
            }
        }
        else
        {
            return false;
        }
    }
    else
    {
        Debug.LogWarning($"[BlockPlacer] Cannot place {currentBlockType} at {gridPos}. Cost: {actualCostToPlace:F2}, Available: {(resourceManager != null ? resourceManager.CurrentFood : -1f)}");
        return false;
    }
}
    private bool PlaceInsertedBlock(Vector2Int gridPos, string customOrder, float cost)
    {
        bool placedSuccessfully = gridManager.PlaceInsertedBlock(gridPos, currentBlockType, cost, customOrder);

        if (placedSuccessfully)
        {
            if (resourceManager != null) {
                bool spent = resourceManager.SpendFood(cost);
                if (!spent) {
                     Debug.LogError($"[BlockPlacer] Placed inserted block at {gridPos} but FAILED to spend food cost ({cost:F2})!");
                     return false;
                } else {
                     float oldMultiplier = currentPlacementCostMultiplier;
                     currentPlacementCostMultiplier *= costIncreaseFactor;
                     Debug.Log($"[BlockPlacer] Cost Multiplier Increased (insertion): {oldMultiplier:F3} -> {currentPlacementCostMultiplier:F3}");
                     return true;
                }
            } else {
                return true;
            }
        }
        else
        {
            Debug.LogError($"[BlockPlacer] Failed to place inserted block at {gridPos}");
            return false;
        }
    }

    private Vector2Int GetMouseGridPosition() {
        Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        int x = Mathf.RoundToInt(mouseWorldPos.x / this.cellSize);
        int y = Mathf.RoundToInt(mouseWorldPos.y / this.cellSize);
        return new Vector2Int(x, y);
    }

    public void SelectBlockType(BlockType typeToSelect) {
         if (gridManager == null) return;
        currentBlockType = typeToSelect;
        Debug.Log($"[BlockPlacer] Selected Block Type: {currentBlockType} (Current Cost: {GetCurrentBlockCost(currentBlockType):F2})");
        if (indicatorInstance != null && indicatorInstance.activeSelf) {
            HandleIndicator(lastHoveredCell, EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
        }
    }

    private float GetCurrentBlockCost(BlockType type)
    {
        float baseCost;
        switch (type)
        {
            case BlockType.Leaf:    baseCost = leafCost; break;
            case BlockType.Wood:    baseCost = woodCost; break;
            case BlockType.Water:   baseCost = waterCost; break;
            case BlockType.Aquifer: baseCost = 0f; break;
            case BlockType.None:    baseCost = 0f; break;
            default:
                Debug.LogWarning($"[BlockPlacer] GetCurrentBlockCost unhandled type: {type}. Returning 0 cost.");
                baseCost = 0f; break;
        }
        return baseCost * currentPlacementCostMultiplier;
    }
}