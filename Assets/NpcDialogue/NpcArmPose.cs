using UnityEngine;

namespace NpcDialogue
{
    /// <summary>
    /// LateUpdate 每帧把上臂/小臂朝向目标方向，覆盖 Animator 绑定姿势。
    /// 挂在带 Humanoid Animator 的角色根物体上。
    /// </summary>
    [DefaultExecutionOrder(20000)]
    public class NpcArmPose : MonoBehaviour
    {
        [Header("上臂目标方向（世界空间，自动归一化）")]
        public Vector3 leftUpperDir  = new Vector3( 0.38f, -1f, 0.0f);
        public Vector3 rightUpperDir = new Vector3(-0.38f, -1f, 0.0f);

        [Header("小臂目标方向")]
        public Vector3 leftLowerDir  = new Vector3( 0.20f, -1f, 0.0f);
        public Vector3 rightLowerDir = new Vector3(-0.20f, -1f, 0.0f);

        private Animator _anim;
        private Transform _lu, _ll, _lh;
        private Transform _ru, _rl, _rh;

        private void Start()
        {
            _anim = GetComponent<Animator>();
            if (_anim == null || !_anim.isHuman) { enabled = false; return; }
            _lu = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _ll = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _lh = _anim.GetBoneTransform(HumanBodyBones.LeftHand);
            _ru = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rl = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rh = _anim.GetBoneTransform(HumanBodyBones.RightHand);
        }

        private void LateUpdate()
        {
            Aim(_lu, _ll, leftUpperDir);
            Aim(_ru, _rl, rightUpperDir);
            Aim(_ll, _lh, leftLowerDir);
            Aim(_rl, _rh, rightLowerDir);
        }

        private static void Aim(Transform bone, Transform child, Vector3 worldDir)
        {
            if (bone == null || child == null) return;
            Vector3 cur = (child.position - bone.position);
            if (cur.sqrMagnitude < 1e-6f) return;
            bone.rotation = Quaternion.FromToRotation(cur.normalized, worldDir.normalized) * bone.rotation;
        }
    }
}
