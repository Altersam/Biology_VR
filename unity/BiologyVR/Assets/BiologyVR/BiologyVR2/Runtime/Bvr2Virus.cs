using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>
    /// One virus particle. It drifts with the blood toward the wall; once it touches it, it starts to
    /// infect an endothelial cell (a few seconds in which it can still be eaten). Antibodies cover it
    /// progressively (<see cref="tag"/>); a tagged virus is eaten fast and cannot escape a phagocyte.
    /// </summary>
    public sealed class Bvr2Virus : MonoBehaviour
    {
        public enum State { Free, Infecting, Engulfed, Dead, Disabled }
        public Renderer body;
        public Transform antibodies;          // children appear as the tag grows
        [Range(0, 1)] public float tag;
        public float radius = 0.45f;
        [Tooltip("Cell debris (chapter 4): sits in place, never infects; phagocytes clear it.")] public bool debris;
        [Tooltip("Armoured hedgehog: takes three shots during the chapter five waves.")] public bool armored;
        /// <summary>Covered by specific antibodies: harmless, about to be cleared.</summary>
        public bool Neutralized { get; private set; }
        public State Current { get; private set; } = State.Free;
        public bool Tagged => tag >= 0.999f;
        public bool Alive => Current == State.Free || Current == State.Infecting;
        public bool PlayerDefeated { get; private set; }
        public bool CanShoot => isActiveAndEnabled && Alive && !debris && !Neutralized && !Engulfer && (!wallFlight || budAge >= 0.32f);
        public int HitsRemaining => PlayerDefeated ? 0 : (armored ? 3 : 1) - shotHits;
        public uint SpawnNumber { get; private set; }
        public Bvr2WallCell BirthCell { get; private set; }
        public Bvr2WallCell LandingTarget { get; private set; }
        int shotHits;
        float hitFlash;
        public bool Edible => Alive || Current == State.Disabled;
        Transform halves;
        public float InfectProgress { get; private set; }
        public Bvr2Phagocyte Engulfer { get; private set; }
        public float TaggedAt { get; private set; } = -1;

        Bvr2Immune immune; Bvr2Vessel vessel; Bvr2Organism organism;
        float s, angle, r01, targetS, targetAngle, seek, phase, engulfT, engulfTime, infectTime;
        bool wallFlight;
        Vector3 budOrigin;
        float budAge, approachSide;
        const float BudSeconds = 0.85f;
        Vector3 landingFrom;
        float landingAge, landingDuration;
        bool touchedCell;
        bool escapeRoll; Vector3 wobble; MaterialPropertyBlock mpb; float spin; Transform absorbInto; Vector3 anchorPos; bool anchored; float neutralT, anchoredT;
        /// <summary>Debris: seconds before it is cleared on its own (0 = stays until eaten).</summary>
        public float fadeAfter;
        public void Init(Bvr2Immune owner, float s0, float angle0, float r0, float seekSpeed, float infectSeconds)
        {
            immune = owner; vessel = owner.vessel; organism = owner.organism;
            PlayerDefeated = false; shotHits = 0; hitFlash = 0f; SpawnNumber++;
            wallFlight = false; BirthCell = LandingTarget = null;
            landingAge = landingDuration = 0f; touchedCell = false;
            if (halves) halves.gameObject.SetActive(false);
            if (body) body.enabled = true;
            fadeAfter = 0f; anchoredT = 0f; pullHint = -1; wobble = Vector3.zero;
            s = s0; angle = angle0; r01 = r0; seek = seekSpeed; infectTime = infectSeconds;
            targetS = s0 + Random.Range(-4f, 8f); targetAngle = angle0 + Random.Range(-50f, 50f);
            tag = 0; TaggedAt = -1; InfectProgress = 0; Engulfer = null; knock = Vector3.zero; absorbInto = null; Current = State.Free; phase = Random.value * 10f; anchored = false; Neutralized = false; neutralT = 0;
            transform.localScale = Vector3.one * radius; spin = Random.Range(20f, 60f);
            transform.position = vessel.PointAt(s, vessel.Radius(s) * r01, angle);
            if (antibodies) for (int i = 0; i < antibodies.childCount; i++) antibodies.GetChild(i).gameObject.SetActive(false);
            gameObject.SetActive(true);
        }

        Vector3 knock;
        void Awake() { mpb = new MaterialPropertyBlock(); }

        /// <summary>Grow out of the parent cell, then swim into the player's part of the arena.</summary>
        public void BudFromWall(Bvr2WallCell source, Vector3 origin)
        {
            BirthCell = source;
            wallFlight = true; budOrigin = origin; budAge = 0f;
            approachSide = s < Bvr2Game.Instance.PlayerS ? -1f : 1f;
            targetS = Mathf.Clamp(s + Random.Range(-1.6f, 1.6f), immune.sMin, immune.sMax);
            targetAngle = angle + Random.Range(-28f, 28f);
            r01 = Random.Range(0.35f, 0.66f);
            transform.position = origin;
            transform.localScale = Vector3.one * radius * 0.22f;
        }

        /// <summary>A reinforcement arriving with the blood is already full size and shootable.</summary>
        public void EnterCombatFromUpstream(Vector3 origin)
        {
            BirthCell = null;
            wallFlight = true; budAge = BudSeconds; budOrigin = origin;
            s = targetS = vessel.Locate(origin, ref pullHint, out var radial);
            angle = targetAngle = vessel.AngleOf(s, radial);
            r01 = Mathf.Clamp01(radial.magnitude / Mathf.Max(0.01f, vessel.Radius(s)));
            approachSide = s < Bvr2Game.Instance.PlayerS ? -1f : 1f;
            transform.position = origin;
            transform.localScale = Vector3.one * radius;
        }

        public void ApproachCell(Bvr2WallCell destination)
        {
            if (wallFlight && destination && destination.CanReceiveInfection) LandingTarget = destination;
        }

        void AdvanceFromWall(float dt)
        {
            budAge += dt;
            if (budAge <= BudSeconds)
            {
                float t = Mathf.SmoothStep(0f, 1f, budAge / BudSeconds);
                var exit = vessel.PointAt(targetS, vessel.Radius(targetS) * r01, targetAngle);
                transform.position = Vector3.Lerp(budOrigin, exit, t);
                transform.localScale = Vector3.one * radius * Mathf.Lerp(0.22f, 1f, t);
                return;
            }
            if (LandingTarget && budAge > BudSeconds + 1.65f)
            {
                AdvanceLanding(dt);
                return;
            }
            float flightTime = budAge - BudSeconds;
            float lane = approachSide * (5.5f + 2.2f * Mathf.Sin(phase));
            float goal = Mathf.Clamp(Bvr2Game.Instance.PlayerS + lane, immune.sMin, immune.sMax);
            targetS = Mathf.MoveTowards(targetS, goal, (armored ? 2f : 2.8f) * dt);
            s = targetS;
            angle = targetAngle + 32f * Mathf.Sin(flightTime * 0.72f);
            float radial = vessel.Radius(s) * (r01 + 0.12f * Mathf.Sin(flightTime * 1.13f));
            transform.position = vessel.PointAt(s, Mathf.Min(radial, vessel.FreeRadius(s, angle) - 1.2f), angle);
            transform.localScale = Vector3.one * radius;
        }

        // A live particle peels out of the stream, touches the wall and then drifts away again.
        // The same pooled particle is shootable throughout. Contact never spends another wave slot.
        void AdvanceLanding(float dt)
        {
            var cell = LandingTarget;
            if (!cell.isActiveAndEnabled || (!touchedCell && !cell.CanReceiveInfection))
            {
                LandingTarget = null;
                return;
            }
            Vector3 contact = cell.MarkedAimPoint + cell.transform.up * (radius * 0.4f);
            if (landingDuration <= 0f)
            {
                landingFrom = transform.position;
                landingDuration = Mathf.Clamp(Vector3.Distance(landingFrom, contact) / 2.8f, 1.25f, 4.5f);
            }
            landingAge += dt;
            if (landingAge < landingDuration)
            {
                float t = Mathf.SmoothStep(0f, 1f, landingAge / landingDuration);
                transform.position = Vector3.Lerp(landingFrom, contact, t) + cell.transform.up * (Mathf.Sin(t * Mathf.PI) * 0.8f);
                s = vessel.Locate(transform.position, ref pullHint, out var radial);
                angle = vessel.AngleOf(s, radial);
                return;
            }
            if (!touchedCell)
            {
                transform.position = contact;
                cell.InfectOnContact(); touchedCell = true;
                s = targetS = cell.s; angle = targetAngle = cell.angleDeg;
            }
            float depart = Mathf.Clamp01((landingAge - landingDuration - 0.6f) / 1.0f);
            Vector3 exit = vessel.PointAt(s, vessel.Radius(s) * r01, angle);
            transform.position = Vector3.Lerp(contact, exit, Mathf.SmoothStep(0f, 1f, depart));
            if (depart >= 1f)
            {
                LandingTarget = null;
                budAge = BudSeconds;
            }
        }

        /// <summary>Debris: placed at a point, drifts only a little; phagocytes take it only after a Signal.</summary>
        public void InitAnchored(Bvr2Immune owner, Vector3 position)
        {
            Init(owner, 0, 0, 0, 0, 999f);
            anchored = true; anchorPos = position; transform.position = position; anchoredT = 0;
            transform.localScale = Vector3.one * radius * Random.Range(0.8f, 1.25f); spin = Random.Range(8f, 25f);
        }

        /// <summary>Antibodies land on the virus.</summary>
        public void AddTag(float amount)
        {
            if (!Alive || Tagged || armored) return;
            tag = Mathf.Clamp01(tag + amount);
            if (antibodies)
            {
                int show = Mathf.CeilToInt(tag * antibodies.childCount);
                for (int i = 0; i < antibodies.childCount; i++) antibodies.GetChild(i).gameObject.SetActive(i < show);
            }
            if (Tagged) { TaggedAt = Time.time; immune.NotifyTagged(this); }
        }

        /// <summary>Specific antibodies cover it completely: it can no longer enter a cell and is cleared.</summary>
        public void Neutralize()
        {
            if (!Alive || Neutralized || Engulfer) return;
            // antibodies also stop a virion that is only attaching to a cell: it cannot get in any more
            if (Current == State.Infecting) { Current = State.Free; r01 = Mathf.Clamp(r01 * 0.8f, 0.2f, 0.85f); }
            Neutralized = true; tag = 1f; TaggedAt = Time.time; neutralT = 0;
            if (antibodies) for (int i = 0; i < antibodies.childCount; i++) antibodies.GetChild(i).gameObject.SetActive(true);
            immune.NotifyTagged(this);
        }

        /// <summary>A bolt damages the shell exactly once. The last hit leaves the virion for the neutrophils.</summary>
        public void TakeShot()
        {
            if (!CanShoot) return;
            shotHits++;
            hitFlash = 1f;
            if (HitsRemaining == 0) { Defeat(); return; }
            if (antibodies)
            {
                int marks = Mathf.CeilToInt(antibodies.childCount * shotHits / 3f);
                for (int i = 0; i < marks; i++) antibodies.GetChild(i).gameObject.SetActive(true);
            }
        }

        // A successful combat action leaves a recoverable target for an allied cell.
        public void Defeat()
        {
            if (!Alive) return;
            PlayerDefeated = true;
            LandingTarget = null;
            Current = State.Disabled;
            tag = 1f;
            TaggedAt = Time.time;
            anchorPos = transform.position;
            transform.localScale = Vector3.one * radius * 0.72f;
            if (antibodies)
                for (int i = 0; i < antibodies.childCount; i++) antibodies.GetChild(i).gameObject.SetActive(true);
        }

        public void ShowCut(Mesh a, Mesh b, Vector3 normal)
        {
            if (!halves)
            {
                halves = new GameObject("Split capsid").transform;
                halves.SetParent(transform, false);
                for (int i = 0; i < 2; i++)
                {
                    var half = new GameObject("Capsid half");
                    half.transform.SetParent(halves, false);
                    half.transform.localPosition = Vector3.up * (i == 0 ? 0.26f : -0.26f);
                    half.AddComponent<MeshFilter>().sharedMesh = i == 0 ? a : b;
                    half.AddComponent<MeshRenderer>().sharedMaterial = body.sharedMaterial;
                }
            }
            halves.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            halves.gameObject.SetActive(true);
            body.enabled = false;
        }

        /// <summary>A phagocyte wraps around it. Tagged: quick and certain. Untagged: slow and it may escape.</summary>
        public void BeginEngulf(Bvr2Phagocyte p)
        {
            if (!Edible || Engulfer) return;
            Engulfer = p; Current = State.Engulfed; engulfT = 0;
            engulfTime = Tagged ? 0.7f : debris ? 1.1f : 2.4f; escapeRoll = !Tagged && !debris && Random.value < 0.4f;
        }

        /// <summary>The player (synchronised as a macrophage) swallows it: pulled into the hand, gone.</summary>
        public void Absorb(Transform into)
        {
            if (!Alive || Engulfer) return;
            absorbInto = into; Current = State.Engulfed; engulfT = 0; engulfTime = 0.35f; escapeRoll = false;
        }

        /// <summary>A push (an armoured virion bouncing off a hand cell); decays in about a second.</summary>
        public void Knock(Vector3 push) { knock += push; }

        public void Kill(bool byPlayer)
        {
            if (Current == State.Dead) return;
            Current = State.Dead; immune.NotifyKilled(this, byPlayer); gameObject.SetActive(false);
        }

        void Update()
        {
            float dt = Bvr2Time.Delta; if (dt <= 0) return;
            transform.Rotate(new Vector3(0.3f, 1f, 0.15f), spin * dt, Space.Self);
            switch (Current)
            {
                case State.Disabled:
                    // Lift wall hits into the lumen so a leukocyte can reach them.
                    phase += dt;
                    var centre = vessel.Centre(s);
                    if (Vector3.Distance(anchorPos, centre) > vessel.FreeRadius(s, angle) - 2f)
                        anchorPos = Vector3.MoveTowards(anchorPos, centre, dt * 1.5f);
                    transform.position = anchorPos + Vector3.up * (0.08f * Mathf.Sin(phase));
                    break;
                case State.Free when Neutralized:
                {
                    // covered by antibodies: it drifts, clumps and is gone
                    neutralT += dt; phase += dt;
                    s += vessel.FlowAt(s, vessel.Radius(s) * r01, organism ? organism.MeanSpeed : 2.6f).magnitude * 0.1f * dt;
                    transform.position = vessel.PointAt(s, Mathf.Min(vessel.Radius(s) * r01, vessel.FreeRadius(s, angle) - radius), angle) + wobble;
                    transform.localScale = Vector3.one * radius * Mathf.Lerp(1f, 0.2f, Mathf.Clamp01((neutralT - 0.6f) / 0.6f));
                    if (neutralT > 1.2f) Kill(true);
                    break;
                }
                case State.Free when anchored:
                    phase += dt; anchoredT += dt;
                    transform.position = anchorPos + new Vector3(Mathf.Sin(phase * 0.9f), Mathf.Sin(phase * 0.7f + 1f), Mathf.Sin(phase * 1.1f + 2f)) * 0.12f;
                    // remains nobody came for are cleared quietly after a while (other phagocytes, off screen)
                    if (fadeAfter > 0 && anchoredT > fadeAfter) { transform.localScale *= 1f - Mathf.Clamp01(dt * 1.5f); if (anchoredT > fadeAfter + 2f) { Current = State.Dead; gameObject.SetActive(false); } }
                    break;
                case State.Free when wallFlight:
                    AdvanceFromWall(dt);
                    break;
                case State.Free:
                {
                    // drift with the stream (like the player) and steer toward a spot on the wall
                    float mean = organism ? organism.MeanSpeed : 2.6f;
                    float R = vessel.Radius(s);
                    s += vessel.FlowAt(s, R * r01, mean).magnitude * 0.22f * dt;
                    // steer in vessel coordinates toward the chosen spot on the wall
                    r01 = Mathf.MoveTowards(r01, 1f, seek * dt / Mathf.Max(R, 1f));
                    angle = Mathf.MoveTowardsAngle(angle, targetAngle, seek * dt * 12f);
                    targetS += vessel.FlowAt(s, R * r01, mean).magnitude * 0.22f * dt; // the spot it aims at moves on with it
                    s = Mathf.MoveTowards(s, targetS, seek * 0.5f * dt);
                    // a battle arena keeps the virions where the player can reach them (Bvr2Immune.sMin/sMax)
                    if (immune.sMax > immune.sMin) { s = Mathf.Clamp(s, immune.sMin, immune.sMax); targetS = Mathf.Clamp(targetS, immune.sMin, immune.sMax); }
                    phase += dt;
                    wobble = new Vector3(Mathf.Sin(phase * 1.7f), Mathf.Sin(phase * 1.3f + 1f), Mathf.Sin(phase * 2.1f + 2f)) * 0.15f;
                    float wall = vessel.FreeRadius(s, angle);
                    // Staged waves remain in the lumen until cleared. Keep enough room for a
                    // phagocyte to engulf the disabled shell even near a plaque.
                    bool combat = immune.playerFightsViruses && !debris;
                    float rr = Mathf.Min(R * r01, Mathf.Max(0f, wall - (combat ? 1.8f : radius * 0.6f)));
                    knock = Vector3.Lerp(knock, Vector3.zero, 1f - Mathf.Exp(-dt * 2.5f));
                    transform.position = vessel.PointAt(s, rr, angle) + wobble + knock;
                    if (!combat && rr >= wall - radius * 0.65f) { Current = State.Infecting; InfectProgress = 0; immune.NotifyLanded(this); }
                    break;
                }
                case State.Infecting:
                {
                    InfectProgress += dt / infectTime;
                    float sink = Mathf.SmoothStep(0, 1, InfectProgress) * radius * 0.9f;
                    transform.position = vessel.PointAt(s, vessel.FreeRadius(s, angle) - radius * 0.6f + sink, angle);
                    transform.localScale = Vector3.one * radius * (1f + 0.08f * Mathf.Sin(Time.time * 9f));
                    if (InfectProgress >= 1f) { Current = State.Dead; immune.NotifyInfected(this, s, angle); gameObject.SetActive(false); }
                    break;
                }
                case State.Engulfed:
                {
                    if (absorbInto)
                    {
                        engulfT += Time.deltaTime; float ka = Mathf.Clamp01(engulfT / engulfTime);
                        transform.position = Vector3.Lerp(transform.position, absorbInto.position, ka);
                        transform.localScale = Vector3.one * radius * (1f - ka * 0.9f);
                        if (ka >= 1f) { absorbInto = null; Kill(true); }
                        break;
                    }
                    if (!Engulfer) { Current = PlayerDefeated ? State.Disabled : State.Free; break; }
                    engulfT += dt;
                    float k = Mathf.Clamp01(engulfT / engulfTime);
                    Vector3 c = Engulfer.transform.position;
                    transform.position = Vector3.Lerp(transform.position, c + Random.insideUnitSphere * 0.08f * (1f - k), dt * 6f);
                    transform.localScale = Vector3.one * radius * Mathf.Lerp(PlayerDefeated ? 0.72f : 1f, 0.25f, k);
                    if (escapeRoll && k > 0.75f)
                    {
                        // an unmarked virus slips out of the phagocyte
                        Current = State.Free; Engulfer.Released(this); Engulfer = null; transform.localScale = Vector3.one * radius;
                        r01 = Mathf.Clamp(r01 * 0.7f, 0.2f, 0.8f); targetS = s + Random.Range(2f, 8f); targetAngle = angle + Random.Range(-90f, 90f);
                        immune.NotifyEscaped(this);
                        break;
                    }
                    if (k >= 1f) { var e = Engulfer; Engulfer = null; Kill(false); e.Digested(this); }
                    break;
                }
            }
            if (body)
            {
                body.GetPropertyBlock(mpb);
                hitFlash = Mathf.Max(0, hitFlash - dt * 5f);
                float hl = Tagged ? 0.55f + 0.25f * Mathf.Sin(Time.time * 6f) : tag * 0.4f;
                mpb.SetVector("_Inst", new Vector4(0.4f, Mathf.Max(hitFlash, hl), Current == State.Infecting ? InfectProgress : 0f, phase));
                body.SetPropertyBlock(mpb);
            }
        }

        /// <summary>
        /// Drawn towards a point (a phagocyte hand reaching for it, Bvr2Sync): moves in world space and back into
        /// vessel coordinates; a virion that was settling on the wall is lifted off it.
        /// </summary>
        public void PullToward(Vector3 target, float step)
        {
            if (!Alive || anchored || debris || step <= 0f || !vessel) return;
            Vector3 np = Vector3.MoveTowards(transform.position, target, step);
            // The free-flight animation adds wobble after integration. Do not feed that
            // visual offset back into vessel coordinates on every assisted frame.
            Vector3 basePosition = immune.playerFightsViruses && Current == State.Free ? np - wobble : np;
            float ns = vessel.Locate(basePosition, ref pullHint, out var radial);
            float R = Mathf.Max(vessel.Radius(ns), 0.01f);
            s = ns; targetS = ns; angle = vessel.AngleOf(ns, radial); targetAngle = angle;
            r01 = Mathf.Clamp(radial.magnitude / R, 0f, 0.95f);
            if (Current == State.Infecting) { Current = State.Free; InfectProgress = 0f; transform.localScale = Vector3.one * radius; }
            knock = Vector3.zero;
            transform.position = np;
        }
        int pullHint = -1;

        /// <summary>Vessel coordinates (for the wall spot when it infects).</summary>
        public float S => s;
        public float Angle => angle;
    }
}
