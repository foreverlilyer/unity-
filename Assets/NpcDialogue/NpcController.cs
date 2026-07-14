using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace NpcDialogue
{
    /// <summary>
    /// Orchestrates the NPC: STT -> LLM (streaming) -> TTS (per sentence) -> AudioSource -> NpcFace.
    /// Low latency: each sentence is synthesized and played as soon as it streams in, while the LLM keeps generating.
    /// Hold the push-to-talk key (default V) to speak; release to send. Or call SubmitUserText() to test without a mic.
    /// </summary>
    public class NpcController : MonoBehaviour
    {
        [Header("Modules (assign in Inspector)")]
        public SpeechToTextBase stt;
        public ChatBrainBase brain;
        public TextToSpeechBase tts;
        public AudioSource voiceSource;
        public NpcFace face;


        [Header("Input")]
        public KeyCode pushToTalkKey = KeyCode.V;
        [Tooltip("勾选 = 按一次开始/再按一次停止；不勾 = 按住说话、松开发送")]
        public bool toggleMode = false;

        [Header("Debug")]
        public bool logToConsole = true;

        public NpcState State { get; private set; } = NpcState.Idle;
        public event Action<NpcState> OnStateChanged;
        public event Action<string> OnUserText;      // final recognized user text
        public event Action<string> OnUserPartial;   // live speech recognition preview
        public event Action<string> OnNpcTextDelta;  // streaming assistant text (raw)
        public event Action<string> OnNpcSentence;   // each spoken sentence (emotion tag stripped)

        private readonly Queue<string> _toSynth = new Queue<string>();
        private readonly Queue<AudioClip> _toPlay = new Queue<AudioClip>();
        private bool _brainDone = true;
        private bool _synthBusy = false;
        private bool _emotionApplied = false;
        private bool _ptHeld = false;

        private void OnEnable()
        {
            if (stt != null) { stt.OnFinalResult += HandleFinal; stt.OnPartialResult += HandlePartial; }
            StartCoroutine(SynthLoop());
            StartCoroutine(PlayLoop());
        }

        private void OnDisable()
        {
            if (stt != null) { stt.OnFinalResult -= HandleFinal; stt.OnPartialResult -= HandlePartial; }
        }

private void SetState(NpcState s)
        {
            if (State == s) return;
            State = s;
            OnStateChanged?.Invoke(s);
            if (logToConsole) Debug.Log("[NPC] state -> " + s);
        }

        private void Update()
        {
            if (stt == null) return;
            if (toggleMode)
            {
                if (Input.GetKeyDown(pushToTalkKey))
                {
                    if (State == NpcState.Listening || stt.IsListening) stt.StopListening();
                    else BeginListening();
                }
            }
            else
            {
                bool heldNow = Input.GetKey(pushToTalkKey);
                if (heldNow && !_ptHeld)
                {
                    _ptHeld = true;
                    BeginListening();
                }
                else if (!heldNow && _ptHeld)
                {
                    _ptHeld = false;
                    stt.StopListening();
                }
            }
        }

        private void BeginListening()
        {
            if (stt == null || stt.IsListening) return;
            StopSpeaking();
            SetState(NpcState.Listening);
            stt.StartListening();
        }

        private void HandlePartial(string text) { OnUserPartial?.Invoke(text); }

        private void HandleFinal(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                if (State == NpcState.Listening) SetState(NpcState.Idle);
                return;
            }
            OnUserText?.Invoke(text);
            if (logToConsole) Debug.Log("[NPC] 玩家: " + text);
            Think(text);
        }

        /// <summary>Talk to the NPC without a mic (testing / text chat).</summary>
        public void SubmitUserText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            StopSpeaking();
            OnUserText?.Invoke(text);
            Think(text);
        }

        private void Think(string userText)
        {
            if (brain == null) { Debug.LogWarning("[NPC] 未设置 brain"); return; }
            SetState(NpcState.Thinking);
            _brainDone = false;
            _emotionApplied = false;
            _toSynth.Clear();

            brain.Send(
                userText,
                onToken: piece => OnNpcTextDelta?.Invoke(piece),
                onSentence: sentence =>
                {
                    string clean = ExtractEmotion(sentence);
                    if (!string.IsNullOrWhiteSpace(clean))
                    {
                        _toSynth.Enqueue(clean);
                        OnNpcSentence?.Invoke(clean);
                        if (logToConsole) Debug.Log("[NPC] 说: " + clean);
                    }
                },
                onComplete: () => _brainDone = true,
                onError: err => { _brainDone = true; Debug.LogError("[NPC] " + err); }
            );
        }

        private string ExtractEmotion(string sentence)
        {
            string s = sentence.TrimStart();
            if (s.StartsWith("["))
            {
                int close = s.IndexOf(']');
                if (close > 0 && close <= 12)
                {
                    string tag = s.Substring(1, close - 1).Trim().ToLowerInvariant();
                    if (!_emotionApplied && face != null)
                    {
                        face.SetExpression(tag);
                        _emotionApplied = true;
                    }
                    s = s.Substring(close + 1);
                }
            }
            return s.Trim();
        }

        private IEnumerator SynthLoop()
        {
            while (true)
            {
                if (_toSynth.Count > 0 && tts != null)
                {
                    _synthBusy = true;
                    string sentence = _toSynth.Dequeue();
                    yield return tts.Synthesize(sentence,
                        clip => { if (clip != null) _toPlay.Enqueue(clip); },
                        err => Debug.LogError("[NPC] " + err));
                    _synthBusy = false;
                }
                else yield return null;
            }
        }

private IEnumerator PlayLoop()
        {
            while (true)
            {
                if (_toPlay.Count > 0 && voiceSource != null)
                {
                    SetState(NpcState.Speaking);
                    var clip = _toPlay.Dequeue();
                    voiceSource.clip = clip;
                    voiceSource.Play();
                    while (voiceSource.isPlaying) yield return null;
                }
                else
                {
                    if ((State == NpcState.Speaking || State == NpcState.Thinking)
                        && _brainDone && _toSynth.Count == 0 && _toPlay.Count == 0 && !_synthBusy)
                    {
                        if (face != null) face.SetExpression("neutral");
                        SetState(NpcState.Idle);
                    }
                    yield return null;
                }
            }
        }

        private void StopSpeaking()
        {
            _toSynth.Clear();
            _toPlay.Clear();
            if (voiceSource != null && voiceSource.isPlaying) voiceSource.Stop();
        }
    }
}
