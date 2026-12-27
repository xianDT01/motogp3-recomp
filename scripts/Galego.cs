// Laminas de texto del juego: leerlas, localizar sus rotulos y recomponerlos con sus propias letras.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public class Sheet
{
    public string Name; public int At, W, H, UpW, UpH, PixelsAt, Bytes;
    public byte[] Index; public byte[] Palette = new byte[64]; public string Key;

    static readonly int[] B32 = { 0, 1, 4, 5, 16, 17, 20, 21, 2, 3, 6, 7, 18, 19, 22, 23, 8, 9, 12, 13, 24, 25, 28, 29, 10, 11, 14, 15, 26, 27, 30, 31 };
    static readonly int[] B4 = { 0, 2, 8, 10, 1, 3, 9, 11, 4, 6, 12, 14, 5, 7, 13, 15, 16, 18, 24, 26, 17, 19, 25, 27, 20, 22, 28, 30, 21, 23, 29, 31 };
    static readonly int[] C4 = MakeC4();
    // Posicion de cada texel dentro de un bloque de 32x16.
    static int[] MakeC4()
    {
        int[][] first = {
            new[]{0,8,32,40,64,72,96,104}, new[]{16,24,48,56,80,88,112,120}, new[]{65,73,97,105,1,9,33,41}, new[]{81,89,113,121,17,25,49,57},
            new[]{192,200,224,232,128,136,160,168}, new[]{208,216,240,248,144,152,176,184}, new[]{129,137,161,169,193,201,225,233}, new[]{145,153,177,185,209,217,241,249} };
        var t = new int[512];
        for (int y = 0; y < 16; y++) for (int x = 0; x < 32; x++) t[y * 32 + x] = Block(first, x, y);
        return t;
    }
    static int Block(int[][] first, int x, int y)
    {
        // La segunda mitad repite el dibujo con las columnas pares cambiadas de sitio.
        int[][] second = {
            new[]{256,264,288,296,320,328,352,360}, new[]{272,280,304,312,336,344,368,376}, new[]{321,329,353,361,257,265,289,297}, new[]{337,345,369,377,273,281,305,313},
            new[]{448,456,480,488,384,392,416,424}, new[]{464,472,496,504,400,408,432,440}, new[]{385,393,417,425,449,457,481,489}, new[]{401,409,433,441,465,473,497,505} };
        return (y < 8 ? first[y] : second[y - 8])[x & 7] + 2 * (x >> 3);
    }
    static int At32(int bw, int x, int y)
    {
        int col = ((y & 7) >> 1) * 16 + (y & 1) * 2 + ((x & 7) >> 1) * 4 + (x & 1);
        return (((y >> 5) * bw + (x >> 6)) << 13) + B32[((y >> 3) & 3) * 8 + ((x >> 3) & 7)] * 256 + col * 4;
    }
    static int At4(int bw, int x, int y)
    {
        return (((y >> 7) * Math.Max(1, bw >> 1) + (x >> 7)) << 14) + B4[((y >> 4) & 7) * 4 + ((x >> 5) & 3)] * 512 + C4[(y & 15) * 32 + (x & 31)];
    }
    int[] map; // de texel a medio byte del archivo
    int[] Map()
    {
        if (map != null) return map;
        map = new int[W * H];
        if (UpH == 0) { int row = Math.Max(W, UpW); for (int i = 0; i < map.Length; i++) map[i] = i / W * row + i % W; return map; } // sin trocear: filas seguidas, a veces algo mas largas que el dibujo
        var word = new Dictionary<int, int>(); int bw32 = Math.Max(1, UpW / 64), bw = Math.Max(1, W / 64);
        for (int y = 0; y < UpH; y++) for (int x = 0; x < UpW; x++) word[At32(bw32, x, y)] = y * UpW + x;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int q = At4(bw, x, y), b = q >> 1; map[y * W + x] = (word[b & ~3] * 4 + (b & 3)) * 2 + (q & 1); }
        return map;
    }
    public static List<Sheet> Scan(string name, byte[] d, int from, int size)
    {
        var all = new List<Sheet>();
        for (int p = from; p + 0x60 < from + size; p += 16)
        {
            int w = BitConverter.ToUInt16(d, p), h = BitConverter.ToUInt16(d, p + 2), a = BitConverter.ToUInt16(d, p + 4), b = BitConverter.ToUInt16(d, p + 6);
            if (w < 8 || h < 8 || w > 1024 || h > 1024 || b != 0 && ((w & (w - 1)) != 0 || (h & (h - 1)) != 0) || b == 0 && a != 0 && (a < w || a > w + 32)) continue;
            if (BitConverter.ToInt64(d, p + 8) != 0 || BitConverter.ToInt32(d, p + 16) != 0x60 || b == 0 && BitConverter.ToInt32(d, p + 20) != unchecked((int)0xffffff20) || BitConverter.ToInt64(d, p + 24) != 0) continue;
            int bytes = b == 0 ? (Math.Max(w, a) * h + 1) / 2 : w * h / 2; if (p + 0x60 + bytes > d.Length || b != 0 && a * b * 4 != bytes) continue;
            var s = new Sheet { Name = name, At = p, W = w, H = h, UpW = a, UpH = b, PixelsAt = p + 0x60, Bytes = bytes };
            Array.Copy(d, p + 32, s.Palette, 0, 64);
            using (var md = System.Security.Cryptography.MD5.Create()) s.Key = BitConverter.ToString(md.ComputeHash(d, p, 0x60 + bytes)).Replace("-", "").Substring(0, 12).ToLower();
            s.data = d; all.Add(s); p += 0x50;
        }
        return all;
    }
    byte[] data;
    public void Load()
    {
        if (Index != null) return;
        Index = new byte[W * H]; int[] m = Map();
        for (int i = 0; i < Index.Length; i++) Index[i] = (byte)((data[PixelsAt + (m[i] >> 1)] >> ((m[i] & 1) * 4)) & 15);
    }
    public byte[] Pack()
    {
        var o = new byte[Bytes]; int[] m = Map();
        for (int i = 0; i < Index.Length; i++) o[m[i] >> 1] |= (byte)(Index[i] << ((m[i] & 1) * 4));
        return o;
    }
    public int Alpha(int x, int y) { return x < 0 || y < 0 || x >= W || y >= H ? 0 : Palette[Index[y * W + x] * 4 + 3]; }
    public Bitmap Picture(int zoom, Color back)
    {
        var b = new Bitmap(W * zoom, H * zoom);
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            int i = Index[y * W + x] * 4; float a = Math.Min(1f, Palette[i + 3] / 128f);
            var c = Color.FromArgb((int)(Palette[i] * a + back.R * (1 - a)), (int)(Palette[i + 1] * a + back.G * (1 - a)), (int)(Palette[i + 2] * a + back.B * (1 - a)));
            for (int v = 0; v < zoom; v++) for (int u = 0; u < zoom; u++) b.SetPixel(x * zoom + u, y * zoom + v, c);
        }
        return b;
    }
    // Rotulos: manchas de tinta unidas si estan a menos de dx, dy texeles. De arriba abajo y de izquierda a derecha.
    public List<Rectangle> Boxes(int dx, int dy)
    {
        Load();
        var seen = new bool[W * H]; var all = new List<Rectangle>(); var todo = new Stack<int>();
        for (int s = 0; s < seen.Length; s++)
        {
            if (seen[s] || Alpha(s % W, s / W) < 24) continue;
            int x0 = W, y0 = H, x1 = 0, y1 = 0; seen[s] = true; todo.Push(s);
            while (todo.Count > 0)
            {
                int c = todo.Pop(), x = c % W, y = c / W; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                for (int v = Math.Max(0, y - dy); v <= Math.Min(H - 1, y + dy); v++) for (int u = Math.Max(0, x - dx); u <= Math.Min(W - 1, x + dx); u++)
                    if (!seen[v * W + u] && Alpha(u, v) >= 24) { seen[v * W + u] = true; todo.Push(v * W + u); }
            }
            all.Add(Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1));
        }
        all.Sort((a, b) => { int ra = (a.Top + a.Bottom) / 2, rb = (b.Top + b.Bottom) / 2; return Math.Abs(ra - rb) > 5 ? ra - rb : a.Left - b.Left; });
        return all;
    }
}

