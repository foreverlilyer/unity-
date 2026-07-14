using System;
using System.Collections.Generic;
using UnityEngine;

namespace NpcDialogue
{
    [RequireComponent(typeof(NpcController))]
    public class NpcDebugHUD : MonoBehaviour
    {
        [Serializable]
        private sealed class ChatEntry
        {
            public bool fromNpc;
            public string text;
            public ChatEntry(bool npc, string value) { fromNpc = npc; text = value; }
        }

        public NpcController controller;
        public bool show = false;
        public KeyCode toggleKey = KeyCode.F1;
        [Range(4, 30)] public int maxMessages = 14;

        [Header("Scenario")]
        public string title = "AI编辑工作站 · 信源核实";
        [TextArea(2, 6)]
        public string suggestedQuestions = "建议提问：\n1. 这条突发新闻的原始素材来自哪里？\n2. 素材的拍摄、上传和转码时间线能核对吗？\n3. 服务器音频日志为什么和画面时间对不上？\n4. 画面里的光影异常是不是合成痕迹？";

        private readonly List<ChatEntry> _history = new List<ChatEntry>();
        private Vector2 _scroll;
        private NpcState _state = NpcState.Idle;
        private bool _scrollToBottom;
        private string _partialText = string.Empty;

        private GUIStyle _titleStyle, _statusStyle, _roleStyle, _messageStyle, _hintStyle, _suggestStyle;
        private GUIStyle _userBubble, _npcBubble, _suggestBox;
        private Texture2D _panelTexture, _userTexture, _npcTexture, _suggestTexture;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<NpcController>();
        }

        private void OnEnable()
        {
            if (controller == null) return;
            controller.OnStateChanged += HandleState;
            controller.OnUserText += HandleUser;
            controller.OnUserPartial += HandlePartial;
            controller.OnNpcSentence += HandleNpc;
        }

        private void OnDisable()
        {
            if (controller == null) return;
            controller.OnStateChanged -= HandleState;
            controller.OnUserText -= HandleUser;
            controller.OnUserPartial -= HandlePartial;
            controller.OnNpcSentence -= HandleNpc;
        }

