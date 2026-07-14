using UnityEngine;

// Marker for interactable points in the level.
// Two modes:
//  - Simple pickup (requiresFocusScan = false): collected directly with [E], as before
//    (used for clue_audio, ai_dialogue, verification_desk, broadcast_decision, etc.)
//  - Focus-scan point (requiresFocusScan = true): part of Challenge 1 (观察类：视觉细节甄别).
//    The marker only reveals whether it is the real anomaly while the player holds
//    the focus/flashlight scan (see FocusScanner). Only the point with isAnomaly = true
//    is the actual clue; the others are decoys that give no clue when examined.
public class ClueMarker : MonoBehaviour
{
    [Header("Identity")]
    public string markerId;
    [TextArea] public string description;
    public bool isCollected = false;

    [Header("Focus Scan (Challenge 1)")]
    public bool requiresFocusScan = false;
    public bool isAnomaly = true;       // only meaningful when requiresFocusScan = true
    public bool isChecked = false;      // decoy has already been examined once
    [TextArea] public string anomalyHint;   // shown when the real anomaly is found, e.g. "阴影方向与画面光源矛盾"
    [TextArea] public string decoyHint;     // shown when a decoy is examined, e.g. "反光正常，没有问题"

    [Header("Focus Scan Visuals")]
    public Color normalColor = new Color(0.25f, 0.25f, 0.28f);       // dim/camouflaged before scanning
    public Color anomalyRevealColor = new Color(1f, 0.15f, 0.7f);    // glows under the focus light
    public Color checkedDecoyColor = new Color(0.45f, 0.45f, 0.5f);

    private FocusScanner focusScanner;
    private Renderer rend;

    void Start()
    {
        rend = GetComponent<Renderer>();
        if (requiresFocusScan && rend != null)
        {
            rend.material.color = normalColor;
        }
        focusScanner = FindObjectOfType<FocusScanner>();
    }

    void Update()
    {
        if (!requiresFocusScan || isCollected || rend == null) return;

        bool revealing = focusScanner != null && focusScanner.IsFocusing && isAnomaly;
        rend.material.color = revealing ? anomalyRevealColor : (isChecked ? checkedDecoyColor : normalColor);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = isCollected ? Color.green : ((isAnomaly || !requiresFocusScan) ? Color.yellow : Color.gray);
        Gizmos.DrawWireSphere(transform.position, 0.6f);
    }

    // Used by non-focus-scan markers (existing behaviour: clue_audio, ai_dialogue,
    // verification_desk, broadcast_decision).
    public void Collect()
    {
        if (isCollected) return;
        isCollected = true;
        if (rend == null) rend = GetComponent<Renderer>();
        if (rend != null)
        {
            rend.material.color = Color.green;
        }
    }

    // Used by focus-scan markers. Returns true if this examination granted a real clue.
    public bool TryFocusCollect(out string resultMessage)
    {
        if (isCollected)
        {
            resultMessage = "";
            return false;
        }

        if (isAnomaly)
        {
            isCollected = true;
            if (rend != null) rend.material.color = Color.green;
            resultMessage = string.IsNullOrEmpty(anomalyHint) ? "发现异常！已标记为线索①。" : anomalyHint;
            return true;
        }
        else
        {
            isChecked = true;
            resultMessage = string.IsNullOrEmpty(decoyHint) ? "仔细检查了一下，似乎没有问题。" : decoyHint;
            return false;
        }
    }
}
