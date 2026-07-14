using System.Collections.Generic;
using UnityEngine;

namespace NpcDialogue
{
    /// <summary>
    /// Drives a VRoid/VRM (or generic blendshape) face for natural-looking talking:
    ///  - amplitude lip-sync from the voice AudioSource (real-time, low latency)
    ///  - auto-blink, subtle idle head motion, optional look-at
    ///  - emotion expressions (joy/sad/angry/surprised) driven by the LLM's per-sentence tag
    /// Works directly on SkinnedMeshRenderer blendshapes (no external package).
    /// For VRM, export from VRoid as VRM0 so raw blendshapes aren't reset each frame.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class NpcFace : MonoBehaviour
    {
        [Header("References (auto-detected if left empty)")]
        public SkinnedMeshRenderer faceRenderer;
        public AudioSource voiceSource;
        public Transform headBone;
        public Transform lookAtTarget;

        [Header("Lip-sync")]
        [Range(0f, 2000f)] public float mouthGain = 600f;
        [Range(1f, 30f)] public float mouthSmooth = 14f;
        [Range(0f, 100f)] public float maxMouth = 100f;

        [Header("Blink")]
        public Vector2 blinkInterval = new Vector2(2.5f, 5.5f);
        public float blinkDuration = 0.12f;

        [Header("Idle head motion")]
        public bool idleMotion = true;
        [Tooltip("degrees")] public float swayAmount = 2.0f;
        public float swaySpeed = 0.6f;

        [Header("Look-at (off by default; head bone axis varies by model)")]
        public bool lookAt = false;
        [Range(0f, 1f)] public float lookAtWeight = 0.4f;
        public float maxLookAngle = 22f;

        private Mesh _mesh;
        private int _bsA = -1, _bsI = -1, _bsU = -1, _bsE = -1, _bsO = -1, _bsBlink = -1;
        private readonly Dictionary<string, int> _emotion = new Dictionary<string, int>();

        private bool _talking;
        [Header("说话时头部点头")]
        [Range(0f, 8f)] public float nodAmountDeg = 3.5f;
        [Range(0.5f, 4f)] public float nodSpeed = 2.2f;
private float _mouth;
        private float _nextBlink;
        private float _blinkT = -1f;
        private Quaternion _headBase;
        private bool _hasHeadBase;
        private float[] _samples = new float[256];

        private void Start()
        {
            if (faceRenderer == null) faceRenderer = AutoFindFace();
            if (voiceSource == null) voiceSource = GetComponentInParent<AudioSource>();
            if (lookAtTarget == null && Camera.main != null) lookAtTarget = Camera.main.transform;
            if (faceRenderer != null) { _mesh = faceRenderer.sharedMesh; CacheBlendshapes(); }
            else Debug.LogWarning("[NpcFace] 未找到带表情 blendshape 的 SkinnedMeshRenderer，请在 Inspector 手动指定 faceRenderer。");
            if (headBone != null) { _headBase = headBone.localRotation; _hasHeadBase = true; }
            _nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
        }

        private SkinnedMeshRenderer AutoFindFace()
        {
            var all = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (all == null || all.Length == 0) all = FindObjectsOfType<SkinnedMeshRenderer>();
            SkinnedMeshRenderer best = null; int bestScore = 0;
            foreach (var smr in all)
            {
                var m = smr.sharedMesh; if (m == null) continue;
                int score = 0;
                for (int i = 0; i < m.blendShapeCount; i++)
                {
                    string n = m.GetBlendShapeName(i).ToLowerInvariant();
                    if (n.Contains("mth_a") || n.Contains("mouth") || n.Contains("viseme") || n.Contains("_aa") || n.Contains("fcl_")) score++;
                }
                if (score > bestScore) { bestScore = score; best = smr; }
            }
            return best;
        }

        private int FindBS(params string[] candidates)
        {
            if (_mesh == null) return -1;
            for (int i = 0; i < _mesh.blendShapeCount; i++)
            {
                string ln = _mesh.GetBlendShapeName(i).ToLowerInvariant();
                foreach (var c in candidates)
                {
                    string lc = c.ToLowerInvariant();
                    if (ln.EndsWith(lc) || ln.Contains(lc)) return i;
                }
            }
            return -1;
        }

        private void CacheBlendshapes()
        {
            _bsA = FindBS("Fcl_MTH_A", "viseme_aa", "mouth_a", "_aa");
            _bsI = FindBS("Fcl_MTH_I", "viseme_ih", "mouth_i", "_ih");
            _bsU = FindBS("Fcl_MTH_U", "viseme_ou", "mouth_u", "_ou");
            _bsE = FindBS("Fcl_MTH_E", "viseme_ee", "mouth_e", "_ee");
            _bsO = FindBS("Fcl_MTH_O", "viseme_oh", "mouth_o", "_oh");
            _bsBlink = FindBS("Fcl_EYE_Close", "blink", "eyeblink", "eye_close");
            _emotion["joy"] = FindBS("Fcl_ALL_Joy", "happy", "joy");
            _emotion["sad"] = FindBS("Fcl_ALL_Sorrow", "sad", "sorrow");
            _emotion["angry"] = FindBS("Fcl_ALL_Angry", "angry");
            _emotion["surprised"] = FindBS("Fcl_ALL_Surprised", "surprised");
            _emotion["fun"] = FindBS("Fcl_ALL_Fun", "fun");
        }

        private void SetBS(int idx, float weight)
        {
            if (idx < 0 || faceRenderer == null) return;
            faceRenderer.SetBlendShapeWeight(idx, Mathf.Clamp(weight, 0f, 100f));
        }

        /// <summary>Apply an emotion expression (clears the others). tag = joy/neutral/sad/angry/surprised/fun.</summary>
public void SetExpression(string emotion, float weight = 28f)
        {
            foreach (var kv in _emotion) SetBS(kv.Value, 0f);
            if (string.IsNullOrEmpty(emotion)) return;
            string e = emotion.ToLowerInvariant();
            if (e == "neutral") return;
            if (_emotion.TryGetValue(e, out int idx)) SetBS(idx, weight);
        }

public void SetTalking(bool talking) => _talking = talking;


        private void Update()
        {
            UpdateLipSync();
            UpdateBlink();
        }

        private void UpdateLipSync()
        {
            float target = 0f;
            if (voiceSource != null && voiceSource.isPlaying)
            {
                voiceSource.GetOutputData(_samples, 0);
                float sum = 0f;
                for (int i = 0; i < _samples.Length; i++) sum += _samples[i] * _samples[i];
                float rms = Mathf.Sqrt(sum / _samples.Length);
                target = Mathf.Clamp(rms * mouthGain, 0f, maxMouth);
            }
            _mouth = Mathf.Lerp(_mouth, target, Time.deltaTime * mouthSmooth);
            SetBS(_bsA, _mouth);
            SetBS(_bsO, _mouth * 0.35f);
            SetBS(_bsI, _mouth * 0.15f);
        }

        private void UpdateBlink()
        {
            if (_bsBlink < 0) return;
            if (_blinkT >= 0f)
            {
                _blinkT += Time.deltaTime;
                float half = Mathf.Max(0.01f, blinkDuration * 0.5f);
                float w = _blinkT < half ? (_blinkT / half) : 1f - ((_blinkT - half) / half);
                SetBS(_bsBlink, Mathf.Clamp01(w) * 100f);
                if (_blinkT >= blinkDuration)
                {
                    _blinkT = -1f; SetBS(_bsBlink, 0f);
                    _nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
                }
            }
            else if (Time.time >= _nextBlink)
            {
                _blinkT = 0f;
            }
        }

private void LateUpdate()
        {
            if (headBone == null || !_hasHeadBase) return;
            Quaternion rot = _headBase;
            if (idleMotion)
            {
                float t = Time.time * swaySpeed;
                float yaw   = (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f * swayAmount;
                float pitch = (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * swayAmount;
                rot = rot * Quaternion.Euler(pitch, yaw, 0f);
            }
            if (_talking && nodAmountDeg > 0f)
            {
                float nod = Mathf.Sin(Time.time * nodSpeed * Mathf.PI * 2f) * nodAmountDeg;
                rot = rot * Quaternion.Euler(nod, 0f, 0f);
            }
            if (lookAt && lookAtTarget != null)
            {
                Vector3 dir = lookAtTarget.position - headBone.position;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    Quaternion world = Quaternion.LookRotation(dir, Vector3.up);
                    Quaternion local = (headBone.parent != null ? Quaternion.Inverse(headBone.parent.rotation) : Quaternion.identity) * world;
                    Quaternion clamped = Quaternion.RotateTowards(rot, local, maxLookAngle);
                    rot = Quaternion.Slerp(rot, clamped, lookAtWeight);
                }
            }
            headBone.localRotation = rot;
        }
    }
}