        private void OnDestroy()
        {
            if (_panelTexture != null) Destroy(_panelTexture);
            if (_userTexture != null) Destroy(_userTexture);
            if (_npcTexture != null) Destroy(_npcTexture);
            if (_suggestTexture != null) Destroy(_suggestTexture);
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey)) show = !show;
            if (show && Input.GetKeyDown(KeyCode.G)) show = false;
        }

        public void OpenPanel()
        {
            show = true;
            _scrollToBottom = true;
        }

        public void ClosePanel()
        {
            show = false;
            _partialText = string.Empty;
        }

        private void HandleState(NpcState value) { _state = value; }
        private void HandlePartial(string text) { _partialText = text ?? string.Empty; }

        private void HandleUser(string text)
        {
            _partialText = string.Empty;
            AddEntry(false, text);
        }

        private void HandleNpc(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (_history.Count > 0 && _history[_history.Count - 1].fromNpc)
                _history[_history.Count - 1].text += text;
            else
                AddEntry(true, text);
            _scrollToBottom = true;
        }

        private void AddEntry(bool fromNpc, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            _history.Add(new ChatEntry(fromNpc, text.Trim()));
            while (_history.Count > maxMessages) _history.RemoveAt(0);
            _scrollToBottom = true;
        }

        private void EnsureStyles()
        {
            if (_panelTexture != null) return;
            _panelTexture = MakeTexture(new Color(0.025f, 0.035f, 0.060f, 0.92f));
            _userTexture = MakeTexture(new Color(0.12f, 0.34f, 0.62f, 0.94f));
            _npcTexture = MakeTexture(new Color(0.16f, 0.18f, 0.26f, 0.95f));
            _suggestTexture = MakeTexture(new Color(0.04f, 0.12f, 0.18f, 0.82f));

            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, richText = true };
            _titleStyle.normal.textColor = new Color(0.92f, 0.97f, 1f);
            _statusStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleRight };
            _statusStyle.normal.textColor = new Color(0.42f, 0.88f, 1f);
            _roleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _roleStyle.normal.textColor = new Color(0.72f, 0.88f, 1f);
            _messageStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, richText = false };
            _messageStyle.normal.textColor = Color.white;
            _hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _hintStyle.normal.textColor = new Color(0.72f, 0.76f, 0.84f);
            _suggestStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = false };
            _suggestStyle.normal.textColor = new Color(0.85f, 0.95f, 1f);

            _userBubble = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 8, 9), margin = new RectOffset(92, 4, 3, 5) };
            _userBubble.normal.background = _userTexture;
            _npcBubble = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 8, 9), margin = new RectOffset(4, 92, 3, 5) };
            _npcBubble.normal.background = _npcTexture;
            _suggestBox = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10), margin = new RectOffset(4, 4, 8, 8) };
            _suggestBox.normal.background = _suggestTexture;
        }

        private static Texture2D MakeTexture(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        private string StateText()
        {
            switch (_state)
            {
                case NpcState.Listening: return "● 识别中";
                case NpcState.Thinking: return "● AI编辑思考中";
                case NpcState.Speaking: return "● AI编辑回复中";
                default: return "● 等待提问";
            }
        }

        private void OnGUI()
        {
            if (!show) return;
            EnsureStyles();

            float width = Mathf.Min(560f, Screen.width - 28f);
            float height = Mathf.Min(360f, Mathf.Max(235f, Screen.height * 0.42f));
            var panel = new Rect(Screen.width - width - 14f, 14f, width, height);
            GUI.DrawTexture(panel, _panelTexture, ScaleMode.StretchToFill);

            GUILayout.BeginArea(new Rect(panel.x + 16f, panel.y + 12f, panel.width - 32f, panel.height - 20f));
            GUILayout.BeginHorizontal();
            GUILayout.Label(title, _titleStyle, GUILayout.Width(panel.width - 230f));
            GUILayout.FlexibleSpace();
            GUILayout.Label(StateText(), _statusStyle, GUILayout.Width(180f));
            GUILayout.EndHorizontal();

            GUILayout.Space(5f);
            _scroll = GUILayout.BeginScrollView(_scroll, false, true, GUILayout.Height(panel.height - 112f));
            if (_history.Count == 0)
            {
                GUILayout.BeginVertical(_suggestBox);
                GUILayout.Label("你正在核实一条疑似 Deepfake 的突发新闻。向 AI 编辑追问来源、时间线和素材矛盾，尝试捕捉它含糊或自相矛盾的回答。", _messageStyle);
                GUILayout.Space(6f);
                GUILayout.Label(suggestedQuestions, _suggestStyle);
                GUILayout.EndVertical();
            }
            else
            {
                foreach (var entry in _history)
                {
                    GUILayout.BeginVertical(entry.fromNpc ? _npcBubble : _userBubble);
                    GUILayout.Label(entry.fromNpc ? "AI编辑" : "你", _roleStyle);
                    GUILayout.Label(entry.text, _messageStyle);
                    GUILayout.EndVertical();
                }
                if (!string.IsNullOrWhiteSpace(_partialText))
                {
                    GUILayout.BeginVertical(_userBubble);
                    GUILayout.Label("你 · 识别中", _roleStyle);
                    GUILayout.Label(_partialText, _messageStyle);
                    GUILayout.EndVertical();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.Label("按住 V 说话，松开发送 · 按 G 关闭对话 · F1 临时隐藏/显示", _hintStyle);
            GUILayout.EndArea();

            if (_scrollToBottom)
            {
                _scroll.y = float.MaxValue;
                _scrollToBottom = false;
            }
        }
    }
}
