using UnityEngine;

namespace Alufei
{
    public class WheelTurn : MonoBehaviour
    {
        void Update() => transform.Rotate(0, 0, 8 * Time.deltaTime, Space.Self);
    }
}
