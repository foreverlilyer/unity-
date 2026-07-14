using UnityEngine;
using UnityEngine.UI;

// Detects ClueMarker objects via a forward raycast from the player camera,
// shows an interaction prompt, and handles collection / verification / ending logic.
public class PlayerInteractor : MonoBehaviour
{
    private enum EndingType { SuccessA, WrongB, RushedC }

    [Header("Refs")]
    public Camera playerCamera;
    public Text promptText;
    public Text clueCounterText;
    public Text endingText;
    public Text feedbackText;
    public EndingPanel endingPanel;
    public AudioCluePanel audioCluePanel;
    public FocusScanner focusScanner;

    [Header("Settings")]
    public float interactRange = 4f;
    public LayerMask interactLayerMask = ~0;

    private ClueMarker currentTarget;
    private GameManager gm;

    private bool awaitingVerdict = false;
    private bool endingResolved = false;
    private ClueMarker broadcastMarker;

void Start()
    {
        gm = FindObjectOfType<GameManager>();
        if (focusScanner == null) focusScanner = FindObjectOfType<FocusScanner>();
        if (audioCluePanel == null) audioCluePanel = FindObjectOfType<AudioCluePanel>(true);
        if (endingPanel == null) endingPanel = FindObjectOfType<EndingPanel>(true);
        if (promptText != null) promptText.text = "";
        if (endingText != null) endingText.text = "";
        if (feedbackText != null) feedbackText.text = "";
        UpdateClueCounterUI();
    }

void Update()
    {
        DetectTarget();

        // If audio log panel is open, E confirms archiving; other input blocked.
        if (audioCluePanel != null && audioCluePanel.IsOpen)
        {
            if (Input.GetKeyDown(KeyCode.E) && audioCluePanel.IsReadyToConfirm)
                audioCluePanel.Confirm();
            return;
        }

        if (awaitingVerdict)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) ResolveVerdict(true);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) ResolveVerdict(false);
            return;
        }

        if (currentTarget != null && Input.GetKeyDown(KeyCode.E))
        {
            Interact(currentTarget);
        }
    }

    void DetectTarget()
    {
        currentTarget = null;
        if (playerCamera != null)
        {
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, interactRange, interactLayerMask))
                currentTarget = hit.collider.GetComponent<ClueMarker>();
        }
        if (promptText != null && !awaitingVerdict)
            promptText.text = BuildPromptText(currentTarget);
    }

string BuildPromptText(ClueMarker target)
    {
        if (target == null) return "";

        if (target.requiresFocusScan)
        {
            if (target.isCollected) return "（异常已标记为线索①）";
            if (target.isChecked)   return "（已检查，没有发现问题）";
            if (focusScanner != null && focusScanner.IsFocusing) return "[E] 仔细检查这处细节";
            return "这里似乎可以仔细看看…（按住鼠标右键 / F 开启聚焦扫描）";
        }

        if (target.markerId == "clue_audio")
        {
            if (target.isCollected) return "（线索②已归档）";
            return "[E] 检索服务器音频日志";
        }

        if (target.markerId == "broadcast_decision" && endingResolved)
            return "（已完成最终判断）";

        string suffix = target.isCollected ? "（已收集）" : "";
        return "[E] " + target.description + suffix;
    }

void Interact(ClueMarker marker)
    {
        if (marker.requiresFocusScan)
        {
            HandleFocusScan(marker);
            return;
        }

        switch (marker.markerId)
        {
            case "clue_audio":
                HandleAudioClue(marker);
                break;
            case "clue_visual":
                if (!marker.isCollected)
                {
                    marker.Collect();
                    if (gm != null) gm.CollectClue(marker.markerId);
                    UpdateClueCounterUI();
                }
                break;
            case "ai_dialogue":
            {
                var hud = FindObjectOfType<NpcDialogue.NpcDebugHUD>();
                if (hud != null) hud.show = true;
                if (!marker.isCollected)
                {
                    marker.Collect();
                    if (gm != null) gm.CollectClue(marker.markerId);
                    UpdateClueCounterUI();
                }
                break;
            }
            case "verification_desk":
                ShowVerificationResult();
                break;
            case "broadcast_decision":
                TryBroadcastDecision(marker);
                break;
        }
    }

