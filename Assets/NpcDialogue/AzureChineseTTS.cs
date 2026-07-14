using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NpcDialogue
{
    /// <summary>
    /// Chinese (and multilingual) TTS via the Azure Cognitive Services Speech REST API.
    /// Requests raw 24kHz 16-bit mono PCM and builds an AudioClip directly (low latency).
    /// Create a free "Speech service" resource at portal.azure.com, then fill subscriptionKey + region.
    /// Voices: zh-CN-XiaoxiaoNeural (warm female), zh-CN-YunxiNeural (male), zh-CN-XiaoyiNeural, etc.
    /// </summary>
    public class AzureChineseTTS : TextToSpeechBase
    {
        [Header("Azure Speech resource")]
        public string subscriptionKey = "";
        [Tooltip("资源区域，如 eastasia / southeastasia / eastus / westus2")]
        public string region = "eastasia";
        [Tooltip("可选：完整 endpoint 覆盖（中国版 Azure 用 *.tts.speech.azure.cn 时填这里，否则留空）")]
        public string endpointOverride = "";

        [Header("Voice")]
        [Tooltip("中文音色，如 zh-CN-XiaoxiaoNeural / zh-CN-YunxiNeural / zh-CN-XiaoyiNeural")]
        public string voice = "zh-CN-XiaoxiaoNeural";
        public string language = "zh-CN";
        [Tooltip("语速，0.5~2.0，1 为正常")]
        [Range(0.5f, 2f)] public float rate = 1f;
        [Tooltip("可选风格：cheerful / sad / angry / excited 等（留空=无）。需音色支持")]
        public string style = "";

        private const int SampleRate = 24000;

        public override IEnumerator Synthesize(string text, Action<AudioClip> onClip, Action<string> onError)
        {
            if (string.IsNullOrWhiteSpace(text)) { onClip?.Invoke(null); yield break; }

            string url = !string.IsNullOrEmpty(endpointOverride)
                ? endpointOverride
                : "https://" + region + ".tts.speech.microsoft.com/cognitiveservices/v1";

            byte[] body = Encoding.UTF8.GetBytes(BuildSsml(text));

            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Ocp-Apim-Subscription-Key", subscriptionKey);
                req.SetRequestHeader("Content-Type", "application/ssml+xml");
                req.SetRequestHeader("X-Microsoft-OutputFormat", "raw-24khz-16bit-mono-pcm");
                req.SetRequestHeader("User-Agent", "UnityNPC");

                yield return req.SendWebRequest();

#if UNITY_2020_1_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                if (failed)
                {
                    onError?.Invoke("Azure TTS 失败: " + req.responseCode + " " + req.error);
                    yield break;
                }

                byte[] pcm = req.downloadHandler.data;
                onClip?.Invoke(AudioUtil.PcmToClip(pcm, SampleRate, 1, "azure_tts"));
            }
        }

        private string BuildSsml(string text)
        {
            string safe = Escape(text);
            int ratePct = Mathf.RoundToInt((rate - 1f) * 100f);
            string rateStr = (ratePct >= 0 ? "+" : "") + ratePct + "%";

            var sb = new StringBuilder();
            sb.Append("<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' ");
            sb.Append("xmlns:mstts='https://www.w3.org/2001/mstts' xml:lang='").Append(language).Append("'>");
            sb.Append("<voice name='").Append(voice).Append("'>");

            bool hasStyle = !string.IsNullOrEmpty(style);
            if (hasStyle) sb.Append("<mstts:express-as style='").Append(style).Append("'>");
            sb.Append("<prosody rate='").Append(rateStr).Append("'>").Append(safe).Append("</prosody>");
            if (hasStyle) sb.Append("</mstts:express-as>");

            sb.Append("</voice></speak>");
            return sb.ToString();
        }

        private static string Escape(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                    .Replace("\"", "&quot;").Replace("'", "&apos;");
        }
    }
}
