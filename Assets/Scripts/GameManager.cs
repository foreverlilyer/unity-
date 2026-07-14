using System.Collections.Generic;
using UnityEngine;

// Tracks evidence collection progress for the "证据核实系统" (core system),
// and the ground truth used to judge the player's final verdict at the
// 全息播出台 (broadcast podium).
public class GameManager : MonoBehaviour
{
    [Header("Evidence")]
    public int RequiredClueCount = 3;
    private readonly HashSet<string> collectedClueIds = new HashSet<string>();

    public int CollectedCount => collectedClueIds.Count;

    [Header("Ground Truth")]
    // This level's scenario: the breaking news really is a deepfake.
    // Kept as a field (rather than a hardcoded constant) so future levels
    // could flip it for a "the news was actually real" scenario.
    public bool ActualIsDeepfake = true;

    public void CollectClue(string id)
    {
        if (collectedClueIds.Contains(id)) return;
        collectedClueIds.Add(id);
        Debug.Log("[GameManager] 已收集线索：" + id + "  (" + CollectedCount + "/" + RequiredClueCount + ")");
    }
}
