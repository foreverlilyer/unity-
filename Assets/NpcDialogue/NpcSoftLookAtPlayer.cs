using UnityEngine;

namespace NpcDialogue
{
    [DefaultExecutionOrder(16000)]
    public class NpcSoftLookAtPlayer : MonoBehaviour
    {
        public Transform target;
        public float activeDistance = 5.0f;
        [Range(0f, 30f)] public float maxYaw = 18f;
        [Range(0f, 15f)] public float maxPitch = 7f;
        [Range(0f, 1f)] public float weight = 0.42f;
        public float blendSpeed = 4.5f;
        public Vector3 targetOffset = new Vector3(0f, 0.25f, 0f);

        private Animator _animator;
        private Transform _head;
        private float _currentWeight;

        private void Start()
        {
            _animator = GetComponent<Animator>();
            if (_animator != null && _animator.isHuman) _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (target == null && Camera.main != null) target = Camera.main.transform;
        }

        private void LateUpdate()
        {
            if (_head == null || target == null) return;
            float dist = Vector3.Distance(target.position, transform.position);
            float desiredWeight = dist <= activeDistance ? weight : 0f;
            _currentWeight = Mathf.MoveTowards(_currentWeight, desiredWeight, blendSpeed * Time.deltaTime);
            if (_currentWeight <= 0.001f) return;

            Vector3 toTarget = (target.position + targetOffset) - _head.position;
            if (toTarget.sqrMagnitude < 0.0001f) return;

            float yaw = Vector3.SignedAngle(transform.forward, Vector3.ProjectOnPlane(toTarget, Vector3.up), Vector3.up);
            yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
            float pitch = Mathf.Clamp(-toTarget.normalized.y * maxPitch, -maxPitch, maxPitch);
            _head.localRotation = _head.localRotation * Quaternion.Euler(pitch, yaw * _currentWeight, 0f);
        }
    }
}