public class Label
{
    public Sheet S; public Rectangle R, R2; public string Style, Es, Gl; public char Align;
    public bool Italic { get { return Style.EndsWith("i"); } }
}

// Una letra: colores premultiplicados (r, g, b, a de 0 a 1) y donde cae respecto a la linea base.
public class Glyph
{
    public char C, Prev, Next; public int W, Top, H, Pad; public float[] P; public bool Before, After, Bad; // Pad: columnas de mas a cada lado, para las cursivas
}

public class Style
{
    public string Name; public bool Light, Outline, Italic; public float Slope, EdgeLuma, Gain = 1.15f; public int LowFont = -1, UpFont = -1; public float[] Ink = new float[4], Back = new float[4];
    public Dictionary<char, List<Glyph>> Letters = new Dictionary<char, List<Glyph>>();
    public List<float> Low = new List<float>(), Up = new List<float>(), LowW = new List<float>(), UpW = new List<float>();
}

public static class Composer
{
    const string Below = "gjpqyQ,;/()Ç", Flat = "hiklmnrfxzvíñABDEFHIKLMNPRTVXZÁÉÍ12347";
    static readonly Bitmap pad = new Bitmap(8, 8); static readonly Graphics g = MakeG();
    static Graphics MakeG() { var x = Graphics.FromImage(pad); x.PageUnit = GraphicsUnit.Pixel; return x; }
    static readonly Dictionary<string, float> widths = new Dictionary<string, float>();
    public static float Advance(char c, bool light)
    {
        string k = c + (light ? "l" : "b"); float w; if (widths.TryGetValue(k, out w)) return w;
        using (var f = new Font("Arial", 100, light ? FontStyle.Regular : FontStyle.Bold, GraphicsUnit.Pixel))
        using (var sf = new StringFormat(StringFormat.GenericTypographic)) { sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces; w = g.MeasureString(c.ToString(), f, 1000, sf).Width; }
        return widths[k] = w;
    }
    static float Median(List<float> v) { if (v.Count == 0) return 0; v.Sort(); return v[v.Count / 2]; }
    static void Pixel(Sheet s, int x, int y, float[] o) { int i = s.Index[y * s.W + x] * 4; float a = Math.Min(1f, s.Palette[i + 3] / 128f); for (int k = 0; k < 3; k++) o[k] = s.Palette[i + k] / 255f * a; o[3] = a; }
    static float Luma(float[] a, int i) { return (a[i] + a[i + 1] + a[i + 2]) / 3f; }
    // Cuanto relleno hay en un punto: en los rotulos con contorno, el contorno no cuenta.
    static float Fill(float[] a, int i, Style st) { return st.Outline ? Math.Min(1f, Math.Abs(Luma(a, i) - st.EdgeLuma * a[i + 3]) * st.Gain) : Far(a, i, st.Back); }
    static float Rank(float[] a, int i, Style st) { return st.Outline ? a[i + 3] + 2f * Fill(a, i, st) : Far(a, i, st.Back); }
    static float Far(float[] a, int i, float[] b) { float d = 0; for (int k = 0; k < 4; k++) { float e = a[i + k] - b[k]; d += e * e; } return (float)Math.Sqrt(d) / 2f; }
    static int Common(Sheet s, Rectangle r) { var n = new int[16]; for (int y = r.Top; y < r.Bottom; y++) for (int x = r.Left; x < r.Right; x++) n[s.Index[y * s.W + x]]++; int b = 0; for (int i = 1; i < 16; i++) if (n[i] > n[b]) b = i; return b; }

