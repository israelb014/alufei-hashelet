using UnityEngine;

namespace Alufei
{
    public class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var c = Camera.main != null ? Camera.main : FindCam();
            if (c != null) transform.rotation = c.transform.rotation;
        }

        static Camera cached;
        static Camera FindCam()
        {
            if (cached == null || !cached.isActiveAndEnabled) cached = GameObject.Find("WorldCamera")?.GetComponent<Camera>();
            return cached;
        }
    }
}
