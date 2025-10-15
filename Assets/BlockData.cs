// Filename: BlockData.cs
using UnityEngine;
using System.Collections.Generic;

// Enum to define the types of blocks available
public enum BlockType
{
    None,    // Represents an empty space or default
    Wood,    // Structure, enables placement nearby
    Leaf,    // Generates energy (Food)
    Water,   // Provides multipliers OR acts as Root underground
    Aquifer, // Underground resource block
}

// Holds shared information about a group of Phase 1 blocks that transformed together.
public class Phase1GroupInfo
{
    private static int nextGroupId = 1;
    public int GroupId { get; private set; }
    public BlockType Type { get; private set; }
    public List<Vector2Int> MemberPositions { get; private set; }
    public List<GameObject> BorderSegments { get; private set; } = new List<GameObject>();
    public float FoodGenerationRate { get; set; } = 0f;
    public bool IsRootGroup { get; private set; } = false;

    // Sun Buff
    public float SunBuffUntil = 0f;
    public float SunBuffMultiplier = 1.5f;
    public bool IsSunBuffActive => Time.time < SunBuffUntil;

    public void ApplySunBuff(float seconds, float mult = 1.5f)
    {
        float newUntil = Time.time + Mathf.Max(0f, seconds);
        SunBuffUntil = Mathf.Max(SunBuffUntil, newUntil);
        SunBuffMultiplier = mult;
    }

    public Phase1GroupInfo(List<Vector2Int> memberPositions, BlockType type)
    {
        GroupId = nextGroupId++;
        MemberPositions = new List<Vector2Int>(memberPositions);
        Type = type;
        FoodGenerationRate = 0f;
        IsRootGroup = false;
    }

    public void SetAsRootGroup()
    {
        if (this.Type == BlockType.Water) { this.IsRootGroup = true; }
        else { Debug.LogWarning($"[Phase1GroupInfo] Attempted to set non-Water group {GroupId} as root group."); }
    }

    // +++ ADDED: Method to update member positions (used by BlockDependencyManager during shifts) +++
    public void UpdateMemberPositions(List<Vector2Int> newPositions)
    {
        MemberPositions = new List<Vector2Int>(newPositions);
    }

    public void AddBorderSegment(GameObject segment) { BorderSegments.Add(segment); }
}

// Class to hold information about a placed block
public class BlockInfo
{
    public GameObject Instance;
    public BlockType Type;
    public int Phase = 0;
    public List<Vector2Int> OccupiedCells;
    public Phase1GroupInfo GroupInfo = null;
    public float FoodGenerationRate { get; set; } = 0f;
    public bool isRoot { get; set; } = false;
    
    // Store original placement cost for refunds
    public float OriginalPlacementCost { get; set; } = 0f;

    // +++ ADDED: Dependency tracking for insertion system +++
    public string PlacementOrder { get; set; } = "0"; // Versioned string: "1", "1.1", "1.2.1", etc.

    // Sun Buff
    public float SunBuffUntil = 0f;
    public float SunBuffMultiplier = 1.25f;
    public bool IsSunBuffActive => Time.time < SunBuffUntil;

    public void ApplySunBuff(float seconds, float mult = 1.25f)
    {
        float newUntil = Time.time + Mathf.Max(0f, seconds);
        SunBuffUntil = Mathf.Max(SunBuffUntil, newUntil);
        SunBuffMultiplier = mult;
    }

    public BlockInfo(GameObject instance, BlockType type, Vector2Int position)
    {
        Instance = instance;
        Type = type;
        Phase = 0;
        OccupiedCells = new List<Vector2Int> { position };
        GroupInfo = null;
        FoodGenerationRate = 0f;
        isRoot = false;
        OriginalPlacementCost = 0f;
        PlacementOrder = null; // Will be assigned by BlockDependencyManager
        
    }
}