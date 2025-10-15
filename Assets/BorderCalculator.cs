// Filename: BorderCalculator.cs
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public static class BorderCalculator
{
    // Corner offsets relative to cell center (BL, BR, TR, TL)
    private static readonly Vector2[] cornerOffsets = {
        new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f),
        new Vector2(0.5f, 0.5f), new Vector2(-0.5f, 0.5f)
    };

    // Directions ordered N, E, S, W (Indices 0, 1, 2, 3)
    private static readonly Vector2Int[] directions = {
        Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
    };

    // For each direction, the corner indices defining the edge perpendicular to it (Clockwise winding)
    private static readonly int[,] cwEdgeCornerIndices = { { 3, 2 }, { 2, 1 }, { 1, 0 }, { 0, 3 } }; // N, E, S, W


    public static List<Vector3> CalculatePerimeterVertices(HashSet<Vector2Int> groupPositions, float cellSize)
    {
        List<Vector3> orderedVertices = new List<Vector3>();
        if (groupPositions == null || groupPositions.Count == 0) return orderedVertices;

        // Dictionary to store directed perimeter edges: start vertex -> end vertex
        var vector3Comparer = new Vector3EqualityComparer(0.001f);
        Dictionary<Vector3, Vector3> perimeterEdges = new Dictionary<Vector3, Vector3>(vector3Comparer);


        // --- Step 1: Find all perimeter edges ---
        foreach (Vector2Int cell in groupPositions)
        {
            // Check neighbours in N, E, S, W order
            for (int dirIndex = 0; dirIndex < 4; dirIndex++)
            {
                Vector2Int neighborCell = cell + directions[dirIndex];

                // If neighbour is NOT in the group, this edge is part of the perimeter
                if (!groupPositions.Contains(neighborCell))
                {
                    int startCornerIdx = cwEdgeCornerIndices[dirIndex, 0];
                    int endCornerIdx = cwEdgeCornerIndices[dirIndex, 1];

                    // *** RENAMED variable inside the loop ***
                    Vector3 edgeStartVertex = GetWorldVertex(cell, startCornerIdx, cellSize);
                    Vector3 edgeEndVertex = GetWorldVertex(cell, endCornerIdx, cellSize);

                    // Add the directed edge if not already present
                    // *** Use the RENAMED variable here ***
                    if (!perimeterEdges.ContainsKey(edgeStartVertex))
                    {
                        // *** And here ***
                        perimeterEdges.Add(edgeStartVertex, edgeEndVertex);
                    }
                    else
                    {
                       // Debug.LogWarning($"[BorderCalculator] Edge starting at {edgeStartVertex} already exists.");
                    }
                }
            }
        }

        if (perimeterEdges.Count == 0)
        {
            Debug.LogWarning("[BorderCalculator] No perimeter edges found.");
            return orderedVertices;
        }

        // --- Step 2: Link the edges together ---
        // Declare startVertex for the *whole loop* here - no conflict now
        Vector3 startVertex = perimeterEdges.Keys.First();
        Vector3 currentVertex = startVertex;
        orderedVertices.Add(startVertex);

        int safety = 0;
        int maxSafety = perimeterEdges.Count + 5;

        while (safety < maxSafety)
        {
            safety++;
            if (perimeterEdges.TryGetValue(currentVertex, out Vector3 nextVertex))
            {
                if (Vector3.Distance(nextVertex, startVertex) < 0.001f)
                {
                    Debug.Log($"[BorderCalculator] Edge linking complete. Iterations: {safety}");
                    break; // Finished the loop
                }

                if (orderedVertices.Count == 0 || Vector3.Distance(nextVertex, orderedVertices.Last()) > 0.001f)
                {
                     orderedVertices.Add(nextVertex);
                     currentVertex = nextVertex;
                } else {
                     Debug.LogWarning($"[BorderCalculator] Attempted to add duplicate vertex during linking: {nextVertex}");
                     break;
                }
            }
            else
            {
                Debug.LogError($"[BorderCalculator] Perimeter edge chain broken at vertex: {currentVertex}. Edges found: {perimeterEdges.Count}");
                return new List<Vector3>();
            }
        } // End while

         if (safety >= maxSafety) {
             Debug.LogError("[BorderCalculator] Safety break triggered during edge linking!");
             return new List<Vector3>();
         }

        if (orderedVertices.Count < 3) {
            Debug.LogWarning($"[BorderCalculator] Linked perimeter has only {orderedVertices.Count} vertices. Invalid.");
            return new List<Vector3>();
        }

        Debug.Log($"[BorderCalculator] Final Vertex Count: {orderedVertices.Count}");
        return orderedVertices;
    }


    // Helper to get world position of a cell's corner vertex
    private static Vector3 GetWorldVertex(Vector2Int gridPos, int cornerIndex, float cellSize)
    {
        Vector2 cornerOffset = cornerOffsets[cornerIndex % 4];
        float worldX = (gridPos.x + cornerOffset.x) * cellSize;
        float worldY = (gridPos.y + cornerOffset.y) * cellSize;
        return new Vector3(worldX, worldY, -0.1f);
    }
}

// Custom comparer for Vector3 using approximate equality (No changes needed)
public class Vector3EqualityComparer : IEqualityComparer<Vector3>
{
    private readonly float tolerance;
    public Vector3EqualityComparer(float tolerance = 0.001f) { this.tolerance = tolerance; }
    public bool Equals(Vector3 v1, Vector3 v2) { return Vector3.Distance(v1, v2) < tolerance; }
    public int GetHashCode(Vector3 vec) {
        int scale = (int)(1f / tolerance); int h1 = ((int)(vec.x * scale)).GetHashCode(); int h2 = ((int)(vec.y * scale)).GetHashCode(); int h3 = ((int)(vec.z * scale)).GetHashCode();
        int hash = 17; hash = hash * 31 + h1; hash = hash * 31 + h2; hash = hash * 31 + h3; return hash;
    }
}
