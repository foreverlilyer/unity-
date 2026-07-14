using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NpcDialogue
{
    public enum NpcState { Idle, Listening, Thinking, Speaking }

    [Serializable]
    public class ChatMessage
    {
        public string role;
        public string content;
        public ChatMessage() { }
        public ChatMessage(string r, string c) { role = r; content = c; }
    }

    /// <summary>Base class for speech-to-text providers. Swap implementations in the Inspector.</summary>
    public abstract class SpeechToTextBase : MonoBehaviour
    {
        public event Action<string> OnPartialResult;
        public event Action<string> OnFinalResult;
        public bool IsListening { get; protected set; }
        public abstract void StartListening();
        public abstract void StopListening();
        protected void RaisePartial(string text) { OnPartialResult?.Invoke(text); }
        protected void RaiseFinal(string text) { OnFinalResult?.Invoke(text); }
    }

    /// <summary>Base class for the conversational LLM brain.</summary>
    public abstract class ChatBrainBase : MonoBehaviour
    {
        /// <summary>Stream a reply. onToken = each text delta; onSentence = a complete sentence (for low-latency TTS); onComplete = done; onError = failure.</summary>
        public abstract void Send(string userText, Action<string> onToken, Action<string> onSentence, Action onComplete, Action<string> onError);
        public virtual void ResetConversation() { }
    }

    /// <summary>Base class for text-to-speech providers. Returns an AudioClip via callback.</summary>
    public abstract class TextToSpeechBase : MonoBehaviour
    {
        public abstract System.Collections.IEnumerator Synthesize(string text, Action<AudioClip> onClip, Action<string> onError);
    }

    /// <summary>Receives an HTTP response incrementally and emits complete text lines (UTF-8 safe across chunk boundaries).</summary>
    public class LineStreamDownloadHandler : DownloadHandlerScript
    {
        private readonly Action<string> _onLine;
        private readonly List<byte> _bytes = new List<byte>(8192);

        public LineStreamDownloadHandler(Action<string> onLine) : base(new byte[8192]) { _onLine = onLine; }

        protected override bool ReceiveData(byte[] data, int dataLength)
        {
            if (data == null || dataLength <= 0) return false;
            for (int i = 0; i < dataLength; i++) _bytes.Add(data[i]);
            int nl;
            while ((nl = _bytes.IndexOf((byte)0x0A)) >= 0)
            {
                int len = nl;
                if (len > 0 && _bytes[len - 1] == 0x0D) len--;
                string line = len > 0 ? Encoding.UTF8.GetString(_bytes.GetRange(0, len).ToArray()) : string.Empty;
                _bytes.RemoveRange(0, nl + 1);
                try { _onLine?.Invoke(line); } catch (Exception e) { Debug.LogException(e); }
            }
            return true;
        }
    }

    public static class AudioUtil
    {
        /// <summary>Convert little-endian 16-bit PCM bytes to an AudioClip.</summary>
        public static AudioClip PcmToClip(byte[] pcm, int sampleRate, int channels, string name)
        {
            if (pcm == null || pcm.Length < 2) return null;
            int total = pcm.Length / 2;
            float[] f = new float[total];
            for (int i = 0; i < total; i++)
            {
                short s = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8));
                f[i] = s / 32768f;
            }
            int ch = Mathf.Max(1, channels);
            int frames = total / ch;
            if (frames <= 0) return null;
            var clip = AudioClip.Create(name, frames, ch, sampleRate, false);
            clip.SetData(f, 0);
            return clip;
        }

        /// <summary>Parse a 16-bit PCM WAV byte array into an AudioClip.</summary>
        public static AudioClip WavToClip(byte[] wav, string name)
        {
            if (wav == null || wav.Length < 44) return null;
            int channels = wav[22] | (wav[23] << 8);
            int sampleRate = wav[24] | (wav[25] << 8) | (wav[26] << 16) | (wav[27] << 24);
            int bits = wav[34] | (wav[35] << 8);
            int pos = 12;
            int dataOffset = -1, dataLen = 0;
            while (pos + 8 <= wav.Length)
            {
                string id = Encoding.ASCII.GetString(wav, pos, 4);
                int size = wav[pos + 4] | (wav[pos + 5] << 8) | (wav[pos + 6] << 16) | (wav[pos + 7] << 24);
                if (id == "data") { dataOffset = pos + 8; dataLen = size; break; }
                pos += 8 + size + (size & 1);
            }
            if (dataOffset < 0 || bits != 16) return null;
            dataLen = Mathf.Min(dataLen, wav.Length - dataOffset);
            byte[] pcm = new byte[dataLen];
            Array.Copy(wav, dataOffset, pcm, 0, dataLen);
            return PcmToClip(pcm, sampleRate, channels, name);
        }
    }
}
