using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Paisaje andino del valle del Mantaro.
///
/// Se arma solo al dar Play (no toca la escena guardada):
///  · Cielo HDR de Poly Haven (CC0) en lugar del cielo procedural.
///  · Cordillera continua alrededor del valle: los cerros ya no quedan como
///    islas sueltas y no se ve el borde del suelo en el horizonte. Tiene una
///    quebrada por donde entra y sale el río Shullcas.
///  · Nevado Huaytapallana al fondo con su RELIEVE REAL (modelo de elevación
///    de AWS Terrain Tiles, el mismo que usa "Guardianes del Huaytapallana"),
///    con nieve sobre los 4900 m. Va hacia el lado de donde viene el Shullcas,
///    que nace en sus lagunas glaciares.
///  · Río más natural: cauce más largo que entra en la quebrada, piedras en
///    las orillas y matas de ichu.
///  · La neblina del valle es más ligera para que se vean las montañas; con
///    la contaminación se vuelve a espesar y el nevado desaparece en el smog.
/// </summary>
public partial class PaisajeAndino : MonoBehaviour
{
    // Escala: 1 unidad = 6.7 m en altura. El valle (Huancayo) está a 3250 m.
    const float METROS_POR_U = 6.7f;
    const float VALLE_MSNM   = 3250f;
    const float NIEVE_MSNM   = 4900f;
    const float ALT_MAX      = 420f;     // rango de la paleta de colores (u sobre el valle)

    public static PaisajeAndino Instancia { get; private set; }

    private Vector3 centro;
    private float baseY;
    private float R0 = 420f, R1 = 1120f;
    private float rioZ = float.NaN, rioX, rioAncho = 26f, rioLargo = 200f;
    private bool hayRio;
    private float aguaY;
    private Vector3 dirNevado = Vector3.right;

    private Camera cam;
    private float farCalidad = -1f;
    private const float FAR_PAISAJE = 3000f;
    private int capa = -1;
    private Material cieloHDR;
    private bool ocultarNubes;

    // ------------------------------------------------------------------ arranque
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        if (FindFirstObjectByType<PaisajeAndino>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        GameObject go = new GameObject("=== PAISAJE ANDINO (runtime) ===");
        go.AddComponent<PaisajeAndino>().Armar();
    }

    private void Armar()
    {
        Instancia = this;
        // Corre antes que los Start() de la escena: ClimaContaminacion copia el
        // cielo que encuentre, así que tiene que encontrar ya el HDR.
        Cielo();
        Sol();
        Medir();
        MedirCiudad();
        capa = CapaLibre();

        Terreno();

        if (hayRio) RioNatural();
        Reales3D();
        NeblinaLigera();
    }

    // ------------------------------------------------------------------ cielo
    private void Cielo()
    {
        Material m = Resources.Load<Material>("Paisaje/Cielo_Huancayo_HDR");
        if (m == null) return;
        cieloHDR = m;
        RenderSettings.skybox = m;
        // El cielo HDR ya trae nubes de verdad: las nubes low poly de NubesCielo
        // quedaban delante de la cordillera y chocaban con la foto.
        NubesCielo nubes = FindFirstObjectByType<NubesCielo>();
        if (nubes != null) nubes.gameObject.SetActive(false);
        else ocultarNubes = true;
        DynamicGI.UpdateEnvironment();
    }

