using UnityEngine;

namespace Alufei
{
    /// Spins and bobs a collectable.
    public class Spin : MonoBehaviour
    {
        public float speed = 90, bob = .18f, phase;
        Vector3 basePos;
        void Start() { basePos = transform.localPosition; phase = Random.value * 6; }
        void Update()
        {
            transform.localRotation = Quaternion.Euler(0, Time.time * speed + phase * 30, 0);
            transform.localPosition = basePos + Vector3.up * Mathf.Sin(Time.time * 2.2f + phase) * bob;
        }
    }
}
