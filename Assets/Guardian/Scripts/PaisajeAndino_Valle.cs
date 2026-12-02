using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Guardián de Huancayo - Paisaje andino (2): luz, río natural, chacras y árboles.
///  · Sol en la misma dirección que el sol del cielo HDR (las sombras cuadran con el cielo).
///  · El Shullcas sigue encauzado dentro de la ciudad (como el real) y fuera de ella
///    serpentea con orillas de canto rodado hasta entrar a la quebrada.
///  · Valle del Mantaro con chacras de colores (papa, maíz, cebada, alfalfa, tierra
///    arada), filas de eucaliptos y casitas de adobe con techo de teja.
///  · Arboledas en las laderas de las lomas.
/// Todo es una malla combinada por tipo: pocas llamadas de dibujo, va bien en Web.
/// </summary>
public partial class PaisajeAndino
{
    // Dirección HACIA el sol medida en el HDR (kloofendal_48d: 48° de elevación).
    private static readonly Vector3 SOL_HDR = new Vector3(0.554f, 0.743f, -0.375f);

    private Rect ciudad;           // planta de la ciudad (x, z)
    private bool hayCiudad;

    // ------------------------------------------------------------------ luz
    private void Sol()
    {
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            if (l.type == LightType.Directional)
            {
                l.transform.rotation = Quaternion.LookRotation(-SOL_HDR.normalized);
                break;
            }
        // Luz ambiente en tres tonos: cielo arriba, horizonte al medio, suelo abajo.
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor     = new Color(0.60f, 0.66f, 0.76f);
        RenderSettings.ambientEquatorColor = new Color(0.52f, 0.55f, 0.56f);
        RenderSettings.ambientGroundColor  = new Color(0.33f, 0.33f, 0.26f);

        ClimaContaminacion cc = FindFirstObjectByType<ClimaContaminacion>();
        if (cc != null)
        {
            cc.solColorLimpio = new Color(1.00f, 0.95f, 0.86f);   // sol de altura, cálido
            cc.ambienteLimpio = new Color(0.60f, 0.66f, 0.76f);
        }
    }