    void Update()
    {
        if (ocultarNubes && Time.frameCount < 600)
        {
            NubesCielo nb = FindFirstObjectByType<NubesCielo>();
            if (nb != null) { nb.gameObject.SetActive(false); ocultarNubes = false; }
        }
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.insertKey.wasPressedThisFrame) Fotos();
#else
        if (Input.GetKeyDown(KeyCode.Insert)) Fotos();
#endif
        // El cielo HDR no tiene "SkyTint": se ensucia con _Tint según la contaminación.
        Material sky = RenderSettings.skybox;
        if (sky == null || !sky.HasProperty("_Tint")) return;
        float k = 0f;
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.maxContaminacion > 0f && gm.estado == GameManager.Estado.Jugando)
            k = Mathf.Clamp01(gm.contaminacion / gm.maxContaminacion);
        Color limpio = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        Color sucio  = new Color(0.55f, 0.47f, 0.36f, 0.5f);
        sky.SetColor("_Tint", Color.Lerp(limpio, sucio, k));
    }

    // Las montañas están lejos: se amplía el plano lejano SOLO para su capa,
    // la ciudad se sigue recortando a la distancia que pide la calidad elegida.
    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        if (cam.farClipPlane != FAR_PAISAJE)
        {
            farCalidad = cam.farClipPlane;
            if (capa >= 0)
            {
                float[] d = new float[32];
                for (int i = 0; i < 32; i++) d[i] = (i == capa) ? 0f : farCalidad;
                cam.layerCullDistances = d;
            }
            cam.farClipPlane = FAR_PAISAJE;
        }
        DibujarPasto();
    }

    private static int CapaLibre()
    {
        for (int i = 29; i >= 8; i--)   // la 31 la usa el retrato de los diálogos
            if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) return i;
        return -1;
    }

    // ------------------------------------------------------------------ medir la escena
    private void Medir()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        centro = pj != null ? pj.transform.position : Vector3.zero;
        GameObject suelo = GameObject.Find("SueloValle");
        baseY = suelo != null ? suelo.transform.position.y : 0f;

        // Los cerros del valle (Cerro_0..19) rodean la ciudad: su centro es el
        // centro del valle y la cordillera va justo detrás de ellos.
        List<Transform> cerros = new List<Transform>();
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            if (t.parent == null || !t.parent.name.StartsWith("Cerro_"))
                if (t.name.StartsWith("Cerro_")) cerros.Add(t);

        if (cerros.Count >= 4)
        {
            Vector3 s = Vector3.zero;
            foreach (Transform t in cerros) s += t.position;
            centro = s / cerros.Count;
            float rmax = 0f;
            foreach (Transform t in cerros)
            {
                float radio = 30f;
                Renderer[] rs = t.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    radio = Mathf.Max(b.extents.x, b.extents.z);
                }
                Vector3 d = t.position - centro; d.y = 0f;
                rmax = Mathf.Max(rmax, d.magnitude + radio * 0.4f);
            }
            // Los cerros sueltos (prefabs de roca) se veían como islas en medio del valle:
            // se esconden y la cordillera de Terrain empieza donde estaban.
            float suma = 0f;
            foreach (Transform t in cerros) { Vector3 d = t.position - centro; d.y = 0f; suma += d.magnitude; }
            R0 = Mathf.Clamp(suma / cerros.Count, 220f, 900f);
            foreach (Transform t in cerros) t.gameObject.SetActive(false);
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (t != null && t.name.StartsWith("AdornoCerro_")) t.gameObject.SetActive(false);
        }
        else if (suelo != null)
        {
            centro = suelo.transform.position;
            R0 = 420f;
        }
        centro.y = baseY;
        R1 = R0 + 700f;

        Transform rio = Buscar("Rio_Shullcas");
        if (rio != null)
        {
            hayRio = true;
            rioZ = rio.position.z;
            aguaY = rio.position.y;
            rioX = rio.position.x;
            rioAncho = Mathf.Abs(rio.lossyScale.z) * 10f;
            rioLargo = Mathf.Abs(rio.lossyScale.x) * 10f;
        }
        // Dirección del nevado en el juego: aguas arriba del Shullcas, del lado
        // opuesto a la ciudad respecto del río.
        dirNevado = new Vector3(1f, 0f, hayRio ? (rioZ < centro.z ? -0.55f : 0.55f) : 0f).normalized;
    }

    private static Transform Buscar(string n)
    {
        GameObject g = GameObject.Find(n);
        return g != null ? g.transform : null;
    }

    // ------------------------------------------------------------------ ruido
    private static float Ruido(float x, float z, int oct)
    {
        float a = 1f, f = 1f, s = 0f, n = 0f;
        for (int i = 0; i < oct; i++)
        {
            s += a * Mathf.PerlinNoise(x * f + 31.7f * i, z * f - 17.3f * i);
            n += a; a *= 0.5f; f *= 2.03f;
        }
        return s / n;
    }

    private static float Cresta(float x, float z, int oct)
    {
        float a = 1f, f = 1f, s = 0f, n = 0f;
        for (int i = 0; i < oct; i++)
        {
            float v = 1f - Mathf.Abs(Mathf.PerlinNoise(x * f + 11.1f * i, z * f + 5.3f * i) * 2f - 1f);
            s += a * v * v; n += a; a *= 0.5f; f *= 2.1f;
        }
        return s / n;
    }

    // ------------------------------------------------------------------ cordillera del valle
    /// <summary>
    /// Anillo de montañas alrededor del valle. Se usan dos: uno cercano (lomas
    /// verdes y puna) y uno lejano y más alto (cordillera con algunas cumbres
    /// nevadas). Por la perspectiva del aire el lejano se ve azulado.
    /// </summary>
    private Mesh MallaAnillo(float rIn, float rOut, float hBase, float hVar, float semilla,
                             float escala, bool quebrada, int NT, int NR, string nombre, bool abrirAlNevado = false)
    {
        Vector3[] v = new Vector3[(NT + 1) * (NR + 1)];
        for (int it = 0; it <= NT; it++)
        {
            float th = it / (float)NT * Mathf.PI * 2f;
            float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
            // Altura de cada sector: el valle tiene lados más altos y más bajos.
            float hTh = hBase + hVar * Ruido(cs * 1.4f + semilla, sn * 1.4f + 7f + semilla, 3);
            // Delante del Huaytapallana la cordillera lejana baja: el nevado manda.
            if (abrirAlNevado)
            {
                float al = Vector3.Dot(new Vector3(cs, 0f, sn), dirNevado);
                hTh *= Mathf.Lerp(1f, 0.32f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f, 0.97f, al)));
            }
            for (int ir = 0; ir <= NR; ir++)
            {
                float t = ir / (float)NR;
                float r = Mathf.Lerp(rIn, rOut, t);
                // Pequeño desorden para que las caras no formen anillos perfectos.
                float jit = (Mathf.PerlinNoise(it * 0.37f + semilla, ir * 0.41f) - 0.5f) * (rOut - rIn) / NR * 0.7f;
                if (ir > 0 && ir < NR) r += jit;
                float x = centro.x + cs * r;
                float z = centro.z + sn * r;

                float subida = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.30f));
                float cr = Cresta(x * escala + semilla, z * escala - semilla, 4);
                float det = Ruido(x * escala * 5f, z * escala * 5f, 2);
                float h = subida * hTh * (0.22f + 1.05f * cr * cr * cr) + subida * hTh * 0.07f * (det - 0.5f);

                // Quebrada del Shullcas: el río entra y sale del valle entre los
                // cerros; al fondo la quebrada se cierra contra la cordillera.
                if (quebrada && hayRio)
                {
                    float dz = Mathf.Abs(z - rioZ);
                    float g = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rioAncho * 0.5f + 12f, rioAncho * 0.5f + 170f, dz));
                    g = Mathf.Lerp(g, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, t)));
                    h = Mathf.Lerp(-0.9f, h, g);
                }

                // El borde interior queda apenas bajo el suelo (sin costura).
                h = Mathf.Lerp(-1.5f, h, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.06f)));
                v[it * (NR + 1) + ir] = new Vector3(x, baseY + h, z);
            }
        }

        int[] tri = new int[NT * NR * 6];
        int k = 0;
        for (int it = 0; it < NT; it++)
            for (int ir = 0; ir < NR; ir++)
            {
                int a = it * (NR + 1) + ir, b = a + 1, c = a + (NR + 1), d = c + 1;
                // diagonal alterna: las caras quedan como triángulos de verdad, no franjas
                if (((it + ir) & 1) == 0) { tri[k++] = a; tri[k++] = b; tri[k++] = c; tri[k++] = b; tri[k++] = d; tri[k++] = c; }
                else { tri[k++] = a; tri[k++] = d; tri[k++] = c; tri[k++] = a; tri[k++] = b; tri[k++] = d; }
            }
        return Facetada(v, tri, nombre);
    }

    // ------------------------------------------------------------------ nevado con relieve real
    private GameObject MallaNevado(Material mat)
    {
        TextAsset ta = Resources.Load<TextAsset>("Paisaje/huaytapallana_relieve");
        if (ta == null) return null;
        byte[] by = ta.bytes;
        int n = System.BitConverter.ToInt32(by, 0);
        int m = System.BitConverter.ToInt32(by, 4);
        if (n < 8 || m < 8 || by.Length < 8 + n * m * 2) return null;
        float[] hm = new float[n * m];
        int si = 0, sj = 0; float hmax = 0f;
        for (int i = 0; i < n * m; i++)
        {
            hm[i] = System.BitConverter.ToUInt16(by, 8 + i * 2);
            if (hm[i] > hmax) { hmax = hm[i]; si = i % n; sj = i / n; }
        }

        Vector3 dir = dirNevado;
        Vector3 cumbre = centro + dir * (R1 + 380f);

        // El modelo viene con el este a la derecha y el norte arriba; Huancayo
        // queda al suroeste de la cumbre, así que el noreste real apunta a "dir".
        float ang = Mathf.Atan2(dir.z, dir.x) - Mathf.Atan2(1f, 1f);
        float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
        const float METROS_POR_CELDA = 3f * 18.7f;   // 3 píxeles del modelo z13
        const float METROS_POR_U_H = 9.5f;            // escala horizontal del fondo

        const int P = 2;                               // una de cada 2 celdas: caras grandes, low poly
        int n2 = (n - 1) / P + 1, m2 = (m - 1) / P + 1;
        Vector3[] v = new Vector3[n2 * m2];
        for (int j2 = 0; j2 < m2; j2++)
            for (int i2 = 0; i2 < n2; i2++)
            {
                int i = i2 * P, j = j2 * P;
                float este  = (i - si) * METROS_POR_CELDA / METROS_POR_U_H;
                float norte = -(j - sj) * METROS_POR_CELDA / METROS_POR_U_H;
                float x = este * ca - norte * sa;
                float z = este * sa + norte * ca;
                float h = (hm[j * n + i] - VALLE_MSNM) / METROS_POR_U * 1.12f;
                // Los bordes del recorte bajan suave detrás de la cordillera.
                float borde = Mathf.Min(Mathf.Min(i, n - 1 - i), Mathf.Min(j, m - 1 - j)) / (float)Mathf.Min(n, m);
                float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(borde / 0.16f));
                h = Mathf.Lerp(-30f, h, e);
                v[j2 * n2 + i2] = new Vector3(cumbre.x + x, baseY + h, cumbre.z + z);
            }

        int[] tri = new int[(n2 - 1) * (m2 - 1) * 6];
        int k = 0;
        for (int j = 0; j < m2 - 1; j++)
            for (int i = 0; i < n2 - 1; i++)
            {
                int a = j * n2 + i, b = a + 1, c = a + n2, d = c + 1;
                // el norte de la grilla es -j: este orden deja las caras hacia arriba
                tri[k++] = a; tri[k++] = b; tri[k++] = c;
                tri[k++] = b; tri[k++] = d; tri[k++] = c;
            }
        Mesh malla = Facetada(v, tri, "Nevado_Huaytapallana");
        return Malla("Nevado_Huaytapallana (relieve real)", malla, mat);
    }

    // Caras planas (estilo low poly, igual que la ciudad). Cada cara toma un
    // solo color de la paleta según su pendiente y la altura de su centro.
    private Mesh Facetada(Vector3[] v, int[] tri, string nombre)
    {
        // orientar hacia arriba
        float suma = 0f;
        for (int i = 0; i < tri.Length; i += 3 * 37)
            suma += Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]).y;
        bool voltear = suma < 0f;

        int nt = tri.Length / 3;
        Vector3[] fv = new Vector3[tri.Length];
        Vector2[] fu = new Vector2[tri.Length];
        int[] ft = new int[tri.Length];
        for (int f = 0; f < nt; f++)
        {
            Vector3 a = v[tri[f * 3]], b = v[tri[f * 3 + (voltear ? 2 : 1)]], c = v[tri[f * 3 + (voltear ? 1 : 2)]];
            Vector3 nrm = Vector3.Cross(b - a, c - a).normalized;
            Vector3 cen = (a + b + c) / 3f;
            float pend = Mathf.Clamp01((1f - nrm.y) * 2.3f);
            float ru = Mathf.PerlinNoise(cen.x * 0.05f, cen.z * 0.05f) - 0.5f;
            float rv = Mathf.PerlinNoise(cen.x * 0.013f + 9f, cen.z * 0.013f) - 0.5f;
            float azar = Mathf.Repeat(Mathf.Sin(f * 12.9898f) * 43758.5453f, 1f) - 0.5f;
            float alt = cen.y - baseY;
            Vector2 uv = new Vector2(Mathf.Clamp01(pend + ru * 0.25f + azar * 0.10f),
                                     Mathf.Clamp01((alt + 20f + rv * 26f + azar * 6f) / (ALT_MAX + 20f)));
            fv[f * 3] = a; fv[f * 3 + 1] = b; fv[f * 3 + 2] = c;
            fu[f * 3] = uv; fu[f * 3 + 1] = uv; fu[f * 3 + 2] = uv;
            ft[f * 3] = f * 3; ft[f * 3 + 1] = f * 3 + 1; ft[f * 3 + 2] = f * 3 + 2;
        }
        Mesh m = new Mesh { name = nombre };
        if (fv.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = fv; m.uv = fu; m.triangles = ft;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private GameObject Malla(string nombre, Mesh malla, Material mat)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    // ------------------------------------------------------------------ colores del cerro
    private static Material MaterialTerreno()
    {
        const int W = 32, H = 256;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        Color chacra   = new Color(0.44f, 0.60f, 0.29f);   // chacras y pasto del valle
        Color ichu     = new Color(0.78f, 0.67f, 0.38f);   // pajonal de puna
        Color ichuSeco = new Color(0.64f, 0.54f, 0.35f);
        Color roca     = new Color(0.57f, 0.53f, 0.46f);
        Color rocaAlta = new Color(0.50f, 0.48f, 0.45f);
        Color nieve    = new Color(0.97f, 0.98f, 1.00f);
        float lineaNieve = (NIEVE_MSNM - VALLE_MSNM) / METROS_POR_U;

        Color verde    = new Color(0.36f, 0.56f, 0.25f);   // lomas en época de lluvias
        Color oliva    = new Color(0.52f, 0.58f, 0.30f);
        Color[] px = new Color[W * H];
        for (int y = 0; y < H; y++)
        {
            float a = y / (H - 1f) * (ALT_MAX + 20f) - 20f;
            Color b;
            if (a < 10f) b = chacra;
            else if (a < 75f) b = Color.Lerp(chacra, verde, (a - 10f) / 65f);
            else if (a < 120f) b = Color.Lerp(verde, oliva, (a - 75f) / 45f);
            else if (a < 165f) b = Color.Lerp(oliva, ichu, (a - 120f) / 45f);
            else if (a < 215f) b = Color.Lerp(ichu, ichuSeco, (a - 165f) / 50f);
            else b = Color.Lerp(ichuSeco, rocaAlta, Mathf.Clamp01((a - 215f) / 30f));
            Color r = Color.Lerp(roca, rocaAlta, Mathf.Clamp01(a / 260f));
            for (int x = 0; x < W; x++)
            {
                float s = x / (W - 1f);
                Color c = Color.Lerp(b, r, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.40f, 0.72f, s)));
                float nv = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lineaNieve - 4f, lineaNieve + 12f, a))
                         * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, s)));
                c = Color.Lerp(c, nieve, nv);
                c.a = 1f;
                px[y * W + x] = c;
            }
        }
        t.SetPixels(px);
        t.Apply(false, true);

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (sh == null) sh = Shader.Find("Standard");
        Material m = new Material(sh) { name = "Paisaje_Cordillera" };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
        m.mainTexture = t;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.0f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
        if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
        return m;
    }

    // ------------------------------------------------------------------ río
    private void OrillasDelRio()
    {
        System.Random rnd = new System.Random(2026);
        float R() => (float)rnd.NextDouble();

        // ---- piedras en las orillas (una sola malla)
        List<Vector3> pv = new List<Vector3>(); List<int> pt = new List<int>(); List<Vector2> pu = new List<Vector2>();
        Mesh piedraBase = Icosfera();
        Vector3[] bv = piedraBase.vertices; int[] bt = piedraBase.triangles;
        float x0 = rioX - rioLargo * 0.5f - LargoFuera() * 0.85f, x1 = rioX + rioLargo * 0.5f + LargoFuera() * 0.85f;
        for (float x = x0; x < x1; x += 2.6f + R() * 4.5f)
            for (int lado = -1; lado <= 1; lado += 2)
            {
                if (R() < 0.15f) continue;
                float tam = Mathf.Lerp(0.9f, 3.2f, R() * R());
                float z = ZRio(x) + lado * (rioAncho * 0.5f + Mathf.Lerp(-2.6f, 2.0f, R()));
                Vector3 p = new Vector3(x + R() * 2f, aguaY - tam * 0.12f, z);
                Quaternion q = Quaternion.Euler(R() * 30f, R() * 360f, R() * 30f);
                Vector3 esc = new Vector3(tam * Mathf.Lerp(0.9f, 1.5f, R()), tam * Mathf.Lerp(0.45f, 0.8f, R()), tam);
                float tono = (Mathf.Floor(R() * 8f) + 0.5f) / 8f;
                int b0 = pv.Count;
                for (int i = 0; i < bv.Length; i++) { pv.Add(p + q * Vector3.Scale(bv[i], esc)); pu.Add(new Vector2(tono, 0.5f)); }
                for (int i = 0; i < bt.Length; i++) pt.Add(b0 + bt[i]);
            }
        Mesh mp = new Mesh { name = "Piedras_Shullcas" };
        if (pv.Count > 65000) mp.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mp.SetVertices(pv); mp.SetTriangles(pt, 0); mp.SetUVs(0, pu); mp.RecalculateNormals(); mp.RecalculateBounds();
        Color[] tonosRoca = {
            new Color(0.42f, 0.40f, 0.37f), new Color(0.50f, 0.47f, 0.42f), new Color(0.36f, 0.35f, 0.33f), new Color(0.56f, 0.52f, 0.46f),
            new Color(0.46f, 0.42f, 0.36f), new Color(0.40f, 0.39f, 0.39f), new Color(0.31f, 0.30f, 0.28f), new Color(0.52f, 0.50f, 0.48f) };
        Malla("Piedras_Shullcas", mp, MaterialPaleta("Paisaje_Piedras", tonosRoca, 0.22f));

        // ---- matas de ichu y totora en el borde de la playa
        List<Vector3> iv = new List<Vector3>(); List<int> it2 = new List<int>(); List<Vector2> iu = new List<Vector2>();
        for (float x = x0; x < x1; x += 2.2f + R() * 3.5f)
            for (int lado = -1; lado <= 1; lado += 2)
            {
                if (R() < 0.3f) continue;
                Vector3 c = new Vector3(x + R() * 2f, aguaY, ZRio(x) + lado * (rioAncho * 0.5f + (R() < 0.5f ? 0.8f + R() * 2.5f : 7.6f + R() * 6f)));
                bool totora = R() < 0.3f;
                int hojas = 7 + (int)(R() * 7f);
                float alto = totora ? Mathf.Lerp(1.6f, 2.6f, R()) : Mathf.Lerp(0.8f, 1.5f, R());
                float tono = (Mathf.Floor(R() * 6f) + 0.5f) / 6f;
                for (int h = 0; h < hojas; h++)
                {
                    float a = R() * Mathf.PI * 2f;
                    Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 per = new Vector3(-d.z, 0f, d.x) * (totora ? 0.06f : 0.045f);
                    Vector3 pie = c + d * R() * 0.35f;
                    Vector3 punta = pie + d * alto * Mathf.Lerp(0.2f, 0.55f, R()) + Vector3.up * alto * Mathf.Lerp(0.75f, 1f, R());
                    int b0 = iv.Count;
                    iv.Add(pie - per); iv.Add(pie + per); iv.Add(punta);
                    iu.Add(new Vector2(tono, 0.5f)); iu.Add(new Vector2(tono, 0.5f)); iu.Add(new Vector2(tono, 0.5f));
                    it2.Add(b0); it2.Add(b0 + 1); it2.Add(b0 + 2);
                    it2.Add(b0); it2.Add(b0 + 2); it2.Add(b0 + 1);   // dos caras
                }
            }
        Mesh mi = new Mesh { name = "Ichu_Shullcas" };
        if (iv.Count > 65000) mi.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mi.SetVertices(iv); mi.SetTriangles(it2, 0); mi.SetUVs(0, iu); mi.RecalculateNormals(); mi.RecalculateBounds();
        // Normales hacia arriba: con hojas de dos caras se ven parejas desde cualquier lado.
        Vector3[] nn = new Vector3[iv.Count];
        for (int i = 0; i < nn.Length; i++) nn[i] = Vector3.up;
        mi.normals = nn;
        Color[] tonosIchu = {
            new Color(0.66f, 0.58f, 0.33f), new Color(0.58f, 0.52f, 0.30f), new Color(0.47f, 0.52f, 0.26f),
            new Color(0.38f, 0.48f, 0.24f), new Color(0.71f, 0.63f, 0.40f), new Color(0.52f, 0.47f, 0.28f) };
        Malla("Ichu_Shullcas", mi, MaterialPaleta("Paisaje_Ichu", tonosIchu, 0.05f));
    }

    private static Material MaterialPaleta(string nombre, Color[] tonos, float brillo)
    {
        Texture2D t = new Texture2D(tonos.Length, 1, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
        t.SetPixels(tonos); t.Apply(false, true);
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        Material m = new Material(sh) { name = nombre };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
        m.mainTexture = t;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", brillo);
        return m;
    }

    // Piedra low poly: icosaedro subdividido una vez, deformado y con caras planas.
    private static Mesh Icosfera()
    {
        float f = (1f + Mathf.Sqrt(5f)) * 0.5f;
        List<Vector3> v = new List<Vector3> {
            new Vector3(-1, f, 0), new Vector3(1, f, 0), new Vector3(-1, -f, 0), new Vector3(1, -f, 0),
            new Vector3(0, -1, f), new Vector3(0, 1, f), new Vector3(0, -1, -f), new Vector3(0, 1, -f),
            new Vector3(f, 0, -1), new Vector3(f, 0, 1), new Vector3(-f, 0, -1), new Vector3(-f, 0, 1) };
        int[] t = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                    3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        Dictionary<long, int> medio = new Dictionary<long, int>();
        int Medio(int a, int b)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (medio.TryGetValue(key, out int idx)) return idx;
            v.Add(((v[a] + v[b]) * 0.5f).normalized);
            medio[key] = v.Count - 1;
            return v.Count - 1;
        }
        List<int> t2 = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = t[i], b = t[i + 1], c = t[i + 2];
            int ab = Medio(a, b), bc = Medio(b, c), ca = Medio(c, a);
            t2.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        // Deformación por posición (vértices iguales se mueven igual: sin grietas).
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 p = v[i];
            float r = 1f + (Mathf.PerlinNoise(p.x * 1.7f + 3f, p.z * 1.7f + p.y * 1.3f) - 0.5f) * 0.55f;
            p *= r * 0.5f;
            if (p.y < -0.12f) p.y = -0.12f + (p.y + 0.12f) * 0.3f;   // base aplanada
            v[i] = p;
        }
        // Caras planas.
        List<Vector3> fv = new List<Vector3>(); List<int> ft = new List<int>();
        for (int i = 0; i < t2.Count; i += 3)
        {
            fv.Add(v[t2[i]]); fv.Add(v[t2[i + 2]]); fv.Add(v[t2[i + 1]]);
            ft.Add(i); ft.Add(i + 1); ft.Add(i + 2);
        }
        Mesh m = new Mesh();
        m.SetVertices(fv); m.SetTriangles(ft, 0); m.RecalculateNormals();
        return m;
    }

    // ------------------------------------------------------------------ neblina
    private void NeblinaLigera()
    {
        ClimaContaminacion cc = FindFirstObjectByType<ClimaContaminacion>();
        if (cc == null) return;
        // Antes 0.0022 (a 600 u ya no se veía nada): ahora se ve la cordillera.
        // Con la ciudad sucia el smog vuelve y la tapa: el nevado "desaparece".
        cc.densidadLimpia = 0.00042f;
        cc.densidadSucia  = 0.0040f;
        cc.nieblaLimpia   = new Color(0.72f, 0.80f, 0.90f);
    }

    // ------------------------------------------------------------------ Insert: fotos del paisaje
    public void Fotos()
    {
        string dir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Capturas_Juego"));
        if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
        float alto = 38f;
        Vector3[] pos = {
            centro + Vector3.up * alto,
            centro + Vector3.up * alto,
            centro + Vector3.up * alto,
            centro + Vector3.up * alto,
            hayRio ? new Vector3(rioX, baseY + 3.5f, rioZ) : centro + Vector3.up * 4f,
            hayRio ? new Vector3(rioX, baseY + 3.5f, rioZ) : centro + Vector3.up * 4f,
            centro + Vector3.up * 30f,
            centro - dirNevado * (R0 * 0.9f) + Vector3.up * 140f };
        Vector3[] mira = {
            dirNevado, Quaternion.Euler(0f, 90f, 0f) * dirNevado, -dirNevado, Quaternion.Euler(0f, -90f, 0f) * dirNevado,
            Vector3.right, Vector3.left,
            new Vector3(SOL_HDR.x, 0.25f, SOL_HDR.z),
            dirNevado + Vector3.down * 0.35f };
        for (int i = 0; i < pos.Length; i++)
        {
            GameObject g = new GameObject("CamPaisaje");
            Camera c = g.AddComponent<Camera>();
            c.fieldOfView = 55f; c.nearClipPlane = 0.3f; c.farClipPlane = FAR_PAISAJE;
            g.transform.position = pos[i];
            g.transform.rotation = Quaternion.LookRotation(mira[i] + Vector3.down * (i < 4 ? 0.10f : 0.02f));
            RenderTexture rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            c.targetTexture = rt; c.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            Texture2D tx = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tx.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tx.Apply();
            RenderTexture.active = prev; c.targetTexture = null;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "paisaje_" + i + ".png"), tx.EncodeToPNG());
            Destroy(tx); Destroy(rt); Destroy(g);
        }
        Debug.Log("[Paisaje] fotos en " + dir);
    }
}
