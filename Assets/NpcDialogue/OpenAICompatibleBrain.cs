using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NpcDialogue
{
    /// <summary>
    /// Streaming chat brain that talks to any OpenAI-compatible /chat/completions endpoint
    /// (OpenAI, DeepSeek, Moonshot/Kimi, Zhipu GLM, local Ollama, course proxies, etc.).
    /// Streams tokens and emits complete sentences for low-latency TTS.
    /// </summary>
    public class OpenAICompatibleBrain : ChatBrainBase
    {
        [Header("Endpoint (OpenAI-compatible)")]
        [Tooltip("Base URL, e.g. https://api.openai.com/v1  |  https://api.deepseek.com/v1")]
        public string baseUrl = "https://api.openai.com/v1";
        public string apiKey = "";
        public string model = "gpt-4o-mini";

        [Header("Persona")]
        [TextArea(3, 8)]
        public string systemPrompt =
            "你是一个生活在动漫风格游戏世界里的友好 NPC。用自然、口语化的中文简短回答，通常 1-3 句话。" +
            "每句回复最开头用方括号标注当前情绪，只能是 [joy] [neutral] [sad] [angry] [surprised] 之一，" +
            "例如：[joy]你好呀，欢迎来到这片森林！";

        [Header("Tuning")]
        [Range(0f, 1.5f)] public float temperature = 0.8f;
        public int maxHistoryMessages = 12;
        [Tooltip("攒够这么多字且遇到逗号/分号时先送出一句去合成，降低首句延时")]
        public int softFlushMinChars = 14;

        private readonly List<ChatMessage> _history = new List<ChatMessage>();

        public override void ResetConversation() { _history.Clear(); }

        public override void Send(string userText, Action<string> onToken, Action<string> onSentence, Action onComplete, Action<string> onError)
        {
            StartCoroutine(SendRoutine(userText, onToken, onSentence, onComplete, onError));
        }

        [Serializable] private class ReqBody { public string model; public ChatMessage[] messages; public bool stream; public float temperature; }
        [Serializable] private class Delta { public string content; }
        [Serializable] private class Choice { public Delta delta; }
        [Serializable] private class Chunk { public Choice[] choices; }

        private IEnumerator SendRoutine(string userText, Action<string> onToken, Action<string> onSentence, Action onComplete, Action<string> onError)
        {
            _history.Add(new ChatMessage("user", userText));

            var msgs = new List<ChatMessage>();
            if (!string.IsNullOrEmpty(systemPrompt)) msgs.Add(new ChatMessage("system", systemPrompt));
            msgs.AddRange(_history);

            var body = new ReqBody { model = model, messages = msgs.ToArray(), stream = true, temperature = temperature };
            string json = JsonUtility.ToJson(body);

            var full = new StringBuilder();
            var sentence = new StringBuilder();

            Action<string> handleLine = (line) =>
            {
                if (string.IsNullOrEmpty(line)) return;
                line = line.Trim();
                if (line.StartsWith(":")) return;
                if (!line.StartsWith("data:")) return;
                string payload = line.Substring(5).Trim();
                if (payload == "[DONE]") return;
                Chunk c = null;
                try { c = JsonUtility.FromJson<Chunk>(payload); } catch { return; }
                if (c == null || c.choices == null || c.choices.Length == 0 || c.choices[0].delta == null) return;
                string piece = c.choices[0].delta.content;
                if (string.IsNullOrEmpty(piece)) return;

                full.Append(piece);
                onToken?.Invoke(piece);
                sentence.Append(piece);

                char last = piece[piece.Length - 1];
                bool hard = "。！？!?…\n".IndexOf(last) >= 0;
                bool soft = "，,；;：:".IndexOf(last) >= 0 && sentence.Length >= softFlushMinChars;
                if (hard || soft)
                {
                    string s = sentence.ToString().Trim();
                    sentence.Length = 0;
                    if (s.Length > 0) onSentence?.Invoke(s);
                }
            };

            string url = baseUrl.TrimEnd('/') + "/chat/completions";
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new LineStreamDownloadHandler(handleLine);
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(apiKey)) req.SetRequestHeader("Authorization", "Bearer " + apiKey);

                yield return req.SendWebRequest();

#if UNITY_2020_1_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                if (failed)
                {
                    onError?.Invoke("LLM 请求失败: " + req.responseCode + " " + req.error);
                    yield break;
                }
            }

            if (sentence.Length > 0)
            {
                string s = sentence.ToString().Trim();
                if (s.Length > 0) onSentence?.Invoke(s);
            }

            string assistant = full.ToString();
            if (!string.IsNullOrEmpty(assistant)) _history.Add(new ChatMessage("assistant", assistant));
            while (_history.Count > maxHistoryMessages) _history.RemoveAt(0);

            onComplete?.Invoke();
        }
    }
}
