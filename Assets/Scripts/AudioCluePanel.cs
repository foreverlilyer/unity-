using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Full-screen panel for the server-room audio-log inspection (线索②).
// Flow:
//   1. PlayerInteractor calls Open()  → panel fades in, typewriter starts.
//   2. Once typing is done the hint line changes to "[E] 确认归档为线索②".
//   3. PlayerInteractor polls IsReadyToConfirm and calls Confirm() on the next E press.
//   4. Panel fades out and fires OnConfirmed so PlayerInteractor can collect the clue.
public class AudioCluePanel : MonoBehaviour
{
    [Header("Panel Refs")]
    public CanvasGroup panelGroup;
    public Text headerText;     // "[ 服务器日志检索 ]"
    public Text logText;        // main typewriter content
    public Text hintText;       // bottom hint line

    [Header("Settings")]
    public float fadeDuration   = 0.5f;
    public float typeInterval   = 0.03f;   // seconds per character

    public bool IsOpen            { get; private set; }
    public bool IsReadyToConfirm  { get; private set; }

    // Fired after Confirm() + fade-out finishes.
    public System.Action OnConfirmed;

    // ── Log content ─────────────────────────────────────────────────────────
    private const string Header = "[ 服务器音频日志检索  FILE #0847 ]";

    private const string LogContent =
        "▶  正在读取新闻素材包元数据……\n\n" +
        "  视频轨  META 时间戳 ：2047-03-15  14:23:07\n" +
        "  音频轨  嵌入时间戳 ：2047-03-15  09:41:33\n\n" +
        "  ── 时间差  ▲ 4 h 41 min 34 s ──\n\n" +
        "  警告：画面与音频时间轴不同步。\n" +
        "  音频轨嵌入时间早于视频录制时间约 4.7 小时，\n" +
        "  疑似经过二次剪辑合成。原始素材完整性存疑。\n\n" +
        "  建议：将本条记录移交核实台进行人工比对。";

    private const string HintReading  = "正在检索…";
    private const string HintReady    = "[E]  确认归档为线索②      [Esc]  关闭";

    // ────────────────────────────────────────────────────────────────────────

void Awake()
    {
        // Reset alpha only — do NOT deactivate self here.
        // The panel starts inactive in the editor; Open() re-activates it when needed.
        if (panelGroup != null) panelGroup.alpha = 0f;
        if (logText    != null) logText.text     = "";
    }

    void Update()
    {
        if (!IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape)) StartCoroutine(FadeOut(confirmed: false));
    }

    // ── Public API ──────────────────────────────────────────────────────────

    public void Open()
    {
        if (IsOpen) return;
        IsReadyToConfirm = false;
        gameObject.SetActive(true);
        if (headerText != null) headerText.text = Header;
        if (logText    != null) logText.text    = "";
        if (hintText   != null) hintText.text   = HintReading;
        StopAllCoroutines();
        StartCoroutine(FadeIn());
    }

    public void Confirm()
    {
        if (!IsReadyToConfirm) return;
        StartCoroutine(FadeOut(confirmed: true));
    }

    // ── Coroutines ──────────────────────────────────────────────────────────

    IEnumerator FadeIn()
    {
        IsOpen = true;
        float t = 0f;
        while (t < fadeDuration)
        {
            if (panelGroup != null) panelGroup.alpha = Mathf.Lerp(0f, 1f, t / fadeDuration);
            t += Time.deltaTime;
            yield return null;
        }
        if (panelGroup != null) panelGroup.alpha = 1f;
        yield return StartCoroutine(Typewriter());
    }

    IEnumerator Typewriter()
    {
        if (logText == null) yield break;
        string full = LogContent;
        for (int i = 0; i <= full.Length; i++)
        {
            logText.text = full.Substring(0, i);
            yield return new WaitForSeconds(typeInterval);
        }
        // Done typing — unlock confirmation
        IsReadyToConfirm = true;
        if (hintText != null) hintText.text = HintReady;
    }

    IEnumerator FadeOut(bool confirmed)
    {
        IsReadyToConfirm = false;
        float t = 0f;
        while (t < fadeDuration)
        {
            if (panelGroup != null) panelGroup.alpha = Mathf.Lerp(1f, 0f, t / fadeDuration);
            t += Time.deltaTime;
            yield return null;
        }
        if (panelGroup != null) panelGroup.alpha = 0f;
        IsOpen = false;
        gameObject.SetActive(false);
        if (confirmed) OnConfirmed?.Invoke();
    }
}
