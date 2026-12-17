// Airlock 07 environment generator · geometry primitives.
// Original code. Builds chamfered boxes, cylinders, tubes and quads into
// per-material buffers with world-space box-projected UVs (metres * uvScale).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Airlock07Gen {

public class MeshBuf {
    public readonly List<Vector3> v = new List<Vector3>();
    public readonly List<Vector3> n = new List<Vector3>();
    public readonly List<Vector2> uv = new List<Vector2>();
    public readonly List<int> t = new List<int>();
    public float uvScale = 1f;      // UV units per metre
    public Vector2 uvOffset;         // varies per call to break tiling
    public bool fitUV;               // quads only: 0..1 UVs

    // ---------- low level ----------
    Vector2 Project(Vector3 p, Vector3 nrm) {
        float ax = Mathf.Abs(nrm.x), ay = Mathf.Abs(nrm.y), az = Mathf.Abs(nrm.z);
        Vector2 r;
        if (ax >= ay && ax >= az) r = new Vector2(p.z * Mathf.Sign(nrm.x), p.y);
        else if (ay >= az) r = new Vector2(p.x, p.z * Mathf.Sign(nrm.y));
        else r = new Vector2(-p.x * Mathf.Sign(nrm.z), p.y);
        return r * uvScale + uvOffset;
    }

    // Flat polygon (convex), oriented so its normal agrees with `outward`.
    public void Poly(Vector3[] pts, Vector3 outward) {
        Vector3 nrm = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
        if (nrm.sqrMagnitude < 1e-12f) {
            if (pts.Length > 3) nrm = Vector3.Cross(pts[2] - pts[0], pts[3] - pts[0]);
        }
        bool flip = Vector3.Dot(nrm, outward) < 0;
        nrm = flip ? -nrm.normalized : nrm.normalized;
        int b = v.Count;
        foreach (var p in pts) { v.Add(p); n.Add(nrm); uv.Add(Project(p, nrm)); }
        for (int i = 1; i < pts.Length - 1; i++) {
            if (flip) { t.Add(b); t.Add(b + i + 1); t.Add(b + i); }
            else { t.Add(b); t.Add(b + i); t.Add(b + i + 1); }
        }
    }

