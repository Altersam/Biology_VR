using System;
using System.Collections.Generic;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>
    /// «Тир антител» (chapter 5, 09.11): the BioTool in the right hand becomes an antibody blaster. The trigger fires
    /// bolts of antibodies (hold = auto-fire); a bolt neutralises an ordinary virion on hit. Armoured "hedgehogs"
    /// shrug ordinary antibodies off — the bolt ricochets with a clang, but every ricochet helps the scanner read the
    /// spikes (the key, <see cref="OnGlance"/>). After the key is found (<see cref="specific"/>) the bolts are gold
    /// and take hedgehogs too. A laser sight and a soft aim assist keep it readable in VR; muzzle flash, recoil,
    /// tracers, impact rings, haptics and sounds make each shot felt.
    /// </summary>
    public sealed class Bvr2Blaster : MonoBehaviour
    {
        public Bvr2Rig rig; public Bvr2Input input; public Bvr2Immune immune; public Bvr2Fx fx; public Bvr2Audio audioDirector;
        public Transform tip, model;
        public Mesh boltMesh, quadMesh; public Material glowMaterial, trailMaterial;
        public float boltSpeed = 32f, boltLife = 1.1f, fireInterval = 0.17f, assistCone = 6f, assistTurn = 160f, range = 40f;
        public bool active, specific, autoplay;
        public int Shots { get; private set; }
        public int Hits { get; private set; }
        public int Ricochets { get; private set; }
        public event Action<Bvr2Virus> OnHit, OnGlance;
        public static readonly Color BoltColor = new Color(0.5f, 0.95f, 1f), SpecificColor = new Color(1f, 0.82f, 0.3f);

        sealed class Bolt { public Transform t; public Renderer r; public TrailRenderer trail; public Vector3 v; public float life; public Bvr2Virus target; public bool bounced; }
        readonly List<Bolt> bolts = new List<Bolt>();
        Transform root, flash, dotT; Renderer flashR, dotR; LineRenderer sight; MaterialPropertyBlock mpb;
        float cool, flashT, recoil; Vector3 modelRest; bool restSaved;

        void Awake() { mpb = new MaterialPropertyBlock(); }

        public void SetActive(bool on)
        {
            if (on == active) return;
            active = on; Build();
            root.gameObject.SetActive(on);
            if (!on) foreach (var b in bolts) { b.life = 0; b.t.gameObject.SetActive(false); }
            if (on) { Shots = Hits = Ricochets = 0; }
        }

        void Build()
        {
            if (root) return;
            root = new GameObject("Blaster FX").transform; root.SetParent(transform, false);
            flash = new GameObject("Muzzle Flash").transform; flash.SetParent(root, false);
            flash.gameObject.AddComponent<MeshFilter>().sharedMesh = quadMesh; flashR = flash.gameObject.AddComponent<MeshRenderer>(); flashR.sharedMaterial = glowMaterial; flashR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dotT = new GameObject("Sight Dot").transform; dotT.SetParent(root, false);
            dotT.gameObject.AddComponent<MeshFilter>().sharedMesh = boltMesh; dotR = dotT.gameObject.AddComponent<MeshRenderer>(); dotR.sharedMaterial = glowMaterial; dotR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var sg = new GameObject("Laser Sight"); sg.transform.SetParent(root, false);
            sight = sg.AddComponent<LineRenderer>(); sight.sharedMaterial = glowMaterial; sight.widthMultiplier = 0.0035f; sight.positionCount = 2; sight.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            root.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!active || !rig || !rig.rightHand) return;
            float dt = Time.deltaTime; if (Bvr2Pause.Active) return;
            var hand = rig.rightHand; Vector3 origin = tip ? tip.position : hand.position + hand.forward * 0.15f, dir = hand.forward;
            Color col = specific ? SpecificColor : BoltColor;
            // aim: the virion closest to the sight line (soft assist)
            Bvr2Virus aim = Pick(origin, dir, autoplay ? 180f : assistCone);
            if (autoplay && aim) dir = (aim.transform.position - origin).normalized; // tests: the autopilot turns the gun
            Vector3 end = aim ? aim.transform.position : origin + dir * 12f;
            sight.SetPosition(0, origin); sight.SetPosition(1, end);
            mpb.Clear(); mpb.SetColor("_Color", col * (aim ? 1.3f : 0.45f)); sight.SetPropertyBlock(mpb);
            dotT.position = end; dotT.localScale = Vector3.one * (aim ? 0.045f + 0.012f * Mathf.Sin(Time.time * 18f) : 0.02f);
            mpb.Clear(); mpb.SetColor("_Color", col * (aim ? 2.2f : 0.8f)); dotR.SetPropertyBlock(mpb);
            // fire
            cool -= dt;
            bool trigger = input && input.Tool;
            if (autoplay) trigger = aim != null;
            if (trigger && cool <= 0f) { Fire(origin, dir, aim, col); cool = fireInterval; }
            // muzzle flash and recoil
            flashT = Mathf.Max(0, flashT - dt * 14f);
            flash.position = origin + dir * 0.03f; flash.rotation = Quaternion.LookRotation(rig.head.transform.position - flash.position) * Quaternion.Euler(0, 0, Time.frameCount * 37f);
            flash.localScale = Vector3.one * (0.01f + 0.07f * flashT); // quad is 2×2
            mpb.Clear(); mpb.SetColor("_Color", Color.Lerp(col, Color.white, 0.6f) * 3f * flashT); flashR.SetPropertyBlock(mpb);
            flash.gameObject.SetActive(flashT > 0.01f);
            if (model)
            {
                if (!restSaved) { modelRest = model.localPosition; restSaved = true; }
                recoil = Mathf.MoveTowards(recoil, 0f, dt * 0.6f);
                model.localPosition = modelRest - Vector3.forward * recoil;
            }
            UpdateBolts(dt);
        }

        Bvr2Virus Pick(Vector3 origin, Vector3 dir, float cone)
        {
            Bvr2Virus best = null; float bestA = cone;
            foreach (var v in immune.viruses)
            {
                if (!v || !v.gameObject.activeSelf || !v.Alive || v.debris || v.Engulfer) continue;
                if (v.Neutralized && !v.armored) continue;
                if (autoplay && v.WallFocus && v.armored) continue;
                Vector3 to = v.transform.position - origin; float d = to.magnitude; if (d > range || d < 0.3f) continue;
                float a = Vector3.Angle(dir, to) - Mathf.Atan2(v.TargetRadius * 0.5f, d) * Mathf.Rad2Deg;
                if (autoplay && v.WallFocus && !v.armored) return v;
                if (a < bestA) { bestA = a; best = v; }
            }
            return best;
        }

        void Fire(Vector3 origin, Vector3 dir, Bvr2Virus aim, Color col)
        {
            Shots++;
            var b = GetBolt();
            b.t.position = origin; b.v = dir * boltSpeed; b.life = boltLife; b.target = aim; b.bounced = false;
            b.t.rotation = Quaternion.LookRotation(dir);
            mpb.Clear(); mpb.SetColor("_Color", col * 2.2f); b.r.SetPropertyBlock(mpb);
            if (b.trail)
            {
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(col, 0), new GradientColorKey(col, 1) }, new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
                b.trail.colorGradient = g; b.trail.Clear(); b.trail.emitting = true;
            }
            b.t.gameObject.SetActive(true);
            flashT = 1f; recoil = 0.035f;
            fx?.Burst(origin + dir * 0.05f, col, 6, 1.4f, 0.025f, 0.18f, dir * 3f);
            audioDirector?.Play("BVR2_Shot", 0.6f, UnityEngine.Random.Range(0.93f, 1.07f) * (specific ? 0.9f : 1f));
            Bvr2Haptics.Pulse(false, 0.35f, 0.04f);
        }

        Bolt GetBolt()
        {
            foreach (var x in bolts) if (x.life <= 0) return x;
            var go = new GameObject("Antibody Bolt"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = boltMesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = glowMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localScale = new Vector3(0.02f, 0.02f, 0.11f); // unit-radius sphere → a 4 cm × 22 cm bolt
            TrailRenderer tr = null;
            if (trailMaterial)
            {
                tr = go.AddComponent<TrailRenderer>(); tr.sharedMaterial = trailMaterial; tr.time = 0.12f; tr.minVertexDistance = 0.05f; tr.widthMultiplier = 0.045f;
                tr.widthCurve = AnimationCurve.EaseInOut(0, 1, 1, 0); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var b = new Bolt { t = go.transform, r = r, trail = tr }; bolts.Add(b); return b;
        }

        void UpdateBolts(float dt)
        {
            foreach (var b in bolts)
            {
                if (b.life <= 0) continue;
                b.life -= dt;
                // soft homing toward the aimed virion
                if (b.target && b.target.Alive && !b.bounced)
                {
                    Vector3 want = (b.target.transform.position - b.t.position).normalized * boltSpeed;
                    b.v = Vector3.RotateTowards(b.v, want, assistTurn * Mathf.Deg2Rad * dt, 0f);
                }
                Vector3 p0 = b.t.position, p1 = p0 + b.v * dt;
                Bvr2Virus hit = null; float best = float.MaxValue;
                foreach (var v in immune.viruses)
                {
                    if (!v || !v.gameObject.activeSelf || !v.Alive || v.debris || v.Engulfer) continue;
                    float r = v.TargetRadius * 0.55f + 0.06f;
                    float d = DistanceToSegment(v.transform.position, p0, p1);
                    if (d < r) { float along = Vector3.Distance(p0, v.transform.position); if (along < best) { best = along; hit = v; } }
                }
                if (hit) { Impact(b, hit); continue; }
                b.t.position = p1; if (b.v.sqrMagnitude > 1e-4f) b.t.rotation = Quaternion.LookRotation(b.v);
                if (b.life <= 0) { if (b.trail) b.trail.emitting = false; b.t.gameObject.SetActive(false); }
            }
        }

        void Impact(Bolt b, Bvr2Virus v)
        {
            Vector3 p = v.transform.position;
            if (v.armored && !specific)
            {
                // ordinary antibodies slide off the armour: a ricochet (that teaches the scanner the spikes)
                Ricochets++;
                Vector3 n = (b.t.position - p).normalized; if (n.sqrMagnitude < 0.5f) n = -b.v.normalized;
                b.v = Vector3.Reflect(b.v, n) * 0.6f + UnityEngine.Random.insideUnitSphere * 4f; b.bounced = true; b.life = Mathf.Min(b.life, 0.35f);
                b.t.position = p + n * (v.TargetRadius * 0.6f + 0.08f);
                fx?.Burst(b.t.position, new Color(1f, 0.85f, 0.4f), 12, 2.8f, 0.03f, 0.3f, n * 2f);
                audioDirector?.Play("BVR2_Clang", 0.65f, UnityEngine.Random.Range(1.05f, 1.25f));
                OnGlance?.Invoke(v); // (not immune.Glance: that one is the antibody spray's, with its own line)
                return;
            }
            Hits++;
            b.life = 0; if (b.trail) b.trail.emitting = false; b.t.gameObject.SetActive(false);
            Color col = specific ? SpecificColor : BoltColor;
            if (specific || v.armored) v.Neutralize();
            v.Kill(true);
            fx?.Burst(p, col, 20, 2.6f, 0.05f, 0.45f);
            fx?.Shock(p, (rig.head.transform.position - p).normalized, col, 0.05f, 0.7f, 0.28f);
            audioDirector?.Play("BVR2_Pop", 0.8f, UnityEngine.Random.Range(0.9f, 1.15f));
            Bvr2Haptics.Pulse(false, 0.5f, 0.05f);
            OnHit?.Invoke(v);
        }

        internal static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; float l = ab.sqrMagnitude;
            if (l < 1e-8f) return Vector3.Distance(p, a);
            float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l);
            return Vector3.Distance(p, a + ab * k);
        }

        public string StatusLine => $"blaster {(active ? "on" : "off")} · shots {Shots} · hits {Hits} · ricochets {Ricochets} · specific {specific}";
    }
}
