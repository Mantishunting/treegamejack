// Filename: BlockOrderUtility.cs
using UnityEngine;

/// <summary>
/// Utility methods for working with block placement orders.
/// Orders are version strings like "1", "2", "2.1", "4.1.3", etc.
/// </summary>
public static class BlockOrderUtility
{
    /// <summary>
    /// Compares two version strings.
    /// Returns -1 if a < b, 0 if equal, 1 if a > b.
    /// </summary>
    public static int CompareVersionStrings(string a, string b)
    {
        if (a == b) return 0;
        if (a == null) return -1;
        if (b == null) return 1;

        // string[] aParts = a.Split('.');
        // string[] bParts = b.Split('.');
        // int maxLength = Mathf.Max(aParts.Length, bParts.Length);

        // for (int i = 0; i < maxLength; i++)
        // {
        //     int aVal = (i < aParts.Length) ? int.Parse(aParts[i]) : 0;
        //     int bVal = (i < bParts.Length) ? int.Parse(bParts[i]) : 0;

        //     if (aVal < bVal) return -1;
        //     if (aVal > bVal) return 1;
        // }
        // check if i need a double and single

        return 0;


            float aVal = float.Parse(a);
            float bVal = float.Parse(b);

            if (aVal < bVal) return -1;
            if (aVal > bVal) return 1;
        
        return 0;
    }

    /// <summary>
    /// Generates a midpoint version string between two orders that is guaranteed to be unique.
    /// </summary>
    public static string GenerateMidpointOrder(string olderOrder, string youngerOrder)
    {
        if (olderOrder == null || youngerOrder == null)
        {
            Debug.LogError("[BlockOrderUtility] Cannot generate midpoint with null orders");
            return "1.1"; // Fallback
        }

        string[] olderParts = olderOrder.Split('.');
        string[] youngerParts = youngerOrder.Split('.');
        int maxLength = Mathf.Max(olderParts.Length, youngerParts.Length);

        // First, try to find a gap to insert into (e.g., between "2.1" and "2.3" -> create "2.2")
        for (int i = 0; i < maxLength; i++)
        {
            int olderVal = (i < olderParts.Length) ? int.Parse(olderParts[i]) : 0;
            int youngerVal = (i < youngerParts.Length) ? int.Parse(youngerParts[i]) : 0;

            if (olderVal < youngerVal)
            {
                if (youngerVal - olderVal > 1)
                {
                    // Found a clear gap.
                    var resultParts = new string[i + 1];
                    System.Array.Copy(olderParts, resultParts, i + 1);
                    resultParts[i] = (olderVal + 1).ToString();
                    return string.Join(".", resultParts);
                }
                // If the gap is only 1, we can't insert, so we break and handle it by appending.
                break;
            }
        }

        // If no gap was found, it means one order is an ancestor of the other (or they are adjacent).
        // The safe, robust solution is to append ".1" to the older order.
        // This avoids the duplicate order bug.
        // e.g., between "40" and "40.1", this will correctly generate "40.1",
        // but it's the job of ExecuteInsertion to pass in the NEXT SIBLING, not the child.
        // To make this utility truly safe, we add a final check.
        
        string potentialOrder = olderOrder + ".1";
        if (CompareVersionStrings(potentialOrder, youngerOrder) < 0)
        {
            // The simple append is valid and correctly sorted before the younger order.
            return potentialOrder;
        }
        else
        {
            // This happens in the "40" and "40.1" case. 
            // "40.1" is NOT less than "40.1".
            // To guarantee a valid order, we must add another level of depth to the younger order's parent.
            return youngerOrder + ".1";
        }
    }
}