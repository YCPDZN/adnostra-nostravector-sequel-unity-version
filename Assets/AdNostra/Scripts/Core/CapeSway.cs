using UnityEngine;

namespace AdNostra
{
    // A cloth cape's chain of bones (Appearance.Cape): it hangs at rest, lifts behind as the wearer moves forward (and
    // as they fall), and flutters a little all the time, more at speed. It runs after the body's animation.
    public class CapeSway : MonoBehaviour
    {
        public Transform[] bones;
        public Transform body;   // the wearer's root: its forward is theirs
        Vector3 last; bool started; float lift, flutter, seed;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || bones == null) return;
            var p = transform.position;
            if (!started) { last = p; started = true; seed = Random.value * 10; }
            var vel = (p - last) / dt; last = p;
            if (vel.sqrMagnitude > 900) vel = Vector3.zero;   // a teleport (a tram, a beacon), not a run
            float flat = new Vector2(vel.x, vel.z).magnitude;
            float fwd = body ? Mathf.Max(0, Vector3.Dot(vel, body.forward)) : flat;
            float speed = fwd + 0.35f * flat;
            float want = Mathf.Clamp(speed * 6.5f, 0, 62) + Mathf.Clamp(-vel.y * 4, -8, 25);
            lift = Mathf.Lerp(lift, want, 1 - Mathf.Exp(-dt * 4));
            flutter += dt * (1.2f + speed * 0.6f);
            for (int i = 0; i < bones.Length; i++)
            {
                if (!bones[i]) continue;
                float share = i == 0 ? 0.45f : 0.55f / Mathf.Max(1, bones.Length - 1);
                float fl = Mathf.Sin(flutter * 2.1f + seed - i * 0.9f) * (1.5f + speed * 1.1f) * (0.4f + 0.3f * i);
                float side = Mathf.Sin(flutter * 1.3f + seed + i) * (1 + speed * 0.4f);
                bones[i].localRotation = Quaternion.Euler(lift * share + fl, 0, side);
            }
        }
    }
}
