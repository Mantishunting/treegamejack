// Filename: SunController.cs
// Purpose: Moves a sun along an arc and emits "laser bar" beams that apply a temporary sun-buff
//          to Leaf blocks (P0) and Leaf groups (P1). Buff is later consumed by ResourceManager.
// Dependencies:
//   - GridManager: read-only access to blocksOnGrid and CellSize
//   - BlockData: uses BlockType, BlockInfo, Phase1GroupInfo ApplySunBuff helpers
// Optional:
//   - LineRenderer prefab for short-lived beam VFX

using UnityEngine;
using System.Collections;

public class SunController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager grid;   // Assign in Inspector (or found in Reset)

    [Header("Arc Motion")]
    [Tooltip("World-space center of the sun's arc.")]
    public Vector2 arcCenter = new Vector2(0f, 8f);

    [Tooltip("Distance from center to the sun along the arc.")]
    public float arcRadius = 14f;

    [Tooltip("Degrees; 0°=+X, 90°=+Y. Where along the circle the sun starts.")]
    public float startAngleDeg = 200f;

    [Tooltip("How many degrees to sweep per lap. 220 gives some under-leaf lighting.")]
    public float sweepAngleDeg = 220f;

    [Tooltip("Seconds for one full sweep across the arc.")]
    public float secondsPerLap = 60f;

    [Header("Emission (Beams)")]
    [Tooltip("Seconds between beam bursts.")]
    public float emitInterval = 0.25f;

    [Tooltip("How many beams per burst.")]
    public int beamsPerBurst = 6;

    [Tooltip("Total spread of beams around the forward vector (degrees).")]
    public float beamSpreadDeg = 30f;

    [Tooltip("How long the buff persists on hit cells/groups (seconds).")]
    public float buffSeconds = 3f;

    [Tooltip("Multiplier for Phase 0 Leaf blocks when sun-buffed.")]
    public float p0LeafMultiplier = 1.25f;

    [Tooltip("Multiplier for Phase 1 Leaf groups when sun-buffed.")]
    public float p1GroupMultiplier = 1.5f;

    [Header("Beam VFX (Optional)")]
    [Tooltip("Optional LineRenderer prefab to briefly show the beam path.")]
    public LineRenderer beamPrefab;

    [Tooltip("Seconds each beam VFX stays visible.")]
    public float beamDrawSeconds = 0.08f;

    [Header("Safety / Limits")]
    [Tooltip("Max steps per beam to avoid infinite loops.")]
    public int maxRaySteps = 2000;

    [Tooltip("If |grid coords| exceed this, stop the ray (world bounds).")]
    public int gridAbsLimit = 150;

    private float emitTimer = 0f;
    private float t = 0f; // 0..1 along the arc

    void Reset()
    {
        if (!grid) grid = FindObjectOfType<GridManager>();
        secondsPerLap = Mathf.Max(1f, secondsPerLap);
    }

    void Update()
    {
        if (!grid) return;

        // 1) Move along arc (t cycles 0..1)
        t += Time.deltaTime / Mathf.Max(0.01f, secondsPerLap);
        if (t > 1f) t -= 1f;
        float angleRad = (startAngleDeg + sweepAngleDeg * t) * Mathf.Deg2Rad;
        Vector2 sunPos = arcCenter + new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad)) * arcRadius;
        transform.position = new Vector3(sunPos.x, sunPos.y, -2f);

        // Aim approximately toward the playfield center (downwards bias)
        Vector2 forward = (Vector2.zero - sunPos).normalized;
        if (forward.sqrMagnitude < 1e-6f) forward = Vector2.down;

        // 2) Emit beams on interval
        emitTimer += Time.deltaTime;
        if (emitTimer >= emitInterval)
        {
            emitTimer = 0f;
            FireBurst(sunPos, forward);
        }
    }

    private void FireBurst(Vector2 origin, Vector2 forward)
    {
        float half = beamSpreadDeg * 0.5f;
        int n = Mathf.Max(1, beamsPerBurst);
        for (int i = 0; i < n; i++)
        {
            float tLerp = (n == 1) ? 0.5f : (i / (float)(n - 1)); // 0..1
            float offsetDeg = Mathf.Lerp(-half, +half, tLerp);
            Vector2 dir = Rotate(forward, offsetDeg * Mathf.Deg2Rad).normalized;
            CastGridRay(origin, dir);
        }
    }

    private void CastGridRay(Vector2 worldOrigin, Vector2 dir)
    {
        // Step size: a fraction of cell size so we don't skip thin diagonals
        float step = Mathf.Max(0.01f, grid.CellSize * 0.5f);
        Vector2 p = worldOrigin;
        int steps = 0;

        while (steps++ < maxRaySteps)
        {
            p += dir * step;

            int gx = Mathf.RoundToInt(p.x / grid.CellSize);
            int gy = Mathf.RoundToInt(p.y / grid.CellSize);
            if (Mathf.Abs(gx) > gridAbsLimit || Mathf.Abs(gy) > gridAbsLimit)
                return; // out of world bounds

            var cell = new Vector2Int(gx, gy);
            if (grid.blocksOnGrid.TryGetValue(cell, out BlockInfo info))
            {
                // Leaf P0 hit → buff cell
                if (info.Type == BlockType.Leaf && info.Phase == 0)
                {
                    info.ApplySunBuff(buffSeconds, p0LeafMultiplier);
                    DrawBeam(worldOrigin, p);
                    return; // stop at first hit
                }

                // Leaf P1 hit → buff group
                if (info.Type == BlockType.Leaf && info.Phase == 1 && info.GroupInfo != null)
                {
                    info.GroupInfo.ApplySunBuff(buffSeconds, p1GroupMultiplier);
                    DrawBeam(worldOrigin, p);
                    return; // stop at first hit
                }

                // Blocked by other types → stop (beams don't pass through solids)
                DrawBeam(worldOrigin, p);
                return;
            }
        }
    }

    private void DrawBeam(Vector2 a, Vector2 b)
    {
        if (!beamPrefab) return;
        var lr = Instantiate(beamPrefab);
        lr.positionCount = 2;
        lr.SetPosition(0, new Vector3(a.x, a.y, -1f));
        lr.SetPosition(1, new Vector3(b.x, b.y, -1f));
        StartCoroutine(DespawnLine(lr, beamDrawSeconds));
    }

    private IEnumerator DespawnLine(LineRenderer lr, float life)
    {
        yield return new WaitForSeconds(life);
        if (lr) Destroy(lr.gameObject);
    }

    private static Vector2 Rotate(Vector2 v, float radians)
    {
        float ca = Mathf.Cos(radians), sa = Mathf.Sin(radians);
        return new Vector2(v.x * ca - v.y * sa, v.x * sa + v.y * ca);
    }
}
