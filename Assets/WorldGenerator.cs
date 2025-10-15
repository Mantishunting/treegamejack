// Filename: WorldGenerator.cs
using UnityEngine;
using System.Collections.Generic;

public class WorldGenerator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager; // Assign GridManager in Inspector

    [Header("Generation Settings")]
    [Tooltip("How many layers deep below y=0 to generate features.")]
    [SerializeField] private int generationDepth = 10;
    [Tooltip("How far left/right from x=0 to generate features.")]
    [SerializeField] private int generationWidth = 15;
    [Tooltip("Probability (0.0 to 1.0) for an empty underground cell to become an Aquifer.")]
    [Range(0f, 1f)]
    [SerializeField] private float aquiferDensity = 0.05f; // 5% chance

    // TODO: Add density settings for Minerals and Stone later

    void Awake()
    {
        // Ensure GridManager reference is set
        if (gridManager == null)
        {
            Debug.LogError("[WorldGenerator] GridManager reference not set in the Inspector! Aborting generation.", this);
            enabled = false; // Disable if dependency missing
            return;
        }
    }

    void Start()
    {
        Debug.Log("[WorldGenerator] Starting underground feature generation...");
        GenerateUndergroundFeatures();
        Debug.Log("[WorldGenerator] Underground feature generation complete.");
    }

    /// <summary>
    /// Iterates through the defined underground area and randomly places features like Aquifers.
    /// </summary>
    private void GenerateUndergroundFeatures()
    {
        if (gridManager == null) return; // Extra safety check

        int blocksPlaced = 0;

        // Loop through the defined underground grid area
        // Y goes from -1 down to -generationDepth
        for (int y = -1; y >= -generationDepth; y--)
        {
            // X goes from -generationWidth to +generationWidth
            for (int x = -generationWidth; x <= generationWidth; x++)
            {
                Vector2Int currentPos = new Vector2Int(x, y);

                // Check if the cell is already occupied (e.g., by player-placed roots)
                if (gridManager.blocksOnGrid.ContainsKey(currentPos))
                {
                    continue; // Skip already occupied cells
                }

                // --- Aquifer Generation ---
                // Roll the dice for placing an Aquifer
                if (Random.value < aquiferDensity) // Random.value is 0.0 to 1.0
                {
                    // Attempt to place the block using a simplified method
                    // We need to add PlaceGeneratedBlock to GridManager next!
                    bool placed = gridManager.PlaceGeneratedBlock(currentPos, BlockType.Aquifer);
                    if (placed) blocksPlaced++;
                }
                // --- End Aquifer Generation ---

                // TODO: Add similar checks for Minerals and Stone later
                // else if (Random.value < mineralDensity) { ... }
                // else if (Random.value < stoneDensity) { ... }

            } // End x loop
        } // End y loop

        Debug.Log($"[WorldGenerator] Placed {blocksPlaced} Aquifer blocks.");
    }
}
