// Filename: BlockOrderDisplay.cs
using UnityEngine;
using TMPro;

/// <summary>
/// Displays the placement order on each block for debugging/testing.
/// Attach to GridManager to enable visual order display.
/// </summary>
public class BlockOrderDisplay : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private bool showOrders = true;
    [SerializeField] private float fontSize = 0.3f;
    [SerializeField] private Color textColor = Color.white;
    [SerializeField] private Vector3 textOffset = new Vector3(0, 0, -1);

    private GridManager gridManager;
    private Camera mainCamera;
    private bool previousShowOrders;

    void Awake()
    {
        gridManager = GetComponent<GridManager>();
        mainCamera = Camera.main;
        previousShowOrders = showOrders;
    }

    void Update()
    {
        // Check if showOrders changed in inspector
        if (showOrders != previousShowOrders)
        {
            previousShowOrders = showOrders;
            
            if (!showOrders)
            {
                // Hide all labels
                HideAllLabels();
            }
        }

        if (!showOrders) return;

        // Update all block labels
        foreach (var kvp in gridManager.blocksOnGrid)
        {
            BlockInfo blockInfo = kvp.Value;
            
            if (blockInfo.Instance == null) continue;

            // Check if block already has a text label
            TextMeshPro textLabel = blockInfo.Instance.GetComponentInChildren<TextMeshPro>();
            
            if (textLabel == null)
            {
                // Create text label
                textLabel = CreateTextLabel(blockInfo.Instance);
            }

            // Update text content
            string orderText = blockInfo.PlacementOrder ?? "???";
            
            // Show parent direction for debugging (optional)
            // string parentInfo = blockInfo.Neighbors != null ? GetParentDirection(blockInfo) : "";
            // textLabel.text = $"{orderText}\n{parentInfo}";
            
            textLabel.text = orderText;
            
            // Make sure it's visible
            textLabel.gameObject.SetActive(true);
        }
    }

    private TextMeshPro CreateTextLabel(GameObject blockObject)
    {
        // Create child GameObject for text
        GameObject textObj = new GameObject("OrderLabel");
        textObj.transform.SetParent(blockObject.transform);
        textObj.transform.localPosition = textOffset;
        textObj.transform.localRotation = Quaternion.identity;
        textObj.transform.localScale = Vector3.one;

        // Add TextMeshPro component
        TextMeshPro tmp = textObj.AddComponent<TextMeshPro>();
        tmp.fontSize = fontSize;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.sortingOrder = 10; // Render on top

        // Add outline for readability
        tmp.outlineWidth = 0.2f;
        tmp.outlineColor = Color.black;

        return tmp;
    }

   

    private void HideAllLabels()
    {
        foreach (var kvp in gridManager.blocksOnGrid)
        {
            if (kvp.Value.Instance != null)
            {
                TextMeshPro tmp = kvp.Value.Instance.GetComponentInChildren<TextMeshPro>();
                if (tmp != null) tmp.gameObject.SetActive(false);
            }
        }
    }
}