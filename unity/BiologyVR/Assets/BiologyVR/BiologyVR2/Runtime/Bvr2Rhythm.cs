using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BiologyVR.V2
{
    /// <summary>
    /// «Линия обороны» (chapter 3, reworked 09.11 after playtest: chasing virions while swimming was awkward).
    /// The player stands still, synchronised with a macrophage, facing upstream; the blood brings virions straight
    /// at them on the heartbeat (the heart is paced to the wave's tempo, so every thump is a note arriving).
    /// Each hand is a phagocyte (11.11: no pseudopod sticks any more — the cell itself strikes): cyan notes are hit
    /// with the left hand, pink with the right; gold notes are antibody-tagged (opsonised) — either hand, double points. An arrow asks for the swing
    /// direction (later waves). Red blood cells drift through the lanes too: do not hit them. A missed virion flies
    /// past and lands on the wall behind — infection and fever rise. Score, combo and a multiplier ×1/×2/×4/×8.
    /// Desktop: aim at a note and click (any colour, any direction) — the mode is for testing.
    /// </summary>
    public sealed class Bvr2Rhythm : MonoBehaviour
    {
        public enum Side { Left, Right, Any }
        public enum Swing { Any, Up, Down, Left, Right }
        public enum Kind { Virus, Gold, Cell }

        [Header("Links")]
        public Bvr2Rig rig; public Bvr2Input input; public Bvr2Organism organism; public Bvr2Fx fx; public Bvr2Audio audioDirector;
        public GameObject[] hideWhileActive = new GameObject[0];
        [Header("Looks")]
        public Mesh virusMesh, halfAMesh, halfBMesh, cellMesh, ringMesh, quadMesh, blobMesh;
        public Material virusMaterial, cellMaterial, glowMaterial, trailMaterial, blobMaterial;
        [Header("Feel")]
        public float spawnDistance = 16f, hitDistance = 0.62f, hitDistanceDesktop = 1.25f;
        public float laneWidth = 0.34f, rowHeight = 0.26f, rowBase = -0.3f, noteScale = 0.3f, hitRadius = 0.25f; // meshes have radius 1: a virion of 0.3 m with its spikes
        public float handRadius = 0.12f, minSwing = 0.9f, fastSwing = 2.4f, directionDot = 0.2f, missAfter = 0.38f;
        public int leadBeats = 4;
        public bool autoplay;

        public static readonly Color LeftColor = new Color(0.32f, 0.82f, 1f), RightColor = new Color(1f, 0.42f, 0.86f), GoldColor = new Color(1f, 0.84f, 0.32f);

        public bool Active { get; private set; }
        public float Clock { get; private set; }
        public float Bpm { get; private set; } = 72f;
        public float BeatLength => 60f / Mathf.Max(30f, Bpm);
        public int Score { get; private set; }
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Cuts { get; private set; }
        public int Precise { get; private set; }
        public int Misses { get; private set; }
        public int BadCuts { get; private set; }
        public int CellHits { get; private set; }
        public int VirusNotes { get; private set; }
        /// <summary>Notes still to be played or in flight.</summary>
        public int Pending => queue.Count + LiveCount;
        public int Multiplier => Combo >= 14 ? 8 : Combo >= 6 ? 4 : Combo >= 2 ? 2 : 1;
        public float Accuracy => VirusNotes > 0 ? Cuts / (float)VirusNotes : 1f;
        /// <summary>(cut well, by the left hand, fast swing).</summary>
        public event Action<bool, bool, bool> OnCut;
        public event Action OnMiss, OnCellHit;
        public event Action<int> OnComboMilestone;

        public struct Spec { public float beat; public int lane, row; public Side side; public Swing swing; public Kind kind; }

        sealed class Note
        {
            public Transform t, body, ring, arrow; public Renderer bodyR, ringR, arrowR, arrowR2; public MeshFilter bodyF;
            public Kind kind; public Side side; public Swing swing; public float hitTime, spin, missT; public Vector2 lane; public bool live, missed; public Vector3 spinAxis;
        }
        sealed class Shard { public Transform t; public Renderer r; public Vector3 v, w; public float life; }
        sealed class Blade
        {
            public bool left; public Transform root, blob, blade; public Renderer blobR, bladeR; public TrailRenderer trail;
            public Vector3 prevBase, prevTip, vel; public bool hasPrev; public float flash;
        }
        sealed class Popup { public RectTransform root; public Text text; public float age = 9f, life = 0.8f; public Vector3 vel; }

        readonly List<Spec> queue = new List<Spec>();
        readonly List<Note> notes = new List<Note>();
        readonly List<Shard> shards = new List<Shard>();
        readonly Popup[] popups = new Popup[6];
        readonly Blade[] blades = new Blade[2];
        Transform root, frame; LineRenderer frameLine; Text scoreText, multText; RectTransform board;
        Vector3 origin, fwd, right, up; float waveStart; int popupNext; MaterialPropertyBlock mpb; float lastBeatFlash;
        int LiveCount { get { int n = 0; foreach (var x in notes) if (x.live) n++; return n; } }
        bool XR => rig && rig.IsXR;

        void Awake() { mpb = new MaterialPropertyBlock(); }

        // ------------------------------------------------------------------ lifecycle
        /// <summary>Starts the defence line in front of the player (their current facing = upstream).</summary>
        public void Begin()
        {
            if (Active) return;
            Active = true; Score = Combo = BestCombo = Cuts = Precise = Misses = BadCuts = CellHits = VirusNotes = 0;
            queue.Clear(); Clock = 0;
            foreach (var g in hideWhileActive) if (g) g.SetActive(false);
            BuildOnce();
            var head = rig.head.transform;
            fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up); if (fwd.sqrMagnitude < 0.01f) fwd = rig.transform.forward; fwd.Normalize();
            up = Vector3.up; right = Vector3.Cross(up, fwd);
            origin = head.position;
            root.gameObject.SetActive(true);
            PlaceFrame();
            foreach (var b in blades) { b.root.gameObject.SetActive(true); b.hasPrev = false; if (b.trail) { b.trail.Clear(); b.trail.emitting = false; } }
            rig.Fade(Color.white, 0.8f, 50f); rig.FadeTo(Color.white, 0f, 1.4f);
            audioDirector?.Play("BVR2_Sync", 1f);
        }

        public void End()
        {
            if (!Active) return;
            Active = false; queue.Clear();
            foreach (var n in notes) { n.live = false; n.t.gameObject.SetActive(false); }
            foreach (var s in shards) { s.life = 0; s.t.gameObject.SetActive(false); }
            foreach (var g in hideWhileActive) if (g) g.SetActive(true);
            if (root) root.gameObject.SetActive(false);
            foreach (var b in blades) if (b != null) b.root.gameObject.SetActive(false);
            if (organism) organism.pacedRate = 0;
            rig.SetOverlay(Color.clear, 0f);
        }

        /// <summary>Plays a chart: beats are counted from now + the lead (so the first note arrives on beat 0 of the chart).</summary>
        public void Play(List<Spec> chart, float bpm)
        {
            Bpm = bpm; if (organism) organism.Pace(bpm);
            waveStart = Clock + leadBeats * BeatLength + 0.5f;
            if (organism) organism.AlignBeat((waveStart - Clock) / BeatLength); // the arrivals land on heartbeats
            foreach (var s in chart) queue.Add(s);
            queue.Sort((a, b) => a.beat.CompareTo(b.beat));
        }

        // ------------------------------------------------------------------ charts
        /// <summary>A wave chart. level 0: colour only; 1: + swing arrows, gold notes, doubles; 2: + red cells, denser.</summary>
        public static List<Spec> MakeWave(int level, int seed)
        {
            var rnd = new System.Random(seed); var list = new List<Spec>();
            int beats = level == 0 ? 36 : level == 1 ? 44 : 52;
            int step = level == 0 ? 2 : 1;
            Swing[] swings = { Swing.Down, Swing.Up, Swing.Left, Swing.Right, Swing.Down, Swing.Down };
            bool leftNext = true; int skip = 0;
            for (int b = 0; b < beats; b += step)
            {
                if (skip > 0) { skip--; continue; }
                if (level >= 1 && b % 8 == 7) continue; // a breath every two bars
                bool dbl = level >= 1 && rnd.NextDouble() < (level == 1 ? 0.18 : 0.26);
                Side side = leftNext ? Side.Left : Side.Right; leftNext = !leftNext;
                Kind kind = level >= 1 && rnd.NextDouble() < 0.18 ? Kind.Gold : Kind.Virus;
                int row = level == 0 ? 1 : rnd.Next(0, 3);
                Swing sw = level == 0 ? Swing.Any : swings[rnd.Next(swings.Length)];
                if (dbl)
                {
                    list.Add(new Spec { beat = b, lane = rnd.Next(0, 2), row = row, side = Side.Left, swing = sw, kind = Kind.Virus });
                    list.Add(new Spec { beat = b, lane = 2 + rnd.Next(0, 2), row = row, side = Side.Right, swing = sw, kind = Kind.Virus });
                    skip = level == 2 ? 0 : 1;
                }
                else
                {
                    int lane = side == Side.Left ? rnd.Next(0, 2) : 2 + rnd.Next(0, 2);
                    if (kind == Kind.Gold) lane = rnd.Next(1, 3);
                    list.Add(new Spec { beat = b, lane = lane, row = row, side = kind == Kind.Gold ? Side.Any : side, swing = kind == Kind.Gold ? Swing.Any : sw, kind = kind });
                }
                if (level == 2 && b % 4 == 2 && rnd.NextDouble() < 0.55)
                {
                    // a red cell drifting through an empty lane half a beat later
                    int used = list[list.Count - 1].lane, lane = (used + 2) % 4;
                    list.Add(new Spec { beat = b + 0.5f, lane = lane, row = rnd.Next(0, 3), side = Side.Any, swing = Swing.Any, kind = Kind.Cell });
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ frame
        void PlaceFrame()
        {
            Vector3 c = HitCentre();
            frame.SetPositionAndRotation(c, Quaternion.LookRotation(-fwd, up));
            float w = laneWidth * 2.3f, h = rowHeight * 1.75f;
            frameLine.positionCount = 5;
            frameLine.SetPosition(0, new Vector3(-w, -h, 0)); frameLine.SetPosition(1, new Vector3(w, -h, 0)); frameLine.SetPosition(2, new Vector3(w, h, 0)); frameLine.SetPosition(3, new Vector3(-w, h, 0)); frameLine.SetPosition(4, new Vector3(-w, -h, 0));
            board.position = c + up * (h + 0.16f) + fwd * 0.05f; board.rotation = Quaternion.LookRotation(fwd, up);
        }

        Vector3 HitCentre() => origin + fwd * (XR ? hitDistance : hitDistanceDesktop) + up * rowBase;

        Vector3 LaneOffset(int lane, int row) => right * ((lane - 1.5f) * laneWidth) + up * ((row - 1) * rowHeight);

        Vector3 Dir(Swing s) => s == Swing.Up ? up : s == Swing.Down ? -up : s == Swing.Left ? -right : s == Swing.Right ? right : Vector3.zero;

        // ------------------------------------------------------------------ update
        void Update()
        {
            if (!Active) return;
            if (Bvr2Pause.Active)
            {
                foreach (var blade in blades)
                {
                    if (blade == null) continue;
                    blade.hasPrev = false;
                    if (blade.trail) blade.trail.emitting = false;
                }
                return;
            }
            float dt = Bvr2Time.Delta;
            Clock += dt;
            float travel = leadBeats * BeatLength, speed = spawnDistance / travel;
            // spawn
            while (queue.Count > 0 && waveStart + queue[0].beat * BeatLength - travel <= Clock)
            {
                var s = queue[0]; queue.RemoveAt(0);
                Spawn(s, waveStart + s.beat * BeatLength);
            }
            UpdateBlades(Mathf.Max(Time.deltaTime, 1e-4f));
            Vector3 hc = HitCentre();
            foreach (var n in notes)
            {
                if (!n.t.gameObject.activeSelf) continue;
                float ahead = (n.hitTime - Clock) * speed; // metres in front of the hit plane
                if (ahead < 0) ahead = -0.3f * (1f - Mathf.Exp(ahead / 0.3f)); // past the plane it brakes: never flies into the face
                Vector3 p = hc + LaneOffset((int)n.lane.x, (int)n.lane.y) + fwd * ahead;
                n.t.position = p;
                float grow = Mathf.Clamp01((spawnDistance - ahead) / 2.5f);
                n.spin += dt * (n.kind == Kind.Cell ? 40f : 90f);
                n.body.localRotation = Quaternion.AngleAxis(n.spin, n.spinAxis);
                if (n.missed)
                {
                    n.missT += dt; float k = 1f - n.missT / 0.45f;
                    n.t.localScale = Vector3.one * noteScale * Mathf.Max(0.01f, k);
                    if (k <= 0) n.t.gameObject.SetActive(false);
                    continue;
                }
                n.t.localScale = Vector3.one * noteScale * Mathf.SmoothStep(0.05f, 1f, grow);
                n.t.rotation = Quaternion.LookRotation(-fwd, up);
                // a short glow when it enters the reach zone
                if (n.ringR)
                {
                    float near = Mathf.Clamp01(1f - Mathf.Abs(ahead) / 2.2f);
                    mpb.Clear(); mpb.SetColor("_Color", NoteColor(n) * (0.75f + 0.65f * near)); n.ringR.SetPropertyBlock(mpb); // saturated, not blown to white
                    if (n.arrowR) { n.arrowR.SetPropertyBlock(mpb); n.arrowR2.SetPropertyBlock(mpb); }
                }
                if (n.live && Clock > n.hitTime + missAfter)
                {
                    n.live = false; n.missed = true; n.missT = 0;
                    if (n.kind != Kind.Cell) Miss(n);
                }
            }
            if (!XR) DesktopCut(); else if (!autoplay) CheckCuts();
            if (autoplay) AutoPlay();
            UpdateShards(dt);
            UpdatePopups(Time.deltaTime);
            UpdateBoard();
            // the frame breathes on every heartbeat
            float beatPhase = organism ? organism.Pulse : 0f;
            mpb.Clear(); mpb.SetColor("_Color", Bvr2Style.Ally * (0.35f + 0.9f * beatPhase)); if (frameLine) frameLine.SetPropertyBlock(mpb);
            rig.SetOverlay(new Color(0.85f, 0.92f, 0.98f, 1f), 0.22f + 0.05f * beatPhase);
        }

        Color NoteColor(Note n) => n.kind == Kind.Gold ? GoldColor : n.kind == Kind.Cell ? new Color(1f, 0.35f, 0.3f) : n.side == Side.Left ? LeftColor : RightColor;

        void Spawn(Spec s, float hitTime)
        {
            Note n = null;
            foreach (var x in notes) if (!x.t.gameObject.activeSelf) { n = x; break; }
            if (n == null) { n = MakeNote(); notes.Add(n); }
            n.kind = s.kind; n.side = s.side; n.swing = s.swing; n.hitTime = hitTime; n.lane = new Vector2(Mathf.Clamp(s.lane, 0, 3), Mathf.Clamp(s.row, 0, 2));
            n.live = true; n.missed = false; n.spin = UnityEngine.Random.Range(0f, 360f); n.spinAxis = UnityEngine.Random.onUnitSphere;
            bool cell = s.kind == Kind.Cell;
            n.bodyF.sharedMesh = cell ? cellMesh : virusMesh; n.bodyR.sharedMaterial = cell ? cellMaterial : virusMaterial;
            n.body.localScale = Vector3.one * (cell ? 1.15f : 1f);
            n.ring.gameObject.SetActive(!cell);
            n.arrow.gameObject.SetActive(!cell && s.swing != Swing.Any);
            if (s.swing != Swing.Any)
            {
                // the note faces the player (local +X is the player's left): +90° turns the chevron to the player's right
                float a = s.swing == Swing.Down ? 180f : s.swing == Swing.Left ? -90f : s.swing == Swing.Right ? 90f : 0f;
                n.arrow.localRotation = Quaternion.Euler(0, 0, a);
            }
            mpb.Clear(); mpb.SetColor("_Color", NoteColor(n)); n.ringR.SetPropertyBlock(mpb); n.arrowR.SetPropertyBlock(mpb); n.arrowR2.SetPropertyBlock(mpb);
            n.t.localScale = Vector3.one * 0.01f; n.t.gameObject.SetActive(true);
            if (!cell) VirusNotes++;
        }

        // ------------------------------------------------------------------ cutting
        void UpdateBlades(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                var b = blades[i]; if (b == null) continue;
                var hand = b.left ? rig.leftHand : rig.rightHand;
                b.root.SetPositionAndRotation(hand.position, hand.rotation);
                Vector3 tip = b.blob.position; // the phagocyte itself is the striker
                if (b.hasPrev) b.vel = Vector3.Lerp(b.vel, (tip - b.prevTip) / dt, 1f - Mathf.Exp(-dt * 30f)); else b.vel = Vector3.zero;
                b.flash = Mathf.Max(0, b.flash - dt * 4f);
                float speed01 = Mathf.Clamp01(b.vel.magnitude / fastSwing);
                b.blob.localScale = Vector3.one * handRadius * (1f + 0.25f * b.flash + 0.04f * Mathf.Sin(Time.time * 9f + (b.left ? 0f : 1.7f)));
                // a soft membrane glow in the hand's colour (no stick): brighter on a fast swing and on a hit
                b.blade.localScale = Vector3.one * handRadius * (1.22f + 0.35f * b.flash + 0.12f * speed01);
                Color c = (b.left ? LeftColor : RightColor) * (0.9f + 1.4f * b.flash + 0.8f * speed01); c.a = 0.32f + 0.4f * b.flash + 0.2f * speed01;
                mpb.Clear(); mpb.SetColor("_Color", c); b.bladeR.SetPropertyBlock(mpb);
                if (b.trail) b.trail.emitting = b.vel.magnitude > minSwing * 0.8f;
            }
        }

        void CheckCuts()
        {
            foreach (var b in blades)
            {
                if (b == null) continue;
                Vector3 tip = b.blob.position;
                if (b.hasPrev)
                    foreach (var n in notes)
                    {
                        if (!n.live) continue;
                        if (Vector3.Distance(n.t.position, origin) > 2.6f) continue;
                        // the phagocyte sweeps a sphere from its last position to this one (fast swings don't tunnel)
                        float r = (n.kind == Kind.Cell ? 0.12f : hitRadius) * Mathf.Clamp01(n.t.localScale.x / noteScale) + handRadius;
                        if (DistanceToSegment(n.t.position, b.prevTip, tip) < r) Resolve(n, b, b.vel);
                    }
                b.prevBase = tip; b.prevTip = tip; b.hasPrev = true;
            }
        }

        /// <summary>A blade touched a note: judge it.</summary>
        void Resolve(Note n, Blade b, Vector3 swing)
        {
            n.live = false;
            if (n.kind == Kind.Cell) { HitCell(n, b); return; }
            bool rightHand = n.side == Side.Any || (n.side == Side.Left) == b.left;
            float sp = swing.magnitude;
            bool dirOk = n.swing == Swing.Any || sp < 1e-3f || Vector3.Dot(swing / Mathf.Max(sp, 1e-3f), Dir(n.swing)) > directionDot;
            if (!rightHand || !dirOk) { Bad(n, b, rightHand ? "НЕ ТА СТОРОНА УДАРА" : (b.left ? "ЭТО ДЛЯ ПРАВОЙ" : "ЭТО ДЛЯ ЛЕВОЙ")); return; }
            float ahead = Vector3.Dot(n.t.position - HitCentre(), fwd);
            bool precise = Mathf.Abs(ahead) < 0.28f;
            bool fast = sp > fastSwing;
            Good(n, b.left, fast, precise, swing);
        }

        void Good(Note n, bool left, bool fast, bool precise, Vector3 swing)
        {
            Cuts++; if (precise) Precise++;
            Combo++; if (Combo > BestCombo) BestCombo = Combo;
            int pts = (fast ? 115 : 80) + (precise ? 30 : 0);
            if (n.kind == Kind.Gold) pts *= 2;
            Score += pts * Multiplier;
            Vector3 p = n.t.position; Color col = NoteColor(n);
            Split(n, swing.sqrMagnitude > 1e-4f ? swing.normalized : right);
            fx?.Burst(p, col, fast ? 30 : 18, fast ? 3.6f : 2.2f, 0.05f, 0.5f);
            fx?.Shock(p, swing.sqrMagnitude > 1e-4f ? Vector3.Cross(swing.normalized, fwd).normalized : fwd, col, 0.05f, fast ? 0.9f : 0.6f, 0.3f);
            audioDirector?.Play("BVR2_Slice", fast ? 0.95f : 0.75f, UnityEngine.Random.Range(0.94f, 1.08f) + Mathf.Min(Combo, 16) * 0.012f);
            var bl = blades[left ? 0 : 1]; if (bl != null) bl.flash = 1f;
            Bvr2Haptics.Pulse(left, fast ? 0.85f : 0.55f, fast ? 0.09f : 0.06f);
            ShowPopup(p, precise ? "ТОЧНО!" : $"+{pts * Multiplier}", precise ? GoldColor : col, precise ? 54 : 44);
            if (Combo % 10 == 0) { audioDirector?.Play("BVR2_Combo", 0.85f, 1f + Mathf.Min(Combo, 40) * 0.006f); OnComboMilestone?.Invoke(Combo); }
            OnCut?.Invoke(true, left, fast);
        }

        void Bad(Note n, Blade b, string why)
        {
            BadCuts++; Combo = 0;
            Vector3 p = n.t.position;
            n.missed = true; n.missT = 0;
            fx?.Burst(p, new Color(0.6f, 0.6f, 0.65f), 10, 1.6f, 0.04f, 0.35f);
            audioDirector?.Play("BVR2_Clang", 0.7f, 0.85f);
            Bvr2Haptics.Pulse(b.left, 0.95f, 0.05f);
            if (organism) organism.viralLoad = Mathf.Clamp01(organism.viralLoad + 0.012f);
            ShowPopup(p, why, new Color(1f, 0.6f, 0.5f), 34);
            OnCut?.Invoke(false, b.left, false);
        }

        void Miss(Note n)
        {
            Misses++; Combo = 0;
            if (organism) organism.viralLoad = Mathf.Clamp01(organism.viralLoad + 0.02f);
            audioDirector?.Play("BVR2_Miss", 0.8f, UnityEngine.Random.Range(0.95f, 1.05f));
            rig.Fade(new Color(1f, 0.35f, 0.15f), 0.18f, 50f); rig.FadeTo(new Color(1f, 0.35f, 0.15f), 0f, 3f);
            ShowPopup(HitCentre() + LaneOffset((int)n.lane.x, (int)n.lane.y), "ПРОПУЩЕН", Bvr2Style.Danger, 40);
            OnMiss?.Invoke();
        }

        void HitCell(Note n, Blade b)
        {
            CellHits++; Combo = 0; Score = Mathf.Max(0, Score - 150);
            Vector3 p = n.t.position;
            n.missed = true; n.missT = 0.2f;
            fx?.Burst(p, new Color(0.9f, 0.12f, 0.12f), 22, 2.4f, 0.06f, 0.6f);
            audioDirector?.Play("BVR2_Bump", 0.9f, 0.8f);
            Bvr2Haptics.Pulse(b == null || b.left, 1f, 0.12f);
            rig.Fade(new Color(0.9f, 0.1f, 0.1f), 0.28f, 50f); rig.FadeTo(new Color(0.9f, 0.1f, 0.1f), 0f, 2.5f);
            ShowPopup(p, "ЭТО ЭРИТРОЦИТ!", new Color(1f, 0.4f, 0.35f), 40);
            OnCellHit?.Invoke();
        }

        void DesktopCut()
        {
            // PC test mode: click on a note in the reach zone (any colour / direction)
            var head = rig.head.transform;
            if (input && (input.ToolDown || input.ScanDown))
            {
                Note best = null; float bestA = 12f;
                foreach (var n in notes)
                {
                    if (!n.live) continue;
                    float ahead = Vector3.Dot(n.t.position - HitCentre(), fwd);
                    if (ahead > 2.4f || ahead < -0.6f) continue;
                    float a = Vector3.Angle(head.forward, n.t.position - head.position);
                    if (a < bestA) { bestA = a; best = n; }
                }
                if (best != null)
                {
                    best.live = false;
                    bool left = input.ScanDown && !input.ToolDown;
                    if (best.kind == Kind.Cell) HitCell(best, blades[left ? 0 : 1]);
                    else Good(best, left, true, Mathf.Abs(Vector3.Dot(best.t.position - HitCentre(), fwd)) < 0.5f, Dir(best.swing) == Vector3.zero ? right : Dir(best.swing));
                }
            }
        }

        void AutoPlay()
        {
            // a decent player: cuts most virions on time, never touches red cells, sometimes misses
            foreach (var n in notes)
            {
                if (!n.live || n.kind == Kind.Cell) continue;
                if (Clock < n.hitTime - 0.05f) continue;
                n.live = false;
                if (Bvr2Math.Hash(n.GetHashCode() + Cuts + Misses) > 0.12f)
                {
                    bool left = n.side == Side.Left || (n.side == Side.Any && n.lane.x < 2);
                    Good(n, left, true, true, Dir(n.swing) == Vector3.zero ? -up : Dir(n.swing));
                }
                else { n.missed = true; n.missT = 0; Miss(n); }
            }
        }

        void Split(Note n, Vector3 swingDir)
        {
            n.t.gameObject.SetActive(false);
            Vector3 normal = Vector3.Cross(swingDir, fwd); if (normal.sqrMagnitude < 1e-4f) normal = right; normal.Normalize();
            for (int i = 0; i < 2; i++)
            {
                var s = GetShard();
                s.t.GetComponent<MeshFilter>().sharedMesh = i == 0 ? halfAMesh : halfBMesh;
                s.r.sharedMaterial = virusMaterial;
                s.t.SetPositionAndRotation(n.t.position, Quaternion.LookRotation(i == 0 ? normal : -normal, fwd));
                s.t.localScale = Vector3.one * noteScale;
                s.v = (i == 0 ? normal : -normal) * 1.6f + swingDir * 1.2f - fwd * 1.5f; s.w = UnityEngine.Random.onUnitSphere * 360f; s.life = 0.7f;
                s.t.gameObject.SetActive(true);
            }
        }

        Shard GetShard()
        {
            foreach (var s in shards) if (s.life <= 0) return s;
            var go = new GameObject("Shard"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>(); var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var sh = new Shard { t = go.transform, r = r }; shards.Add(sh); return sh;
        }

        void UpdateShards(float dt)
        {
            foreach (var s in shards)
            {
                if (s.life <= 0) continue;
                s.life -= dt;
                s.t.position += s.v * dt; s.v *= 1f - dt * 1.5f;
                s.t.rotation = Quaternion.Euler(s.w * dt) * s.t.rotation;
                s.t.localScale = Vector3.one * noteScale * Mathf.Clamp01(s.life / 0.7f);
                if (s.life <= 0) s.t.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ text
        void ShowPopup(Vector3 at, string text, Color color, int size)
        {
            var p = popups[popupNext]; popupNext = (popupNext + 1) % popups.Length;
            if (p == null) return;
            p.root.position = at + up * 0.12f - fwd * 0.05f; p.root.rotation = Quaternion.LookRotation(p.root.position - rig.head.transform.position, up);
            p.text.text = text; p.text.color = color; p.text.fontSize = size; p.age = 0; p.vel = up * 0.45f;
            p.root.gameObject.SetActive(true);
        }

        void UpdatePopups(float dt)
        {
            foreach (var p in popups)
            {
                if (p == null || p.age > p.life) continue;
                p.age += dt; p.root.position += p.vel * dt; p.vel *= 1f - dt * 3f;
                float k = p.age / p.life; float pop = k < 0.15f ? Mathf.Lerp(0.6f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((k - 0.15f) / 0.2f));
                p.root.localScale = Vector3.one * 0.0016f * pop;
                var c = p.text.color; c.a = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f); p.text.color = c;
                if (p.age > p.life) p.root.gameObject.SetActive(false);
            }
        }

        void UpdateBoard()
        {
            if (!scoreText) return;
            scoreText.text = Score.ToString("N0").Replace(',', ' ');
            multText.text = Combo >= 2 ? $"×{Multiplier}   КОМБО {Combo}" : $"×{Multiplier}";
            multText.color = Multiplier >= 8 ? GoldColor : Multiplier >= 4 ? RightColor : Multiplier >= 2 ? LeftColor : Bvr2Style.TextDim;
        }

        // ------------------------------------------------------------------ build
        void BuildOnce()
        {
            if (root) return;
            root = new GameObject("Defence Line").transform; root.SetParent(transform, false);
            frame = new GameObject("Hit Frame").transform; frame.SetParent(root, false);
            frameLine = frame.gameObject.AddComponent<LineRenderer>(); frameLine.useWorldSpace = false; frameLine.loop = false;
            frameLine.widthMultiplier = 0.008f; frameLine.sharedMaterial = glowMaterial; frameLine.numCornerVertices = 2;
            frameLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // score board above the lanes
            board = Bvr2Ui.Canvas("Defence Board", root, new Vector2(700, 160), 0.0012f, 86);
            scoreText = Bvr2Ui.Label(Bvr2Ui.Rect(board, "Score", new Vector2(0, 0.45f), new Vector2(1, 1)), "0", 64, Bvr2Style.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            multText = Bvr2Ui.Label(Bvr2Ui.Rect(board, "Mult", new Vector2(0, 0), new Vector2(1, 0.45f)), "×1", 38, Bvr2Style.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);
            for (int i = 0; i < popups.Length; i++)
            {
                var c = Bvr2Ui.Canvas("Popup " + i, root, new Vector2(520, 110), 0.0016f, 88);
                var t = Bvr2Ui.Label(c, "", 44, Bvr2Style.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                c.gameObject.SetActive(false); popups[i] = new Popup { root = c, text = t };
            }
            for (int i = 0; i < 2; i++) blades[i] = MakeBlade(i == 0);
        }

        Note MakeNote()
        {
            var go = new GameObject("Note"); go.transform.SetParent(root, false);
            var n = new Note { t = go.transform };
            var b = new GameObject("Body"); b.transform.SetParent(go.transform, false);
            n.bodyF = b.AddComponent<MeshFilter>(); n.bodyR = b.AddComponent<MeshRenderer>(); n.bodyR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; n.body = b.transform;
            var ring = new GameObject("Ring"); ring.transform.SetParent(go.transform, false); ring.transform.localScale = new Vector3(1.12f, 1.12f, 1.12f); // torus (radius 1) lies in local XY: a halo facing the player
            ring.AddComponent<MeshFilter>().sharedMesh = ringMesh; n.ringR = ring.AddComponent<MeshRenderer>(); n.ringR.sharedMaterial = glowMaterial; n.ringR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; n.ring = ring.transform;
            var ar = new GameObject("Arrow"); ar.transform.SetParent(go.transform, false); ar.transform.localPosition = new Vector3(0, 0, 1.08f); // in front of the spikes, toward the player
            // chevron from two thin quads
            for (int s = -1; s <= 1; s += 2)
            {
                var q = new GameObject("Stroke"); q.transform.SetParent(ar.transform, false);
                q.transform.localPosition = new Vector3(s * 0.24f, 0f, 0); q.transform.localRotation = Quaternion.Euler(0, 0, -s * 40f); q.transform.localScale = new Vector3(0.32f, 0.08f, 1f); // quad is 2×2
                q.AddComponent<MeshFilter>().sharedMesh = quadMesh; var qr = q.AddComponent<MeshRenderer>(); qr.sharedMaterial = glowMaterial; qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (n.arrowR == null) n.arrowR = qr; else n.arrowR2 = qr;
            }
            n.arrow = ar.transform;
            go.SetActive(false);
            return n;
        }

        Blade MakeBlade(bool left)
        {
            var b = new Blade { left = left };
            b.root = new GameObject(left ? "Blade L" : "Blade R").transform; b.root.SetParent(root, false);
            var blob = new GameObject("Cell"); blob.transform.SetParent(b.root, false); blob.transform.localScale = Vector3.one * handRadius; blob.transform.localPosition = new Vector3(0, 0, 0.06f);
            blob.AddComponent<MeshFilter>().sharedMesh = blobMesh; b.blobR = blob.AddComponent<MeshRenderer>(); b.blobR.sharedMaterial = blobMaterial; b.blobR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; b.blob = blob.transform;
            var blade = new GameObject("Membrane Glow"); blade.transform.SetParent(blob.transform.parent, false); blade.transform.localPosition = blob.transform.localPosition;
            blade.AddComponent<MeshFilter>().sharedMesh = blobMesh != null ? blobMesh : virusMesh; b.bladeR = blade.AddComponent<MeshRenderer>(); b.bladeR.sharedMaterial = glowMaterial; b.bladeR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; b.blade = blade.transform;
            var tipGo = new GameObject("Trail"); tipGo.transform.SetParent(blob.transform, false); // the cell leaves a short comet tail on a swing
            if (trailMaterial)
            {
                var tr = tipGo.AddComponent<TrailRenderer>(); tr.sharedMaterial = trailMaterial; tr.time = 0.14f; tr.minVertexDistance = 0.015f; tr.widthMultiplier = 0.16f;
                tr.widthCurve = AnimationCurve.EaseInOut(0, 1, 1, 0); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var c = left ? LeftColor : RightColor; var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) }, new[] { new GradientAlphaKey(0.85f, 0), new GradientAlphaKey(0, 1) });
                tr.colorGradient = g; tr.emitting = false; b.trail = tr;
            }
            b.root.gameObject.SetActive(false);
            return b;
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a; float l = ab.sqrMagnitude;
            if (l < 1e-8f) return Vector3.Distance(p, a);
            float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / l);
            return Vector3.Distance(p, a + ab * k);
        }

        // ------------------------------------------------------------------ tests
        /// <summary>Autoplay check: cut the nearest live virion as a good, fast, precise swing.</summary>
        public bool DebugCutNext()
        {
            Note best = null;
            foreach (var n in notes) if (n.live && n.kind != Kind.Cell && (best == null || n.hitTime < best.hitTime)) best = n;
            if (best == null) return false;
            best.live = false; Good(best, best.side == Side.Left, true, true, Dir(best.swing) == Vector3.zero ? -up : Dir(best.swing)); return true;
        }

        public string StatusLine => $"rhythm {(Active ? "on" : "off")} · bpm {Bpm:F0} · score {Score} · cuts {Cuts}/{VirusNotes} · precise {Precise} · miss {Misses} · bad {BadCuts} · cells {CellHits} · combo {Combo} best {BestCombo} · ×{Multiplier} · pending {Pending}";
    }
}
