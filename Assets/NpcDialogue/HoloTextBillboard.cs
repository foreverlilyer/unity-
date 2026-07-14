using UnityEngine;

namespace NpcDialogue
{
    [DefaultExecutionOrder(20000)]
    public class HoloTextBillboard : MonoBehaviour
    {
        public Camera targetCamera;
        public bool keepUpright = true;

        private void LateUpdate()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            Vector3 dir = transform.position - targetCamera.transform.position;
            if (keepUpright) dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;

            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }
}
