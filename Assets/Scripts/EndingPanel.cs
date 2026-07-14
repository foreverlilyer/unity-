using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Manages the full-screen ending panel that fades in when the player makes the
// final broadcast decision.  Call Show(type, bodyText) from PlayerInteractor.
public class EndingPanel : MonoBehaviour
{
    [Header("Panel Refs")]
    public CanvasGroup panelGroup;      // root CanvasGroup for fade
    public Text titleText;
    public Text bodyText;
    public Text hintText;               // "按 R 重新开始" hint

    [Header("Settings")]
    public float fadeDuration = 1.2f;
    public KeyCode restartKey = KeyCode.R;

    public bool IsShowing { get; private set; }

    // Colour palette per ending
    private static readonly Color ColorA = new Color(0.18f, 0.85f, 0.55f); // teal-green
    private static readonly Color ColorB = new Color(0.95f, 0.55f, 0.10f); // amber
    private static readonly Color ColorC = new Color(0.80f, 0.15f, 0.30f); // red

    void Awake()
    {
        if (panelGroup != null)
        {
            panelGroup.alpha = 0f;
            panelGroup.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (IsShowing && Input.GetKeyDown(restartKey))
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    public enum EndingType { SuccessA, WrongB, RushedC }

public void Show(EndingType type, string body)
    {
        // Activate self first — StartCoroutine throws if the GameObject is inactive.
        gameObject.SetActive(true);
        if (panelGroup == null) return;
        panelGroup.gameObject.SetActive(true);
        panelGroup.alpha = 0f;

        string title;
        Color accent;
        switch (type)
        {
            case EndingType.SuccessA:
                title = "\u7ed3\u5c40 A \u00b7 \u6838\u5b9e\u6210\u529f";
                accent = ColorA;
                break;
            case EndingType.WrongB:
                title = "\u7ed3\u5c40 B \u00b7 \u9519\u8bef\u6838\u5b9e";
                accent = ColorB;
                break;
            default:
                title = "\u7ed3\u5c40 C \u00b7 \u4ed3\u4fc3\u64ad\u51fa";
                accent = ColorC;
                break;
        }

        if (titleText != null) { titleText.text = title; titleText.color = accent; }
        if (bodyText  != null) bodyText.text  = body;
        if (hintText  != null) hintText.text  = "[ R ]  \u91cd\u65b0\u5f00\u59cb";

        StopAllCoroutines();
        StartCoroutine(FadeIn());
    }

    IEnumerator FadeIn()
    {
        IsShowing = false;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            panelGroup.alpha = Mathf.Lerp(0f, 1f, elapsed / fadeDuration);
            elapsed += Time.deltaTime;
            yield return null;
        }
        panelGroup.alpha = 1f;
        IsShowing = true;
    }
}
