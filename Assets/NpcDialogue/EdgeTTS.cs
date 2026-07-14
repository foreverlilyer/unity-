using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace NpcDialogue
{
    /// <summary>
    /// FREE, no-account text-to-speech using Microsoft Edge's online "Read Aloud" neural voices
    /// (same zh-CN-XiaoxiaoNeural etc. as Azure, but no key/registration).
    /// Connects over WebSocket, receives MP3, decodes to an AudioClip.
    ///
    /// NOTE: this is an UNOFFICIAL / reverse-engineered endpoint. It can rate-limit or break.
    /// If it stops working: update <see cref="secMsGecVersion"/> to a newer Edge version, or switch
    /// NpcController.tts back to AzureSpeechTTS / OpenAICompatibleTTS.
    /// Desktop only (Windows/Mac/Linux) — relies on System.Net.WebSockets.ClientWebSocket.
    /// Drop this file in Assets/NpcDialogue/, then set it as NpcController.tts.
    /// </summary>
    public class EdgeTTS : TextToSpeechBase
    {
        [Header("Voice")]
        public string voice = "zh-CN-XiaoxiaoNeural";
        public string language = "zh-CN";
        [Tooltip("语速，如 +0% / +10% / -10%")] public string rate = "+0%";
        [Tooltip("音调，如 +0Hz / +20Hz / -20Hz")] public string pitch = "+0Hz";
        [Tooltip("音量，如 +0% / +50%")] public string volume = "+0%";

        [Header("Advanced（一般不用动；接口失效时再改）")]
        [Tooltip("Edge 版本号，接口拒绝连接时可换成更新的版本")]
        public string secMsGecVersion = "1-131.0.2903.86";
        [Tooltip("连接/合成超时（秒）")]
        public int timeoutSeconds = 15;

        private const string TrustedClientToken = "6A5AA1D4EAFF4E9FB37E23D68491D6F4";
        private const string WssBase =
            "wss://speech.platform.bing.com/consumer/speech/synthesize/readaloud/edge/v1?TrustedClientToken=" + TrustedClientToken;
        private const string OutputFormat = "audio-24khz-48kbitrate-mono-mp3";

        public override IEnumerator Synthesize(string text, Action<AudioClip> onClip, Action<string> onError)
        {
            if (string.IsNullOrWhiteSpace(text)) { onClip?.Invoke(null); yield break; }

            Task<byte[]> task = null;
            try { task = FetchMp3Async(text); }
            catch (Exception e) { onError?.Invoke("Edge TTS 启动失败: " + e.Message); yield break; }

            while (task != null && !task.IsCompleted) yield return null;

            if (task == null) { onError?.Invoke("Edge TTS 无任务"); yield break; }
            if (task.IsFaulted)
            {
                var ex = task.Exception != null ? task.Exception.GetBaseException() : null;
                onError?.Invoke("Edge TTS 失败: " + (ex != null ? ex.Message : "unknown"));
                yield break;
            }

            byte[] mp3 = task.Result;
            if (mp3 == null || mp3.Length == 0) { onError?.Invoke("Edge TTS 无音频返回"); yield break; }

            string tmp = Path.Combine(Application.temporaryCachePath, "edgetts_" + Guid.NewGuid().ToString("N") + ".mp3");
            bool wrote = false;
            try { File.WriteAllBytes(tmp, mp3); wrote = true; }
            catch (Exception e) { onError?.Invoke("写临时文件失败: " + e.Message); }

            if (wrote)
            {
                string uri = new Uri(tmp).AbsoluteUri;
                using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.MPEG))
                {
                    yield return req.SendWebRequest();
#if UNITY_2020_1_OR_NEWER
                    bool failed = req.result != UnityWebRequest.Result.Success;
#else
                    bool failed = req.isNetworkError || req.isHttpError;
#endif
                    if (failed) onError?.Invoke("MP3 解码失败: " + req.error);
                    else onClip?.Invoke(DownloadHandlerAudioClip.GetContent(req));
                }
                try { File.Delete(tmp); } catch { }
            }
        }

        private async Task<byte[]> FetchMp3Async(string text)
        {
            string url = WssBase + "&Sec-MS-GEC=" + GenerateSecMsGec() + "&Sec-MS-GEC-Version=" + secMsGecVersion;

            using (var ws = new ClientWebSocket())
            {
                ws.Options.SetRequestHeader("Pragma", "no-cache");
                ws.Options.SetRequestHeader("Cache-Control", "no-cache");
                ws.Options.SetRequestHeader("Origin", "chrome-extension://jdiccldimpahaagkbmpibadhbnnbgnco");
                ws.Options.SetRequestHeader("User-Agent",
                    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0");

                var ct = new CancellationTokenSource(TimeSpan.FromSeconds(Mathf.Max(3, timeoutSeconds))).Token;
                await ws.ConnectAsync(new Uri(url), ct);

                string date = DateTime.UtcNow.ToString("ddd MMM dd yyyy HH:mm:ss", CultureInfo.InvariantCulture)
                              + " GMT+0000 (Coordinated Universal Time)";

                string config = "X-Timestamp:" + date + "\r\n"
                    + "Content-Type:application/json; charset=utf-8\r\n"
                    + "Path:speech.config\r\n\r\n"
                    + "{\"context\":{\"synthesis\":{\"audio\":{\"metadataoptions\":{\"sentenceBoundaryEnabled\":\"false\",\"wordBoundaryEnabled\":\"false\"},\"outputFormat\":\""
                    + OutputFormat + "\"}}}}";
                await SendText(ws, config, ct);

                string ssml = BuildSsml(text);
                string reqId = Guid.NewGuid().ToString("N");
                string ssmlMsg = "X-RequestId:" + reqId + "\r\n"
                    + "Content-Type:application/ssml+xml\r\n"
                    + "X-Timestamp:" + date + "Z\r\n"
                    + "Path:ssml\r\n\r\n" + ssml;
                await SendText(ws, ssmlMsg, ct);

                var audio = new List<byte>();
                var msgBuf = new List<byte>();
                var buffer = new byte[16384];

                while (ws.State == WebSocketState.Open)
                {
                    WebSocketReceiveResult result;
                    try { result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct); }
                    catch { break; }

                    if (result.MessageType == WebSocketMessageType.Close) break;

                    for (int i = 0; i < result.Count; i++) msgBuf.Add(buffer[i]);
                    if (!result.EndOfMessage) continue;

                    byte[] msg = msgBuf.ToArray();
                    msgBuf.Clear();

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string s = Encoding.UTF8.GetString(msg);
                        if (s.IndexOf("Path:turn.end", StringComparison.Ordinal) >= 0) break;
                    }
                    else // Binary frame: [2-byte big-endian header length][header text][audio bytes]
                    {
                        if (msg.Length < 2) continue;
                        int headerLen = (msg[0] << 8) | msg[1];
                        int start = 2 + headerLen;
                        for (int i = start; i < msg.Length; i++) audio.Add(msg[i]);
                    }
                }

                try
                {
                    if (ws.State == WebSocketState.Open)
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None);
                }
                catch { }

                return audio.ToArray();
            }
        }

        private static Task SendText(ClientWebSocket ws, string s, CancellationToken ct)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            return ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
        }

        private string GenerateSecMsGec()
        {
            long ticks = DateTime.UtcNow.ToFileTimeUtc();   // 100ns intervals since 1601-01-01 UTC
            ticks -= ticks % 3000000000L;                   // round down to a 5-minute boundary
            string toHash = ticks.ToString(CultureInfo.InvariantCulture) + TrustedClientToken;
            using (var sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.ASCII.GetBytes(toHash));
                var sb = new StringBuilder(h.Length * 2);
                foreach (byte b in h) sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }

        private string BuildSsml(string text)
        {
            string t = Escape(text);
            return "<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='" + language + "'>"
                 + "<voice name='" + voice + "'>"
                 + "<prosody pitch='" + pitch + "' rate='" + rate + "' volume='" + volume + "'>"
                 + t
                 + "</prosody></voice></speak>";
        }

        private static string Escape(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                    .Replace("\"", "&quot;").Replace("'", "&apos;");
        }
    }
}
