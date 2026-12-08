using System;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>The current swim-through objective in the tutorial, spasm race or sensor route.</summary>
    public sealed class Bvr2Gate : MonoBehaviour
    {
        public Renderer ring, inner;
        public float radius = 1.7f;
        public float s;
        public bool passed, isNext;
        public event Action<Bvr2Gate> OnPassed;
        Vector3 lastHead;
        bool resetAfterPause;
        MaterialPropertyBlock mpb;

        void Awake() { mpb = new MaterialPropertyBlock(); }

        public void Open(Bvr2Game game, float plannedS, float offset, float angle)
        {
            passed = false;
            resetAfterPause = false;
            Place(game, Mathf.Max(plannedS, game.PlayerS + 8f), offset, angle);
            isNext = true;
            gameObject.SetActive(true);
        }

        public void RecoverIfMissed(Bvr2Game game, float distanceAhead, float offset, float angle)
        {
            if (isNext && game.PlayerS > s + 6f && s < game.vessel.Length - 6f)
                Place(game, game.PlayerS + distanceAhead, offset, angle);
        }

        void Place(Bvr2Game game, float distance, float offset, float angle)
        {
            var vessel = game.vessel;
            s = Mathf.Clamp(distance, 0f, vessel.Length - 6f);
            vessel.Frame(s, out _, out var tangent, out var normal, out _);
            transform.SetPositionAndRotation(vessel.PointAt(s, offset, angle), Quaternion.LookRotation(tangent, normal));
            transform.localScale = Vector3.one * radius;
            lastHead = game.Head;
        }

        void OnDisable() { isNext = false; }

        public void ForcePass()
        {
            if (!isNext || passed || !isActiveAndEnabled) return;
            passed = true;
            gameObject.SetActive(false);
            OnPassed?.Invoke(this);
        }

        public void Track(Vector3 head)
        {
            if (!isNext || passed || !isActiveAndEnabled) return;
            if (Bvr2Pause.Active)
            {
                resetAfterPause = true;
                return;
            }
            if (resetAfterPause)
            {
                lastHead = head;
                resetAfterPause = false;
                return;
            }
            var from = transform.InverseTransformPoint(lastHead);
            var to = transform.InverseTransformPoint(head);
            lastHead = head;
            if ((from.z < 0f && to.z >= 0f) || (from.z > 0f && to.z <= 0f))
            {
                var crossing = Vector3.Lerp(from, to, from.z / (from.z - to.z));
                if (crossing.x * crossing.x + crossing.y * crossing.y <= 1.05f * 1.05f) ForcePass();
            }
        }

        void Update()
        {
            float pulse = Mathf.Sin(Time.time * 6f);
            Color c = Bvr2Style.Knowledge;
            c.a = 0.75f + 0.25f * pulse;
            mpb.SetColor("_Color", c);
            if (ring) ring.SetPropertyBlock(mpb);
            if (inner) { var ci = c; ci.a *= 0.18f; mpb.SetColor("_Color", ci); inner.SetPropertyBlock(mpb); }
        }
    }
}