    // El rotulo en una sola tira, aunque en la lamina este partido en dos trozos.
    static float[] Strip(Label l, out int w, out int h)
    {
        w = l.R.Width + l.R2.Width; h = l.R.Height; var o = new float[w * h * 4]; var p = new float[4];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            int sx = x < l.R.Width ? l.R.X + x : l.R2.X + x - l.R.Width, sy = (x < l.R.Width ? l.R.Y : l.R2.Y) + y;
            if (sx < l.S.W && sy < l.S.H) Pixel(l.S, sx, sy, p); else Array.Clear(p, 0, 4);
            Array.Copy(p, 0, o, (y * w + x) * 4, 4);
        }
        return o;
    }

    public static Dictionary<string, Style> Styles = new Dictionary<string, Style>();
    public static StringBuilder Log = new StringBuilder();
    class Cuts { public int[] At; public float Cost, Slope; }

    static Cuts Split(float[] ink, int w, int h, string t, bool light, bool italic)
    {
        Cuts best = null;
        float[] slopes = italic ? new[] { 0.16f, 0.20f, 0.24f, 0.28f } : new[] { 0f };
        foreach (float slope in slopes)
        {
            // Tinta que cruza un corte por delante de la columna x.
            var col = new float[w + 1];
            for (int x = 0; x <= w; x++) for (int y = 0; y < h; y++)
            {
                int u = (int)Math.Round(x + slope * (h / 2f - y)); float a = u > 0 && u <= w ? ink[y * w + u - 1] : 0, b = u >= 0 && u < w ? ink[y * w + u] : 0;
                col[x] += Math.Min(a, b);
            }
            var fill = new float[w + 1]; for (int x = 0; x < w; x++) { float s = 0; for (int y = 0; y < h; y++) { int u = (int)Math.Round(x + slope * (h / 2f - y)); if (u >= 0 && u < w) s += ink[y * w + u]; } fill[x + 1] = fill[x] + s; }
            foreach (float cap in new[] { 1f, 1.25f, 1.6f, 2.1f })
            {
                int n = t.Length; var e = new float[n]; float sum = 0;
                for (int i = 0; i < n; i++) { bool up = char.IsUpper(t[i]); e[i] = Advance(t[i], light && !up) * (up ? cap : 1f); sum += e[i]; }
                for (int i = 0; i < n; i++) e[i] *= (w + 1) / sum;
                var c = new float[n + 1, w + 1]; var from = new int[n + 1, w + 1];
                for (int i = 0; i <= n; i++) for (int x = 0; x <= w; x++) c[i, x] = 1e9f; c[0, 0] = 0;
                for (int i = 0; i < n; i++)
                {
                    int lo = Math.Max(1, (int)(e[i] * 0.35f)), hi = (int)(e[i] * 2.4f) + 3; bool space = t[i] == ' ';
                    for (int a = 0; a < w; a++) if (c[i, a] < 1e8f) for (int b = a + lo; b <= Math.Min(w, a + hi); b++)
                    {
                        float d = (b - a - e[i]) / Math.Max(4f, e[i]), k = fill[b] - fill[a];
                        float v = c[i, a] + (b < w ? col[b] * 1.5f : 0) + (space ? 3f * d * d + k * 2f : 9f * d * d + (k < 0.8f ? 40f : 0));
                        if (v < c[i + 1, b]) { c[i + 1, b] = v; from[i + 1, b] = a; }
                    }
                }
                if (best == null || c[n, w] < best.Cost) { var at = new int[n + 1]; at[n] = w; for (int i = n; i > 0; i--) at[i - 1] = from[i, at[i]]; best = new Cuts { At = at, Cost = c[n, w], Slope = slope }; }
            }
        }
        return best;
    }

    static int Baseline(float[] ink, int w, int h, string t, Cuts c)
    {
        var v = new List<float>(); bool flat = false; foreach (char q in t) flat |= Flat.IndexOf(q) >= 0; // las redondas bajan un poco mas
        for (int i = 0; i < t.Length; i++) if (flat ? Flat.IndexOf(t[i]) >= 0 : char.IsLetterOrDigit(t[i]) && Below.IndexOf(t[i]) < 0) { int b = -1; for (int y = 0; y < h; y++) for (int x = c.At[i]; x < c.At[i + 1]; x++) { int u = (int)Math.Round(x + c.Slope * (h / 2f - y)); if (u >= 0 && u < w && ink[y * w + u] > 0.35f) b = y; } if (b >= 0) v.Add(b); }
        return (int)Median(v) + 1;
    }

    // La tinta del rotulo espanol, ajustada a su caja.
    static void Tight(Label l, Style st, out float[] px, out float[] ink, out int x0, out int w, out int h)
    {
        int fw; float[] all = Strip(l, out fw, out h); x0 = fw; int x1 = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < fw; x++) if (Far(all, (y * fw + x) * 4, st.Back) > 0.1f) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); }
        w = x1 - x0 + 1; px = new float[w * h * 4]; ink = new float[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { Array.Copy(all, (y * fw + x0 + x) * 4, px, (y * w + x) * 4, 4); ink[y * w + x] = Fill(px, (y * w + x) * 4, st); }
    }

    static Style StyleOf(Label l)
    {
        Style st; if (Styles.TryGetValue(l.Style, out st)) return st;
        st = new Style { Name = l.Style, Italic = l.Italic, Light = l.Style[0] == 'L' };
        int b = Common(l.S, l.R) * 4; float a = Math.Min(1f, l.S.Palette[b + 3] / 128f); for (int k = 0; k < 3; k++) st.Back[k] = l.S.Palette[b + k] / 255f * a; st.Back[3] = a;
        // Contorno: los puntos opacos que tocan el fondo son todos claros o todos oscuros, y los de dentro al reves.
        if (st.Back[3] < 0.5f)
        {
            int w, h; float[] p = Strip(l, out w, out h); float rim = 0, core = 0, lo = 1, hi = 0; int nr = 0, nc = 0;
            for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++)
            {
                int i = (y * w + x) * 4; if (p[i + 3] < 0.9f) continue; bool edge = false; lo = Math.Min(lo, Luma(p, i)); hi = Math.Max(hi, Luma(p, i));
                foreach (int d in new[] { -1, 1, -w, w }) edge |= p[i + d * 4 + 3] < 0.5f;
                if (edge) { rim += Luma(p, i); nr++; } else { core += Luma(p, i); nc++; }
            }
            if (nr > 0 && nc > 0 && Math.Abs(rim / nr - core / nc) > 0.2f) { st.Outline = true; st.EdgeLuma = rim / nr < core / nc ? 0f : 1f; st.Gain = 1.15f / (st.EdgeLuma > 0.5f ? 1 - lo : hi); }
        }
        return Styles[l.Style] = st;
    }
    static readonly Dictionary<Label, Cuts> cuts = new Dictionary<Label, Cuts>();
    static readonly Dictionary<Label, int> bases = new Dictionary<Label, int>();

    public static void Learn(Label l)
    {
        l.S.Load(); Style st = StyleOf(l); float[] px, ink; int x0, w, h; Tight(l, st, out px, out ink, out x0, out w, out h);
        Cuts c = Split(ink, w, h, l.Es, st.Light, st.Italic); int bl = Baseline(ink, w, h, l.Es, c); cuts[l] = c; bases[l] = bl;
        if (c.Cost > 1e8f) { Log.AppendLine("no se separa: " + l.Es); return; }
        st.Slope = c.Slope; int pad = st.Italic ? (int)(h * c.Slope / 2) + 2 : 0;
        for (int i = 0; i < l.Es.Length; i++)
        {
            char ch = l.Es[i]; int cw = c.At[i + 1] - c.At[i]; var G = new Glyph { C = ch, Prev = i == 0 ? ' ' : l.Es[i - 1], Next = i + 1 == l.Es.Length ? ' ' : l.Es[i + 1], W = cw, H = h, Top = -bl, Pad = pad, P = new float[(cw + 2 * pad) * h * 4], Before = i == 0 || l.Es[i - 1] == ' ', After = i + 1 == l.Es.Length || l.Es[i + 1] == ' ', Bad = c.Cost > 20 + l.Es.Length * 1.2f };
            for (int k = 0; k < G.P.Length; k++) G.P[k] = st.Back[k & 3];
            int top = h, bot = -1;
            for (int y = 0; y < h; y++) for (int x = 0; x < cw; x++)
            {
                int shift = (int)Math.Round(c.Slope * (h / 2f - y)), u = c.At[i] + x + shift, v = x + shift + pad; if (u < 0 || u >= w || v < 0 || v >= cw + 2 * pad) continue;
                Array.Copy(px, (y * w + u) * 4, G.P, (y * (cw + 2 * pad) + v) * 4, 4);
                if (ink[y * w + u] > 0.35f) { top = Math.Min(top, y); bot = y; if (Fill(px, (y * w + u) * 4, st) > Fill(st.Ink, 0, st)) Array.Copy(px, (y * w + u) * 4, st.Ink, 0, 4); }
            }
            List<Glyph> all; if (!st.Letters.TryGetValue(ch, out all)) st.Letters[ch] = all = new List<Glyph>(); all.Add(G);
            if (ch == ' ') continue; if (bot < 0 || ch == '.' && (bot < bl - 2 || top < bl - 6) || ch == ',' && bot < bl) G.Bad = true;
            if ("aenorsuvxzmc".IndexOf(ch) >= 0) { st.Low.Add(bl - top); st.LowW.Add(cw / Advance(ch, st.Light)); }
            if ("ABCDEFGHIJKLMNOPRSTUVXYZ".IndexOf(ch) >= 0) { st.Up.Add(bl - top); st.UpW.Add(cw / Advance(ch, false)); }
        }
        
        if (c.Cost > 20 + l.Es.Length * 1.2f) Log.AppendLine("dudoso " + c.Cost.ToString("0") + ": " + l.Es);
    }

    // Una letra que no esta en la lamina, dibujada a la medida de las demas. Only: solo el acento.
    static readonly string[] Fonts = { "Arial", "Arial", "Arial Black" };
    static float Weight(Glyph g2, Style st)
    {
        int w = g2.W + 2 * g2.Pad; float ink = 0, rim = 0.01f;
        for (int y = 0; y < g2.H; y++) for (int x = 0; x < w; x++) { float v = Fill(g2.P, (y * w + x) * 4, st); ink += v; rim += Math.Abs(v - (x + 1 < w ? Fill(g2.P, (y * w + x + 1) * 4, st) : 0)); }
        return ink / rim;
    }
    static Glyph Draw(char ch, Style st, bool onlyAccent)
    {
        bool up = char.IsUpper(ch); int font = up ? st.UpFont : st.LowFont;
        if (font < 0)
        {
            float best = 1e9f; font = 1;
            for (int i = 0; i < 3; i++)
            {
                float d = 0; int n = 0;
                foreach (char r in up ? "ENTRASPCGMDL" : "naoesrctidl") { List<Glyph> a; if (!st.Letters.TryGetValue(r, out a) || n == 4) continue; float have = Weight(a[0], st); d += Math.Abs(Weight(Draw(r, st, false, i), st) - have) / have; n++; }
                if (n > 0 && d / n < best) { best = d / n; font = i; }
                Log.AppendLine("grosor " + st.Name + (up ? " may " : " min ") + Fonts[i] + (i == 1 ? " negrita " : " ") + (n > 0 ? d / n : -1).ToString("0.00"));
            }
            if (up) st.UpFont = font; else st.LowFont = font;
        }
        return Draw(ch, st, onlyAccent, font);
    }
    static Glyph Draw(char ch, Style st, bool onlyAccent, int font)
    {
        bool up = char.IsUpper(ch) || char.IsDigit(ch) && st.Low.Count == 0; float tall = Median(up && st.Up.Count > 0 ? st.Up : st.Low.Count > 0 ? st.Low : st.Up), wide = Median(up && st.UpW.Count > 0 ? st.UpW : st.LowW.Count > 0 ? st.LowW : st.UpW);
        var style = font == 1 ? FontStyle.Bold : FontStyle.Regular; float edge = 0f;
        const int Z = 8;
        using (var fam = new FontFamily(Fonts[font])) using (var path = new GraphicsPath()) using (var probe = new GraphicsPath())
        {
            probe.AddString(up ? "H" : "x", fam, (int)style, 100, PointF.Empty, StringFormat.GenericTypographic); RectangleF pr = probe.GetBounds();
            float sy = tall / pr.Height, sx = wide > 0 ? wide : sy;
            path.AddString(ch.ToString(), fam, (int)style, 100, PointF.Empty, StringFormat.GenericTypographic);
            int cw = (int)Math.Round(Advance(ch, st.Light && !up) * sx); int above = (int)(tall * 1.75f) + 3, below = (int)(tall * 0.45f) + 3, h = above + below, pad = st.Italic ? (int)(h * st.Slope / 2) + 3 : 2, w = cw + 2 * pad;
            var m = new Matrix(); m.Scale(Z, Z, MatrixOrder.Prepend); m.Translate(pad, above - edge); if (st.Italic) m.Multiply(new Matrix(1, 0, -st.Slope, 1, 0, 0)); m.Translate(0, 0); m.Scale(sx, sy); m.Translate(0, -pr.Bottom);
            if (st.Italic) m.Translate(-tall * st.Slope / 2 / sx, 0);
            float own; using (var ff = new Font(fam, 100, style, GraphicsUnit.Pixel)) using (var sf = new StringFormat(StringFormat.GenericTypographic)) own = g.MeasureString(ch.ToString(), ff, 1000, sf).Width;
            if (own > 1) m.Scale(Advance(ch, st.Light && !up) / own, 1); // las tres letras ocupan lo mismo
            path.Transform(m);
            using (var big = new Bitmap(w * Z, h * Z)) using (var gg = Graphics.FromImage(big))
            {
                gg.SmoothingMode = SmoothingMode.AntiAlias; gg.PixelOffsetMode = PixelOffsetMode.Half;
                if (st.Outline) using (var pen = new Pen(st.EdgeLuma < 0.5f ? Color.Black : Color.White, 2.6f * Z)) { pen.LineJoin = LineJoin.Round; gg.DrawPath(pen, path); }
                float a = Math.Max(0.01f, st.Ink[3]); using (var br = new SolidBrush(Color.FromArgb(255, B(st.Ink[0] / a), B(st.Ink[1] / a), B(st.Ink[2] / a)))) gg.FillPath(br, path);
                var G = new Glyph { C = ch, W = cw, H = h, Top = -above, Pad = pad, P = new float[w * h * 4] };
                int cut = onlyAccent ? above - (int)Math.Round(tall) : h;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float r = 0, gr = 0, bl = 0, al = 0; if (y < cut) for (int v = 0; v < Z; v += 2) for (int u = 0; u < Z; u += 2) { var c = big.GetPixel(x * Z + u, y * Z + v); float q = c.A / 255f; r += c.R / 255f * q; gr += c.G / 255f * q; bl += c.B / 255f * q; al += q; }
                    r /= 16; gr /= 16; bl /= 16; al /= 16; int o = (y * w + x) * 4; G.P[o] = r + st.Back[0] * (1 - al); G.P[o + 1] = gr + st.Back[1] * (1 - al); G.P[o + 2] = bl + st.Back[2] * (1 - al); G.P[o + 3] = al * (st.Back[3] > 0.5f ? 1 : st.Ink[3]) + st.Back[3] * (1 - al);
                }
                return G;
            }
        }
    }
    static int B(float v) { return (int)Math.Max(0, Math.Min(255, v * 255f + 0.5f)); }

    static readonly string Marked = "áéíóúñÁÉÍÓÚÑ", Plain = "aeiounAEIOUN";
    // Une dos letras: en cada punto manda la que mas se aparta del fondo.
    static Glyph Join(Glyph a, Glyph b, Style st)
    {
        int pad = Math.Max(a.Pad, b.Pad + Math.Abs(a.W - b.W) / 2 + 1), top = Math.Min(a.Top, b.Top), bot = Math.Max(a.Top + a.H, b.Top + b.H); var G = new Glyph { C = b.C, W = a.W, Pad = pad, Top = top, H = bot - top }; int w = G.W + 2 * pad; G.P = new float[w * G.H * 4]; for (int k = 0; k < G.P.Length; k++) G.P[k] = st.Back[k & 3];
        Put(G.P, w, G.H, a, pad, -top, st); Put(G.P, w, G.H, b, pad + (a.W - b.W) / 2, -top, st); return G;
    }
    static void Put(float[] o, int w, int h, Glyph g2, int x0, int baseY, Style st)
    {
        int gw = g2.W + 2 * g2.Pad;
        for (int y = 0; y < g2.H; y++) for (int x = 0; x < gw; x++) { int X = x0 - g2.Pad + x, Y = baseY + g2.Top + y; if (X < 0 || Y < 0 || X >= w || Y >= h) continue; int i = (y * gw + x) * 4, j = (Y * w + X) * 4; if (Rank(g2.P, i, st) > Rank(o, j, st)) Array.Copy(g2.P, i, o, j, 4); }
    }
    // Quita lo que hay por encima de la altura de las letras sin acento.
    static Glyph Bare(Glyph s, char to, Style st)
    {
        float tall = Median(char.IsUpper(to) ? st.Up : st.Low); var G = new Glyph { C = to, W = s.W, H = s.H, Top = s.Top, Pad = s.Pad, P = (float[])s.P.Clone() }; int gw = s.W + 2 * s.Pad;
        for (int y = 0; y < s.H; y++) if (s.Top + y < -tall) for (int x = 0; x < gw; x++) Array.Copy(st.Back, 0, G.P, (y * gw + x) * 4, 4); return G;
    }
    static Glyph Find(char ch, Style st, bool before, bool after, char prev, char next, string word)
    {
        List<Glyph> all; if (st.Letters.TryGetValue(ch, out all)) {
            Glyph best = all[0]; float bs = -1e9f; var ws = new List<float>(); foreach (var x in all) ws.Add(x.W); float mid = Median(ws);
            foreach (var x in all) { float s = (x.Before == before ? 2 : 0) + (x.After == after ? 2 : 0) + (x.Prev == prev ? 2 : 0) + (x.Next == next ? 2 : 0) - (",.':;j".IndexOf(x.Next) >= 0 ? 8 : 0) - (x.Bad ? 20 : 0) - (x.After && !after ? 2 : 0) - (x.Next != next && Marked.IndexOf(x.Next) >= 0 || x.Prev != prev && Marked.IndexOf(x.Prev) >= 0 ? 3 : 0) - 14f * Math.Abs(x.W - mid) / Math.Max(1, mid); if (s > bs) { bs = s; best = x; } }
            return best;
        }
        int k = Marked.IndexOf(ch); Glyph made;
        if (k >= 0 && st.Letters.ContainsKey(Plain[k])) { Glyph b = Find(Plain[k], st, before, after, prev, next, word); if (Plain[k] == 'i') b = Bare(b, 'i', st); made = Join(b, Draw(ch, st, true), st); }
        else if ((k = Plain.IndexOf(ch)) >= 0 && char.IsUpper(ch) && st.Letters.ContainsKey(Marked[k])) made = Bare(st.Letters[Marked[k]][0], ch, st);
        else made = Draw(ch, st, false);
        made.C = ch; st.Letters[ch] = new List<Glyph> { made }; Log.AppendLine("hecha '" + ch + "' en " + st.Name + " para " + word); return made;
    }

    // Escribe el rotulo gallego en la lamina.
    public static void Write(Label l)
    {
        if (!cuts.ContainsKey(l)) return; Style st = Styles[l.Style]; float[] px, ink; int x0, w0, h; Tight(l, st, out px, out ink, out x0, out w0, out h);
        int bl = bases[l], n = l.Gl.Length, need = 0; var run = new List<Glyph>();
        for (int i = 0; i < n; i++) { var q = Find(l.Gl[i], st, i == 0 || l.Gl[i - 1] == ' ', i + 1 == n || l.Gl[i + 1] == ' ', i == 0 ? ' ' : l.Gl[i - 1], i + 1 == n ? ' ' : l.Gl[i + 1], l.Gl); run.Add(q); need += q.W; }
        int room = l.R.Width + l.R2.Width, margin = 6, W = need + 2 * margin; var line = new float[W * h * 4]; for (int k = 0; k < line.Length; k++) line[k] = st.Back[k & 3];
        for (int i = 0; i < n; i++)
        {
            var q = run[i]; int gw = q.W + 2 * q.Pad, top = q.H; for (int y = q.H - 1; y >= 0; y--) for (int x = 0; x < gw; x++) if (Fill(q.P, (y * gw + x) * 4, st) > 0.2f) top = y;
            int tall = -(q.Top + top), can = bl - (st.Outline ? 1 : 0); if (Marked.IndexOf(l.Gl[i]) < 0 || tall <= can || tall <= 0) continue;
            var s = new Glyph { C = q.C, W = q.W, Pad = q.Pad, H = bl, Top = -bl, P = new float[gw * bl * 4] }; for (int k = 0; k < s.P.Length; k++) s.P[k] = st.Back[k & 3];
            for (int y = 0; y < can; y++) for (int x = 0; x < gw; x++) // desde la linea base hacia arriba
            {
                float f0 = y * (float)tall / can, f1 = (y + 1) * (float)tall / can; var c = new float[4]; float t = 0;
                for (int v = (int)f0; v < f1; v++) { int Y = -q.Top - 1 - v; float z = Math.Min(f1, v + 1) - Math.Max(f0, v); if (Y < 0 || Y >= q.H || z <= 0) continue; for (int k = 0; k < 4; k++) c[k] += q.P[(Y * gw + x) * 4 + k] * z; t += z; }
                if (t > 0) for (int k = 0; k < 4; k++) s.P[((bl - 1 - y) * gw + x) * 4 + k] = c[k] / t;
            }
            run[i] = s;
        }
        int pen = margin; foreach (var q in run) { Put(line, W, h, q, pen, bl, st); pen += q.W; }
        if (st.Outline)
        {
            var fill = new bool[W * h]; for (int i = 0; i < fill.Length; i++) fill[i] = Fill(line, i * 4, st) > 0.55f;
            for (int y = 0; y < h; y++) for (int x = 0; x < W; x++)
            {
                int i = y * W + x; if (fill[i]) continue; bool near = false, far = false;
                for (int v = Math.Max(0, y - 2); v <= Math.Min(h - 1, y + 2); v++) for (int u = Math.Max(0, x - 2); u <= Math.Min(W - 1, x + 2); u++) if (fill[v * W + u]) { far = true; near |= Math.Abs(u - x) + Math.Abs(v - y) == 1; }
                if (!far) Array.Copy(st.Back, 0, line, i * 4, 4);
                else if (near && line[i * 4 + 3] < 0.6f) { for (int k = 0; k < 3; k++) line[i * 4 + k] = st.EdgeLuma; line[i * 4 + 3] = 1f; }
            }
        }
        int a0 = W, a1 = 0; for (int y = 0; y < h; y++) for (int x = 0; x < W; x++) if (Far(line, (y * W + x) * 4, st.Back) > 0.1f) { a0 = Math.Min(a0, x); a1 = Math.Max(a1, x); }
        int have = a1 - a0 + 1, use = Math.Min(have, room); if (use < have * 0.86f) Log.AppendLine("apretado " + (100 * use / have) + "%: " + l.Gl);
        int left = l.Align == 'r' ? x0 + w0 - use : l.Align == 'c' ? x0 + (w0 - use) / 2 : x0; left = Math.Max(0, Math.Min(room - use, left));
        int back = Common(l.S, l.R); int bi = Nearest(l.S, st.Back, 0, back);
        for (int y = 0; y < h; y++) for (int x = 0; x < room; x++)
        {
            int sx = x < l.R.Width ? l.R.X + x : l.R2.X + x - l.R.Width, sy = (x < l.R.Width ? l.R.Y : l.R2.Y) + y; if (sx >= l.S.W || sy >= l.S.H) continue;
            var c = new float[4]; Array.Copy(st.Back, c, 4);
            if (x >= left && x < left + use)
            {
                float f0 = a0 + (x - left) * (float)have / use, f1 = a0 + (x - left + 1) * (float)have / use; Array.Clear(c, 0, 4); float t = 0;
                for (int u = (int)f0; u < f1 && u < W; u++) { float q = Math.Min(f1, u + 1) - Math.Max(f0, u); if (q <= 0) continue; for (int k = 0; k < 4; k++) c[k] += line[(y * W + u) * 4 + k] * q; t += q; }
                for (int k = 0; k < 4; k++) c[k] /= Math.Max(t, 1e-3f);
            }
            l.S.Index[sy * l.S.W + sx] = (byte)Nearest(l.S, c, 0, bi);
        }
    }
    static int Nearest(Sheet s, float[] c, int at, int prefer)
    {
        int b = prefer; float bd = 1e9f; var p = new float[4];
        for (int i = 0; i < 16; i++) { float a = Math.Min(1f, s.Palette[i * 4 + 3] / 128f); for (int k = 0; k < 3; k++) p[k] = s.Palette[i * 4 + k] / 255f * a; p[3] = a; float d = Far(c, at, p) - (i == prefer ? 1e-4f : 0); if (d < bd) { bd = d; b = i; } }
        return b;
    }
}

