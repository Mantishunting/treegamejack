// Filename: ResourceManager.cs
using UnityEngine;
using TMPro;
using System.Collections.Generic;
using System;

public class ResourceManager : MonoBehaviour
{
    [Header("Resource Settings")]
    [Tooltip("The amount of food the player starts the game with. Set this to 50!")]
    [SerializeField] private float currentFood = 50f;
    [Tooltip("The base maximum food storage capacity without any root bonuses.")]
    [SerializeField] private float baseMaxFoodCapacity = 100f;
    [Tooltip("The bonus capacity granted per Phase 1 root group connected to an Aquifer.")]
    [SerializeField] private float bonusCapacityPerRootConnection = 50f;

    [Header("Generation & Recalculation")]
    [Tooltip("Time in seconds between resource generation AND capacity/efficiency recalculation.")]
    [SerializeField] public float calculationInterval = 1.0f;

    [Header("Nightly Upkeep")]
    [Tooltip("Time in seconds between nightly food deductions.")]
    [SerializeField] public float nightInterval = 60.0f;
    [Tooltip("Food deducted per Wood block each night.")]
    [SerializeField] public float woodUpkeepCost = 0.5f;
    [Tooltip("Food deducted per Leaf block/group each night.")]
    [SerializeField] public float leafUpkeepCost = 0.2f;
    [Tooltip("Food deducted per Water/Root/Aquifer block/group each night.")]
    [SerializeField] public float waterUpkeepCost = 0.1f;

    [Header("Leaf Efficiency")]
    [Tooltip("Base efficiency multiplier for leaves (1.0 = 100%). Will be modified by block counts.")]
    [SerializeField] private float baseLeafEfficiency = 1.0f;

    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private TextMeshProUGUI foodDisplayUIText;

    // --- Public Access ---
    public float CurrentFood => currentFood;
    public float CurrentMaxFoodCapacity => _currentCalculatedMaxCapacity;
    public int TotalWoodBlocks => _totalWoodBlocks;
    public int TotalLeafBlocks => _totalLeafBlocks;
    public int TotalWaterBlocks => _totalWaterBlocks;
    public int TotalBlocks => _totalBlocks;

    // --- Internal ---
    private float calculationTimer = 0f;
    private float nightTimer = 0f;
    private HashSet<int> processedGroupIds_Generation = new HashSet<int>();
    private HashSet<int> processedGroupIds_Capacity = new HashSet<int>();
    private float _currentCalculatedMaxCapacity;
    private int _totalWoodBlocks = 0;
    private int _totalLeafBlocks = 0;
    private int _totalWaterBlocks = 0;
    private int _totalBlocks = 0;
    private float _currentLeafEfficiencyMultiplier = 1.0f;

    void Awake()
    {
        if (gridManager == null) { Debug.LogError("[ResourceManager] GridManager missing!", this); enabled = false; return; }
        _currentCalculatedMaxCapacity = baseMaxFoodCapacity;
        currentFood = Mathf.Min(currentFood, _currentCalculatedMaxCapacity);
        _currentLeafEfficiencyMultiplier = baseLeafEfficiency;
    }

    void Start()
    {
        UpdateBlockCountsAndEfficiency();
        RecalculateMaxFoodCapacity();
        currentFood = Mathf.Min(currentFood, _currentCalculatedMaxCapacity);
        UpdateFoodDisplay();
        nightTimer = 0f;
    }

    void Update()
    {
        calculationTimer += Time.deltaTime;
        if (calculationTimer >= calculationInterval)
        {
            calculationTimer -= calculationInterval;
            UpdateBlockCountsAndEfficiency();
            RecalculateMaxFoodCapacity();
            GenerateResources();
        }

        nightTimer += Time.deltaTime;
        if (nightTimer >= nightInterval)
        {
            nightTimer -= nightInterval;
            PerformNightlyUpkeep();
        }
    }

    private void UpdateBlockCountsAndEfficiency()
    {
        if (gridManager == null || gridManager.blocksOnGrid == null) return;

        _totalWoodBlocks = 0;
        _totalLeafBlocks = 0;
        _totalWaterBlocks = 0;
        _totalBlocks = 0;
        HashSet<int> countedGroupIds = new HashSet<int>();

        foreach (var pair in gridManager.blocksOnGrid.Values)
        {
            _totalBlocks++;

            if (pair.Phase == 0)
            {
                switch (pair.Type)
                {
                    case BlockType.Wood: _totalWoodBlocks++; break;
                    case BlockType.Leaf: _totalLeafBlocks++; break;
                    case BlockType.Water: _totalWaterBlocks++; break;
                    case BlockType.Aquifer: _totalWaterBlocks++; break;
                }
            }
            else if (pair.Phase == 1 && pair.GroupInfo != null)
            {
                if (!countedGroupIds.Contains(pair.GroupInfo.GroupId))
                {
                    countedGroupIds.Add(pair.GroupInfo.GroupId);
                    switch (pair.GroupInfo.Type)
                    {
                        case BlockType.Wood: _totalWoodBlocks++; break;
                        case BlockType.Leaf: _totalLeafBlocks++; break;
                        case BlockType.Water: _totalWaterBlocks++; break;
                    }
                }
            }
        }

        _currentLeafEfficiencyMultiplier = baseLeafEfficiency;
        _currentLeafEfficiencyMultiplier = Mathf.Max(0.1f, _currentLeafEfficiencyMultiplier);
    }

