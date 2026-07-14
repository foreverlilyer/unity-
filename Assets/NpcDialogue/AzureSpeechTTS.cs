using System;
using System.Collections;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NpcDialogue
{
    /// <summary>
    /// Text-to-speech via Azure Cognitive Services Speech REST API (raw 24kHz 16-bit mono PCM).
    /// Fill in region + apiKey from your Azure Speech resource. Optional speaking style.
    /// </summary>
    public class AzureSpeechTTS : TextToSpeechBase
    {
        [Header("Azure Speech resource")]
        [Tooltip("区域，例如 eastus / eastasia / southeastasia / japaneast")]
        public string region = "eastus";
        [Tooltip("语音资源密钥 Key1 或 Key2")]
        public string apiKey = "";
        [Tooltip("可选：直接填完整端点，覆盖按 region 自动拼接")]
        public string endpointOverride = "";

        [Header("Voice")]
        [Tooltip("中文女声 zh-CN-XiaoxiaoNeural；男声 zh-CN-YunxiNeural / zh-CN-YunyangNeural")]
        public string voice = "zh-CN-XiaoxiaoNeural";
        public string language = "zh-CN";
        [Tooltip("可选语音风格 cheerful / sad / angry / calm / friendly；留空为默认")]
        public string style = "";
        [Range(0.01f, 2f)] public float styleDegree = 1f;
        [Tooltip("可选语速 SSML prosody rate，例如 +10%；留空不调整")]
        public string prosodyRate = "";

        private const int SampleRate = 24000;

        public override IEnumerator Synthesize(string text, Action<AudioClip> onClip, Action<string> onError)
        {
            if (string.IsNullOrWhiteSpace(text)) { onClip?.Invoke(null); yield break; }

            string url = !string.IsNullOrEmpty(endpointOverride)
                ? endpointOverride
                : "https://" + region + ".tts.speech.microsoft.com/cognitiveservices/v1";

            string ssml = BuildSsml(text);

            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(ssml));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Ocp-Apim-Subscription-Key", apiKey);
                req.SetRequestHeader("Content-Type", "application/ssml+xml");
                req.SetRequestHeader("X-Microsoft-OutputFormat", "raw-24khz-16bit-mono-pcm");
                req.SetRequestHeader("User-Agent", "UnityNpcDialogue");

                yield return req.SendWebRequest();

#if UNITY_2020_1_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                if (failed)
                {
                    onError?.Invoke("Azure TTS 失败: " + req.responseCode + " " + req.error + " " + req.downloadHandler.text);
                    yield break;
                }

                AudioClip clip = AudioUtil.PcmToClip(req.downloadHandler.data, SampleRate, 1, "tts");
                onClip?.Invoke(clip);
            }
        }

        private string BuildSsml(string text)
        {
            string inner = Escape(text);
            if (!string.IsNullOrEmpty(prosodyRate))
                inner = "<prosody rate='" + Escape(prosodyRate) + "'>" + inner + "</prosody>";
            if (!string.IsNullOrEmpty(style))
                inner = "<mstts:express-as style='" + Escape(style) + "' styledegree='" + styleDegree.ToString(CultureInfo.InvariantCulture) + "'>" + inner + "</mstts:express-as>";

            var sb = new StringBuilder();
            sb.Append("<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xmlns:mstts='http://www.w3.org/2001/mstts' xml:lang='");
            sb.Append(language).Append("'><voice name='").Append(voice).Append("'>");
            sb.Append(inner);
            sb.Append("</voice></speak>");
            return sb.ToString();
        }

        private static string Escape(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
        }
    }
}
