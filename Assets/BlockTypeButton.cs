// Filename: BlockTypeButton.cs
using UnityEngine;
using UnityEngine.UI; // Needed for Button

// Make sure BlockData.cs with BlockType enum exists

[RequireComponent(typeof(Button))] // Ensures this script is on a GameObject with a Button component
public class BlockTypeButton : MonoBehaviour
{
    [Header("Block Type Settings")]
    [SerializeField] private BlockType typeToSelect = BlockType.None; // Set this in the Inspector for each button

    // Reference to the BlockPlacer script in the scene
    private BlockPlacer blockPlacer;

    void Start()
    {
        // Find the BlockPlacer instance in the scene.
        // Assumes there is only one BlockPlacer.
        blockPlacer = FindObjectOfType<BlockPlacer>();
        if (blockPlacer == null)
        {
            Debug.LogError($"BlockTypeButton on {gameObject.name} could not find BlockPlacer in the scene!");
        }

        // Optional: Add listener through code if not using Inspector OnClick()
        // GetComponent<Button>().onClick.AddListener(HandleClick);
    }

    // This method will be called by the Button's OnClick event (configured in Inspector)
    public void HandleClick()
    {
        if (blockPlacer != null)
        {
            // Tell the BlockPlacer to select the type assigned to this button
            blockPlacer.SelectBlockType(typeToSelect);
        }
        else
        {
            Debug.LogError($"BlockTypeButton on {gameObject.name} cannot call BlockPlacer because it wasn't found!");
        }
    }
}