// Lectura (solo lectura) del ejecutable y de MOTOGP.DAT.
public class Game
{
    public class Entry { public string Name; public long Lba; public int Sectors, First, Last, Packed, PackedSize, Size; }
    public class Part { public int Id; public string Name; public int Size, Offset; }
    readonly byte[] elf; readonly string dat; public List<Entry> Packs = new List<Entry>();
    int W(uint a) { return BitConverter.ToInt32(elf, (int)(a - 0xff000)); }
    string Str(uint a) { var s = new StringBuilder(); for (int i = (int)(a - 0xff000); elf[i] >= 32 && elf[i] < 127; i++) s.Append((char)elf[i]); return s.ToString(); }
    public Game(string elfPath, string datPath)
    {
        elf = File.ReadAllBytes(elfPath); dat = datPath;
        for (uint a = 0x31FE90; a < 0x324D20; a += 0x28) if (W(a) != 0) Packs.Add(new Entry { Name = Str((uint)W(a)), Lba = (uint)W(a + 4), Sectors = W(a + 8), First = W(a + 12), Last = W(a + 16), Packed = W(a + 20), PackedSize = W(a + 24), Size = W(a + 28) });
    }
    public byte[] Open(Entry e)
    {
        var raw = new byte[e.Sectors * 2048]; using (var s = File.OpenRead(dat)) { s.Position = e.Lba * 2048; int g = 0, k; while (g < raw.Length && (k = s.Read(raw, g, raw.Length - g)) > 0) g += k; }
        if (e.Packed == 0) return raw;
        var o = new byte[e.Size]; int p = 0, at = raw.Length - e.PackedSize; // lo comprimido esta al final de sus sectores
        while (at + 1 < raw.Length && p < o.Length)
        {
            int c = raw[at] | raw[at + 1] << 8; at += 2;
            if (c > 0xFEFF) { int n = (c & 255) + 1; Array.Copy(raw, at, o, p, n); at += n; p += n; }
            else { int n = (c & 31) + 3, d = (c >> 5) + 1; for (int i = 0; i < n; i++) o[p + i] = o[p + i - d]; p += n; }
        }
        if (p != o.Length) throw new Exception(e.Name + ": " + p + " de " + o.Length); return o;
    }
    public List<Part> Parts(Entry e) { var v = new List<Part>(); for (int i = e.First; i < e.Last; i++) { uint a = (uint)(0x324D28 + i * 24); v.Add(new Part { Id = i, Name = Str((uint)W(a)), Size = W(a + 12), Offset = W(a + 16) }); } return v; }
}