    // ---------- chamfered box ----------
    // center/size in section space, rot applied around center. bevel in metres.
    public void Box(Vector3 c, Vector3 size, float bevel = 0.01f) { Box(c, size, Quaternion.identity, bevel); }
    public void Box(Vector3 c, Vector3 size, Quaternion rot, float bevel = 0.01f, int skipFaces = 0) {
        Vector3 h = size * 0.5f;
        float bv = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.45f);
        if (bv < 0.0005f) bv = 0;
        Vector3 Pt(float x, float y, float z) => c + rot * new Vector3(x, y, z);
        float[] H = { h.x, h.y, h.z };
        Vector3 V(int a, float va, int b2, float vb, int c2, float vc) {
            float[] q = new float[3]; q[a] = va; q[b2] = vb; q[c2] = vc;
            return Pt(q[0], q[1], q[2]);
        }
        Vector3 Ax(int a, float s) { var q = Vector3.zero; q[a] = s; return rot * q; }
        // faces
        for (int a = 0; a < 3; a++) for (int s = -1; s <= 1; s += 2) {
            int faceBit = 1 << (a * 2 + (s > 0 ? 1 : 0));
            if ((skipFaces & faceBit) != 0) continue;
            int b2 = (a + 1) % 3, c2 = (a + 2) % 3;
            float eb = H[b2] - bv, ec = H[c2] - bv;
            Poly(new[] { V(a, s * H[a], b2, -eb, c2, -ec), V(a, s * H[a], b2, eb, c2, -ec),
                         V(a, s * H[a], b2, eb, c2, ec), V(a, s * H[a], b2, -eb, c2, ec) }, Ax(a, s));
        }
        if (bv <= 0) return;
        // edge chamfers
        for (int a = 0; a < 3; a++) {
            int b2 = (a + 1) % 3, c2 = (a + 2) % 3;
            for (int sa = -1; sa <= 1; sa += 2) for (int sb = -1; sb <= 1; sb += 2) {
                float ec = H[c2] - bv;
                Poly(new[] { V(a, sa * H[a], b2, sb * (H[b2] - bv), c2, -ec), V(a, sa * H[a], b2, sb * (H[b2] - bv), c2, ec),
                             V(a, sa * (H[a] - bv), b2, sb * H[b2], c2, ec), V(a, sa * (H[a] - bv), b2, sb * H[b2], c2, -ec) },
                     Ax(a, sa) + Ax(b2, sb));
            }
        }
        // corners
        for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2) {
            Poly(new[] { Pt(sx * H[0], sy * (H[1] - bv), sz * (H[2] - bv)),
                         Pt(sx * (H[0] - bv), sy * H[1], sz * (H[2] - bv)),
                         Pt(sx * (H[0] - bv), sy * (H[1] - bv), sz * H[2]) }, Ax(0, sx) + Ax(1, sy) + Ax(2, sz));
        }
    }

    // Box given min/max corners (axis aligned)
    public void BoxMM(Vector3 mn, Vector3 mx, float bevel = 0.01f) {
        Box((mn + mx) * 0.5f, mx - mn, Quaternion.identity, bevel);
    }

    // ---------- cylinder ----------
    public void Cyl(Vector3 a, Vector3 b, float r, int seg = 12, bool caps = true, float bevel = 0f, float r2 = -1f) {
        if (r2 < 0) r2 = r;
        Vector3 axis = b - a; float len = axis.magnitude; Vector3 d = axis / len;
        Vector3 up = Mathf.Abs(Vector3.Dot(d, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
        Vector3 u = Vector3.Cross(d, up).normalized, w = Vector3.Cross(d, u);
        float bvl = Mathf.Min(bevel, len * 0.3f, Mathf.Min(r, r2) * 0.5f);
        // rings: (t along, radius)
        var rings = new List<(float t, float rad)>();
        if (bvl > 0) { rings.Add((0, Mathf.Max(r - bvl, 0.001f))); rings.Add((bvl, r)); rings.Add((len - bvl, r2)); rings.Add((len, Mathf.Max(r2 - bvl, 0.001f))); }
        else { rings.Add((0, r)); rings.Add((len, r2)); }
        float circ = 2 * Mathf.PI * r;
        for (int ri = 0; ri < rings.Count - 1; ri++) {
            int b0 = v.Count;
            var r0 = rings[ri]; var r1 = rings[ri + 1];
            Vector3 slopeN(float ang) {
                Vector3 radial = Mathf.Cos(ang) * u + Mathf.Sin(ang) * w;
                float dr = r1.rad - r0.rad, dt = r1.t - r0.t;
                return (radial * dt - d * dr).normalized;
            }
            for (int i = 0; i <= seg; i++) {
                float ang = i * Mathf.PI * 2 / seg;
                Vector3 radial = Mathf.Cos(ang) * u + Mathf.Sin(ang) * w;
                Vector3 nn = slopeN(ang);
                v.Add(a + d * r0.t + radial * r0.rad); n.Add(nn); uv.Add(new Vector2((float)i / seg * circ, r0.t) * uvScale + uvOffset);
                v.Add(a + d * r1.t + radial * r1.rad); n.Add(nn); uv.Add(new Vector2((float)i / seg * circ, r1.t) * uvScale + uvOffset);
            }
            for (int i = 0; i < seg; i++) {
                int k = b0 + i * 2;
                // outward winding: check with first quad
                t.Add(k); t.Add(k + 2); t.Add(k + 1);
                t.Add(k + 1); t.Add(k + 2); t.Add(k + 3);
            }
        }
        if (caps) {
            for (int e = 0; e < 2; e++) {
                float tt = e == 0 ? rings[0].t : rings[rings.Count - 1].t;
                float rad = e == 0 ? rings[0].rad : rings[rings.Count - 1].rad;
                var pts = new Vector3[seg];
                for (int i = 0; i < seg; i++) {
                    float ang = i * Mathf.PI * 2 / seg;
                    pts[i] = a + d * tt + (Mathf.Cos(ang) * u + Mathf.Sin(ang) * w) * rad;
                }
                Poly(pts, e == 0 ? -d : d);
            }
        }
    }

    // Hex bolt / fastener: short hexagonal prism with washer, normal = facing dir
    public void Bolt(Vector3 p, Vector3 facing, float size = 0.018f) {
        Cyl(p, p + facing * 0.004f, size * 1.35f, 10, true);
        Cyl(p + facing * 0.004f, p + facing * (0.004f + size * 0.55f), size, 6, true, size * 0.12f);
    }

    // ---------- tube along a polyline (smooth) ----------
    public void Tube(IList<Vector3> path, float r, int seg = 8) {
        int N = path.Count; if (N < 2) return;
        var tang = new Vector3[N];
        for (int i = 0; i < N; i++) {
            Vector3 a = path[Mathf.Max(i - 1, 0)], b = path[Mathf.Min(i + 1, N - 1)];
            tang[i] = (b - a).normalized;
        }
        Vector3 up = Mathf.Abs(tang[0].y) > 0.9f ? Vector3.right : Vector3.up;
        Vector3 nrm = Vector3.Cross(tang[0], up).normalized;
        int b0 = v.Count; float acc = 0; float circ = 2 * Mathf.PI * r;
        for (int i = 0; i < N; i++) {
            if (i > 0) {
                acc += (path[i] - path[i - 1]).magnitude;
                var q = Quaternion.FromToRotation(tang[i - 1], tang[i]);
                nrm = (q * nrm).normalized;
            }
            Vector3 bin = Vector3.Cross(tang[i], nrm);
            for (int s = 0; s <= seg; s++) {
                float ang = s * Mathf.PI * 2 / seg;
                Vector3 radial = Mathf.Cos(ang) * nrm + Mathf.Sin(ang) * bin;
                v.Add(path[i] + radial * r); n.Add(radial);
                uv.Add(new Vector2((float)s / seg * circ, acc) * uvScale + uvOffset);
            }
        }
        int ring = seg + 1;
        for (int i = 0; i < N - 1; i++) for (int s = 0; s < seg; s++) {
            int k = b0 + i * ring + s;
            t.Add(k); t.Add(k + 1); t.Add(k + ring);
            t.Add(k + 1); t.Add(k + ring + 1); t.Add(k + ring);
        }
    }

    public static List<Vector3> Sag(Vector3 a, Vector3 b, float sag, int steps = 16) {
        var l = new List<Vector3>();
        for (int i = 0; i <= steps; i++) {
            float f = (float)i / steps;
            l.Add(Vector3.Lerp(a, b, f) + Vector3.down * sag * 4 * f * (1 - f));
        }
        return l;
    }

    // Torus (valve wheels, hose coils). axis = normal of ring plane.
    public void Torus(Vector3 c, Vector3 axis, float R, float r, int segR = 20, int segr = 8) {
        axis.Normalize();
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 w = Vector3.Cross(axis, u);
        var path = new List<Vector3>();
        for (int i = 0; i <= segR; i++) {
            float a = i * Mathf.PI * 2 / segR;
            path.Add(c + (Mathf.Cos(a) * u + Mathf.Sin(a) * w) * R);
        }
        path[segR] = path[0] + (path[1] - path[0]) * 0.0001f; // close
        Tube(path, r, segr);
    }

    // Quad for decals/cards. corners in order; UV 0..1 (u along a->b, v along a->d)
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Rect uvr) {
        Vector3 nrm = outward.normalized;
        int k = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        for (int i = 0; i < 4; i++) n.Add(nrm);
        uv.Add(new Vector2(uvr.xMin, uvr.yMin)); uv.Add(new Vector2(uvr.xMax, uvr.yMin));
        uv.Add(new Vector2(uvr.xMax, uvr.yMax)); uv.Add(new Vector2(uvr.xMin, uvr.yMax));
        Vector3 cr = Vector3.Cross(b - a, c - a);
        if (Vector3.Dot(cr, nrm) >= 0) { t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3); }
        else { t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2); }
    }
    // Axis-aligned decal quad: centre, right axis, up axis (half extents baked in)
    public void Card(Vector3 c, Vector3 right, Vector3 up, Vector3 outward) {
        Quad(c - right - up, c + right - up, c + right + up, c - right + up, outward, new Rect(0, 0, 1, 1));
    }
    public void CardUV(Vector3 c, Vector3 right, Vector3 up, Vector3 outward, Rect r) {
        Quad(c - right - up, c + right - up, c + right + up, c - right + up, outward, r);
    }

    public bool Empty => v.Count == 0;

    public Mesh ToMesh(string name) {
        var m = new Mesh { name = name };
        if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }
}
}
