using System;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>
    /// One endothelial cell of the infection focus (chapter 5). An infected cell is swollen, buds new virions
    /// and shows "flags" — pieces of viral proteins on its surface (MHC I). A T-killer that reaches an infected
    /// cell makes it die by apoptosis: it shrinks and falls apart into vesicles. A T-killer sent to a healthy
    /// cell damages the wall.
    /// </summary>
    public sealed class Bvr2WallCell : MonoBehaviour
    {
        public enum State { Alive, Dying, Dead, Damaged }
        public Renderer body; public Transform flags;
        public bool infected;
        public float s, angleDeg;
        public State Current { get; private set; } = State.Alive;
        public bool InfectedAlive => infected && Current == State.Alive && isActiveAndEnabled;
        public const int RequiredWallHits = 5;
        public int WallHits { get; private set; }
        public int HitsRequired => VirusSource && !VioletSource ? 2 : RequiredWallHits;
        public bool CanShootMarkedTarget => marked && armed && InfectedAlive && gameObject.activeInHierarchy;
        public bool CanShootInCombat => marked ? CanShootMarkedTarget : InfectedAlive && VirusSource && sourceVisible;
        public Vector3 MarkedAimPoint => transform.TransformPoint(Vector3.up * 0.62f);
        public bool Targeted { get; set; }
        public bool VirusSource { get; private set; }
        public bool VioletSource { get; private set; }
        public bool InfectedByLanding { get; private set; }
        public bool CanSeedInfection => !marked && !infected && Current == State.Alive && isActiveAndEnabled;
        public bool CanReceiveInfection => susceptible && CanSeedInfection;
        public bool CanBud => InfectedAlive && sourceVisible && VirusSource && VioletSource;
        public const float MaturationSeconds = 4.5f;
        [Tooltip("Infected cells show their flags (pieces of viral proteins) once the T-killers are in play.")] public bool flagsShown;
        public event Action<Bvr2WallCell> OnApoptosis, OnDamaged;

        Bvr2Vessel vessel; Bvr2Immune immune; Bvr2Fx fx; Bvr2Audio audioDirector;
        float dieT, phase; Vector3 baseScale = new Vector3(1.5f, 0.7f, 1.5f); MaterialPropertyBlock mpb;
        static readonly Color Healthy = new Color(1f, 0.62f, 0.6f), Sick = new Color(0.72f, 0.5f, 0.82f), Hurt = new Color(0.45f, 0.18f, 0.16f);
        static readonly Color MarkedGlow = new Color(0.58f, 0.20f, 0.96f);
        static readonly Color GreenGlow = new Color(0.25f, 0.96f, 0.22f);
        Color InfectionColor => VirusSource && !VioletSource ? Color.Lerp(GreenGlow, MarkedGlow, MaturingTint) : MarkedGlow;
        float MaturingTint => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(MaturationSeconds - 1.15f, MaturationSeconds, maturity));
        GameObject markedModel;
        Renderer membrane;
        readonly Renderer[] receptors = new Renderer[RequiredWallHits];
        Bvr2Scannable targetScan;
        SphereCollider targetCollider;
        Vector3 stockCenter;
        float stockRadius, hitFlash;
        string stockScanName;
        bool marked, armed;
        bool susceptible, sourceVisible;
        float maturity;

        void Awake() { mpb = new MaterialPropertyBlock(); targetCollider = GetComponent<SphereCollider>(); phase = UnityEngine.Random.value * 10f; }

        public void Setup(Bvr2Vessel v, Bvr2Immune imm, Bvr2Fx f, Bvr2Audio a, float sPos, float angle, bool isInfected, bool source, bool violet, bool canBeInfected)
        {
            ResetMarkedTarget(isInfected);
            vessel = v; immune = imm; fx = f; audioDirector = a; s = sPos; angleDeg = angle; infected = isInfected;
            VirusSource = source; VioletSource = violet;
            susceptible = canBeInfected; sourceVisible = false; maturity = 0f; InfectedByLanding = false;
            Current = State.Alive; Targeted = false; dieT = 0;
            Vector3 p = v.SurfacePoint(s, angleDeg, -0.1f);
            transform.position = p; transform.rotation = Quaternion.LookRotation(v.Tangent(s), (v.Centre(s) - p).normalized);
            baseScale = infected ? new Vector3(1.25f, 0.8f, 1.25f) : new Vector3(1.05f, 0.42f, 1.05f);
            transform.localScale = baseScale;
            if (body) body.gameObject.SetActive(true);
            flagsShown = false; if (flags) flags.gameObject.SetActive(false);
            gameObject.SetActive(true);
        }

        void ShowReceptors()
        {
            if (!markedModel)
            {
                var art = Resources.Load<GameObject>("Bvr2MarkedEndothelium");
                if (art)
                {
                    markedModel = Instantiate(art, transform, false);
                    foreach (var renderer in markedModel.GetComponentsInChildren<Renderer>(true))
                    {
                        renderer.sharedMaterial = body.sharedMaterial;
                        if (renderer.name == "Cell_Membrane") membrane = renderer;
                        for (int i = 0; i < receptors.Length; i++)
                            if (renderer.name == "T_Receptor_" + (i + 1)) receptors[i] = renderer;
                    }
                }
                else Debug.LogError("Missing Bvr2MarkedEndothelium wall target model", this);
            }
            if (markedModel)
            {
                markedModel.SetActive(true);
                UpdateReceptors();
                body.enabled = false;
            }
            flagsShown = !markedModel;
            if (flags) flags.gameObject.SetActive(flagsShown);
            DrawMarkedSurface();
        }

        public void ShowSource(bool visible)
        {
            if (!VirusSource || !InfectedAlive) return;
            sourceVisible = visible;
            if (visible) ShowReceptors();
            else
            {
                if (markedModel) markedModel.SetActive(false);
                body.enabled = true;
                flagsShown = false;
                if (flags) flags.gameObject.SetActive(false);
            }
        }

        public void InfectOnContact()
        {
            if (CanReceiveInfection && TrySeedInfection()) InfectedByLanding = true;
        }

        public bool TrySeedInfection(bool violet = false)
        {
            if (!CanSeedInfection) return false;
            infected = VirusSource = true;
            VioletSource = violet; maturity = 0f; WallHits = 0;
            baseScale = new Vector3(1.25f, 0.8f, 1.25f);
            transform.localScale = baseScale;
            ShowSource(true);
            fx?.Shock(MarkedAimPoint, transform.up, InfectionColor, 0.15f, 1.5f, 0.55f);
            fx?.Burst(MarkedAimPoint, InfectionColor, 12, 0.9f, 0.035f, 0.45f);
            return true;
        }

        public Bvr2Virus BudVirus(bool armored)
        {
            if (!CanBud) return null;
            var virion = immune.Spawn(s, angleDeg, 0.5f, 0.12f, 8f, armored);
            if (!virion) return null;
            Vector3 bud = transform.TransformPoint(Vector3.up * 0.48f);
            virion.BudFromWall(this, bud);
            hitFlash = 0.9f;
            fx?.Shock(bud, transform.up, InfectionColor, 0.14f, 0.94f, 0.45f);
            return virion;
        }

        /// <summary>Expose the one scan objective. The five antibody bursts are gated by ArmMarkedTarget.</summary>
        public void ShowMarkedTarget()
        {
            if (!InfectedAlive || marked) return;
            marked = true;
            baseScale *= 1.5f;
            Targeted = true;
            ShowReceptors();
            targetScan = GetComponent<Bvr2Scannable>();
            if (targetScan)
            {
                stockScanName = targetScan.displayName;
                targetScan.displayName = "Клетка с Т-метками";
                targetScan.scannable = true;
                if (membrane) targetScan.highlight = membrane;
            }
            if (targetCollider)
            {
                stockCenter = targetCollider.center; stockRadius = targetCollider.radius;
                targetCollider.center = Vector3.up * 0.24f; targetCollider.radius = 1.15f;
            }
            DrawMarkedSurface();
        }

        public void ArmMarkedTarget()
        {
            if (!marked || armed || !InfectedAlive) return;
            armed = true; hitFlash = 0.5f;
            if (targetScan) targetScan.scannable = false;
            fx?.Shock(MarkedAimPoint, transform.up, new Color(0.85f, 0.62f, 1f), 0.15f, 1.3f, 0.35f);
        }

        public bool HitMarkedTarget() => CanShootMarkedTarget && TakeCombatShot();

        public bool TakeCombatShot()
        {
            if (!CanShootInCombat) return false;
            var receptor = receptors[HitsRequired - 1 - WallHits];
            var impact = receptor ? receptor.bounds.center : MarkedAimPoint;
            if (receptor) receptor.enabled = false;
            WallHits++; hitFlash = 1f;
            fx?.Burst(impact, new Color(1f, 0.80f, 0.54f), 9, 1.3f, 0.04f, 0.25f);
            if (WallHits == HitsRequired) Hit();
            return true;
        }

        void UpdateReceptors()
        {
            for (int i = 0; i < receptors.Length; i++)
                if (receptors[i]) receptors[i].enabled = i < HitsRequired - WallHits;
        }

        internal float ShotIntersection(Vector3 from, Vector3 to, Ray ray, float length)
        {
            float fraction = float.PositiveInfinity;
            if (targetCollider && targetCollider.enabled && targetCollider.Raycast(ray, out var hit, length))
                fraction = hit.distance / length;
            if (Bvr2Blaster.SegmentHit(from, to, MarkedAimPoint, 0.5f, out var receptorHit))
                fraction = Mathf.Min(fraction, receptorHit);
            return fraction;
        }

        void ResetMarkedTarget(bool isInfected)
        {
            if (markedModel) markedModel.SetActive(false);
            if (body) body.enabled = true;
            if (marked)
            {
                if (targetScan) { targetScan.scannable = isInfected; targetScan.displayName = stockScanName; targetScan.highlight = body; }
                if (targetCollider) { targetCollider.center = stockCenter; targetCollider.radius = stockRadius; }
            }
            marked = armed = false;
            WallHits = 0; hitFlash = 0f;
        }

        void DrawMarkedSurface()
        {
            if (!markedModel) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f + phase);
            float damage = WallHits / (float)HitsRequired;
            mpb.Clear();
            bool green = VirusSource && !VioletSource;
            mpb.SetColor("_BaseColor", (green ? Color.Lerp(new Color(0.22f, 1f, 0.23f), Color.white, MaturingTint) : Color.white) * (1f - 0.32f * damage));
            mpb.SetColor("_Emission", InfectionColor * ((green ? 0.30f : 0.12f) + (armed ? 0.04f : 0.12f) * pulse) + Color.white * (0.48f * hitFlash));
            mpb.SetColor("_Rim", InfectionColor * 0.3f);
            if (membrane) membrane.SetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", Color.white);
            mpb.SetColor("_Emission", new Color(1f, 0.77f, 0.47f) * (0.24f + 0.12f * pulse + 0.24f * hitFlash));
            foreach (var receptor in receptors) if (receptor && receptor.enabled) receptor.SetPropertyBlock(mpb);
        }

        /// <summary>A T-killer has reached this cell.</summary>
        public void Hit()
        {
            if (Current != State.Alive || ((marked || VirusSource) && WallHits < HitsRequired)) return;
            if (infected)
            {
                Current = State.Dying; dieT = 0;
                if (!marked) audioDirector?.PlayAt("BVR2_Apoptosis", transform.position, 0.45f);
                OnApoptosis?.Invoke(this);
            }
            else
            {
                Current = State.Damaged;
                fx?.Burst(transform.position, Bvr2Style.Danger, 26, 2f, 0.05f, 0.7f);
                fx?.Shock(transform.position, transform.up, Bvr2Style.Danger, 0.2f, 2f, 0.6f);
                audioDirector?.PlayAt("BVR2_Crack", transform.position, 0.8f);
                OnDamaged?.Invoke(this);
            }
        }

        void Update()
        {
            float dt = Bvr2Time.Delta, t = Time.time + phase;
            if (markedModel && markedModel.activeSelf)
            {
                hitFlash = Mathf.MoveTowards(hitFlash, 0, dt * 5f);
                DrawMarkedSurface();
            }
            switch (Current)
            {
                case State.Alive:
                {
                    if (sourceVisible && VirusSource && !VioletSource)
                    {
                        maturity += dt;
                        if (maturity >= MaturationSeconds)
                        {
                            VioletSource = true; hitFlash = 0.5f;
                            UpdateReceptors();
                            fx?.Shock(MarkedAimPoint, transform.up, MarkedGlow, 0.2f, 1.3f, 0.5f);
                        }
                    }
                    float swell = infected ? 1f + 0.06f * Mathf.Sin(t * 3.1f) : 1f + 0.02f * Mathf.Sin(t * 1.3f);
                    transform.localScale = baseScale * swell;
                    if (body.enabled) Tint(infected && !VirusSource ? Sick : Healthy, infected && !VirusSource ? 0.25f + 0.1f * Mathf.Sin(t * 3.1f) : 0.05f);
                    break;
                }
                case State.Dying:
                {
                    // apoptosis: the cell shrinks, wrinkles and falls apart into vesicles
                    dieT += dt;
                    float k = Mathf.Clamp01(dieT / 1.6f);
                    transform.localScale = baseScale * Mathf.Lerp(1f, 0.3f, k) * (1f + 0.08f * Mathf.Sin(dieT * 30f) * (1f - k));
                    if (flags) flags.gameObject.SetActive(flagsShown && k < 0.5f);
                    Tint(Color.Lerp(Sick, new Color(0.9f, 0.85f, 1f), k), 0.3f * (1f - k));
                    if (k >= 1f)
                    {
                        Current = State.Dead;
                        fx?.Burst(transform.position, new Color(0.95f, 0.85f, 1f), 22, 1.1f, 0.08f, 1f);
                        if (immune) for (int i = 0; i < 3; i++) immune.SpawnDebris(transform.position + transform.up * 0.5f + UnityEngine.Random.insideUnitSphere * 0.5f);
                        if (body) body.gameObject.SetActive(false);
                        if (markedModel) markedModel.SetActive(false);
                        if (!marked && VirusSource)
                        {
                            // Endothelium covers the cleared site. It can receive another live virus.
                            Current = State.Alive; infected = VirusSource = VioletSource = sourceVisible = false;
                            susceptible = true; flagsShown = false;
                            baseScale = new Vector3(1.05f, 0.42f, 1.05f);
                            transform.localScale = baseScale;
                            if (body) { body.gameObject.SetActive(true); body.enabled = true; Tint(Healthy, 0.05f); }
                        }
                    }
                    break;
                }
                case State.Damaged:
                    transform.localScale = baseScale * 0.85f;
                    Tint(Hurt, 0.15f + 0.1f * Mathf.Sin(t * 8f));
                    break;
            }
            if (flags && Current == State.Alive) flags.gameObject.SetActive(flagsShown && infected && !(markedModel && markedModel.activeSelf));
            if (flags && flags.gameObject.activeSelf)
                for (int i = 0; i < flags.childCount; i++) flags.GetChild(i).localRotation = Quaternion.Euler(Mathf.Sin(t * 2f + i) * 12f, i * 72f, 0);
        }

        void Tint(Color c, float emission)
        {
            if (!body) return;
            mpb.Clear(); mpb.SetColor("_BaseColor", c); mpb.SetColor("_Emission", c * emission); body.SetPropertyBlock(mpb);
        }
    }
}
