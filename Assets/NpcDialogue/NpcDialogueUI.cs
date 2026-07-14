using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace NpcDialogue
{
    // 《信源核实——近未来全息编辑部》AI 编辑对话框。
    // 玩家走近 NPC 按 E 时由 PlayerInteractor 调用 Open()，按 G 关闭。
    // 监听 NpcController 事件，把玩家提问与 NPC 应答以字幕滚动显示。
    // 既支持语音提问（按住 V），也支持点击输入框打字提问（便于无麦测试）。
    // 整套 UI 在 Awake 中以代码自建，无需手动摆放。
    [DefaultExecutionOrder(-50)]
    public class NpcDialogueUI : MonoBehaviour
    {
        public NpcController npc;
        public KeyCode closeKey = KeyCode.G;
        [TextArea] public string openingLine = "我是本期值班 AI 编辑……你要核实哪条新闻的素材？尽管问，我尽量答。";

        Font _font;
        GameObject _panel;
        Text _titleText, _transcriptText, _statusText, _hintText;
        InputField _input;

        readonly List<string> _lines = new List<string>();
        const int MaxLines = 6;

        bool _open;
        int _askedCount;
        ClueMarker _marker;
        PlayerInteractor _interactor;
        FirstPersonController _fpc;

        void Awake()
        {
            if (npc == null) npc = FindObjectOfType<NpcController>();
            _fpc = FindObjectOfType<FirstPersonController>();
            var anyText = FindObjectOfType<Text>();
            _font = anyText != null ? anyText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUI();
            _panel.SetActive(false);
            _open = false;
        }

        void Update()
        {
            if (!_open) return;
            bool typing = EventSystem.current != null && _input != null &&
                          EventSystem.current.currentSelectedGameObject == _input.gameObject;
            if (!typing && Input.GetKeyDown(closeKey)) { Close(); return; }
            UpdateStatus(npc != null ? npc.State : NpcState.Idle);
        }

        public bool IsOpen { get { return _open; } }

        public void Open(ClueMarker marker, PlayerInteractor interactor)
        {
            _marker = marker;
            _interactor = interactor;
            if (_open) return;
            _open = true;
            _askedCount = 0;
            _lines.Clear();
            AddLine("AI 编辑：" + openingLine);

            if (npc != null)
            {
                npc.OnUserText += HandleUserText;
                npc.OnNpcSentence += HandleNpcSentence;
            }
            if (_fpc != null) _fpc.enabled = false;
            if (_interactor != null) _interactor.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (_statusText != null) _statusText.text = "";
            _panel.SetActive(true);
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;

            if (npc != null)
            {
                npc.OnUserText -= HandleUserText;
                npc.OnNpcSentence -= HandleNpcSentence;
            }
            if (_input != null) _input.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

            _panel.SetActive(false);
            if (_fpc != null) _fpc.enabled = true;
            if (_interactor != null) _interactor.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // 线索③：与 AI 编辑交谈后（至少提问过一次）归档
            if (_askedCount > 0 && _interactor != null && _marker != null)
                _interactor.CollectAiDialogueClue(_marker);
        }

        void HandleUserText(string text) { AddLine("你：" + text); }
        void HandleNpcSentence(string text) { AddLine("AI 编辑：" + text); }

        void OnInputEnd(string text)
        {
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter)) return;
            text = text == null ? "" : text.Trim();
            if (text.Length == 0) return;
            _askedCount++;
            if (npc != null) npc.SubmitUserText(text);
            else AddLine("你：" + text);
            _input.text = "";
            _input.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void AddLine(string line)
        {
            _lines.Add(line);
            while (_lines.Count > MaxLines) _lines.RemoveAt(0);
            if (_transcriptText != null) _transcriptText.text = string.Join("\n", _lines.ToArray());
        }

        void UpdateStatus(NpcState s)
        {
            string t;
            if (s == NpcState.Listening) t = "［聆听中…］";
            else if (s == NpcState.Thinking) t = "［正在应答…］";
            else if (s == NpcState.Speaking) t = "［应答中…］";
            else t = "";
            if (_statusText != null) _statusText.text = t;
        }

        // ---------- UI construction ----------

        void BuildUI()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            if (GetComponent<CanvasScaler>() == null)
            {
                var sc = gameObject.AddComponent<CanvasScaler>();
                sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                sc.referenceResolution = new Vector2(1920f, 1080f);
                sc.matchWidthOrHeight = 0.5f;
            }
            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            _panel = NewRect("Panel", transform);
            var bg = _panel.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.12f, 0.92f);
            var ol = _panel.AddComponent<Outline>();
            ol.effectColor = new Color(0.20f, 0.85f, 1f, 0.85f);
            ol.effectDistance = new Vector2(2f, -2f);
            var prt = _panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0f, 0f);
            prt.anchorMax = new Vector2(1f, 0f);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.offsetMin = new Vector2(60f, 40f);
            prt.offsetMax = new Vector2(-60f, 360f);

            _titleText = NewText("Title", _panel.transform, 30, new Color(0.5f, 0.95f, 1f), TextAnchor.UpperLeft);
            _titleText.fontStyle = FontStyle.Bold;
            _titleText.text = "◢ AI 编辑 · 信源核实工作站";
            Place(_titleText.rectTransform, 0f, 0.80f, 1f, 1f, 24f, 10f);

            _transcriptText = NewText("Transcript", _panel.transform, 24, new Color(0.90f, 0.95f, 1f), TextAnchor.UpperLeft);
            Place(_transcriptText.rectTransform, 0f, 0.28f, 1f, 0.80f, 24f, 6f);

            _statusText = NewText("Status", _panel.transform, 22, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft);
            Place(_statusText.rectTransform, 0f, 0f, 0.42f, 0.14f, 24f, 8f);

            _hintText = NewText("Hint", _panel.transform, 22, new Color(0.55f, 0.7f, 0.85f), TextAnchor.MiddleRight);
            _hintText.text = "点击输入框打字 / 按住 [V] 语音　·　[G] 结束";
            Place(_hintText.rectTransform, 0.42f, 0f, 1f, 0.14f, 24f, 8f);

            BuildInput();
        }

        void BuildInput()
        {
            var go = NewRect("Input", _panel.transform);
            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.45f);
            Place(go.GetComponent<RectTransform>(), 0f, 0.14f, 1f, 0.30f, 24f, 6f);

            _input = go.AddComponent<InputField>();
            _input.lineType = InputField.LineType.SingleLine;
            _input.targetGraphic = img;

            var textGo = NewText("Text", go.transform, 24, new Color(0.95f, 0.98f, 1f), TextAnchor.MiddleLeft);
            textGo.supportRichText = false;
            Place(textGo.rectTransform, 0f, 0f, 1f, 1f, 14f, 4f);

            var phGo = NewText("Placeholder", go.transform, 24, new Color(0.6f, 0.7f, 0.8f, 0.85f), TextAnchor.MiddleLeft);
            phGo.fontStyle = FontStyle.Italic;
            phGo.text = "输入你的提问，回车发送…";
            Place(phGo.rectTransform, 0f, 0f, 1f, 1f, 14f, 4f);

            _input.textComponent = textGo;
            _input.placeholder = phGo;
            _input.onEndEdit.AddListener(OnInputEnd);
        }

        GameObject NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        Text NewText(string name, Transform parent, int size, Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            return t;
        }

        void Place(RectTransform rt, float axmin, float aymin, float axmax, float aymax, float padX, float padY)
        {
            rt.anchorMin = new Vector2(axmin, aymin);
            rt.anchorMax = new Vector2(axmax, aymax);
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
