using System;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>Anything in the world that the scanner can study (wall layers, features). Needs a collider.</summary>
    public sealed class Bvr2Scannable : MonoBehaviour
    {
        public string codexId;
        public string displayName;
        public float scanSeconds = 1.1f;
        public bool scannable = true;
        public Renderer highlight;
        public event Action OnScanned;
        public void Fire() => OnScanned?.Invoke();

        /// <summary>Everything scannable that is active right now (the scanner's aim assist looks through it).</summary>
        public static readonly System.Collections.Generic.List<Bvr2Scannable> Active = new System.Collections.Generic.List<Bvr2Scannable>();
        Collider col;
        public Collider Col => col ? col : (col = GetComponentInChildren<Collider>());
        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() { Active.Remove(this); }
    }
}