    // ------------------------------------------------------------------ medir la ciudad
    private void MedirCiudad()
    {
        GameObject vias = GameObject.Find("Vias");
        if (vias == null) return;
        Renderer[] rs = vias.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        ciudad = Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z);
        hayCiudad = true;
    }

    /// <summary>¿Se puede poner algo del campo aquí sin tapar la ciudad, el río ni la ribera?</summary>
    private bool Libre(float x, float z, float margen)
    {
        Vector2 d = new Vector2(x - centro.x, z - centro.z);
        if (d.magnitude > R0 + 15f) return false;
        if (hayCiudad)
        {
            Rect c = ciudad;
            if (x > c.xMin - 18f - margen && x < c.xMax + 18f + margen && z > c.yMin - 18f - margen && z < c.yMax + 18f + margen)
                return false;
            if (hayRio && x > c.xMin - 40f && x < c.xMax + 40f)
            {
                float zb = rioZ < c.yMin ? c.yMin : c.yMax;
                float lo = Mathf.Min(rioZ, zb) - (rioAncho * 0.5f + 34f), hi = Mathf.Max(rioZ, zb) + 34f;
                if (z > lo - margen && z < hi + margen) return false;
            }
        }
        if (hayRio && Mathf.Abs(z - ZRio(x)) < rioAncho * 0.5f + 16f + margen) return false;
        return true;
    }

    // ------------------------------------------------------------------ río
    /// <summary>Eje del río: recto en la ciudad, con curvas afuera, recto otra vez en la quebrada.</summary>
    private float ZRio(float x)
    {
        if (!hayRio) return 0f;
        float d = Mathf.Abs(x - rioX) - rioLargo * 0.5f;
        if (d <= 0f) return rioZ;
        float lado = x > rioX ? 1f : -1f;
        float entra = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 70f));
        float sale  = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(R0 - 150f, R0 + 10f, Mathf.Abs(x - centro.x)));
        return rioZ + 26f * entra * sale * Mathf.Sin(d * 2f * Mathf.PI / 230f + (lado > 0 ? 0f : 2.1f));
    }

    public float ZDelRio(float x) => hayRio ? ZRio(x) : 0f;

    private float LargoFuera() => Mathf.Max(60f, R1 * 0.9f - (Mathf.Abs(rioX - centro.x) + rioLargo * 0.5f));

    private void RioNatural()
    {
        Transform rio = Buscar("Rio_Shullcas");
        if (rio == null) return;
        Renderer rr = rio.GetComponent<Renderer>();
        Material agua = rr != null ? rr.material : null;   // la misma instancia que anima AguaRio
        if (agua == null) return;
        Vector2 esc = agua.mainTextureScale;
        if (esc.x == 0f) esc.x = 1f; if (esc.y == 0f) esc.y = 1f;

        Material grava = null;
        Transform arena = Buscar("Arena_Shullcas_0");
        if (arena != null && arena.GetComponent<Renderer>() != null)
        {
            grava = new Material(arena.GetComponent<Renderer>().sharedMaterial) { name = "Grava_Shullcas" };
            grava.color = new Color(0.80f, 0.77f, 0.70f);
            grava.mainTextureScale = Vector2.one;
        }

        List<Vector3> wv = new List<Vector3>(); List<Vector2> wu = new List<Vector2>(); List<int> wt = new List<int>();
        List<Vector3> gv = new List<Vector3>(); List<Vector2> gu = new List<Vector2>(); List<int> gt = new List<int>();
        float largo = LargoFuera();
        for (int lado = -1; lado <= 1; lado += 2)
        {
            float x0 = rioX + lado * rioLargo * 0.5f;
            int pasos = Mathf.CeilToInt(largo / 3f);
            int bw = wv.Count, bg = gv.Count;
            for (int i = 0; i <= pasos; i++)
            {
                float s = i * 3f;
                float x = x0 + lado * s;
                float z = ZRio(x);
                float zn = ZRio(x + lado * 1f) - z;
                Vector3 tan = new Vector3(lado, 0f, zn).normalized;
                Vector3 nor = new Vector3(-tan.z, 0f, tan.x);
                float w = rioAncho * 0.5f * (1f + 0.10f * Mathf.Sin(s * 0.031f + lado) * Mathf.Clamp01(s / 60f));
                float g1 = 5.5f + 2.5f * Mathf.PerlinNoise(s * 0.05f, lado * 3f);
                float g2 = 5.5f + 2.5f * Mathf.PerlinNoise(s * 0.05f + 7f, lado * 3f);
                Vector3 c = new Vector3(x, aguaY, z);
                Vector3 a = c + nor * w, b = c - nor * w;
                wv.Add(a); wv.Add(b);
                wu.Add(new Vector2(x / (12f * esc.x), (a.z) / (12f * esc.y)));
                wu.Add(new Vector2(x / (12f * esc.x), (b.z) / (12f * esc.y)));
                // orillas de canto rodado: del borde del agua (bajo el agua) hacia afuera
                float yg = Mathf.Min(aguaY - 0.015f, baseY + 0.035f);
                Vector3 ai = c + nor * (w - 1.2f), ao = c + nor * (w + g1);
                Vector3 bi = c - nor * (w - 1.2f), bo = c - nor * (w + g2);
                ai.y = ao.y = bi.y = bo.y = yg;
                gv.Add(ai); gv.Add(ao); gv.Add(bi); gv.Add(bo);
                gu.Add(new Vector2(ai.x / 6f, ai.z / 6f)); gu.Add(new Vector2(ao.x / 6f, ao.z / 6f));
                gu.Add(new Vector2(bi.x / 6f, bi.z / 6f)); gu.Add(new Vector2(bo.x / 6f, bo.z / 6f));
                if (i > 0)
                {
                    int p = bw + (i - 1) * 2, q = bw + i * 2;
                    wt.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 });
                    int pg = bg + (i - 1) * 4, qg = bg + i * 4;
                    gt.AddRange(new[] { pg, qg, pg + 1, pg + 1, qg, qg + 1 });           // orilla a
                    gt.AddRange(new[] { pg + 2, pg + 3, qg + 2, pg + 3, qg + 3, qg + 2 }); // orilla b
                }
            }
        }
        Mesh mw = new Mesh { name = "Shullcas_meandros" };
        mw.indexFormat = IndexFormat.UInt32;
        mw.SetVertices(wv); mw.SetUVs(0, wu); mw.SetTriangles(Arriba(wv, wt), 0);
        mw.RecalculateNormals(); mw.RecalculateBounds();
        GameObject go = Malla("Shullcas_meandros", mw, agua);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        if (grava != null)
        {
            Mesh mg = new Mesh { name = "Shullcas_orillas" };
            mg.indexFormat = IndexFormat.UInt32;
            mg.SetVertices(gv); mg.SetUVs(0, gu); mg.SetTriangles(Arriba(gv, gt), 0);
            mg.RecalculateNormals(); mg.RecalculateBounds();
            GameObject og = Malla("Shullcas_orillas", mg, grava);
            og.GetComponent<MeshRenderer>().receiveShadows = true;
        }
    }

    /// <summary>Voltea los triángulos que miran hacia abajo (malla plana horizontal).</summary>
    private static List<int> Arriba(List<Vector3> v, List<int> t)
    {
        for (int i = 0; i < t.Count; i += 3)
        {
            Vector3 n = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            if (n.y < 0f) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
        }
        return t;
    }

    // ------------------------------------------------------------------ chacras del valle
    private void Chacras()
    {
        System.Random rnd = new System.Random(1957);
        float R() => (float)rnd.NextDouble();

        // 8 cultivos: 2 tonos cada uno (surcos). Papa en flor, maíz, cebada, alfalfa,
        // haba, tierra arada, rastrojo, pasto.
        Color[] a = {
            new Color(0.36f, 0.55f, 0.24f), new Color(0.50f, 0.64f, 0.27f), new Color(0.80f, 0.70f, 0.36f), new Color(0.30f, 0.50f, 0.22f),
            new Color(0.42f, 0.58f, 0.30f), new Color(0.50f, 0.38f, 0.26f), new Color(0.70f, 0.60f, 0.40f), new Color(0.46f, 0.62f, 0.30f) };
        Color[] b = {
            new Color(0.30f, 0.46f, 0.20f), new Color(0.43f, 0.55f, 0.22f), new Color(0.72f, 0.62f, 0.30f), new Color(0.30f, 0.50f, 0.22f),
            new Color(0.35f, 0.50f, 0.25f), new Color(0.41f, 0.30f, 0.20f), new Color(0.62f, 0.53f, 0.34f), new Color(0.46f, 0.62f, 0.30f) };
        Texture2D tx = new Texture2D(8, 2, TextureFormat.RGBA32, false);
        tx.filterMode = FilterMode.Point; tx.wrapModeU = TextureWrapMode.Clamp; tx.wrapModeV = TextureWrapMode.Repeat;
        for (int i = 0; i < 8; i++) { tx.SetPixel(i, 0, a[i]); tx.SetPixel(i, 1, b[i]); }
        tx.Apply(false, true);
        Material mat = MaterialDeTextura("Paisaje_Chacras", tx, 0.02f);

        List<Vector3> v = new List<Vector3>(); List<Vector2> u = new List<Vector2>(); List<int> t = new List<int>();
        List<Vector3> filas = new List<Vector3>();   // puntos para eucaliptos
        List<Vector3> casas = new List<Vector3>();
        float ang = 9f * Mathf.Deg2Rad;
        Vector3 ex = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), ez = new Vector3(-ex.z, 0f, ex.x);
        const float CELDA = 34f;
        int n = Mathf.CeilToInt((R0 + 40f) / CELDA);
        float y = baseY + 0.05f;
        for (int gx = -n; gx <= n; gx++)
            for (int gz = -n; gz <= n; gz++)
            {
                Vector3 cc = centro + ex * (gx * CELDA) + ez * (gz * CELDA);
                if (!Libre(cc.x, cc.z, CELDA * 0.72f)) continue;
                if (R() < 0.08f) continue;                       // algún hueco de pasto
                int tiras = 1 + (int)(R() * 3.6f);
                bool aLoLargo = R() < 0.5f;
                Vector3 la = aLoLargo ? ex : ez, an = aLoLargo ? ez : ex;
                for (int k = 0; k < tiras; k++)
                {
                    float w = CELDA / tiras;
                    Vector3 c = cc + an * (-CELDA * 0.5f + w * (k + 0.5f));
                    float hl = CELDA * 0.5f - 0.7f, hw = w * 0.5f - 0.6f;
                    int col = (int)(R() * 8f) % 8;
                    float uu = (col + 0.5f) / 8f;
                    int b0 = v.Count;
                    Vector3 p0 = c - la * hl - an * hw, p1 = c + la * hl - an * hw, p2 = c + la * hl + an * hw, p3 = c - la * hl + an * hw;
                    p0.y = p1.y = p2.y = p3.y = y;
                    v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                    // surcos a lo largo: v cambia a lo ancho (1 surco = 1.3 u)
                    float sw = (hw * 2f) / 1.3f;
                    u.Add(new Vector2(uu, 0f)); u.Add(new Vector2(uu, 0f)); u.Add(new Vector2(uu, sw)); u.Add(new Vector2(uu, sw));
                    t.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });

                    if (R() < 0.28f)                               // fila de eucaliptos en un lindero
                    {
                        Vector3 borde = c + an * (hw + 0.6f);
                        for (float s = -hl; s <= hl; s += 4f + R() * 3f) filas.Add(borde + la * s);
                    }
                }
                if (R() < 0.07f) casas.Add(cc + ex * (R() - 0.5f) * 10f + ez * (R() - 0.5f) * 10f);
            }
        if (v.Count == 0) return;
        Mesh m = new Mesh { name = "Chacras_del_valle" };
        m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(Arriba(v, t), 0);
        Vector3[] nn = new Vector3[v.Count]; for (int i = 0; i < nn.Length; i++) nn[i] = Vector3.up;
        m.normals = nn; m.RecalculateBounds();
        GameObject go = Malla("Chacras_del_valle", m, mat);
        go.GetComponent<MeshRenderer>().receiveShadows = true;

        // ---- eucaliptos de los linderos, casitas de adobe y árboles sueltos
        Vegetacion veg = new Vegetacion();
        foreach (Vector3 p in filas)
            if (Libre(p.x, p.z, 1f)) veg.Eucalipto(new Vector3(p.x, baseY, p.z), R);
        for (int i = 0; i < 160; i++)
        {
            float th = R() * Mathf.PI * 2f, r = Mathf.Lerp(R0 * 0.35f, R0, Mathf.Sqrt(R()));
            Vector3 p = centro + new Vector3(Mathf.Cos(th) * r, 0f, Mathf.Sin(th) * r);
            if (Libre(p.x, p.z, 2f)) veg.Eucalipto(new Vector3(p.x, baseY, p.z), R);
        }
        foreach (Vector3 p in casas)
            if (Libre(p.x, p.z, 4f)) veg.Casa(new Vector3(p.x, baseY, p.z), ang * Mathf.Rad2Deg + (R() < 0.5f ? 0f : 90f), R);
        if (hayRio)   // totorales y quishuares junto a los meandros
        {
            float largo = LargoFuera();
            for (int lado = -1; lado <= 1; lado += 2)
                for (float s = 40f; s < largo; s += 9f + R() * 14f)
                {
                    float x = rioX + lado * (rioLargo * 0.5f + s);
                    float z = ZRio(x) + (R() < 0.5f ? -1f : 1f) * (rioAncho * 0.5f + 12f + R() * 18f);
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(centro.x, centro.z)) > R0 + 10f) continue;
                    veg.Eucalipto(new Vector3(x, baseY, z), R);
                }
        }
        veg.Crear(this, "Arboles_y_casas_del_valle");
    }

    // ------------------------------------------------------------------ arboledas en las lomas
    private float AlturaLomas(float x, float z)
    {
        Vector2 d = new Vector2(x - centro.x, z - centro.z);
        float r = d.magnitude;
        float th = Mathf.Atan2(d.y, d.x);
        float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
        float t = Mathf.InverseLerp(R0, R1, r);
        float hTh = 55f + 95f * Ruido(cs * 1.4f + 3f, sn * 1.4f + 7f + 3f, 3);
        float subida = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.30f));
        float cr = Cresta(x * 0.0036f + 3f, z * 0.0036f - 3f, 4);
        float det = Ruido(x * 0.018f, z * 0.018f, 2);
        float h = subida * hTh * (0.22f + 1.05f * cr * cr * cr) + subida * hTh * 0.07f * (det - 0.5f);
        if (hayRio)
        {
            float dz = Mathf.Abs(z - rioZ);
            float g = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rioAncho * 0.5f + 12f, rioAncho * 0.5f + 170f, dz));
            g = Mathf.Lerp(g, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, t)));
            h = Mathf.Lerp(-0.9f, h, g);
        }
        h = Mathf.Lerp(-1.5f, h, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.06f)));
        return h;
    }

    private void Arboledas()
    {
        System.Random rnd = new System.Random(733);
        float R() => (float)rnd.NextDouble();
        Vegetacion veg = new Vegetacion();
        int puestas = 0;
        for (int g = 0; g < 400 && puestas < 70; g++)
        {
            float th = R() * Mathf.PI * 2f;
            float r = Mathf.Lerp(R0 + (R1 - R0) * 0.05f, R0 + (R1 - R0) * 0.45f, R());
            float x = centro.x + Mathf.Cos(th) * r, z = centro.z + Mathf.Sin(th) * r;
            float h = AlturaLomas(x, z);
            if (h < 2f || h > 95f) continue;
            float hx = AlturaLomas(x + 3f, z) - h, hz = AlturaLomas(x, z + 3f) - h;
            if (Mathf.Sqrt(hx * hx + hz * hz) / 3f > 0.75f) continue;   // muy empinado
            puestas++;
            int nArb = 6 + (int)(R() * 14f);
            float radio = 10f + R() * 18f;
            for (int k = 0; k < nArb; k++)
            {
                float a = R() * Mathf.PI * 2f, rr = radio * Mathf.Sqrt(R());
                float px = x + Mathf.Cos(a) * rr, pz = z + Mathf.Sin(a) * rr;
                float ph = AlturaLomas(px, pz);
                if (ph < 1f) continue;
                if (R() < 0.55f) veg.Eucalipto(new Vector3(px, baseY + ph - 0.3f, pz), R);
                else veg.Quenual(new Vector3(px, baseY + ph - 0.3f, pz), R);
            }
        }
        GameObject go = veg.Crear(this, "Arboledas_de_las_lomas");
        if (go != null && capa >= 0) go.layer = capa;
    }

    // ------------------------------------------------------------------ utilidades de malla
    private static Material MaterialDeTextura(string nombre, Texture2D t, float brillo)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        Material m = new Material(sh) { name = nombre };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
        m.mainTexture = t;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", brillo);
        return m;
    }

    /// <summary>Acumula árboles y casas low poly en una sola malla con una paleta de 8 colores.</summary>
    private class Vegetacion
    {
        // 0 tronco · 1-2 eucalipto · 3 queñual · 4-5 adobe · 6-7 teja
        static readonly Color[] PALETA = {
            new Color(0.42f, 0.32f, 0.24f), new Color(0.42f, 0.56f, 0.46f), new Color(0.36f, 0.50f, 0.34f), new Color(0.27f, 0.42f, 0.24f),
            new Color(0.72f, 0.58f, 0.42f), new Color(0.80f, 0.70f, 0.55f), new Color(0.68f, 0.30f, 0.20f), new Color(0.56f, 0.24f, 0.17f) };
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector2> u = new List<Vector2>();
        readonly List<int> t = new List<int>();

        static Vector2 Col(int i) => new Vector2((i + 0.5f) / PALETA.Length, 0.5f);

        Vector3 fuera;   // centro de la pieza: las caras miran hacia afuera de él

        void Tri(Vector3 a, Vector3 b, Vector3 c, int col)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - fuera) < 0f) { Vector3 x = b; b = c; c = x; }
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            Vector2 uv = Col(col); u.Add(uv); u.Add(uv); u.Add(uv);
            t.Add(k); t.Add(k + 1); t.Add(k + 2);
        }

        void Caja(Vector3 c, Vector3 s, Quaternion q, int col)
        {
            fuera = c + q * Vector3.up * (s.y * 0.5f);
            Vector3[] p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = c + q * Vector3.Scale(new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? 0f : 1f, (i & 4) == 0 ? -0.5f : 0.5f), s);
            int[][] caras = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
            foreach (int[] f in caras) { Tri(p[f[0]], p[f[1]], p[f[2]], col); Tri(p[f[0]], p[f[2]], p[f[3]], col); }
        }

        static readonly Vector3[] ICO;
        static readonly int[] ICO_T = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        static Vegetacion()
        {
            float f = (1f + Mathf.Sqrt(5f)) * 0.5f;
            ICO = new[] { new Vector3(-1, f, 0), new Vector3(1, f, 0), new Vector3(-1, -f, 0), new Vector3(1, -f, 0),
                          new Vector3(0, -1, f), new Vector3(0, 1, f), new Vector3(0, -1, -f), new Vector3(0, 1, -f),
                          new Vector3(f, 0, -1), new Vector3(f, 0, 1), new Vector3(-f, 0, -1), new Vector3(-f, 0, 1) };
            for (int i = 0; i < ICO.Length; i++) ICO[i] = ICO[i].normalized * 0.5f;
        }

        void Copa(Vector3 c, Vector3 s, float giro, int col, System.Func<float> R)
        {
            Quaternion q = Quaternion.Euler(0f, giro, 0f);
            fuera = c;
            Vector3[] p = new Vector3[12];
            for (int i = 0; i < 12; i++) p[i] = c + q * Vector3.Scale(ICO[i] * (0.85f + R() * 0.3f), s);
            for (int i = 0; i < ICO_T.Length; i += 3) Tri(p[ICO_T[i]], p[ICO_T[i + 2]], p[ICO_T[i + 1]], col);
        }

        public void Eucalipto(Vector3 pie, System.Func<float> R)
        {
            float alto = 7f + R() * 7f;
            float giro = R() * 360f;
            Caja(pie, new Vector3(0.35f, alto * 0.62f, 0.35f), Quaternion.Euler(0f, giro, 0f), 0);
            int col = R() < 0.6f ? 1 : 2;
            Copa(pie + Vector3.up * alto * 0.66f, new Vector3(alto * 0.30f, alto * 0.62f, alto * 0.30f), giro, col, R);
            if (R() < 0.5f) Copa(pie + Vector3.up * alto * 0.45f + new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 1.2f,
                                 new Vector3(alto * 0.22f, alto * 0.30f, alto * 0.22f), giro + 40f, col, R);
        }

        public void Quenual(Vector3 pie, System.Func<float> R)
        {
            float alto = 3.5f + R() * 3f;
            float giro = R() * 360f;
            Caja(pie, new Vector3(0.45f, alto * 0.45f, 0.45f), Quaternion.Euler(R() * 10f, giro, R() * 10f), 0);
            Copa(pie + Vector3.up * alto * 0.62f, new Vector3(alto * 0.75f, alto * 0.55f, alto * 0.75f), giro, 3, R);
        }

        public void Casa(Vector3 pie, float giro, System.Func<float> R)
        {
            Quaternion q = Quaternion.Euler(0f, giro, 0f);
            float largo = 7f + R() * 4f, ancho = 4.5f + R() * 1.5f, alto = 2.6f + R() * 0.6f;
            int adobe = R() < 0.5f ? 4 : 5, teja = R() < 0.5f ? 6 : 7;
            Caja(pie, new Vector3(largo, alto, ancho), q, adobe);
            // techo a dos aguas
            float alero = 0.45f, cum = alto + 1.5f;
            Vector3 L = q * Vector3.right * (largo * 0.5f + alero), A = q * Vector3.forward * (ancho * 0.5f + alero);
            Vector3 y0 = pie + Vector3.up * (alto - 0.05f), y1 = pie + Vector3.up * cum;
            Vector3 a0 = y0 - L - A, a1 = y0 + L - A, b0 = y0 - L + A, b1 = y0 + L + A, c0 = y1 - L, c1 = y1 + L;
            fuera = pie + Vector3.up * (alto * 0.7f);
            Tri(a0, c0, c1, teja); Tri(a0, c1, a1, teja);
            Tri(b0, b1, c1, teja); Tri(b0, c1, c0, teja);
            Tri(a0, b0, c0, adobe); Tri(a1, c1, b1, adobe);
        }

        public GameObject Crear(PaisajeAndino p, string nombre)
        {
            if (v.Count == 0) return null;
            Mesh m = new Mesh { name = nombre };
            m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            Texture2D tx = new Texture2D(PALETA.Length, 1, TextureFormat.RGBA32, false);
            tx.filterMode = FilterMode.Point; tx.wrapMode = TextureWrapMode.Clamp;
            tx.SetPixels(PALETA); tx.Apply(false, true);
            Material mat = MaterialDeTextura("Paisaje_Vegetacion", tx, 0.05f);
            GameObject go = p.Malla(nombre, m, mat);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;   // miles de árboles con sombra trababan el juego
            mr.receiveShadows = true;
            return go;
        }
    }
}
