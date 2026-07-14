using UnityEngine;

namespace NpcDialogue
{
    public class NpcProximitySpeechBubble : MonoBehaviour
    {
        public Transform player;
        public Camera playerCamera;
        public string message = "要核实证据吗？";
        public Vector3 worldOffset = new Vector3(0f, 1.95f, 0f);
        public float showDistance = 3.0f;
        public float maxWidth = 220f;

        private GUIStyle _bubbleStyle;
        private GUIStyle _textStyle;
        private Texture2D _bubbleTex;

        private void Start()
        {
            AutoWire();
        }

        private void AutoWire()
        {
            if (player == null)
            {
                var fp = Object.FindObjectOfType<FirstPersonController>();
                if (fp != null) player = fp.transform;
            }
            if (playerCamera == null) playerCamera = Camera.main;
        }

        private void EnsureStyle()
        {
            if (_bubbleTex != null) return;
            _bubbleTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _bubbleTex.hideFlags = HideFlags.HideAndDontSave;
            _bubbleTex.SetPixel(0, 0, new Color(0.03f, 0.08f, 0.12f, 0.88f));
            _bubbleTex.Apply();

            _bubbleStyle = new GUIStyle(GUI.skin.box);
            _bubbleStyle.normal.background = _bubbleTex;
            _bubbleStyle.padding = new RectOffset(14, 14, 10, 10);
            _bubbleStyle.alignment = TextAnchor.MiddleCenter;

            _textStyle = new GUIStyle(GUI.skin.label);
            _textStyle.fontSize = 18;
            _textStyle.fontStyle = FontStyle.Bold;
            _textStyle.alignment = TextAnchor.MiddleCenter;
            _textStyle.wordWrap = true;
            _textStyle.normal.textColor = new Color(0.88f, 0.98f, 1f);
        }

        private void OnGUI()
        {
            if (player == null || playerCamera == null) AutoWire();
            if (player == null || playerCamera == null) return;
            if (Vector3.Distance(player.position, transform.position) > showDistance) return;

            Vector3 screen = playerCamera.WorldToScreenPoint(transform.position + worldOffset);
            if (screen.z <= 0f) return;
            EnsureStyle();

            Vector2 size = _textStyle.CalcSize(new GUIContent(message));
            float width = Mathf.Clamp(size.x + 42f, 130f, maxWidth);
            float height = Mathf.Clamp(size.y + 30f, 48f, 90f);
            Rect rect = new Rect(screen.x - width * 0.5f, Screen.height - screen.y - height * 0.5f, width, height);
            GUI.Box(rect, GUIContent.none, _bubbleStyle);
            GUI.Label(rect, message, _textStyle);
        }

        private void OnDestroy()
        {
            if (_bubbleTex != null) Destroy(_bubbleTex);
        }
    }
}
