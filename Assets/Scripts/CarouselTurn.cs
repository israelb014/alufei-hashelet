using UnityEngine;

namespace Alufei
{
    public class CarouselTurn : MonoBehaviour
    {
        public Transform[] ponies;
        void Update()
        {
            transform.Rotate(0, 18 * Time.deltaTime, 0);
            for (int i = 0; i < ponies.Length; i++)
            {
                var p = ponies[i].localPosition;
                ponies[i].localPosition = new Vector3(p.x, 1.8f + Mathf.Sin(Time.time * 2 + i * 1.1f) * .35f, p.z);
            }
        }
    }
}
