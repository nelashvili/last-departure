// Airlock 07 environment generator · procedural PBR textures (original, no sources).
// Albedo sRGB, mask = URP Lit metallic/gloss (R metallic, A smoothness), normal = tangent space (+Y up).
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Airlock07Gen {

public static class EnvTex {
    public const string Dir = "Assets/Environment/Textures";

    // ---------------- noise ----------------
    static float Hash(int x, int y, int s) {
        unchecked {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)s * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }
    static int Wrap(int a, int p) { a %= p; return a < 0 ? a + p : a; }
    static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);
    // tileable value noise over [0,P)
    static float VN(float x, float y, int Px, int Py, int s) {
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = Fade(x - xi), fy = Fade(y - yi);
        int x0 = Wrap(xi, Px), x1 = Wrap(xi + 1, Px), y0 = Wrap(yi, Py), y1 = Wrap(yi + 1, Py);
        float a = Hash(x0, y0, s), b = Hash(x1, y0, s), c = Hash(x0, y1, s), d = Hash(x1, y1, s);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    // u,v in [0,1)
    public static float Fbm(float u, float v, int freq, int oct, int seed, float gain = 0.5f, int fy = -1) {
        if (fy < 0) fy = freq;
        float sum = 0, amp = 0.5f, norm = 0; int px = freq, py = fy;
        for (int o = 0; o < oct; o++) {
            sum += amp * VN(u * px, v * py, px, py, seed + o * 17);
            norm += amp; amp *= gain; px *= 2; py *= 2;
        }
        return sum / norm;
    }
    static float S(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

    // ---------------- buffers ----------------
    class Buf {
        public int W, H; public float[] d;
        public Buf(int w, int h) { W = w; H = h; d = new float[w * h]; }
        public float this[int x, int y] { get => d[Wrap(y, H) * W + Wrap(x, W)]; set => d[Wrap(y, H) * W + Wrap(x, W)] = value; }
    }

    static void Scratches(Buf b, int count, int seed, float baseAngle, float spread, int minL, int maxL, float inten) {
        var r = new System.Random(seed);
        for (int k = 0; k < count; k++) {
            float x = (float)r.NextDouble() * b.W, y = (float)r.NextDouble() * b.H;
            float ang = baseAngle + ((float)r.NextDouble() - 0.5f) * 2 * spread;
            if (r.NextDouble() < 0.15) ang = (float)r.NextDouble() * Mathf.PI;
            float L = minL + (float)r.NextDouble() * (maxL - minL);
            float I = inten * (0.35f + 0.65f * (float)r.NextDouble());
            float dx = Mathf.Cos(ang), dy = Mathf.Sin(ang);
            float curve = ((float)r.NextDouble() - 0.5f) * 0.004f;
            for (float s = 0; s < L; s += 0.5f) {
                float taper = Mathf.Sin(s / L * Mathf.PI);
                int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
                b[ix, iy] = Mathf.Max(b[ix, iy], I * taper);
                b[ix + 1, iy] = Mathf.Max(b[ix + 1, iy], I * taper * 0.35f);
                x += dx * 0.5f; y += dy * 0.5f;
                float nx = dx * Mathf.Cos(curve) - dy * Mathf.Sin(curve); dy = dx * Mathf.Sin(curve) + dy * Mathf.Cos(curve); dx = nx;
            }
        }
    }

    static Color32[] Normals(Buf h, float strength) {
        var o = new Color32[h.W * h.H];
        for (int y = 0; y < h.H; y++) for (int x = 0; x < h.W; x++) {
            float dx = (h[x + 1, y] - h[x - 1, y]) * strength, dy = (h[x, y + 1] - h[x, y - 1]) * strength;
            var n = new Vector3(-dx, -dy, 1).normalized;
            o[y * h.W + x] = new Color32((byte)(n.x * 127.5f + 127.5f), (byte)(n.y * 127.5f + 127.5f), (byte)(n.z * 127.5f + 127.5f), 255);
        }
        return o;
    }

    static void Save(string name, int w, int h, Color32[] px) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px); tex.Apply();
        Directory.CreateDirectory(Dir);
        File.WriteAllBytes(Path.Combine(Dir, name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }
    static Color32 C(Color c, float a = 1) {
        return new Color32((byte)(Mathf.Clamp01(Mathf.LinearToGammaSpace(c.r)) * 255), (byte)(Mathf.Clamp01(Mathf.LinearToGammaSpace(c.g)) * 255),
                           (byte)(Mathf.Clamp01(Mathf.LinearToGammaSpace(c.b)) * 255), (byte)(Mathf.Clamp01(a) * 255));
    }
    static Color32 Lin(float r, float g, float b, float a) => new Color32((byte)(Mathf.Clamp01(r) * 255), (byte)(Mathf.Clamp01(g) * 255), (byte)(Mathf.Clamp01(b) * 255), (byte)(Mathf.Clamp01(a) * 255));

    // ---------------- painted metal (shared fields, several colours) ----------------
    public static readonly (string name, Color col, float gloss)[] Paints = {
        ("PaintBlueGrey", new Color(0.15f, 0.17f, 0.19f), 0.52f),
        ("PaintOffWhite", new Color(0.40f, 0.40f, 0.38f), 0.48f),
        ("PaintGraphite", new Color(0.045f, 0.05f, 0.055f), 0.50f),
        ("PaintOchre",    new Color(0.42f, 0.22f, 0.05f), 0.45f),
        ("PaintTeal",     new Color(0.07f, 0.13f, 0.14f), 0.50f),
    };

    public static void PaintSet() {
        const int N = 1024;
        var mott = new Buf(N, N); var grime = new Buf(N, N); var streak = new Buf(N, N);
        var chip = new Buf(N, N); var scr = new Buf(N, N); var hgt = new Buf(N, N); var micro = new Buf(N, N);
        Scratches(scr, 110, 11, 0.15f, 0.5f, 10, 80, 0.55f);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
            float u = (float)x / N, v = (float)y / N;
            mott[x, y] = Fbm(u, v, 4, 5, 3);
            grime[x, y] = Fbm(u, v, 3, 6, 7);
            streak[x, y] = Fbm(u, v, 48, 3, 9, 0.5f, 3);
            float zones = S(0.60f, 0.74f, Fbm(u, v, 4, 4, 21));
            float c = Fbm(u, v, 32, 4, 31);
            chip[x, y] = S(0.655f, 0.685f, c) * zones;
            micro[x, y] = Fbm(u, v, 128, 2, 41);
        }
        var alb = new Color32[N * N]; var msk = new Color32[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
            float ch = chip[x, y], s = scr[x, y];
            float rim = Mathf.Clamp01(S(0.0f, 0.5f, ch) - ch) * 2f;
            hgt[x, y] = -ch * 0.5f - s * 0.12f + micro[x, y] * 0.025f + (mott[x, y] - 0.5f) * 0.04f;
        }
        var nrm = Normals(hgt, 6f);
        Save("T_Paint_N", N, N, nrm);
        foreach (var p in Paints) {
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
                int i = y * N + x;
                float ch = chip[x, y], s = scr[x, y];
                float g = Mathf.Clamp01(grime[x, y] * 1.1f + (streak[x, y] - 0.5f) * 0.8f - 0.45f) * 1.4f;
                Color col = p.col * (0.9f + mott[x, y] * 0.2f);
                col = Color.Lerp(col, col * new Color(0.62f, 0.58f, 0.52f), g);
                Color bare = new Color(0.30f, 0.30f, 0.31f) * (0.85f + micro[x, y] * 0.3f);
                float edge = Mathf.Clamp01(S(0.0f, 0.35f, ch) - S(0.35f, 0.9f, ch));
                col = Color.Lerp(col, new Color(0.03f, 0.03f, 0.03f), edge * 0.7f);
                float metal = Mathf.Max(S(0.5f, 0.9f, ch), s * 0.6f);
                col = Color.Lerp(col, bare, Mathf.Max(S(0.5f, 0.9f, ch), s * 0.45f));
                alb[i] = C(col);
                float gl = p.gloss * (1 - g * 0.45f) * (0.92f + micro[x, y] * 0.16f);
                gl = Mathf.Lerp(gl, 0.62f, metal);
                msk[i] = Lin(metal, 0, 0, gl);
            }
            Save("T_" + p.name + "_A", N, N, alb);
            Save("T_" + p.name + "_M", N, N, msk);
        }
    }

    // ---------------- floor tread plate ----------------
    public static void FloorSet() {
        const int N = 1024; const int cells = 32;
        var h = new Buf(N, N); var a = new Color32[N * N]; var m = new Color32[N * N];
        var scr = new Buf(N, N); Scratches(scr, 400, 5, 0.0f, 1.5f, 10, 90, 0.7f);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
            float u = (float)x / N, v = (float)y / N;
            int cx = x / (N / cells), cy = y / (N / cells);
            float lx = (x % (N / cells)) / (float)(N / cells) - 0.5f, ly = (y % (N / cells)) / (float)(N / cells) - 0.5f;
            bool hor = ((cx + cy) & 1) == 0;
            float bx = hor ? 0.34f : 0.11f, by = hor ? 0.11f : 0.34f;
            float dx = Mathf.Abs(lx) - bx + 0.05f, dy = Mathf.Abs(ly) - by + 0.05f;
            float sd = Mathf.Sqrt(Mathf.Max(dx, 0) * Mathf.Max(dx, 0) + Mathf.Max(dy, 0) * Mathf.Max(dy, 0)) + Mathf.Min(Mathf.Max(dx, dy), 0) - 0.05f;
            float bump = 1 - S(-0.03f, 0.015f, sd);
            float wearZ = Fbm(u, v, 3, 5, 61);
            float grime = Fbm(u, v, 6, 6, 63);
            float stain = S(0.6f, 0.75f, Fbm(u, v, 4, 5, 67));
            float s = scr[x, y];
            h[x, y] = bump * 0.6f + Fbm(u, v, 96, 2, 69) * 0.06f - s * 0.12f;
            float bareTop = Mathf.Clamp01(bump * S(0.35f, 0.65f, wearZ) * 1.2f);
            Color paint = new Color(0.075f, 0.08f, 0.085f) * (0.85f + Fbm(u, v, 8, 4, 71) * 0.3f);
            Color bare = new Color(0.34f, 0.34f, 0.35f);
            float cav = (1 - bump) * S(0.4f, 0.8f, grime);
            Color col = Color.Lerp(paint, bare, Mathf.Max(bareTop, s * 0.8f));
            col *= 1 - cav * 0.45f;
            col = Color.Lerp(col, col * 0.55f, stain * 0.7f);
            a[y * N + x] = C(col);
            float metal = Mathf.Max(bareTop, s * 0.8f);
            float gl = Mathf.Lerp(0.42f, 0.62f, metal) * (1 - cav * 0.4f);
            gl = Mathf.Lerp(gl, 0.82f, stain * 0.8f);
            m[y * N + x] = Lin(metal, 0, 0, gl);
        }
        Save("T_Floor_A", N, N, a); Save("T_Floor_M", N, N, m); Save("T_Floor_N", N, N, Normals(h, 6f));
    }

    // ---------------- bar grating (alpha cutout) ----------------
    public static void GrateSet() {
        const int N = 512; var h = new Buf(N, N); var a = new Color32[N * N]; var m = new Color32[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
            float u = (float)x / N, v = (float)y / N;
            float bar = Mathf.Abs(((u * 12) % 1) - 0.5f);     // bearing bars along v
            float rod = Mathf.Abs(((v * 4) % 1) - 0.5f);      // cross rods along u
            float sBar = 1 - S(0.36f, 0.4f, 0.5f - bar) ; // 0 inside bar
            bool inBar = bar > 0.38f, inRod = rod > 0.44f;
            float solid = (inBar || inRod) ? 1 : 0;
            float hh = inBar ? 0.5f + (0.5f - bar) * 4 : 0; if (inRod) hh = Mathf.Max(hh, 0.3f + (0.5f - rod) * 6);
            h[x, y] = hh;
            float g = Fbm(u, v, 4, 5, 81);
            Color col = new Color(0.20f, 0.205f, 0.21f) * (0.7f + g * 0.6f);
            a[y * N + x] = C(col, solid);
            m[y * N + x] = Lin(0.85f, 0, 0, 0.38f + g * 0.25f);
        }
        Save("T_Grate_A", N, N, a); Save("T_Grate_M", N, N, m); Save("T_Grate_N", N, N, Normals(h, 4f));
    }

    // ---------------- brushed / machined steel ----------------
    public static void SteelSet() {
        const int N = 1024; var h = new Buf(N, N); var a = new Color32[N * N]; var m = new Color32[N * N];
        var scr = new Buf(N, N); Scratches(scr, 400, 91, 0f, 0.08f, 30, 300, 0.7f);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
            float u = (float)x / N, v = (float)y / N;
            float br = Fbm(u, v, 2, 4, 93, 0.6f, 256);
            float g = Fbm(u, v, 4, 6, 95);
            float spot = S(0.62f, 0.78f, Fbm(u, v, 8, 4, 97));
            h[x, y] = br * 0.15f + scr[x, y] * 0.1f;
            Color col = new Color(0.46f, 0.46f, 0.47f) * (0.82f + br * 0.3f);
            col = Color.Lerp(col, new Color(0.17f, 0.15f, 0.13f), Mathf.Clamp01(g - 0.45f) * 1.6f + spot * 0.35f);
            a[y * N + x] = C(col);
            m[y * N + x] = Lin(1, 0, 0, Mathf.Clamp01(0.5f + br * 0.25f - (g - 0.5f) * 0.4f - spot * 0.25f + scr[x, y] * 0.15f));
        }
        Save("T_Steel_A", N, N, a); Save("T_Steel_M", N, N, m); Save("T_Steel_N", N, N, Normals(h, 3f));
    }

    // ---------------- worn hazard paint ----------------
    public static void HazardSet() {
        const int N = 1024; var h = new Buf(N, N); var a = new Color32[N * N]; var m = new Color32[N * N];
        var scr = new Buf(N, N); Scratches(scr, 500, 101, 0.3f, 1.2f, 10, 80, 1f);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
            float u = (float)x / N, v = (float)y / N;
            float st = ((u + v) * 4) % 1;          // 4 stripes per tile (0.25 m) at 45 deg
            float yel = S(0.47f, 0.5f, st) - S(0.97f, 1.0f, st);
            float wear = S(0.55f, 0.68f, Fbm(u, v, 8, 5, 103) * 0.7f + Fbm(u, v, 2, 3, 105) * 0.4f);
            float s = scr[x, y];
            float g = Fbm(u, v, 5, 6, 107);
            Color paint = Color.Lerp(new Color(0.02f, 0.02f, 0.02f), new Color(0.58f, 0.38f, 0.035f), yel);
            paint *= 0.85f + g * 0.3f;
            Color bare = new Color(0.25f, 0.25f, 0.26f);
            float b = Mathf.Max(wear, s * 0.9f);
            Color col = Color.Lerp(paint, bare, b);
            col *= 1 - Mathf.Clamp01(g - 0.5f) * 0.8f;
            h[x, y] = (1 - b) * 0.25f + Fbm(u, v, 128, 2, 109) * 0.05f;
            a[y * N + x] = C(col);
            m[y * N + x] = Lin(b, 0, 0, Mathf.Lerp(0.36f, 0.55f, b));
        }
        Save("T_Hazard_A", N, N, a); Save("T_Hazard_M", N, N, m); Save("T_Hazard_N", N, N, Normals(h, 6f));
    }

    // ---------------- stencil "07" (alpha decal, worn) ----------------
    static float SdBox(Vector2 p, Vector2 b) { var d = new Vector2(Mathf.Abs(p.x) - b.x, Mathf.Abs(p.y) - b.y); return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0); }
    static float SdSeg(Vector2 p, Vector2 a, Vector2 b, float r) { var pa = p - a; var ba = b - a; float hh = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba)); return (pa - ba * hh).magnitude - r; }
    public static void Stencil() {
        const int W = 512, H = 256; var px = new Color32[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            var p = new Vector2((float)x / H, (float)y / H); // 0..2 x 0..1
            // "0": rounded ring with stencil bridges
            var q = p - new Vector2(0.55f, 0.5f);
            float outer = SdBox(q, new Vector2(0.24f, 0.36f)) - 0.08f;
            float inner = SdBox(q, new Vector2(0.10f, 0.22f)) - 0.04f;
            float zero = Mathf.Max(outer, -inner);
            zero = Mathf.Max(zero, -(SdBox(q - new Vector2(0, 0.38f), new Vector2(0.025f, 0.12f))));
            zero = Mathf.Max(zero, -(SdBox(q + new Vector2(0, 0.38f), new Vector2(0.025f, 0.12f))));
            // "7"
            var r = p - new Vector2(1.42f, 0.5f);
            float top = SdBox(r - new Vector2(0, 0.37f), new Vector2(0.3f, 0.07f));
            float diag = SdSeg(r, new Vector2(0.18f, 0.28f), new Vector2(-0.1f, -0.43f), 0.085f);
            float seven = Mathf.Min(top, diag);
            seven = Mathf.Max(seven, -SdBox(r - new Vector2(0.17f, 0.37f), new Vector2(0.025f, 0.1f)));
            float d = Mathf.Min(zero, seven);
            float u = (float)x / W, v = (float)y / H;
            float wear = S(0.58f, 0.72f, Fbm(u, v, 8, 5, 121, 0.55f, 4));
            float alpha = (1 - S(-0.004f, 0.004f, d)) * (1 - wear) * 0.92f;
            px[y * W + x] = C(new Color(0.55f, 0.55f, 0.52f) * (0.85f + Fbm(u, v, 16, 3, 123, 0.5f, 8) * 0.3f), alpha);
        }
        Save("T_Stencil07_A", W, H, px);
    }

    // ---------------- control screen (emissive) ----------------
    public static void Screen() {
        const int W = 512, H = 320; var px = new Color32[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
            float u = (float)x / W, v = (float)y / H;
            Color c = new Color(0.008f, 0.02f, 0.022f);
            float grid = (x % 32 == 0 || y % 32 == 0) ? 1 : 0;
            c += new Color(0.01f, 0.04f, 0.04f) * grid * (u > 0.06f && u < 0.94f && v > 0.08f && v < 0.92f ? 1 : 0);
            // frame
            if ((u > 0.04f && u < 0.96f) && (Mathf.Abs(v - 0.08f) < 0.004f || Mathf.Abs(v - 0.92f) < 0.004f)) c += new Color(0.05f, 0.22f, 0.22f);
            // pressure curve
            float curve = 0.55f + 0.18f * Mathf.Sin(u * 9f) * Mathf.Exp(-u * 1.2f) + 0.05f * Mathf.Sin(u * 41f);
            if (u > 0.08f && u < 0.62f && Mathf.Abs(v - curve) < 0.007f) c += new Color(0.25f, 0.85f, 0.8f);
            // bars
            for (int b = 0; b < 5; b++) {
                float bx = 0.68f + b * 0.055f; float bh = 0.18f + 0.11f * ((b * 37) % 5);
                if (u > bx && u < bx + 0.035f && v > 0.16f && v < 0.16f + bh) c += b == 3 ? new Color(0.9f, 0.5f, 0.08f) : new Color(0.12f, 0.5f, 0.48f);
            }
            // status lamp blocks
            if (u > 0.08f && u < 0.22f && v > 0.14f && v < 0.22f) c += new Color(0.9f, 0.55f, 0.1f) * 0.8f;
            // scanlines
            c *= 0.85f + 0.15f * ((y & 2) == 0 ? 1 : 0);
            px[y * W + x] = C(c);
        }
        Save("T_Screen_E", W, H, px);
    }

    // ---------------- cards: blob shadow, AO strip, light shaft, diffuser ----------------
    public static void Cards() {
        { const int N = 128; var px = new Color32[N * N];
          for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
              float dx = Mathf.Abs((x + 0.5f) / N * 2 - 1), dy = Mathf.Abs((y + 0.5f) / N * 2 - 1);
              // rounded-rect falloff (good for crates/machines)
              float d = Mathf.Sqrt(Mathf.Pow(dx, 4) + Mathf.Pow(dy, 4));
              float a = Mathf.Pow(1 - S(0.35f, 1f, Mathf.Sqrt(d)), 1.6f);
              px[y * N + x] = new Color32(0, 0, 0, (byte)(a * 255)); }
          Save("T_Blob", N, N, px); }
        { const int N = 64; var px = new Color32[N * N];
          for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
              float r = new Vector2((x + 0.5f) / N * 2 - 1, (y + 0.5f) / N * 2 - 1).magnitude;
              px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Pow(Mathf.Clamp01(1 - r), 2f) * 255)); }
          Save("T_Dot", N, N, px); }
        { const int W = 16, H = 128; var px = new Color32[W * H];
          for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
              float v = (y + 0.5f) / H; float a = Mathf.Pow(1 - v, 2.6f);
              px[y * W + x] = new Color32(0, 0, 0, (byte)(a * 255)); }
          Save("T_AOStrip", W, H, px); }
        { const int W = 128, H = 256; var px = new Color32[W * H];
          for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
              float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
              float side = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2.2f);
              float len = Mathf.Pow(v, 1.4f) * (1 - S(0.94f, 1f, v));     // bright near the fixture (top)
              float n = 0.8f + 0.2f * Fbm(u, v, 8, 3, 131, 0.5f, 2);
              float a = side * len * n;
              px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255)); }
          Save("T_Shaft", W, H, px); }
        { const int W = 256, H = 64; var px = new Color32[W * H];
          for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
              float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
              float slat = 0.75f + 0.25f * S(0.2f, 0.5f, Mathf.Abs(((u * 24) % 1) - 0.5f) * 2);
              float fall = Mathf.Sin(v * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(u * Mathf.PI));
              float e = slat * Mathf.Pow(fall, 0.5f);
              px[y * W + x] = Lin(e, e, e, 1); }
          Save("T_Diffuser_E", W, H, px); }
        { const int N = 256; var px = new Color32[N * N];   // glass smudge mask
          for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
              float u = (float)x / N, v = (float)y / N;
              float sm = S(0.55f, 0.8f, Fbm(u, v, 4, 5, 141)) * 0.5f + S(0.65f, 0.9f, Fbm(u, v, 16, 3, 143)) * 0.2f;
              float dust = S(0.0f, 0.35f, 0.35f - v) * 0.25f;
              px[y * N + x] = Lin(0, 0, 0, 0.95f - sm * 0.22f - dust * 0.5f); }
          Save("T_Glass_M", N, N, px); }
        { const int N = 128; var px = new Color32[N * N];   // gauge dial
          for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) {
              var p = new Vector2((x + 0.5f) / N * 2 - 1, (y + 0.5f) / N * 2 - 1); float r = p.magnitude;
              float ang = Mathf.Atan2(p.y, p.x);
              Color c = new Color(0.55f, 0.55f, 0.5f);
              if (r > 0.92f) c = new Color(0.05f, 0.05f, 0.05f);
              else if (r > 0.7f && r < 0.82f && Mathf.Abs(((ang / Mathf.PI * 18) % 1 + 1) % 1 - 0.5f) > 0.42f && p.y > -0.4f) c = new Color(0.03f, 0.03f, 0.03f);
              if (r < 0.75f && SdSeg(p, Vector2.zero, new Vector2(0.45f, 0.38f), 0.03f) < 0) c = new Color(0.45f, 0.12f, 0.03f);
              if (r < 0.08f) c = new Color(0.05f, 0.05f, 0.05f);
              px[y * N + x] = C(c); }
          Save("T_Gauge_A", N, N, px); }
    }

    public static void GenerateAll() {
        PaintSet(); FloorSet(); GrateSet(); SteelSet(); HazardSet(); Stencil(); Screen(); Cards();
        AssetDatabase.Refresh();
        foreach (var f in Directory.GetFiles(Dir, "*.png")) ConfigureImporter(f.Replace('\\', '/'));
    }

    public static void ConfigureImporter(string path) {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) return;
        string n = Path.GetFileNameWithoutExtension(path);
        ti.wrapMode = TextureWrapMode.Repeat; ti.mipmapEnabled = true; ti.anisoLevel = 4;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        if (n.EndsWith("_N")) { ti.textureType = TextureImporterType.NormalMap; ti.sRGBTexture = false; }
        else if (n.EndsWith("_M")) { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; }
        else { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; }
        if (n == "T_Blob" || n == "T_Dot" || n == "T_AOStrip" || n == "T_Shaft" || n == "T_Stencil07_A" || n == "T_Grate_A") { ti.alphaIsTransparency = true; }
        if (n == "T_Blob" || n == "T_Dot" || n == "T_AOStrip" || n == "T_Shaft") ti.wrapMode = TextureWrapMode.Clamp;
        if (n == "T_Stencil07_A" || n == "T_Screen_E" || n == "T_Gauge_A" || n == "T_Diffuser_E") ti.wrapMode = TextureWrapMode.Clamp;
        ti.maxTextureSize = n.StartsWith("T_Floor") ? 2048 : 1024;
        ti.SaveAndReimport();
    }
}
}
