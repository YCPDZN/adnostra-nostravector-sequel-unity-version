using UnityEngine;

namespace AdNostra
{
    // spins a transform (orbs, beacon flames, drone rings)
    public class Spin : MonoBehaviour
    {
        public Vector3 speed;
        void Update() { transform.Rotate(speed * Time.deltaTime, Space.Self); }
    }
}
