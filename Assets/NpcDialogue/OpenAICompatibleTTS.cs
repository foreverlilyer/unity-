using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NpcDialogue
{
    /// <summary>OpenAI-compatible /audio/speech TTS. Decodes mp3/wav via Unity's native decoder (robust); pcm built directly.</summary>
    public class OpenAICompatibleTTS : TextToSpeechBase
    {
        [Header("Endpoint (OpenAI-compatible)")]
        public string baseUrl = "https://api.openai.com/v1";
        public string apiKey = "";
        public string model = "tts-1";
        public string voice = "nova";

        [Header("Format")]
        [Tooltip("mp3 / wav / pcm；SiliconFlow 建议 mp3")]
        public string responseFormat = "mp3";
        public int pcmSampleRate = 24000;
        [Range(0.25f, 4f)] public float speed = 1f;

        [Serializable] private class TtsBody { public string model; public string input; public string voice; public string response_format; public float speed; }

        public override IEnumerator Synthesize(string text, Action<AudioClip> onClip, Action<string> onError)
        {
            if (string.IsNullOrWhiteSpace(text)) { onClip?.Invoke(null); yield break; }

            var body = new TtsBody { model = model, input = text, voice = voice, response_format = responseFormat, speed = speed };
            string json = JsonUtility.ToJson(body);
            string url = baseUrl.TrimEnd('/') + "/audio/speech";

            byte[] audio = null;
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(apiKey)) req.SetRequestHeader("Authorization", "Bearer " + apiKey);
                yield return req.SendWebRequest();
#if UNITY_2020_1_OR_NEWER
                bool failed = req.result != UnityWebRequest.Result.Success;
#else
                bool failed = req.isNetworkError || req.isHttpError;
#endif
                if (failed) { onError?.Invoke("TTS 失败: " + req.responseCode + " " + req.error + " " + req.downloadHandler.text); yield break; }
                audio = req.downloadHandler.data;
            }

            if (audio == null || audio.Length == 0) { onError?.Invoke("TTS 无音频"); yield break; }

            if (responseFormat == "pcm")
            {
                onClip?.Invoke(AudioUtil.PcmToClip(audio, pcmSampleRate, 1, "tts"));
                yield break;
            }

            AudioType at = responseFormat == "wav" ? AudioType.WAV : AudioType.MPEG;
            string ext = responseFormat == "wav" ? ".wav" : ".mp3";
            string tmp = Path.Combine(Application.temporaryCachePath, "tts_" + Guid.NewGuid().ToString("N") + ext);
            bool wrote = false;
            try { File.WriteAllBytes(tmp, audio); wrote = true; }
            catch (Exception e) { onError?.Invoke("写临时文件失败: " + e.Message); }

            if (wrote)
            {
                using (var dec = UnityWebRequestMultimedia.GetAudioClip(new Uri(tmp).AbsoluteUri, at))
                {
                    yield return dec.SendWebRequest();
#if UNITY_2020_1_OR_NEWER
                    bool df = dec.result != UnityWebRequest.Result.Success;
#else
                    bool df = dec.isNetworkError || dec.isHttpError;
#endif
                    if (df) onError?.Invoke("音频解码失败: " + dec.error);
                    else onClip?.Invoke(DownloadHandlerAudioClip.GetContent(dec));
                }
                try { File.Delete(tmp); } catch { }
            }
        }
    }
}
