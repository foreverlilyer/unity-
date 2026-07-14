using System;
using System.Collections;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

namespace NpcDialogue
{
    public class WindowsDictationSTT : SpeechToTextBase
    {
        [Range(1f, 12f)] public float initialSilenceTimeoutSeconds = 8f;
        [Range(0.5f, 5f)] public float autoSilenceTimeoutSeconds = 2.5f;
        [Range(0.1f, 1.2f)] public float releaseTailSeconds = 0.45f;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private DictationRecognizer _recognizer;
        private Coroutine _startRoutine;
        private Coroutine _stopRoutine;
        private bool _wantListening;
        private bool _hasFinalResult;
        private bool _finishPending;
        private string _latestHypothesis = string.Empty;

        private void EnsureRecognizer()
        {
            if (_recognizer != null && _recognizer.Status != SpeechSystemStatus.Failed) return;
            DisposeRecognizer();
            _recognizer = new DictationRecognizer(ConfidenceLevel.Medium);
            _recognizer.InitialSilenceTimeoutSeconds = initialSilenceTimeoutSeconds;
            _recognizer.AutoSilenceTimeoutSeconds = autoSilenceTimeoutSeconds;
            _recognizer.DictationHypothesis += OnHypothesis;
            _recognizer.DictationResult += OnResult;
            _recognizer.DictationComplete += OnComplete;
            _recognizer.DictationError += OnError;
        }
#endif

        public override void StartListening()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            _wantListening = true;
            if (_stopRoutine != null) { StopCoroutine(_stopRoutine); _stopRoutine = null; }
            if (_startRoutine == null) _startRoutine = StartCoroutine(StartWhenReady());
#else
            IsListening = false;
            Debug.LogWarning("[STT] WindowsDictationSTT is only available on Windows.");
            RaiseFinal(string.Empty);
#endif
        }

        public override void StopListening()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            _wantListening = false;
            if (_stopRoutine == null) _stopRoutine = StartCoroutine(StopWhenReady());
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private IEnumerator StartWhenReady()
        {
            EnsureRecognizer();
            if (_recognizer.Status == SpeechSystemStatus.Running)
            {
                _recognizer.Stop();
                float resetDeadline = Time.realtimeSinceStartup + 1.5f;
                while (_recognizer.Status == SpeechSystemStatus.Running && Time.realtimeSinceStartup < resetDeadline)
                    yield return null;
            }

            if (!_wantListening) { _startRoutine = null; yield break; }
            if (_recognizer.Status == SpeechSystemStatus.Failed) EnsureRecognizer();

            Exception startError = null;
            try
            {
                _hasFinalResult = false;
                _finishPending = true;
                _latestHypothesis = string.Empty;
                _recognizer.InitialSilenceTimeoutSeconds = initialSilenceTimeoutSeconds;
                _recognizer.AutoSilenceTimeoutSeconds = autoSilenceTimeoutSeconds;
                _recognizer.Start();
                IsListening = true;
            }
            catch (Exception e)
            {
                startError = e;
            }

            if (startError != null)
            {
                IsListening = false;
                _finishPending = false;
                Debug.LogWarning("[STT] Windows dictation failed to start: " + startError.Message);
                RaiseFinal(string.Empty);
            }
            else
            {
                float readyDeadline = Time.realtimeSinceStartup + 2f;
                while (_recognizer.Status == SpeechSystemStatus.Stopped && _wantListening && Time.realtimeSinceStartup < readyDeadline)
                    yield return null;

                if (_recognizer.Status == SpeechSystemStatus.Failed)
                {
                    IsListening = false;
                    _finishPending = false;
                    Debug.LogWarning("[STT] Windows speech recognizer entered Failed state.");
                    RaiseFinal(string.Empty);
                }
                else
                {
                    Debug.Log("[STT] Listening ready. Speak while holding V.");
                }
            }
            _startRoutine = null;
        }

        private IEnumerator StopWhenReady()
        {
            float tailDeadline = Time.realtimeSinceStartup + releaseTailSeconds;
            while (!_hasFinalResult && Time.realtimeSinceStartup < tailDeadline)
                yield return null;

            if (_hasFinalResult) { _stopRoutine = null; yield break; }

            float readyDeadline = Time.realtimeSinceStartup + 1.2f;
            while (_recognizer != null && _recognizer.Status == SpeechSystemStatus.Stopped && IsListening && Time.realtimeSinceStartup < readyDeadline)
                yield return null;

            try
            {
                if (_recognizer != null && _recognizer.Status == SpeechSystemStatus.Running)
                {
                    _finishPending = true;
                    _recognizer.Stop();
                    Debug.Log("[STT] Listening stopped; waiting for final text.");
                }
                else if (!_hasFinalResult)
                {
                    CommitFallback("recognizer stopped without final result");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[STT] Windows dictation failed to stop: " + e.Message);
                CommitFallback("stop exception");
            }
            _stopRoutine = null;
        }

        private void OnHypothesis(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            _latestHypothesis = text.Trim();
            RaisePartial(_latestHypothesis);
        }

        private void OnResult(string text, ConfidenceLevel confidence)
        {
            if (_hasFinalResult) return;
            string finalText = string.IsNullOrWhiteSpace(text) ? _latestHypothesis : text.Trim();
            _hasFinalResult = true;
            _finishPending = false;
            IsListening = false;
            RaiseFinal(finalText ?? string.Empty);
        }

        private void OnComplete(DictationCompletionCause cause)
        {
            if (!_hasFinalResult && _finishPending)
                CommitFallback("dictation completed: " + cause);
            else
                IsListening = false;
        }

        private void OnError(string error, int hresult)
        {
            Debug.LogWarning("[STT] Windows dictation error: " + error + " (" + hresult + ")");
            if (!_hasFinalResult && _finishPending)
                CommitFallback("dictation error");
            else
                IsListening = false;
        }

        private void CommitFallback(string reason)
        {
            if (_hasFinalResult) return;
            string text = string.IsNullOrWhiteSpace(_latestHypothesis) ? string.Empty : _latestHypothesis.Trim();
            _hasFinalResult = true;
            _finishPending = false;
            IsListening = false;
            if (!string.IsNullOrEmpty(text))
                Debug.Log("[STT] Using last partial result (" + reason + "): " + text);
            else
                Debug.LogWarning("[STT] No speech recognized (" + reason + "). Please hold V until the listening indicator appears, then speak closer to the microphone.");
            RaiseFinal(text);
        }

        private void DisposeRecognizer()
        {
            if (_recognizer == null) return;
            _recognizer.DictationHypothesis -= OnHypothesis;
            _recognizer.DictationResult -= OnResult;
            _recognizer.DictationComplete -= OnComplete;
            _recognizer.DictationError -= OnError;
            try { if (_recognizer.Status == SpeechSystemStatus.Running) _recognizer.Stop(); } catch { }
            _recognizer.Dispose();
            _recognizer = null;
        }

        private void OnDestroy() { DisposeRecognizer(); }
#endif
    }
}
