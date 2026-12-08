using UnityEngine;

namespace BiologyVR.V2
{
    // Two small lateral vessels on the open stretches of each chapter. Story apertures
    // (the wall layers, tear and infection focus) keep their own independent shader slot.
    internal sealed class Bvr2ScenicBranches
    {
        internal const int Count = 2;
        // Early/late bands in metres along the artery. They are outside the plaque,
        // constriction, combat arenas and wound, or between the fixed training/sensor gates.
        static readonly Vector4[] Bands = {
            new(23f, 26f, 125f, 131f),          // tutorial gates at 36, 116 and 140
            new(970f, 984f, 1100f, 1140f),      // plaques 1010/1036, narrowing from 1196
            new(1388f, 1398f, 1415f, 1424f),    // before the defence line at 1452
            new(1748f, 1756f, 1770f, 1779f),    // wound at 1800
            new(2151f, 2163f, 2233f, 2246f),    // outside the arena at 2173–2219
            new(2271f, 2275f, 2331f, 2333f)     // sensors at 2284, 2322 and 2342
        };
        readonly int sessionSeed = System.Environment.TickCount;
        internal readonly Bvr2SideBranch[] vessels = new Bvr2SideBranch[Count];
        readonly Vector4[] openings = new Vector4[Count];
        static readonly int Windows = Shader.PropertyToID("_B2_BranchWindows");
        Bvr2ChapterBase owner;
        Bvr2Gate[] gates;

        internal void Enter(Bvr2ChapterBase chapter)
        {
            Clear();
            int n = chapter.Number;
            if (n < 1 || n > Bands.Length) return;
            owner = chapter;
            // A retry or checkpoint keeps the same scenery in this play session.
            var random = new System.Random(unchecked(sessionSeed + n * 7919));
            float firstTurn = (float)random.NextDouble();
            var band = Bands[n - 1];
            var game = chapter.game;
            gates ??= Object.FindObjectsByType<Bvr2Gate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < Count; i++)
            {
                float t = (float)random.NextDouble();
                float s = i == 0 ? Mathf.Lerp(band.x, band.y, t) : Mathf.Lerp(band.z, band.w, t);
                float turn = i == 0 ? firstTurn : Mathf.Repeat(firstTurn + 0.35f + 0.3f * (float)random.NextDouble(), 1f);
                float size = Mathf.Lerp(0.66f, 0.77f, (float)random.NextDouble());
                float halfTurn = 1.94f * size / (2f * Mathf.PI * game.vessel.Radius(s));
                var aperture = new Vector4(s, turn, 2.85f * size, halfTurn);
                vessels[i] = Bvr2SideBranch.Create(chapter.transform, game.vessel, aperture, size, true);
                game.blood.ScenicBranches[i] = vessels[i];
            }
        }

        internal void Leave(Bvr2ChapterBase chapter)
        {
            if (owner == chapter) Clear();
        }

        internal void Clear()
        {
            for (int i = 0; i < Count; i++)
            {
                if (owner && owner.game && owner.game.blood) owner.game.blood.ScenicBranches[i] = null;
                if (vessels[i])
                {
                    vessels[i].gameObject.SetActive(false);
                    Object.Destroy(vessels[i].gameObject);
                }
                vessels[i] = null;
                openings[i] = Vector4.zero;
            }
            owner = null;
            Shader.SetGlobalVectorArray(Windows, openings);
        }

        internal void UpdateOpenings(Bvr2Environment env)
        {
            if (!owner) return;
            for (int i = 0; i < Count; i++)
            {
                var branch = vessels[i];
                bool visible = !NearLesson(env, branch);
                if (branch.gameObject.activeSelf != visible) branch.gameObject.SetActive(visible);
                openings[i] = visible ? branch.Aperture : Vector4.zero;
            }
            Shader.SetGlobalVectorArray(Windows, openings);
        }

        bool NearLesson(Bvr2Environment env, Bvr2SideBranch b)
        {
            float margin = b.Aperture.z + 3f;
            if (env.windowOn && Mathf.Abs(env.windowS - b.MouthS) < margin + env.windowHalfLength) return true;
            foreach (var zone in env.vessel.zones)
                if (zone.active && Mathf.Abs(zone.centre - b.MouthS) < margin + zone.halfWidth) return true;
            foreach (var gate in gates)
                if (gate && gate.isActiveAndEnabled && Mathf.Abs(gate.s - b.MouthS) < margin + gate.radius) return true;
            return owner.game.blood.NearStudy(b.Mouth);
        }
    }
}
