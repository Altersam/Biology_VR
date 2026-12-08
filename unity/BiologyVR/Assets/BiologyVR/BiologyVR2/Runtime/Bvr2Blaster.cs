using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BiologyVR.V2
{
    /// <summary>Chapter five. The scanner emits signal pulses and the BioTool fires antibodies.
    /// Both triggers can be held independently while swimming.</summary>
    public sealed class Bvr2Blaster : MonoBehaviour
    {
        public Bvr2Rig rig; public Bvr2Input input; public Bvr2Immune immune; public Bvr2Fx fx; public Bvr2Audio audioDirector;
        public Transform tip, model;
        public Mesh boltMesh, quadMesh; public Material glowMaterial, trailMaterial;
        public float boltSpeed = 32f, boltLife = 1.1f, fireInterval = 0.17f, assistCone = 6f, assistTurn = 160f, range = 40f;
        public bool active, specific, autoplay;
        public int LeftShots { get; private set; }
        public int RightShots { get; private set; }
        public int Shots => LeftShots + RightShots;
        public int Hits { get; private set; }
        public int ArmorHits { get; private set; }
        public const int WallHitsRequired = Bvr2WallCell.RequiredWallHits;
        public int WallHits { get; private set; }
        public Bvr2WallCell WallTarget { get; private set; }
        public bool AutoplayWallFirst { get; set; }
        public event Action<Bvr2Virus> OnHit, OnGlance;
        public event Action<Bvr2WallCell, int> OnWallHit;
        public static readonly Color BoltColor = new Color(0.5f, 0.95f, 1f), SpecificColor = new Color(1f, 0.82f, 0.3f);
        static readonly Color SignalColor = new Color(0.43f, 1f, 0.72f), ArmorColor = new Color(0.84f, 0.46f, 1f);

        sealed class Emitter
        {
            public bool left, waitForRelease;
            public Transform hand, muzzle, toolModel;
            public Vector3 rest;
            public LineRenderer sight;
            public Renderer dot;
            public float cooldown, recoil;
        }

        sealed class Bolt
        {
            public Transform t;
            public Renderer body;
            public TrailRenderer trail;
            public Emitter emitter;
            public Vector3 velocity;
            public float life;
            public Bvr2Virus target;
            public uint spawnNumber;
            public Bvr2WallCell cell;
        }

        Emitter left, right;
        Transform root;
        IReadOnlyList<Bvr2WallCell> combatCells;
        readonly List<Bolt> bolts = new List<Bolt>();
        MaterialPropertyBlock block;
        Gradient signalTrail, antibodyTrail, specificTrail;

        public void SetActive(bool on)
        {
            if (on == active) return;
            if (on && !root) Build();
            active = on;
            if (on)
            {
                LeftShots = RightShots = Hits = ArmorHits = WallHits = 0;
                ArmTriggers();
            }
            else
            {
                SetWallTarget(null);
                SetCombatCells(null);
                AutoplayWallFirst = false;
                ClearBolts();
                ResetEmitter(left); ResetEmitter(right);
            }
            root.gameObject.SetActive(on);
        }

        public void SetWallTarget(Bvr2WallCell cell)
        {
            if (WallTarget == cell) return;
            // Shots fired at a wave or another cell cannot carry over into a scan or a new objective.
            ClearBolts();
            WallTarget = cell;
            if (cell)
            {
                WallHits = cell.WallHits;
                if (active) ArmTriggers();
            }
        }

        public void SetCombatCells(IReadOnlyList<Bvr2WallCell> cells)
        {
            if (ReferenceEquals(combatCells, cells)) return;
            ClearBolts();
            combatCells = cells;
        }

        int WallCandidateCount => (combatCells?.Count ?? 0) + (WallTarget ? 1 : 0);

        Bvr2WallCell WallCandidate(int index)
        {
            if (combatCells == null || index == combatCells.Count) return WallTarget;
            var cell = combatCells[index];
            return cell != WallTarget ? cell : null;
        }

        void Build()
        {
            root = new GameObject("Combat projectiles").transform;
            // The component is on the right controller. Projectiles must remain in world space
            // when the player swims, turns, or pulls that controller back.
            root.SetParent(immune.transform, false);
            var scanner = Bvr2Game.Instance.scanner;
            block = new MaterialPropertyBlock();
            signalTrail = TrailGradient(SignalColor); antibodyTrail = TrailGradient(BoltColor); specificTrail = TrailGradient(SpecificColor);
            left = MakeEmitter(true, rig.leftHand, scanner.tip, scanner.transform);
            right = MakeEmitter(false, rig.rightHand, tip, model);
        }

        Emitter MakeEmitter(bool isLeft, Transform hand, Transform muzzle, Transform toolModel)
        {
            var reticle = new GameObject(isLeft ? "Signal sight" : "Antibody sight");
            reticle.transform.SetParent(root, false);
            var line = reticle.AddComponent<LineRenderer>();
            line.sharedMaterial = glowMaterial; line.positionCount = 2; line.useWorldSpace = true;
            line.startWidth = 0.0028f; line.endWidth = 0.005f; line.shadowCastingMode = ShadowCastingMode.Off;
            var dot = new GameObject("Sight dot");
            dot.transform.SetParent(root, false);
            dot.AddComponent<MeshFilter>().sharedMesh = boltMesh;
            var r = dot.AddComponent<MeshRenderer>(); r.sharedMaterial = glowMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
            return new Emitter { left = isLeft, hand = hand, muzzle = muzzle, toolModel = toolModel,
                rest = toolModel ? toolModel.localPosition : Vector3.zero, sight = line, dot = r };
        }

        static Gradient TrailGradient(Color color)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.4f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static void ResetEmitter(Emitter emitter)
        {
            if (emitter.toolModel) emitter.toolModel.localPosition = emitter.rest;
            emitter.cooldown = emitter.recoil = 0f;
        }

        void Update()
        {
            if (!active || Bvr2Pause.Active) return;
            var game = Bvr2Game.Instance;
            if (input.Captured || game.KnowledgeBusy || (game.question && game.question.Showing))
            {
                ClearBolts();
                left.waitForRelease = right.waitForRelease = true;
                left.sight.enabled = right.sight.enabled = left.dot.enabled = right.dot.enabled = false;
                return;
            }
            float dt = Time.deltaTime;
            UpdateEmitter(left, input.Scan, dt);
            UpdateEmitter(right, input.Tool, dt);
            UpdateBolts(dt);
        }

        void ArmTriggers()
        {
            // Menus mask gameplay input after reading the raw triggers. A held confirm or
            // scan must not become the first shot of the next phase.
            bool maskedHold = input.UiTriggerHeld && (input.Captured || (!input.Scan && !input.Tool));
            left.waitForRelease = input.Scan || maskedHold;
            right.waitForRelease = input.Tool || maskedHold;
        }

        void UpdateEmitter(Emitter emitter, bool held, float dt)
        {
            Vector3 origin = emitter.muzzle ? emitter.muzzle.position : emitter.hand.position + emitter.hand.forward * 0.1f;
            // Desktop hands flank a single screen reticle. Select its target using the camera,
            // then send each projectile from its own actual muzzle. VR uses each controller ray.
            var aimFrom = rig.IsXR ? emitter.hand : rig.head.transform;
            Vector3 from = rig.IsXR ? origin : aimFrom.position;
            Vector3 direction = aimFrom.forward;
            float cone = autoplay ? 180f : assistCone;
            PickTargets(from, direction, cone, out var virus, out var cell);
            bool locked = virus || cell;
            Vector3 end = cell ? cell.MarkedAimPoint : virus ? virus.transform.position : from + direction * 12f;
            direction = (end - origin).normalized;
            Color color = emitter.left ? SignalColor : specific ? SpecificColor : BoltColor;
            emitter.sight.enabled = emitter.dot.enabled = true;
            emitter.sight.SetPosition(0, origin); emitter.sight.SetPosition(1, end);
            Tint(emitter.sight, color * (locked ? 0.75f : 0.25f));
            emitter.dot.transform.position = end;
            emitter.dot.transform.localScale = Vector3.one * (locked ? 0.045f : 0.018f);
            Tint(emitter.dot, color * (locked ? 2f : 0.7f));
            emitter.cooldown -= dt;
            if (!held) emitter.waitForRelease = false;
            if ((autoplay ? locked : held && !emitter.waitForRelease) && emitter.cooldown <= 0f)
            {
                Fire(emitter, origin, direction, virus, cell, color);
                emitter.cooldown = fireInterval;
            }
            if (emitter.toolModel)
            {
                emitter.recoil = Mathf.MoveTowards(emitter.recoil, 0f, dt * 0.38f);
                emitter.toolModel.localPosition = emitter.rest - Vector3.forward * emitter.recoil;
            }
        }

        float AimCost(Vector3 from, Vector3 dir, Vector3 at, float cone, float radius)
        {
            Vector3 to = at - from;
            float distance = to.magnitude;
            if (distance > range) return float.PositiveInfinity;
            float angle = Mathf.Max(0f, Vector3.Angle(dir, to) - Mathf.Atan2(radius, distance) * Mathf.Rad2Deg);
            return angle <= cone ? angle + distance * 0.015f : float.PositiveInfinity;
        }

        void PickTargets(Vector3 from, Vector3 dir, float cone, out Bvr2Virus virus, out Bvr2WallCell cell)
        {
            virus = null; cell = null;
            float virusCost = float.PositiveInfinity, wallCost = float.PositiveInfinity;
            if (combatCells != null || !WallTarget)
            {
                foreach (var v in immune.viruses)
                {
                    if (!v || !v.CanShoot) continue;
                    float cost = AimCost(from, dir, v.transform.position, cone, v.radius);
                    if (cost < virusCost) { virus = v; virusCost = cost; }
                }
            }
            for (int i = 0; i < WallCandidateCount; i++)
            {
                var c = WallCandidate(i);
                if (!c || !c.CanShootInCombat) continue;
                float cost = AimCost(from, dir, c.MarkedAimPoint, cone, 0.85f);
                if (float.IsPositiveInfinity(cost)) continue;
                if (autoplay && c == WallTarget) { cell = c; virus = null; return; }
                if (cost < wallCost) { cell = c; wallCost = cost; }
            }
            if (!cell || !virus) return;
            if (autoplay ? AutoplayWallFirst : wallCost < virusCost) virus = null;
            else cell = null;
        }

        void Tint(Renderer renderer, Color color)
        {
            block.Clear(); block.SetColor("_Color", color); renderer.SetPropertyBlock(block);
        }

        void Fire(Emitter emitter, Vector3 origin, Vector3 dir, Bvr2Virus aim, Bvr2WallCell cell, Color color)
        {
            if (emitter.left) LeftShots++; else RightShots++;
            var b = GetBolt();
            b.emitter = emitter; b.target = aim; b.spawnNumber = aim ? aim.SpawnNumber : 0; b.cell = cell;
            b.velocity = dir * boltSpeed; b.life = Mathf.Max(boltLife, range / boltSpeed + 0.06f);
            b.t.SetPositionAndRotation(origin, Quaternion.LookRotation(dir));
            b.t.localScale = emitter.left ? new Vector3(0.035f, 0.035f, 0.105f) : new Vector3(0.026f, 0.026f, 0.15f);
            Tint(b.body, color * 2.4f);
            b.t.gameObject.SetActive(true);
            if (b.trail)
            {
                b.trail.colorGradient = emitter.left ? signalTrail : specific ? specificTrail : antibodyTrail;
                b.trail.Clear(); b.trail.emitting = true;
            }
            emitter.recoil = 0.024f;
            Vector3 muzzle = origin + dir * 0.07f;
            fx?.Burst(muzzle, color, 5, 0.72f, 0.021f, 0.11f, dir * 1.8f);
            fx?.Shock(muzzle, dir, color, 0.025f, emitter.left ? 0.11f : 0.082f, 0.12f);
            audioDirector?.CombatShot(emitter.left);
            Bvr2Haptics.Pulse(emitter.left, 0.19f, 0.025f);
        }

        Bolt GetBolt()
        {
            foreach (var b in bolts) if (b.life <= 0) return b;
            var go = new GameObject("Combat pulse"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = boltMesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = glowMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
            TrailRenderer trail = null;
            if (trailMaterial)
            {
                trail = go.AddComponent<TrailRenderer>(); trail.sharedMaterial = trailMaterial;
                trail.time = 0.11f; trail.minVertexDistance = 0.04f; trail.widthMultiplier = 0.048f;
                trail.widthCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 0f);
                trail.shadowCastingMode = ShadowCastingMode.Off;
            }
            var bolt = new Bolt { t = go.transform, body = r, trail = trail }; bolts.Add(bolt);
            return bolt;
        }

        void ClearBolts()
        {
            foreach (var bolt in bolts) if (bolt.life > 0) Retire(bolt);
        }

        static void Retire(Bolt bolt)
        {
            bolt.life = 0;
            if (bolt.trail) { bolt.trail.emitting = false; bolt.trail.Clear(); }
            bolt.t.gameObject.SetActive(false);
        }

        void UpdateBolts(float dt)
        {
            foreach (var b in bolts)
            {
                if (b.life <= 0) continue;
                float step = Mathf.Min(b.life, dt);
                Vector3 p = b.t.position;
                bool tracking = b.target && b.target.SpawnNumber == b.spawnNumber && b.target.CanShoot;
                bool wallAim = b.cell && b.cell.CanShootInCombat;
                if (tracking || wallAim)
                {
                    Vector3 dest = wallAim ? b.cell.MarkedAimPoint : b.target.transform.position;
                    b.velocity = Vector3.RotateTowards(b.velocity, (dest - p).normalized * boltSpeed, assistTurn * Mathf.Deg2Rad * step, 0f);
                }
                Vector3 end = p + b.velocity * step;
                Bvr2Virus closestVirus = null; Bvr2WallCell closestCell = null;
                float first = float.PositiveInfinity;
                if (combatCells != null || !WallTarget)
                {
                    foreach (var v in immune.viruses)
                    {
                        if (!v || !v.CanShoot) continue;
                        if (SegmentHit(p, end, v.transform.position, v.radius + 0.04f, out float fraction) && fraction < first)
                        { first = fraction; closestVirus = v; }
                    }
                }
                float length = Vector3.Distance(p, end);
                if (length > 0.0001f)
                {
                    var ray = new Ray(p, (end - p) / length);
                    for (int i = 0; i < WallCandidateCount; i++)
                    {
                        var c = WallCandidate(i);
                        if (!c || !c.CanShootInCombat) continue;
                        float fraction = c.ShotIntersection(p, end, ray, length);
                        if (fraction < first) { first = fraction; closestCell = c; }
                    }
                }
                if (closestCell)
                {
                    Retire(b);
                    var color = closestCell.HitsRequired == WallHitsRequired ? ArmorColor : Bvr2Style.Good;
                    if (closestCell.TakeCombatShot())
                    {
                        WallHits = closestCell.WallHits;
                        ImpactFx(b, Vector3.Lerp(p, end, first), color, !closestCell.InfectedAlive);
                        OnWallHit?.Invoke(closestCell, WallHits);
                    }
                    continue;
                }
                if (closestVirus)
                {
                    Retire(b);
                    closestVirus.TakeShot();
                    if (closestVirus.PlayerDefeated) Hits++; else ArmorHits++;
                    Color color = closestVirus.armored ? ArmorColor : Bvr2Style.Good;
                    ImpactFx(b, closestVirus.PlayerDefeated ? closestVirus.transform.position : Vector3.Lerp(p, end, first), color, closestVirus.PlayerDefeated);
                    if (closestVirus.PlayerDefeated) OnHit?.Invoke(closestVirus); else OnGlance?.Invoke(closestVirus);
                    continue;
                }
                b.life -= step;
                if (b.life <= 0f) Retire(b);
                else b.t.SetPositionAndRotation(end, Quaternion.LookRotation(b.velocity));
            }
        }

        void ImpactFx(Bolt bolt, Vector3 point, Color color, bool destroyed)
        {
            Vector3 outward = -bolt.velocity.normalized;
            fx?.Burst(point, color, destroyed ? 21 : 8, destroyed ? 2.1f : 1.1f, destroyed ? 0.067f : 0.04f, destroyed ? 0.38f : 0.19f);
            fx?.Shock(point, outward, color, 0.08f, destroyed ? 0.95f : 0.46f, destroyed ? 0.31f : 0.18f);
            if (destroyed) fx?.Burst(point, Color.white, 7, 0.9f, 0.045f, 0.21f);
            audioDirector?.CombatImpact(point, destroyed);
            Bvr2Haptics.Pulse(bolt.emitter.left, destroyed ? 0.37f : 0.21f, 0.04f);
        }

        // First intersection on a swept segment, expressed as a fraction of that segment.
        internal static bool SegmentHit(Vector3 a, Vector3 b, Vector3 center, float radius, out float fraction)
        {
            fraction = 0;
            Vector3 offset = a - center;
            float c = offset.sqrMagnitude - radius * radius;
            if (c <= 0f) return true;
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude, dot = Vector3.Dot(offset, ab);
            if (dot >= 0f || len2 < 1e-8f) return false;
            float discriminant = dot * dot - len2 * c;
            if (discriminant < 0f) return false;
            fraction = (-dot - Mathf.Sqrt(discriminant)) / len2;
            return fraction <= 1f;
        }

        internal static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            return ab.sqrMagnitude < 1e-8f ? Vector3.Distance(p, a) :
                Vector3.Distance(p, a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude));
        }

        public string StatusLine => $"blaster {(active ? "on" : "off")} · left {LeftShots} · right {RightShots} · defeated {Hits} · armor hits {ArmorHits} · wall {WallHits}/{WallHitsRequired}";
    }
}