    private void RecalculateMaxFoodCapacity()
    {
        if (gridManager == null || gridManager.blocksOnGrid == null) return;

        float calculatedCapacity = baseMaxFoodCapacity;
        processedGroupIds_Capacity.Clear();
        Vector2Int[] neighborOffsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        foreach (var blockInfo in gridManager.blocksOnGrid.Values)
        {
            bool connectionFoundForThisGroup = false;

            if (blockInfo.Phase == 1 && blockInfo.GroupInfo != null && blockInfo.GroupInfo.IsRootGroup)
            {
                int groupId = blockInfo.GroupInfo.GroupId;
                if (!processedGroupIds_Capacity.Contains(groupId))
                {
                    processedGroupIds_Capacity.Add(groupId);
                    foreach (Vector2Int memberPos in blockInfo.GroupInfo.MemberPositions)
                    {
                        foreach (Vector2Int offset in neighborOffsets)
                        {
                            Vector2Int neighborPos = memberPos + offset;
                            if (gridManager.blocksOnGrid.TryGetValue(neighborPos, out BlockInfo neighborInfo) && neighborInfo.Type == BlockType.Aquifer)
                            {
                                calculatedCapacity += bonusCapacityPerRootConnection;
                                connectionFoundForThisGroup = true;
                                break;
                            }
                        }
                        if (connectionFoundForThisGroup) break;
                    }
                }
            }
        }

        if (_currentCalculatedMaxCapacity != calculatedCapacity)
        {
            _currentCalculatedMaxCapacity = calculatedCapacity;
            currentFood = Mathf.Min(currentFood, _currentCalculatedMaxCapacity);
            UpdateFoodDisplay();
        }
    }

    private void GenerateResources()
    {
        if (gridManager == null || gridManager.blocksOnGrid == null) return;

        float foodGeneratedThisTick = 0f;
        processedGroupIds_Generation.Clear();

        foreach (var blockInfo in gridManager.blocksOnGrid.Values)
        {
            if (blockInfo.Type != BlockType.Leaf) continue;

            if (blockInfo.Phase == 0)
            {
                float sunMult = blockInfo.IsSunBuffActive ? blockInfo.SunBuffMultiplier : 1f;
                foodGeneratedThisTick += blockInfo.FoodGenerationRate * _currentLeafEfficiencyMultiplier * sunMult;
            }
            else if (blockInfo.Phase == 1 && blockInfo.GroupInfo != null)
            {
                if (!processedGroupIds_Generation.Contains(blockInfo.GroupInfo.GroupId))
                {
                    var g = blockInfo.GroupInfo;
                    float sunMult = g.IsSunBuffActive ? g.SunBuffMultiplier : 1f;
                    foodGeneratedThisTick += g.FoodGenerationRate * _currentLeafEfficiencyMultiplier * sunMult;
                    processedGroupIds_Generation.Add(g.GroupId);
                }
            }
        }

        if (foodGeneratedThisTick > 0)
        {
            float spaceAvailable = _currentCalculatedMaxCapacity - currentFood;
            float actualFoodToAdd = Mathf.Max(0, Mathf.Min(foodGeneratedThisTick, spaceAvailable));

            if (actualFoodToAdd > 0)
            {
                currentFood += actualFoodToAdd;
                UpdateFoodDisplay();
            }
        }
    }

    private void PerformNightlyUpkeep()
    {
        float totalUpkeep = 0f;
        totalUpkeep += _totalWoodBlocks * woodUpkeepCost;
        totalUpkeep += _totalLeafBlocks * leafUpkeepCost;
        totalUpkeep += _totalWaterBlocks * waterUpkeepCost;

        if (totalUpkeep > 0)
        {
            Debug.Log($"[ResourceManager] Nightly Upkeep Triggered. Cost: {totalUpkeep:F2} (W:{_totalWoodBlocks}, L:{_totalLeafBlocks}, H2O:{_totalWaterBlocks})");
            bool spent = SpendFood(totalUpkeep);
            if (!spent)
            {
                Debug.LogWarning("[ResourceManager] Not enough food to pay full nightly upkeep!");
            }
        }
    }

    private void UpdateFoodDisplay()
    {
        if (foodDisplayUIText != null)
        {
            foodDisplayUIText.text = $"Food: {Mathf.FloorToInt(currentFood)}/{Mathf.FloorToInt(_currentCalculatedMaxCapacity)}";
        }
    }

    public bool SpendFood(float amount)
    {
        if (amount <= 0) return false;
        if (currentFood >= amount)
        {
            currentFood -= amount;
            UpdateFoodDisplay();
            return true;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// +++ ADDED: Refund food when overriding blocks +++
    /// </summary>
    public void RefundFood(float amount)
    {
        if (amount <= 0) return;
        currentFood += amount;
        // Don't clamp to max capacity - allow temporary over-capacity from refunds
        UpdateFoodDisplay();
        Debug.Log($"[ResourceManager] Refunded {amount:F2} food. New total: {currentFood:F2}");
    }
}