using UnityEngine;
using UnityEngine.UI;

namespace NpcDialogue
{
    [DefaultExecutionOrder(2000)]
    public class NpcProximityDialogueTrigger : MonoBehaviour
    {
        [Header("References")]
        public Transform player;
        public NpcController controller;
        public NpcDebugHUD hud;
        public Text promptText;
        public GameManager gameManager;
        public ClueMarker dialogueMarker;

        [Header("Interaction")]
        public float triggerDistance = 3.2f;
        public float autoCloseDistance = 4.6f;
        public KeyCode openKey = KeyCode.E;
        public KeyCode closeKey = KeyCode.G;
        public string nearPrompt = "[E] 与 AI编辑工作站对话";
        public string openedPrompt = "按住 V 提问 · 按 G 关闭对话";

        public bool IsOpen { get; private set; }

        private void Start()
        {
            AutoWire();
            CloseDialogue(false);
        }

        private void AutoWire()
        {
            if (player == null)
            {
                var fp = Object.FindObjectOfType<FirstPersonController>();
                if (fp != null) player = fp.transform;
                else if (Camera.main != null) player = Camera.main.transform;
            }
            if (controller == null) controller = Object.FindObjectOfType<NpcController>(true);
            if (hud == null) hud = Object.FindObjectOfType<NpcDebugHUD>(true);
            if (gameManager == null) gameManager = Object.FindObjectOfType<GameManager>();
            if (dialogueMarker == null) dialogueMarker = GetComponent<ClueMarker>();
            if (promptText == null)
            {
                var go = GameObject.Find("PromptText");
                if (go != null) promptText = go.GetComponent<Text>();
            }
        }

        private void Update()
        {
            if (player == null || controller == null || hud == null) AutoWire();
            if (player == null) return;

            float distance = Vector3.Distance(player.position, transform.position);
            bool near = distance <= triggerDistance;

            if (!IsOpen && near)
            {
                if (promptText != null) promptText.text = nearPrompt;
                if (Input.GetKeyDown(openKey)) OpenDialogue();
            }
            else if (IsOpen)
            {
                if (promptText != null) promptText.text = openedPrompt;
                if (Input.GetKeyDown(closeKey) || distance > autoCloseDistance) CloseDialogue(true);
            }
        }

        public void OpenDialogue()
        {
            IsOpen = true;
            if (controller != null) controller.enabled = true;
            if (hud != null) hud.OpenPanel();
            if (dialogueMarker != null && !dialogueMarker.isCollected)
            {
                var interactor = Object.FindObjectOfType<PlayerInteractor>();
                if (interactor != null) interactor.CollectAiDialogueClue(dialogueMarker);
                else
                {
                    dialogueMarker.Collect();
                    if (gameManager != null) gameManager.CollectClue(dialogueMarker.markerId);
                }
            }
        }

        public void CloseDialogue(bool clearPrompt)
        {
            IsOpen = false;
            if (controller != null)
            {
                if (controller.stt != null && controller.stt.IsListening) controller.stt.StopListening();
                if (controller.voiceSource != null && controller.voiceSource.isPlaying) controller.voiceSource.Stop();
                controller.enabled = false;
            }
            if (hud != null) hud.ClosePanel();
            if (clearPrompt && promptText != null) promptText.text = string.Empty;
        }
    }
}