// El archivo de mensajes: directorio de textos hechos con numeros de letra.
public static class Messages
{
    static int U(byte[] d, int a) { return BitConverter.ToInt32(d, a); }
    static readonly StringBuilder log = new StringBuilder(); public static string Log { get { return log.ToString(); } }
    static string Read(byte[] d, int at, Dictionary<int, char> face)
    {
        var s = new StringBuilder(); if (BitConverter.ToUInt16(d, at) != 0) throw new Exception("mensaje sin su cero delante");
        for (at += 2; ; at += 2)
        {
            int c = BitConverter.ToUInt16(d, at); char ch; if (c == 0) return s.ToString();
            if (c == 0xFFFE) s.Append('\n'); else if (c == 0xFFFD) s.Append('\u0001');
            else if (c == 0xFF38) { s.Append("{38}<" + BitConverter.ToUInt16(d, at + 2).ToString("x4") + ">"); at += 4; } // otro mensaje, y un cero
            else if (c >= 0xFF00) s.Append("{" + (c & 255).ToString("x2") + "}");
            else if (face.TryGetValue(c, out ch)) s.Append(ch); else s.Append("[" + c.ToString("x4") + "]");
        }
    }
    static List<ushort> Code(string t, Dictionary<char, int> glyph)
    {
        var o = new List<ushort> { 0 };
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i] == '\n') o.Add(0xFFFE); else if (t[i] == '\u0001') o.Add(0xFFFD);
            else if (t[i] == '{') { int c = Convert.ToInt32(t.Substring(i + 1, 2), 16); o.Add((ushort)(0xFF00 | c)); i += 3; if (c == 0x38) { o.Add(Convert.ToUInt16(t.Substring(i + 2, 4), 16)); o.Add(0); i += 6; } }
            else if (t[i] == '[') { o.Add(Convert.ToUInt16(t.Substring(i + 1, 4), 16)); i += 5; }
            else { int g; if (!glyph.TryGetValue(t[i], out g)) throw new Exception("la letra '" + t[i] + "' no esta en el juego: " + t); o.Add((ushort)g); }
        }
        o.Add(0); return o;
    }
    public static byte[] Build(byte[] d, string[] table)
    {
        int n = U(d, 4), dir = U(d, 8), map = U(d, 0x18), count = U(d, 0x20), start = dir + 8 * n; var face = new Dictionary<int, char>(); var glyph = new Dictionary<char, int>();
        for (int i = 0; i < count; i++) { int v = U(d, map + 4 * i), g = (int)((uint)v >> 16); char c = (char)(v & 0xFFFF); if (!face.ContainsKey(g)) face[g] = c; if (!glyph.ContainsKey(c)) glyph[c] = g; }
        var ids = new int[n]; var text = new string[n]; var byId = new Dictionary<int, string>();
        for (int i = 0; i < n; i++)
        {
            ids[i] = U(d, dir + 8 * i); int at = start + 2 * U(d, dir + 8 * i + 4); text[i] = Read(d, at, face); byId[ids[i]] = text[i];
            var back = Code(text[i], glyph); for (int k = 0; k < back.Count; k++) if (back[k] != BitConverter.ToUInt16(d, at + 2 * k)) { char a, b; if (!(face.TryGetValue(back[k], out a) && face.TryGetValue(BitConverter.ToUInt16(d, at + 2 * k), out b) && a == b)) throw new Exception("mensaje " + ids[i] + " no se relee igual"); }
        }
        var swap = new List<string[]>(); var whole = new Dictionary<string, string>(); var own = new Dictionary<int, string>();
        foreach (string l in table)
        {
            if (l.Length == 0 || l[0] == '#') continue; int b = l.IndexOf('|'); if (b < 0) throw new Exception("linea sin |: " + l);
            if (l[0] == '~') { swap.Add(new[] { l.Substring(1, b - 1), l.Substring(b + 1) }); continue; }
            int id = int.Parse(l.Substring(0, b)); if (!byId.ContainsKey(id)) throw new Exception("no hay mensaje " + id);
            string g = l.Substring(b + 1).Replace('/', '\n').Replace('\\', '/').Replace('^', '\u0001'); own[id] = g; whole[byId[id]] = g;
            if (Marks(g) != Marks(byId[id])) throw new Exception("los datos del mensaje " + id + " no son los mismos: " + Marks(g) + " / " + Marks(byId[id]));
        }
        var o = new byte[d.Length]; Array.Copy(d, 0, o, 0, start); int pos = 0, changed = 0; var known = new Dictionary<string, int>();
        for (int i = 0; i < n; i++)
        {
            string g; if (!own.TryGetValue(ids[i], out g) && !whole.TryGetValue(text[i], out g)) { g = text[i]; foreach (var s in swap) g = g.Replace(s[0], s[1]); }
            if (g != text[i]) changed++;
            int at; if (!known.TryGetValue(g, out at))
            {
                at = known[g] = pos; var c = Code(g, glyph); if (start + 2 * (pos + c.Count) > o.Length) throw new Exception("los mensajes no caben");
                foreach (ushort v in c) { o[start + 2 * pos] = (byte)v; o[start + 2 * pos + 1] = (byte)(v >> 8); pos++; }
            }
            BitConverter.GetBytes(at).CopyTo(o, dir + 8 * i + 4); if (g == text[i]) log.AppendLine(ids[i] + "|" + g.Replace('\n', '/').Replace('\u0001', '^'));
        }
        Count = changed; Used = start + 2 * pos; return o;
    }
    public static int Count, Used;
    static string Marks(string t) { var v = new List<string>(); for (int i = t.IndexOf('{'); i >= 0; i = t.IndexOf('{', i + 1)) v.Add(t.Substring(i, t[i + 1] == '3' && t[i + 2] == '8' ? 10 : 4)); foreach (char c in t) if (c == '\n' || c == '/') v.Add(c == '/' ? "/" : "salto"); v.Sort(StringComparer.Ordinal); return string.Join(" ", v.ToArray()); }
}

// Lo que el port cambia en memoria: archivo del juego, sitio, comprobacion de lo que habia y bytes nuevos.
public class Changes
{
    readonly MemoryStream s = new MemoryStream(); int n;
    static uint Sum(byte[] d, int at, int size) { uint h = 2166136261; for (int i = 0; i < size; i++) h = (h ^ d[at + i]) * 16777619; return h; }
    public void Add(int file, int offset, byte[] old, int at, byte[] now)
    {
        foreach (uint v in new[] { (uint)file, (uint)offset, (uint)now.Length, Sum(old, at, now.Length) }) s.Write(BitConverter.GetBytes(v), 0, 4);
        s.Write(now, 0, now.Length); n++;
    }
    public int Save(string path) { using (var f = File.Create(path)) { f.Write(Encoding.ASCII.GetBytes("GLG1"), 0, 4); f.Write(BitConverter.GetBytes(n), 0, 4); s.WriteTo(f); } return n; }
}
