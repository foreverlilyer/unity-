using System;
using System.Collections;
using System.Text;
using UnityEngine;

namespace NpcDialogue
{
    /// <summary>
    /// A no-API test brain: returns canned, emotion-tagged Chinese replies with simulated token
    /// streaming. Drag this into NpcController.brain (in place of OpenAICompatibleBrain) to test the
    /// dialogue pipeline, sentence chunking, state machine and face expressions without any API key.
    /// </summary>
    public class MockBrain : ChatBrainBase
    {
        [TextArea(2, 4)]
        public string[] replies = new string[]
        {
            "[joy]你好呀，很高兴见到你！这片森林最近来了好多旅行者呢。",
            "[neutral]嗯，我想想……往北走过那座小桥，就能看到瀑布啦。",
            "[surprised]哇，你居然问到这个！这可是只有老居民才知道的秘密哦。",
        };
        [Tooltip("每个字之间的模拟延时，越小越快")]
        public float perCharDelay = 0.03f;

        private int _i = 0;

        public override void ResetConversation() { _i = 0; }

        public override void Send(string userText, Action<string> onToken, Action<string> onSentence, Action onComplete, Action<string> onError)
        {
            StartCoroutine(Stream(onToken, onSentence, onComplete));
        }

        private IEnumerator Stream(Action<string> onToken, Action<string> onSentence, Action onComplete)
        {
            string reply = (replies != null && replies.Length > 0) ? replies[_i % replies.Length] : "[neutral]你好。";
            _i++;

            var sentence = new StringBuilder();
            foreach (char ch in reply)
            {
                onToken?.Invoke(ch.ToString());
                sentence.Append(ch);
                if ("。！？!?…\n".IndexOf(ch) >= 0)
                {
                    string s = sentence.ToString().Trim();
                    sentence.Length = 0;
                    if (s.Length > 0) onSentence?.Invoke(s);
                }
                yield return new WaitForSeconds(perCharDelay);
            }
            if (sentence.Length > 0)
            {
                string s = sentence.ToString().Trim();
                if (s.Length > 0) onSentence?.Invoke(s);
            }
            onComplete?.Invoke();
        }
    }
}
