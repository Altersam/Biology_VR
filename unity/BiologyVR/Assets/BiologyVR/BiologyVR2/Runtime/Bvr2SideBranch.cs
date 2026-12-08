using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BiologyVR.V2
{
    /// <summary>A perfused, blind-to-the-player side passage at the infection focus.</summary>
    public sealed class Bvr2SideBranch : MonoBehaviour
    {
        public const int CellCount = 14;
        public const int ScenicCellCount = 8;
        const int Rings = 22, Sides = 36;
        const float ApproachLength = 16f, BranchLength = 20f;
        public float MouthS { get; private set; }
        public Vector4 Aperture { get; private set; } // centre s, turn, half-length, half-turn
        public int StreamCount { get; private set; }
        public Vector3 Mouth => transform.position;
        public Vector3 OutletDirection { get; private set; }
        Vector3 along, across;
        Mesh lumen;
        float travel, size;

        public static Bvr2SideBranch Create(Transform parent, Bvr2Vessel vessel, Bvr2Environment env)
            => Create(parent, vessel, new Vector4(env.windowS, env.windowAngle01, env.windowHalfLength, env.windowHalfAngle01), 1f, false);

        public static Bvr2SideBranch Create(Transform parent, Bvr2Vessel vessel, Vector4 aperture, float size, bool scenic)
        {
            var go = new GameObject(scenic ? "Small side artery" : "Side artery");
            go.transform.SetParent(parent, true);
            var branch = go.AddComponent<Bvr2SideBranch>();
            branch.Aperture = aperture;
            branch.size = size;
            branch.StreamCount = scenic ? ScenicCellCount : CellCount;
            branch.MouthS = aperture.x;
            float angle = aperture.y * 360f;
            go.transform.position = vessel.SurfacePoint(aperture.x, angle);
            branch.along = vessel.Tangent(aperture.x);
            branch.OutletDirection = (branch.Mouth - vessel.Centre(aperture.x)).normalized;
            branch.across = Vector3.Cross(branch.along, branch.OutletDirection).normalized;
            branch.lumen = branch.BuildLumen(vessel, angle, aperture.z, aperture.w * 360f);
            go.AddComponent<MeshFilter>().sharedMesh = branch.lumen;
            var wall = go.AddComponent<MeshRenderer>();
            wall.sharedMaterial = vessel.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_DaughterWall", 1f);
            wall.SetPropertyBlock(properties);
            wall.shadowCastingMode = ShadowCastingMode.Off;
            wall.receiveShadows = false;
            return branch;
        }

        Vector3 Centre(float t) => OutletDirection * (13f * t - 3f * t * t)
                                + along * (3f * t + 11f * t * t);

        Vector3 Tangent(float t) => (OutletDirection * (13f - 6f * t) + along * (3f + 22f * t)).normalized;

        Mesh BuildLumen(Bvr2Vessel vessel, float angle, float halfLength, float halfAngle)
        {
            int stride = Sides + 1;
            var vertices = new Vector3[(Rings + 1) * stride];
            var normals = new Vector3[vertices.Length];
            var tangents = new Vector4[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var centres = new List<Vector3>(vertices.Length);
            var triangles = new int[Rings * Sides * 6];
            int ti = 0;
            for (int r = 0; r <= Rings; r++)
            {
                float t = (float)r / Rings;
                var axis = Tangent(t);
                var narrow = Vector3.Cross(axis, across).normalized;
                var centre = Centre(t) * size;
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 5.5f));
                for (int side = 0; side <= Sides; side++)
                {
                    int i = r * stride + side;
                    float turn = (float)side / Sides, theta = turn * 2f * Mathf.PI;
                    float co = Mathf.Cos(theta), si = Mathf.Sin(theta);
                    // The lip overlaps the elliptical cut on the actual curved (and pulsing) parent wall.
                    float ss = MouthS + 1.10f * halfLength * co;
                    var lip = vessel.SurfacePoint(ss, angle + 1.10f * halfAngle * si, 0.09f) - Mouth;
                    float radius = size * Mathf.Lerp(1.40f, 1.04f, t);
                    vertices[i] = centre + Vector3.Lerp(lip, radius * (narrow * co + across * si), blend);
                    centres.Add(Vector3.Lerp(vessel.Centre(ss) - Mouth, centre, blend));
                    uv[i] = new Vector2(Mathf.Lerp(ss, MouthS + size * BranchLength * t, blend), turn);
                    if (side == Sides || r == Rings) continue;
                    triangles[ti++] = i; triangles[ti++] = i + 1; triangles[ti++] = i + stride;
                    triangles[ti++] = i + 1; triangles[ti++] = i + stride + 1; triangles[ti++] = i + stride;
                }
            }
            for (int r = 0; r <= Rings; r++)
            for (int side = 0; side <= Sides; side++)
            {
                int i = r * stride + side;
                Vector3 down = vertices[Mathf.Min(r + 1, Rings) * stride + side] - vertices[Mathf.Max(0, r - 1) * stride + side];
                Vector3 round = vertices[r * stride + (side + 1) % Sides] - vertices[r * stride + (side + Sides - 1) % Sides];
                Vector3 tangent = down.normalized;
                normals[i] = Vector3.Cross(down, round).normalized; // the endothelium shader lights the inside
                tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, 1f);
            }
            var mesh = new Mesh { name = "Side artery lumen", vertices = vertices, normals = normals, tangents = tangents, uv = uv, triangles = triangles };
            mesh.SetUVs(1, centres);
            return mesh;
        }

        public void Advance(float dt, float meanSpeed)
        {
            travel = Mathf.Repeat(travel + dt * Mathf.Clamp(meanSpeed * 1.15f, 1.8f, 5f) / size, ApproachLength + BranchLength);
        }

        // A small part of the existing red-cell pool follows this streamline from upstream.
        // Staggering the cells along the whole path also gives a resumed chapter an established flow.
        public Vector3 CellPosition(int index, float phase, out Vector3 tangent, out float scale)
        {
            const float length = ApproachLength + BranchLength;
            float d = Mathf.Repeat(travel + length * index / StreamCount, length);
            float lane = phase * 2f * Mathf.PI;
            Vector3 offset;
            if (d < ApproachLength)
            {
                float t = d / ApproachLength;
                offset = along * (-ApproachLength * (1f - t) * (1f - 0.8f * t)) + OutletDirection * (4.8f * (t * t * t - 1f));
                tangent = (along * (ApproachLength * (1.8f - 1.6f * t)) + OutletDirection * (14.4f * t * t)).normalized;
            }
            else
            {
                float t = (d - ApproachLength) / BranchLength;
                offset = Centre(t);
                tangent = Tangent(t);
            }
            scale = Mathf.SmoothStep(0, 1, Mathf.Min(d, length - d));
            Vector3 lateral = across * Mathf.Sin(lane) + Vector3.Cross(tangent, across) * Mathf.Cos(lane);
            return Mouth + size * (offset + lateral * (0.25f + 0.28f * phase));
        }

        void OnDestroy() { if (lumen) Destroy(lumen); }
    }
}
