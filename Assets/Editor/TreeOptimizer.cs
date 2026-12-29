using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Juda og'ir daraxt modelidan (3,9 mln uchburchak) ko'rinishi o'xshash yengil nusxa yasaydi:
    /// har barg 40 o'rniga 4 uchburchakli egilgan tasma bo'ladi, barglar siyraklashtirilib kattalashtiriladi, tana va shoxlar soddalashtiriladi.
    /// </summary>
    public static class TreeOptimizer
    {
        const string OutPath = "Assets/Art/Generated/JacarandaLight.asset";
        const float Keep = 0.4f, Grow = 1.4f;

        class Part { public List<int> tris = new List<int>(); public Vector3 center; public bool keep; }

        class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public int Add(Vector3 p, Vector3 nn, Vector2 t) { v.Add(p); n.Add(nn); uv.Add(t); return v.Count - 1; }
        }

        public static Mesh LightTree(Mesh src)
        {
            var done = AssetDatabase.LoadAssetAtPath<Mesh>(OutPath);
            if (done != null) return done;
            Vector3[] v = src.vertices, n = src.normals; Vector2[] uv = src.uv;
            var weld = new Dictionary<Vector3, int>(v.Length); var id = new int[v.Length];
            for (int i = 0; i < v.Length; i++) { if (!weld.TryGetValue(v[i], out int k)) weld[v[i]] = k = i; id[i] = k; }

            // FBX tartibi: 0 = shoxlar, 1 = tana, 2 = barglar
            var branchParts = Split(src.GetTriangles(0), id, v);
            var twigs = branchParts.Where(p => p.tris.Count <= 180).ToList();
            var leaves = Split(src.GetTriangles(2), id, v);
            var rng = new System.Random(7);
            foreach (var t in twigs) t.keep = rng.NextDouble() < Keep;
            var centers = twigs.Select(t => t.center).ToArray();
            Parallel.ForEach(leaves, l => // barg o'z novdasi bilan birga qoladi
            {
                int best = 0; float bd = float.MaxValue;
                for (int i = 0; i < centers.Length; i++) { float d = (centers[i] - l.center).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
                l.keep = twigs.Count == 0 || twigs[best].keep;
            });

            var b = new Builder();
            var subs = new[] { new List<int>(), new List<int>(), new List<int>() };
            foreach (var p in twigs) if (p.keep) Ribbon(b, subs[0], p, v, n, uv, true);
            var big = branchParts.Where(p => p.tris.Count > 180).SelectMany(p => p.tris).ToArray();
            if (big.Length > 0) Simplify(b, subs[0], big, v, n, uv, 40000);
            Simplify(b, subs[1], src.GetTriangles(1), v, n, uv, 14000);
            foreach (var p in leaves) if (p.keep) Ribbon(b, subs[2], p, v, n, uv);

            var m = new Mesh { name = "JacarandaLight", indexFormat = IndexFormat.UInt32, subMeshCount = 3 };
            m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.uv);
            for (int s = 0; s < 3; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds(); m.RecalculateTangents(); m.Optimize();
            MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Medium);
            Debug.Log($"[TreeOptimizer] {src.triangles.Length / 3} -> {subs.Sum(s => s.Count) / 3} uchburchak ({string.Join("/", subs.Select(s => s.Count / 3))}), {b.v.Count} nuqta");
            m.UploadMeshData(true);
            AssetDatabase.CreateAsset(m, OutPath);
            return m;
        }

        static List<Part> Split(int[] t, int[] id, Vector3[] v)
        {
            var p = new Dictionary<int, int>();
            int F(int a) { if (!p.TryGetValue(a, out int q)) return p[a] = a; while (q != a) { int g = p[q]; p[a] = g; a = q; q = g; } return a; }
            for (int i = 0; i < t.Length; i += 3) { int r = F(id[t[i]]); p[F(id[t[i + 1]])] = r; p[F(id[t[i + 2]])] = F(r); }
            var parts = new Dictionary<int, Part>();
            for (int i = 0; i < t.Length; i += 3)
            {
                int r = F(id[t[i]]);
                if (!parts.TryGetValue(r, out var q)) parts[r] = q = new Part();
                for (int k = 0; k < 3; k++) { q.tris.Add(t[i + k]); q.center += v[t[i + k]]; }
            }
            foreach (var q in parts.Values) q.center /= q.tris.Count;
            return parts.Values.ToList();
        }

        /// <summary>Bo'lakka UV bo'yicha egilgan sirt moslaydi: joy = c0 + c1*a + c2*b + c3*a² (a = tasma bo'yi, b = eni).</summary>
        static void Ribbon(Builder o, List<int> tri, Part p, Vector3[] v, Vector3[] n, Vector2[] uv, bool twig = false)
        {
            var idx = p.tris.Distinct().ToArray();
            Vector2 lo = uv[idx[0]], hi = lo; Vector3 nn = Vector3.zero;
            foreach (int i in idx) { lo = Vector2.Min(lo, uv[i]); hi = Vector2.Max(hi, uv[i]); nn += n[i]; }
            Vector2 sz = hi - lo; bool longU = sz.x > sz.y;
            float su = Mathf.Max(sz.x, 1e-6f), sv = Mathf.Max(sz.y, 1e-6f);
            var A = new double[4, 7];
            foreach (int i in idx)
            {
                float x = (uv[i].x - lo.x) / su * 2f - 1f, y = (uv[i].y - lo.y) / sv * 2f - 1f;
                double a = longU ? x : y, w = longU ? y : x;
                var f = new[] { 1.0, a, w, a * a };
                for (int r = 0; r < 4; r++)
                {
                    for (int c = 0; c < 4; c++) A[r, c] += f[r] * f[c];
                    for (int c = 0; c < 3; c++) A[r, 4 + c] += f[r] * v[i][c];
                }
            }
            for (int r = 0; r < 4; r++) A[r, r] += 1e-4 * idx.Length;
            for (int r = 0; r < 4; r++) // Gauss usuli
            {
                double d = A[r, r]; if (System.Math.Abs(d) < 1e-12) return;
                for (int c = r; c < 7; c++) A[r, c] /= d;
                for (int q = 0; q < 4; q++) if (q != r) { double m = A[q, r]; for (int c = r; c < 7; c++) A[q, c] -= m * A[r, c]; }
            }
            Vector3 C(int r) => new Vector3((float)A[r, 4], (float)A[r, 5], (float)A[r, 6]);
            Vector3 c0 = C(0), c1 = C(1), c2 = C(2), c3 = C(3);
            if (twig) // ingichka novda: eni o'rtacha yo'g'onligiga teng, UV noto'g'ri bo'lsa keng parchaga aylanmasin
            {
                if (c1.magnitude < c2.magnitude) { var sw = c1; c1 = c2; c2 = sw; longU = !longU; c3 = Vector3.zero; }
                Vector3 ax = c1.normalized; float r = 0f, len = 0f;
                foreach (int i in idx) { Vector3 d = v[i] - p.center; len = Mathf.Max(len, Mathf.Abs(Vector3.Dot(d, ax))); r += (d - ax * Vector3.Dot(d, ax)).magnitude; }
                c1 = ax * Mathf.Min(c1.magnitude, len);
                c2 = Vector3.ProjectOnPlane(c2, ax).normalized * Mathf.Min(r / idx.Length, len * 0.06f);
            }
            int start = o.v.Count;
            for (int s = -1; s <= 1; s++)
                for (int w = -1; w <= 1; w += 2)
                {
                    Vector3 pos = c0 + c1 * s + c2 * w + c3 * (s * s);
                    Vector3 nr = Vector3.Cross(c1 + c3 * (2 * s), c2); if (Vector3.Dot(nr, nn) < 0f) nr = -nr;
                    if (nr.sqrMagnitude < 1e-20f) nr = nn;
                    Vector2 k = longU ? new Vector2(s, w) : new Vector2(w, s);
                    o.Add(p.center + (pos - p.center) * Grow, (nr * (1f / Mathf.Max(1e-12f, nr.magnitude))), lo + Vector2.Scale(sz, (k + Vector2.one) * 0.5f));
                }
            for (int s = 0; s < 2; s++)
            {
                int q = start + s * 2;
                bool flip = Vector3.Dot(Vector3.Cross(o.v[q + 1] - o.v[q], o.v[q + 2] - o.v[q]), nn) < 0f;
                tri.AddRange(flip ? new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 } : new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 });
            }
        }

        /// <summary>Unity'ning o'z LOD generatori bilan soddalashtirib, kerakli darajani oladi.</summary>
        static void Simplify(Builder o, List<int> tri, int[] t, Vector3[] v, Vector3[] n, Vector2[] uv, int target)
        {
            var map = new Dictionary<int, int>(); var used = new List<int>();
            var local = new int[t.Length];
            for (int i = 0; i < t.Length; i++) { if (!map.TryGetValue(t[i], out int k)) { map[t[i]] = k = used.Count; used.Add(t[i]); } local[i] = k; }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 };
            m.SetVertices(used.Select(i => v[i]).ToList()); m.SetNormals(used.Select(i => n[i]).ToList()); m.SetUVs(0, used.Select(i => uv[i]).ToList());
            m.SetTriangles(local, 0);
            MeshLodUtility.GenerateMeshLods(m, -1);
            var pick = m.GetLod(0, 0);
            for (int l = 0; l < m.lodCount; l++) { var r = m.GetLod(0, l); if (r.indexCount > 0) pick = r; if (r.indexCount / 3 <= target) break; }
            using (var data = Mesh.AcquireReadOnlyMeshData(m))
            {
                int vc = data[0].vertexCount, sub = (int)m.GetIndexStart(0);
                var remap = new Dictionary<int, int>();
                Vector3[] mv = m.vertices, mn = m.normals; Vector2[] mu = m.uv;
                bool wide = data[0].indexFormat == IndexFormat.UInt32;
                var i32 = wide ? data[0].GetIndexData<uint>() : default; var i16 = wide ? default : data[0].GetIndexData<ushort>();
                for (long i = 0; i < pick.indexCount; i++)
                {
                    int at = sub + (int)(pick.indexStart + i), k = wide ? (int)i32[at] : i16[at];
                    if (!remap.TryGetValue(k, out int g)) remap[k] = g = o.Add(mv[k], mn[k], mu[k]);
                    tri.Add(g);
                }
            }
            Object.DestroyImmediate(m);
        }
    }
}
