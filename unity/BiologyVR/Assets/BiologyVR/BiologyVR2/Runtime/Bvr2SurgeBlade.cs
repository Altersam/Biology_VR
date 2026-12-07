using System.Collections.Generic;
using UnityEngine;

namespace BiologyVR.V2
{
    /// <summary>Left-hand cuts during the last surge. The blade tests the same live virions the player can see.</summary>
    public sealed class Bvr2SurgeBlade
    {
        const float Length = 0.82f, SwingTime = 0.3f;
        readonly Bvr2Game game;
        readonly Transform root;
        readonly LineRenderer blade;
        readonly List<Fragment> fragments = new List<Fragment>();
        static readonly Color Violet = new Color(0.82f, 0.44f, 1f);
        Vector3 lastBase, lastTip;
        bool tracked;
        float swing, direction;

        sealed class Fragment { public Transform mesh; public Vector3 velocity; public float age, size; }

        public Bvr2SurgeBlade(Bvr2Game game, Transform parent)
        {
            this.game = game;
            root = new GameObject("Surge blade").transform;
            root.SetParent(parent, false);
            blade = root.gameObject.AddComponent<LineRenderer>();
            blade.sharedMaterial = game.blaster.glowMaterial;
            blade.useWorldSpace = true;
            blade.positionCount = 2;
            blade.startWidth = 0.035f; blade.endWidth = 0.012f; blade.numCapVertices = 4;
            blade.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Color", Violet * 2f);
            blade.SetPropertyBlock(tint);
            End();
        }

        public void Begin()
        {
            tracked = false; swing = 0; direction = 1;
            root.gameObject.SetActive(true);
        }

        public void End()
        {
            root.gameObject.SetActive(false);
            foreach (var piece in fragments) piece.mesh.gameObject.SetActive(false);
        }

        public void Pause() => tracked = false;

        public void Tick(bool autoplay)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) { Pause(); return; }
            var rig = game.rig;
            Vector3 start = game.scanner.tip.position, aim = rig.leftHand.forward;
            var head = rig.head.transform;
            // Each exposed purple core comes out of its own lesion into the left hand's reach.
            // Tracking the head also keeps it reachable if the player swims away from the wall.
            Vector3 catchPoint = head.TransformPoint(new Vector3(-0.31f, -0.22f, rig.IsXR ? 0.75f : 1.15f));
            Bvr2Virus closest = null; float best = float.MaxValue;
            int incoming = 0;
            foreach (var virus in game.immune.viruses)
            {
                if (!CanCut(virus) || !virus.WallFocus) continue;
                Vector3 lane = incoming++ == 0 ? catchPoint : catchPoint + head.up * 0.37f - head.right * 0.10f;
                virus.ApproachBlade(lane, dt * 5.5f);
                float dist = (virus.transform.position - start).sqrMagnitude;
                if (dist < best) { best = dist; closest = virus; }
            }
            bool synthetic = !rig.IsXR || autoplay;
            if (synthetic)
            {
                if (autoplay && closest) aim = (closest.transform.position - start).normalized;
                bool request = autoplay ? closest && best < 1f : game.input.ScanDown;
                if (request && swing <= 0f) { swing = SwingTime; direction = -direction; game.sound.Play("BVR2_Swish", 0.55f); }
                swing = Mathf.Max(0f, swing - dt);
                aim = Quaternion.AngleAxis((2f * Mathf.SmoothStep(0f, 1f, swing / SwingTime) - 1f) * 55f * direction, head.up) * aim;
            }

            Vector3 tip = start + aim * Length;
            blade.SetPosition(0, start); blade.SetPosition(1, tip);
            // Compare poses in tracking space. Swimming or a snap turn alone must not count as a swing.
            var space = rig.cameraOffset;
            Vector3 priorBase = space.TransformPoint(lastBase), priorTip = space.TransformPoint(lastTip);
            Vector3 swipe = tip - priorTip;
            if (tracked && (!synthetic || swing > 0f) && Mathf.Max(swipe.magnitude, (start - priorBase).magnitude) > 0.65f * dt)
            {
                foreach (var virus in game.immune.viruses)
                {
                    if (!CanCut(virus)) continue;
                    Vector3 p = virus.transform.position;
                    for (int i = 0; i <= 6; i++)
                    {
                        float along = i / 6f;
                        if (Bvr2Blaster.DistanceToSegment(p, Vector3.Lerp(priorBase, priorTip, along), Vector3.Lerp(start, tip, along)) > virus.TargetRadius * 0.82f + 0.04f) continue;
                        Vector3 normal = Vector3.Cross(aim, swipe).normalized;
                        if (normal.sqrMagnitude < 0.5f) normal = head.up;
                        Split(virus, normal);
                        virus.Kill(true);
                        game.sound.Play("BVR2_Slice", 0.9f);
                        Bvr2Haptics.Pulse(true, 0.68f, 0.07f);
                        break;
                    }
                }
            }
            lastBase = space.InverseTransformPoint(start); lastTip = space.InverseTransformPoint(tip); tracked = true;
            foreach (var piece in fragments)
            {
                if (!piece.mesh.gameObject.activeSelf) continue;
                piece.age += dt;
                if (piece.age >= 0.45f) { piece.mesh.gameObject.SetActive(false); continue; }
                piece.mesh.position += piece.velocity * dt;
                piece.mesh.localScale = Vector3.one * piece.size * (1f - Mathf.SmoothStep(0f, 1f, piece.age / 0.45f));
            }
        }

        static bool CanCut(Bvr2Virus v) => v && v.gameObject.activeSelf && v.Alive && v.armored && !v.Neutralized && !v.Engulfer;

        void Split(Bvr2Virus virus, Vector3 normal)
        {
            for (int side = 0; side < 2; side++)
            {
                Fragment piece = fragments.Find(f => !f.mesh.gameObject.activeSelf);
                if (piece == null)
                {
                    var obj = new GameObject("Capsid fragment");
                    obj.transform.SetParent(root, false);
                    obj.AddComponent<MeshFilter>();
                    obj.AddComponent<MeshRenderer>().sharedMaterial = game.immune.hedgehogTemplate.body.sharedMaterial;
                    piece = new Fragment { mesh = obj.transform }; fragments.Add(piece);
                }
                piece.mesh.GetComponent<MeshFilter>().sharedMesh = side == 0 ? game.diorama.virusHalfA : game.diorama.virusHalfB;
                piece.age = 0f; piece.size = virus.TargetRadius;
                piece.mesh.SetPositionAndRotation(virus.transform.position, Quaternion.FromToRotation(Vector3.up, normal));
                piece.velocity = normal * (side == 0 ? 1.55f : -1.55f);
                piece.mesh.gameObject.SetActive(true);
            }
            game.fx.Burst(virus.transform.position, Violet, 15, 1.6f, 0.035f, 0.35f);
        }
    }
}
