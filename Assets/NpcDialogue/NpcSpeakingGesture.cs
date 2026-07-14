using UnityEngine;

namespace NpcDialogue
{
    /// <summary>Adds subtle conversational gestures only while the NPC voice AudioSource is playing.</summary>
    [DefaultExecutionOrder(15000)]
    public class NpcSpeakingGesture : MonoBehaviour
    {
        public AudioSource voiceSource;

        [Header("Blend")]
        [Range(1f, 12f)] public float fadeInSpeed = 5f;
        [Range(1f, 12f)] public float fadeOutSpeed = 6f;

        [Header("Gesture strength (degrees)")]
        [Range(0f, 5f)] public float headNod = 1.8f;
        [Range(0f, 5f)] public float bodySway = 1.25f;
        [Range(0f, 5f)] public float shoulderMotion = 1.4f;
        [Range(0f, 5f)] public float armMotion = 1.6f;

        private Animator _animator;
        private Transform _head, _chest, _upperChest;
        private Transform _leftShoulder, _rightShoulder;
        private Transform _leftUpperArm, _rightUpperArm;
        private float _weight;
        private float _phase;
        private bool _wasSpeaking;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            if (_animator == null || !_animator.isHuman) { enabled = false; return; }
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            _upperChest = _animator.GetBoneTransform(HumanBodyBones.UpperChest);
            _leftShoulder = _animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
            _rightShoulder = _animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        }

        private void Update()
        {
            bool speaking = voiceSource != null && voiceSource.isPlaying;
            if (speaking && !_wasSpeaking) _phase = Random.Range(0f, 10f);
            _wasSpeaking = speaking;
            float speed = speaking ? fadeInSpeed : fadeOutSpeed;
            _weight = Mathf.MoveTowards(_weight, speaking ? 1f : 0f, speed * Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (_weight <= 0.001f || _animator == null) return;

            float t = Time.time + _phase;
            float slow = Mathf.Sin(t * 1.35f);
            float slow2 = Mathf.Sin(t * 0.83f + 1.2f);
            float speechBeat = Mathf.Sin(t * 3.1f) * 0.55f + Mathf.Sin(t * 1.9f + 0.7f) * 0.45f;

            Apply(_head, new Vector3(speechBeat * headNod, slow2 * 0.25f * headNod, 0f));
            Transform torso = _upperChest != null ? _upperChest : _chest;
            Apply(torso, new Vector3(slow2 * 0.25f * bodySway, slow * bodySway, slow2 * 0.35f * bodySway));

            float shoulder = slow2 * shoulderMotion;
            Apply(_leftShoulder, new Vector3(0f, 0f, shoulder));
            Apply(_rightShoulder, new Vector3(0f, 0f, -shoulder));

            float arm = speechBeat * armMotion;
            Apply(_leftUpperArm, new Vector3(arm * 0.35f, 0f, arm));
            Apply(_rightUpperArm, new Vector3(arm * 0.35f, 0f, -arm));
        }

        private void Apply(Transform bone, Vector3 euler)
        {
            if (bone == null) return;
            bone.localRotation = bone.localRotation * Quaternion.Euler(euler * _weight);
        }
    }
}