public void CollectAiDialogueClue(ClueMarker marker)
    {
        if (marker == null || marker.isCollected) return;
        marker.Collect();
        if (gm != null) gm.CollectClue(marker.markerId);
        UpdateClueCounterUI();
    }

    void HandleAudioClue(ClueMarker marker)
    {
        if (marker.isCollected) return;
        if (audioCluePanel == null) return;
        audioCluePanel.OnConfirmed = null;
        audioCluePanel.OnConfirmed = () =>
        {
            marker.Collect();
            if (gm != null) gm.CollectClue(marker.markerId);
            UpdateClueCounterUI();
            if (feedbackText != null) feedbackText.text = "线索②已归档：音频时间戳矛盾（差异 4.7 小时）";
        };
        audioCluePanel.Open();
    }

        void HandleFocusScan(ClueMarker marker)
    {
        if (focusScanner == null || !focusScanner.IsFocusing) return;
        if (marker.isCollected) return;
        bool gotClue = marker.TryFocusCollect(out string message);
        if (gotClue) { if (gm != null) gm.CollectClue(marker.markerId); UpdateClueCounterUI(); }
        if (feedbackText != null) feedbackText.text = message;
    }

    void UpdateClueCounterUI()
    {
        if (clueCounterText != null && gm != null)
            clueCounterText.text = "\u8bc1\u636e\u6536\u96c6\u8fdb\u5ea6\uff1a" + gm.CollectedCount + "/" + gm.RequiredClueCount;
    }

    void ShowVerificationResult()
    {
        if (endingText == null || gm == null) return;
        endingText.text = gm.CollectedCount >= gm.RequiredClueCount
            ? "\u8bc1\u636e\u5145\u5206\uff0c\u53ef\u4ee5\u524d\u5f80\u5168\u606f\u64ad\u51fa\u53f0\u505a\u51fa\u6700\u7ec8\u5224\u65ad\u3002"
            : "\u7ebf\u7d22\u8fd8\u4e0d\u591f\uff08" + gm.CollectedCount + "/" + gm.RequiredClueCount + "\uff09\uff0c\u5efa\u8bae\u518d\u53bb\u8c03\u67e5\u4e00\u4e0b\u3002";
    }

    void TryBroadcastDecision(ClueMarker marker)
    {
        if (endingResolved || awaitingVerdict || gm == null) return;
        if (gm.CollectedCount < gm.RequiredClueCount)
        {
            broadcastMarker = marker;
            ResolveEnding(EndingType.RushedC);
            return;
        }
        broadcastMarker = marker;
        awaitingVerdict = true;
        if (endingText != null)
            endingText.text = "\u8bc1\u636e\u5145\u5206\uff0c\u53ef\u4ee5\u505a\u51fa\u6700\u7ec8\u5224\u65ad\u4e86\uff1a\n[1] \u5224\u5b9a\u4e3a\u6df1\u5ea6\u4f2a\u9020 \u2014\u2014 \u5efa\u8bae\u64a4\u7a3f\n[2] \u5224\u5b9a\u4e3a\u771f\u5b9e\u65b0\u95fb \u2014\u2014 \u7167\u5e38\u64ad\u51fa";
        if (promptText != null) promptText.text = "";
    }

    void ResolveVerdict(bool judgedAsDeepfake)
    {
        awaitingVerdict = false;
        bool correct = gm != null && judgedAsDeepfake == gm.ActualIsDeepfake;
        ResolveEnding(correct ? EndingType.SuccessA : EndingType.WrongB);
    }

void ResolveEnding(EndingType type)
    {
        endingResolved = true;
        if (broadcastMarker != null) broadcastMarker.Collect();

        string body;
        EndingPanel.EndingType epType;
        switch (type)
        {
            case EndingType.SuccessA:
                body = "\u8bc1\u636e\u5145\u5206\uff0c\u4e14\u6b63\u786e\u5224\u5b9a\u65b0\u95fb\u4e3a\u6df1\u5ea6\u4f2a\u9020\u3002\u7f16\u8f91\u90e8\u53ca\u65f6\u64a4\u7a3f\uff0c\u907f\u514d\u4e86\u4e00\u573a\u865a\u5047\u4fe1\u606f\u6269\u6563\u3002";
                epType = EndingPanel.EndingType.SuccessA;
                break;
            case EndingType.WrongB:
                body = "\u5c3d\u7ba1\u8bc1\u636e\u5145\u5206\uff0c\u5374\u8bef\u5224\u65b0\u95fb\u4e3a\u771f\u5b9e\u3002\u65b0\u95fb\u7167\u5e38\u64ad\u51fa\uff0c\u4e8b\u540e\u88ab\u8bc1\u5b9e\u4e3a\u865a\u5047\u5185\u5bb9\u2026\u2026\n\u547c\u5e94\u4e86\u201c\u4fe1\u606f\u628a\u5173\u5931\u804c\u201d\u7684\u8b66\u793a\u3002";
                epType = EndingPanel.EndingType.WrongB;
                break;
            default:
                body = "\u7ebf\u7d22\u8fd8\u4e0d\u591f\uff08" + (gm != null ? gm.CollectedCount : 0) + "/" + (gm != null ? gm.RequiredClueCount : 0) + "\uff09\u5c31\u5f3a\u884c\u5728\u5168\u606f\u64ad\u51fa\u53f0\u505a\u51fa\u5224\u65ad\u3002\n\u65b0\u95fb\u4ed3\u4fc3\u4e0a\u7ebf\uff0c\u8bf7\u53cd\u601d\u6838\u5b9e\u6d41\u7a0b\u7684\u5fc5\u8981\u6027\u3002";
                epType = EndingPanel.EndingType.RushedC;
                break;
        }

        // Show the proper full-screen ending panel if available;
        // fall back to the legacy EndingText for scenes without the panel.
        if (endingPanel != null)
        {
            endingPanel.Show(epType, body);
            if (endingText != null) endingText.text = "";
        }
        else if (endingText != null)
        {
            endingText.text = "\u300a" + epType.ToString() + "\u300b " + body;
        }
    }
}
