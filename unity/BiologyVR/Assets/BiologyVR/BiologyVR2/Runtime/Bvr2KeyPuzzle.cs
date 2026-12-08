using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BiologyVR.V2
{
    /// <summary>
    /// Rotate the virion and dock a Y on each matching spike. The ring at the foot of a
    /// matching spike echoes the antibody's paratope. The docking tips start bare.
    /// </summary>
    public sealed class Bvr2KeyPuzzle : MonoBehaviour
    {
        public Bvr2Input input; public Bvr2Fx fx; public Bvr2Audio audioDirector;
        public Mesh capsidMesh, sphereMesh, coneMesh, ringMesh, antibodyMesh, stalkMesh; public Material holoMaterial, glowMaterial, antibodyMaterial;
        public int needed = 3;
        public float turnSpeed = 95f, alignDeg = 24f;

        public int Locks { get; private set; }
        public int Mistakes { get; private set; }
        public bool Done => Locks >= needed;
        public bool Showing { get; private set; }
        public bool InputReady { get; set; }

        class Spike { public Transform root; public Renderer needle; public bool matches, locked; }
        readonly List<Spike> spikes = new List<Spike>();
        Transform root, virion, antibody, guide; Renderer guideR; MaterialPropertyBlock mpb; float flash; Color flashColor;
        Text progressLabel;
        const float SpikeTip = 0.175f;
        static readonly Vector3 BindingArm = new Vector3(0.32f, 0.95f, 0); // outer end of the right arm in Antibody.mesh

        void Awake() { mpb = new MaterialPropertyBlock(); }

        public void ResetScore() { Locks = 0; Mistakes = 0; }

        public void Show(Transform parent, Vector3 position, Quaternion rotation)
        {
            Hide();
            ResetScore();
            Showing = true; InputReady = true;
            root = new GameObject("Key Puzzle").transform; root.SetParent(parent, true);
            root.position = position; root.rotation = rotation;
            virion = new GameObject("Virion").transform; virion.SetParent(root, false); virion.localPosition = new Vector3(-0.12f, 0, 0);
            Part("Capsid", capsidMesh, holoMaterial, virion, Vector3.zero, Vector3.one * 0.1f);
            // Space sites around a sphere. Each alignment cone contains at most one shaft at the default count.
            int sites = Mathf.Max(12, needed * 4);
            for (int i = 0; i < sites; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / sites;
                float radius = Mathf.Sqrt(1f - y * y);
                float turn = i * 2.39996323f; // golden angle
                var direction = new Vector3(radius * Mathf.Cos(turn), y, radius * Mathf.Sin(turn));
                spikes.Add(MakeSpike(direction, i % 4 == 0 && i / 4 < needed));
            }
            var panel = Bvr2Ui.Canvas("Docking instructions", root, new Vector2(1020f, 124f), 0.00055f, 78);
            panel.localPosition = new Vector3(0f, 0.27f, 0f);
            Bvr2Ui.Panel(panel, Bvr2Style.Panel, "Back");
            var title = Bvr2Ui.Rect(panel, "Progress", new Vector2(0f, 0.47f), Vector2.one);
            progressLabel = Bvr2Ui.Label(title, $"Подбери антитело · {Locks}/{needed}", 52, Bvr2Style.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            var hint = Bvr2Ui.Rect(panel, "Controls", Vector2.zero, new Vector2(1f, 0.47f));
            var controls = input && input.IsXR ? "Стик — вращать · курок — пристыковать" : "WASD — вращать · ЛКМ — пристыковать";
            Bvr2Ui.Fit(Bvr2Ui.Label(hint, controls, 42, Bvr2Style.Ally), 32, 42);
            // antibody on the right, paratope (its arm tips) shows the key shape
            antibody = new GameObject("Antibody").transform; antibody.SetParent(root, false);
            antibody.localPosition = new Vector3(0.3f, 0, 0); antibody.localRotation = Quaternion.Euler(0, 0, 90f);
            Part("Y", antibodyMesh, antibodyMaterial, antibody, Vector3.zero, Vector3.one * 0.13f);
            for (int a = -1; a <= 1; a += 2)
            {
                var t = Part("Paratope", ringMesh, glowMaterial, antibody, new Vector3(a * BindingArm.x, BindingArm.y, 0) * 0.13f, Vector3.one * 0.014f);
                t.transform.localRotation = Quaternion.Euler(90, 0, 0);
                Glow(t.GetComponent<Renderer>(), new Color(1f, 0.85f, 0.4f));
            }
            // guide ring between them: where a spike has to point
            var g = Part("Guide", ringMesh, glowMaterial, root, new Vector3(0.11f, 0, 0), Vector3.one * 0.045f);
            g.transform.localRotation = Quaternion.Euler(0, 90, 0); guide = g.transform; guideR = g.GetComponent<Renderer>();
            virion.localRotation = Quaternion.Euler(20, 140, 0);
            fx?.Shock(root.position, -root.forward, new Color(1f, 0.85f, 0.4f), 0.05f, 0.7f, 0.5f);
        }

        Spike MakeSpike(Vector3 direction, bool matches)
        {
            var site = new GameObject("Spike").transform;
            site.SetParent(virion, false);
            site.localRotation = Quaternion.FromToRotation(Vector3.up, direction);
            // The cone's apex is at its origin, with its broad base along local +Z.
            var needle = Part("Bare spike", coneMesh, glowMaterial, site, Vector3.up * SpikeTip, new Vector3(0.018f, 0.018f, 0.083f));
            needle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (matches)
            {
                var collar = Part("Epitope ring at base", ringMesh, glowMaterial, site, Vector3.up * 0.108f, Vector3.one * 0.020f);
                collar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Glow(collar.GetComponent<Renderer>(), new Color(1f, 0.78f, 0.32f));
            }
            return new Spike { root = site, needle = needle.GetComponent<Renderer>(), matches = matches };
        }

        GameObject Part(string name, Mesh mesh, Material mat, Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        void Glow(Renderer r, Color c) { mpb.Clear(); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb); }

        public void Hide()
        {
            if (root) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            root = null; spikes.Clear(); Showing = false;
        }

        /// <summary>The spike now pointing at the antibody (within the alignment cone), if any.</summary>
        Spike Aligned(out float angle)
        {
            Spike best = null; angle = alignDeg;
            Vector3 axis = (antibody.position - virion.position).normalized;
            foreach (var s in spikes)
            {
                if (s.locked) continue;
                float a = Vector3.Angle(s.root.up, axis);
                if (a < angle) { angle = a; best = s; }
            }
            return best;
        }

        void Update()
        {
            if (!Showing || !root || Bvr2Pause.Active) return;
            float dt = Time.unscaledDeltaTime;
            Vector2 m = InputReady && input ? input.Move : Vector2.zero;
            if (m.sqrMagnitude > 0.01f)
            {
                virion.Rotate(root.up, -m.x * turnSpeed * dt, Space.World);
                virion.Rotate(root.right, m.y * turnSpeed * dt, Space.World);
            }
            var al = Aligned(out _);
            foreach (var s in spikes)
            {
                Color c = s.locked ? new Color(1f, 0.8f, 0.3f) : s == al ? (s.matches ? new Color(1f, 0.9f, 0.5f) : new Color(1f, 0.5f, 0.4f)) : new Color(0.75f, 0.9f, 1f);
                Glow(s.needle, c);
            }
            flash = Mathf.MoveTowards(flash, 0, dt * 2f);
            Color gc = al == null ? new Color(0.5f, 0.8f, 1f, 0.5f) : al.matches ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.45f, 0.35f);
            Glow(guideR, Color.Lerp(gc, flashColor, flash));
            guide.localScale = Vector3.one * 0.045f * (1f + 0.15f * flash);
            antibody.localPosition = new Vector3(0.3f + 0.02f * Mathf.Sin(Time.unscaledTime * 2f), 0, 0);
            if (InputReady && input && (input.ToolDown || input.ScanDown)) TryDock();
        }

        /// <summary>Dock the antibody on the aligned spike (also used by tests).</summary>
        public bool TryDock()
        {
            if (!Showing || !InputReady || Done || Bvr2Pause.Active) return false;
            var al = Aligned(out _);
            if (al == null) { flash = 0.6f; flashColor = new Color(0.5f, 0.8f, 1f); audioDirector?.Play("UI_Hover", 0.6f, 0.8f); return false; }
            if (!al.matches)
            {
                Mistakes++; flash = 1f; flashColor = Bvr2Style.Danger;
                audioDirector?.Play("SFX_Error", 0.7f); Bvr2Haptics.Pulse(false, 0.4f, 0.1f);
                fx?.Burst(al.root.TransformPoint(Vector3.up * SpikeTip), Bvr2Style.Danger, 12, 0.6f, 0.012f, 0.4f);
                return false;
            }
            al.locked = true; Locks++;
            progressLabel.text = $"Подбери антитело · {Locks}/{needed}";
            flash = 1f; flashColor = new Color(1f, 0.85f, 0.4f);
            // Seat one binding arm exactly on the exposed apex. The other arm and stem remain visible.
            const float size = 0.082f;
            var orientation = Quaternion.Euler(0f, 0f, -162f);
            Vector3 position = Vector3.up * SpikeTip - orientation * (BindingArm * size);
            var y = Part("Docked Antibody", antibodyMesh, antibodyMaterial, al.root, position, Vector3.one * size);
            y.transform.localRotation = orientation;
            audioDirector?.Play("BVR2_Lock", 0.9f, 0.9f + Locks * 0.1f); Bvr2Haptics.Pulse(false, 0.6f, 0.12f);
            fx?.Burst(al.root.TransformPoint(Vector3.up * SpikeTip), new Color(1f, 0.85f, 0.4f), 24, 0.8f, 0.012f, 0.6f);
            return true;
        }

        /// <summary>Test hook: turn the next unlocked key spike toward the antibody.</summary>
        public void AutoAlign()
        {
            if (!root) return;
            foreach (var s in spikes)
            {
                if (s.locked || !s.matches) continue;
                Vector3 axis = (antibody.position - virion.position).normalized;
                virion.rotation = Quaternion.FromToRotation(s.root.up, axis) * virion.rotation;
                return;
            }
        }

        /// <summary>Test hook: point a wrong spike at the antibody (to check the bounce).</summary>
        public void AutoAlignWrong()
        {
            if (!root) return;
            foreach (var s in spikes)
            {
                if (s.locked || s.matches) continue;
                Vector3 axis = (antibody.position - virion.position).normalized;
                virion.rotation = Quaternion.FromToRotation(s.root.up, axis) * virion.rotation;
                return;
            }
        }
    }
}
