using UnityEngine;

namespace Alufei
{
    public class YBillboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var c = GameObject.Find("WorldCamera");
            if (c == null) return;
            var d = transform.position - c.transform.position; d.y = 0;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
