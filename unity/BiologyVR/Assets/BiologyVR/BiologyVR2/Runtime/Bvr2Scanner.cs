using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BiologyVR.V2
{
    /// <summary>
    /// Left-hand scanner. Hold the trigger on a cell, the plasma or a structure: a light cone locks on,
    /// the ring fills, and the first scan opens a knowledge moment. Moving cells are easy to keep in
    /// the cone (sticky lock with a generous angle).
    /// </summary>
    public sealed class Bvr2Scanner : MonoBehaviour
    {
        public Bvr2Rig rig; public Bvr2Input input; public Bvr2Blood blood; public Bvr2Codex codex; public Bvr2Audio audioDirector; public Bvr2Fx fx;
        public Transform tip; public Renderer cone; public Image ring; public Text screenText;
        /// <summary>Model effects: the lens ring segments turn (faster while scanning), the accent lights follow the state.</summary>
        public Transform[] spinners; public Renderer[] accents; public Renderer lens;
        float spin, flash, lockFx;
        public float range = 22f, cellCone = 5.5f;
        /// <summary>11.11: aim assist for things not studied yet — within this angle the beam snaps to them, and they
        /// win over blood cells drifting through the beam (before, a passing cell stole the lock and the scan of a
        /// plaque or a foam cell "didn't start").</summary>
        public float assistDeg = 9f;
        public string DebugHit { get; private set; } = "";
        public string DebugState { get; private set; } = "";
        public bool locked; // disabled by the chapter while not yet introduced
        /// <summary>Set by <see cref="Bvr2Antibodies"/> while the trigger is spraying antibodies.</summary>
        public bool suspended;

        public enum Kind { None, Cell, Thing, Plasma }
        public Kind TargetKind { get; private set; }
        public string TargetId { get; private set; } = "";
        public float Progress { get; private set; }
        public Vector3 TargetPoint { get; private set; }
        Vector3 thingHit;
        /// <summary>id, world point, first time.</summary>
        public event Action<string, Vector3, bool> OnScan;

        readonly HashSet<string> allowed = new HashSet<string>();
        const float PlasmaDistance = 3.5f;
        public bool InspectionOnly { get; private set; }
        public bool FreeSwim { get; private set; }
        float cooldownUntil;
        int cellIndex = -1; Bvr2Scannable thing; MaterialPropertyBlock mpb;

        float objectiveRange;

        public void BeginObjective(params string[] ids) => BeginObjective(range, ids);

        public void BeginObjective(float reach, params string[] ids)
        {
            SetNone();
            allowed.Clear();
            allowed.UnionWith(ids);
            objectiveRange = reach;
            FreeSwim = false; InspectionOnly = false;
            cooldownUntil = 0f;
        }

        // Reinspect one known specimen as a story action without replaying its codex lecture.
        public void BeginInspection(float reach, string id)
        {
            BeginObjective(reach, id);
            InspectionOnly = true;
        }

        public bool NeedsScan(string id) => allowed.Contains(id);

        public void BeginFreeSwim(int chapter)
        {
            BeginObjective();
            FreeSwim = true;
            foreach (var e in codex.entries)
                if (e.chapter <= chapter) allowed.Add(e.id);
        }

        bool Eligible(Bvr2Scannable s) => s && s.isActiveAndEnabled && s.scannable && NeedsScan(s.codexId);

        bool CanScan => !locked && !suspended && allowed.Count > 0 && !Bvr2Pause.Active
            && !(Bvr2Game.Instance && Bvr2Game.Instance.KnowledgeBusy);

        void Awake() { mpb = new MaterialPropertyBlock(); }

        public static string CellId(CellKind k) => k == CellKind.RedCell ? "rbc" : k == CellKind.WhiteCell ? "wbc" : "platelet";

        void Update()
        {
            var hand = rig ? rig.leftHand : null; if (!hand) return;
            Vector3 origin = tip ? tip.position : hand.position; Vector3 dir = hand.forward;
            bool held = input && input.Scan && CanScan && Time.unscaledTime >= cooldownUntil;
            DebugState = $"held={held} scan={(input && input.Scan)} locked={locked} susp={suspended} cap={(input && input.Captured)} kind={TargetKind}";
            ModelFx(held);
            if (!held) { Clear(); return; }
            var ray = new Ray(origin, dir);
            // keep a moving cell locked while it stays inside a wider cone
            if (TargetKind == Kind.Cell)
            {
                if (!blood || cellIndex < 0 || blood.IsHidden(cellIndex) || CellId(blood.KindOf(cellIndex)) != TargetId) SetNone();
                else
                {
                    Vector3 to = blood.PositionOf(cellIndex) - origin;
                    if (Vector3.Angle(dir, to) > 12f || to.magnitude > objectiveRange * 1.2f) SetNone();
                }
            }
            else if (TargetKind == Kind.Thing)
            {
                bool rayHit = Physics.Raycast(ray, out var hit, objectiveRange * 1.3f);
                var other = rayHit ? hit.collider.GetComponentInParent<Bvr2Scannable>() : null;
                DebugHit = rayHit ? hit.collider.name + "@" + hit.distance.ToString("F1") : "-";
                if (!Eligible(thing)) SetNone();
                else if (other == thing) thingHit = hit.point;
                else if (!Eligible(other) && AngleTo(thing, origin, dir, out var ap) < assistDeg * 1.5f && (ap - origin).sqrMagnitude <= objectiveRange * objectiveRange * 1.69f) thingHit = ap;
                else SetNone();
            }
            // a scannable thing on the beam (or an unstudied one close to it) beats a blood cell passing in front
            if (TargetKind == Kind.Cell)
            {
                Bvr2Scannable ts = null; Vector3 tp = default;
                if (Physics.Raycast(ray, out var th, objectiveRange) && th.collider.GetComponentInParent<Bvr2Scannable>() is Bvr2Scannable hs && Eligible(hs)) { ts = hs; tp = th.point; }
                else ts = Assist(origin, dir, out tp);
                if (ts) { thing = ts; cellIndex = -1; TargetKind = Kind.Thing; TargetId = ts.codexId; Progress = 0; thingHit = tp; }
            }
            if (TargetKind == Kind.None || TargetKind == Kind.Plasma)
            {
                Bvr2Scannable assisted = null; Vector3 assistPoint = default;
                if (Physics.Raycast(ray, out var hit, objectiveRange) && hit.collider.GetComponentInParent<Bvr2Scannable>() is Bvr2Scannable s && Eligible(s))
                { if (thing != s) { thing = s; cellIndex = -1; TargetKind = Kind.Thing; TargetId = s.codexId; Progress = 0; } thingHit = hit.point; }
                else if ((assisted = Assist(origin, dir, out assistPoint)) != null)
                { thing = assisted; cellIndex = -1; TargetKind = Kind.Thing; TargetId = assisted.codexId; Progress = 0; thingHit = assistPoint; }
                else if (PickCell(ray, out int idx, out var kind))
                { cellIndex = idx; thing = null; TargetKind = Kind.Cell; TargetId = CellId(kind); Progress = 0; }
                else if (NeedsScan("plasma") && (!hit.collider || hit.distance > PlasmaDistance)
                    && (!blood || !blood.Pick(ray, PlasmaDistance, cellCone, out _, out _, out _)))
                {
                    if (TargetKind != Kind.Plasma) { TargetKind = Kind.Plasma; TargetId = "plasma"; Progress = 0; }
                }
                else SetNone();
            }
            float seconds = TargetKind == Kind.Cell ? 0.85f : TargetKind == Kind.Thing ? (thing ? thing.scanSeconds : 1.1f) : 1.6f;
            if (TargetKind != Kind.None)
            {
                TargetPoint = TargetKind == Kind.Cell ? blood.PositionOf(cellIndex) : TargetKind == Kind.Thing ? thingHit : origin + dir * PlasmaDistance;
                if (TargetKind == Kind.Cell) blood.Highlight(cellIndex, 1f);
                Progress += Time.unscaledDeltaTime / seconds;
                // 09.11 lock-on: a ring closes in on the target and motes run along the beam
                lockFx -= Time.unscaledDeltaTime;
                if (fx && lockFx <= 0f && TargetKind != Kind.Plasma)
                {
                    lockFx = 0.12f; var lc = Color.Lerp(Bvr2Style.Ally, Bvr2Style.Knowledge, Progress);
                    Vector3 toEye = (origin - TargetPoint).normalized;
                    fx.Shock(TargetPoint + toEye * 0.1f, toEye, lc, Mathf.Lerp(0.55f, 0.2f, Progress), 0.05f, 0.24f);
                    fx.Burst(origin + dir * 0.15f, lc, 2, 0f, 0.018f, 0.32f, (TargetPoint - origin).normalized * 10f);
                }
                if (Progress >= 1f) Complete();
            }
            if (audioDirector) audioDirector.ScanLevel = TargetKind == Kind.None ? 0.01f : Mathf.Max(0.01f, Progress);
            Visuals(origin, dir);
        }

        bool PickCell(Ray ray, out int index, out CellKind kind)
        {
            index = -1; kind = CellKind.RedCell;
            if (!blood || !blood.isActiveAndEnabled) return false;
            if (FreeSwim) return blood.Pick(ray, objectiveRange, cellCone, out index, out kind, out _) && NeedsScan(CellId(kind));
            int filter;
            if (NeedsScan("rbc")) filter = (int)CellKind.RedCell;
            else if (NeedsScan("wbc")) filter = (int)CellKind.WhiteCell;
            else if (NeedsScan("platelet")) filter = (int)CellKind.Platelet;
            else return false;
            return blood.Pick(ray, objectiveRange, cellCone, out index, out kind, out _, filter);
        }

        void ModelFx(bool held)
        {
            float speed = held ? 260f + 900f * Progress : 45f;
            spin = Mathf.Repeat(spin + speed * Time.unscaledDeltaTime, 360f);
            flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime * 2.5f);
            if (spinners != null)
                for (int i = 0; i < spinners.Length; i++)
                    if (spinners[i]) spinners[i].Rotate(transform.forward, speed * Time.unscaledDeltaTime * (i % 2 == 0 ? 1f : -0.6f), Space.World);
            Color c = !held ? Bvr2Style.Ally * 0.55f : Color.Lerp(Bvr2Style.Ally, Bvr2Style.Knowledge, Progress) * (1f + Progress);
            c = Color.Lerp(c, Color.white * 2f, flash);
            c.a = 1f; // brightness in rgb only: the glow shader takes alpha as opacity, a dim idle colour must not fade the parts out
            if (accents != null) foreach (var r in accents) if (r) { r.GetPropertyBlock(mpb); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb); }
            if (lens)
            {
                float pulse = held ? 1.2f + 0.6f * Mathf.Sin(Time.unscaledTime * 18f) * Progress : 0.7f + 0.15f * Mathf.Sin(Time.unscaledTime * 2f);
                lens.GetPropertyBlock(mpb); var lc = Color.Lerp(c, Color.white, 0.25f) * pulse; lc.a = 1f; mpb.SetColor("_Color", lc); lens.SetPropertyBlock(mpb);
            }
        }

        void Complete()
        {
            flash = 1f;
            string id = TargetId; Vector3 p = TargetPoint;
            if (!FreeSwim) allowed.Remove(id);
            bool first = codex && !codex.Has(id);
            if (TargetKind == Kind.Thing && thing) thing.Fire();
            Bvr2Haptics.Pulse(true, 0.6f, 0.12f);
            fx?.Burst(p, first ? Bvr2Style.Knowledge : Bvr2Style.Ally, first ? 34 : 14, 2.4f, 0.07f, 0.8f);
            audioDirector?.Play("SFX_Scan_Complete", 0.9f);
            OnScan?.Invoke(id, p, first);
            SetNone(); Progress = 0;
            cooldownUntil = Time.unscaledTime + 0.6f;
        }

        /// <summary>The closest not-yet-studied scannable within <see cref="assistDeg"/> of the beam.</summary>
        Bvr2Scannable Assist(Vector3 origin, Vector3 dir, out Vector3 point)
        {
            point = default; Bvr2Scannable best = null; float bestAng = assistDeg;
            var list = Bvr2Scannable.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (!Eligible(s) || (FreeSwim && codex && codex.Has(s.codexId))) continue;
                float ang = AngleTo(s, origin, dir, out var p);
                if (ang < bestAng && (p - origin).sqrMagnitude <= objectiveRange * objectiveRange) { bestAng = ang; best = s; point = p; }
            }
            return best;
        }

        /// <summary>Angle between the beam and the nearest point of the thing's collider (bounds for concave meshes).</summary>
        static float AngleTo(Bvr2Scannable s, Vector3 origin, Vector3 dir, out Vector3 p)
        {
            var c = s.Col; p = s.transform.position;
            if (!c || !c.enabled) return 180f;
            Vector3 centre = c.bounds.center;
            Vector3 onRay = origin + dir * Mathf.Max(0.3f, Vector3.Dot(centre - origin, dir));
            bool convex = c is SphereCollider || c is BoxCollider || c is CapsuleCollider || (c is MeshCollider mc && mc.convex);
            p = convex ? c.ClosestPoint(onRay) : c.ClosestPointOnBounds(onRay);
            if ((p - origin).sqrMagnitude < 1e-6f) return 0f;
            return Vector3.Angle(dir, p - origin);
        }

        void SetNone() { TargetKind = Kind.None; TargetId = ""; cellIndex = -1; thing = null; Progress = 0; }

        void Clear()
        {
            if (TargetKind != Kind.None) SetNone();
            if (audioDirector) audioDirector.ScanLevel = 0;
            if (cone) cone.enabled = false;
            if (ring) ring.fillAmount = 0;
            if (screenText)
            {
                var game = Bvr2Game.Instance;
                screenText.text = game && game.blaster && game.blaster.active ? "СИГНАЛ" : locked ? "" : "СКАНЕР";
            }
        }

        void Visuals(Vector3 origin, Vector3 dir)
        {
            if (cone)
            {
                cone.enabled = true;
                float d = TargetKind == Kind.None ? 6f : Vector3.Distance(origin, TargetPoint);
                cone.transform.position = origin;
                cone.transform.rotation = Quaternion.LookRotation(TargetKind == Kind.None || TargetKind == Kind.Plasma ? dir : (TargetPoint - origin).normalized);
                float w = TargetKind == Kind.Cell ? 0.55f : TargetKind == Kind.Thing ? 1.1f : 0.9f;
                cone.transform.localScale = new Vector3(w, w, d);
                var c = TargetKind == Kind.None ? new Color(0.45f, 0.93f, 1f, 0.15f) : Color.Lerp(Bvr2Style.Ally, Bvr2Style.Knowledge, Progress);
                c.a = TargetKind == Kind.None ? 0.15f : 0.35f + 0.3f * Progress;
                cone.GetPropertyBlock(mpb); mpb.SetColor("_Color", c); cone.SetPropertyBlock(mpb);
            }
            if (ring) ring.fillAmount = Progress;
            if (screenText)
            {
                string name = TargetKind == Kind.None ? "наведи на объект" : NameOf(TargetId);
                screenText.text = name;
            }
        }

        public string NameOf(string id)
        {
            var e = codex ? codex.Get(id) : null;
            if (e == null) return id;
            return codex.Has(id) ? e.title : "? " + e.title.Substring(0, 1) + "…";
        }

        /// <summary>Test / autopilot hook: complete a scan of an id at a point.</summary>
        public void ForceScan(string id, Vector3 point)
        {
            if (!CanScan || !NeedsScan(id)) return;
            if (!FreeSwim) allowed.Remove(id);
            TargetId = id; TargetPoint = point; TargetKind = Kind.Thing;
            bool first = codex && !codex.Has(id);
            OnScan?.Invoke(id, point, first); SetNone();
        }
    }
}
