using System.Collections.Generic;
using UnityEngine;

// Guardián de Huancayo - Nubes low poly para el cielo del menú y del juego.
// Uso: crea un GameObject vacío "Cielo_Nubes" en la escena y agrégale este script.
// (Si te olvidas, se crea solo al darle Play gracias a CrearSiNoExiste.)
// Cada nube se arma por código juntando varias "bolitas" facetadas con la base plana,
// como cúmulos de mediodía del valle del Mantaro. Se mueven lento con el viento.
public class NubesCielo : MonoBehaviour
{
    [Header("Cantidad y zona")]
    public int cantidad = 18;
    [Tooltip("Nubes extra puestas delante de la cámara para que el menú siempre muestre algunas")]
    public int nubesFrente = 5;
    public float radioMin = 150f;
    public float radioMax = 430f;
    public float alturaMin = 85f;
    public float alturaMax = 150f;

    [Header("Forma")]
    public float tamanoMin = 22f;
    public float tamanoMax = 48f;
    [Range(0f, 0.3f)] public float irregularidad = 0.14f;
    [Range(0.4f, 1f)] public float aplastado = 0.72f;

    [Header("Viento")]
    public Vector3 direccionViento = new Vector3(1f, 0f, 0.35f);
    public float velocidad = 4f;
    [Tooltip("Cuánto 'respira' cada nube (cambio de tamaño suave)")]
    public float respiracion = 0.03f;

    [Header("Color")]
    public Color colorNube = new Color(1f, 1f, 1f);
    [Tooltip("Luz propia para que la panza no quede gris oscuro")]
    public Color brilloPropio = new Color(0.36f, 0.40f, 0.48f);

    [Tooltip("Color de las nubes cuando la contaminación llega al máximo (smog)")]
    public Color colorSucio = new Color(0.55f, 0.52f, 0.47f);
    public Color brilloSucio = new Color(0.16f, 0.15f, 0.13f);

    public int semilla = 2026;

    readonly List<Transform> nubes = new List<Transform>();
    readonly List<float> fases = new List<float>();
    readonly List<Vector3> escalas = new List<Vector3>();
    Vector3 centro;
    Material material;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CrearSiNoExiste()
    {
        if (FindFirstObjectByType<NubesCielo>() != null) return;
        new GameObject("Cielo_Nubes").AddComponent<NubesCielo>();
    }

    void Start()
    {
        Random.InitState(semilla);
        Camera cam = Camera.main;
        centro = cam != null ? new Vector3(cam.transform.position.x, 0f, cam.transform.position.z) : Vector3.zero;
        material = CrearMaterial();

        for (int i = 0; i < cantidad; i++)
        {
            Vector2 p = Random.insideUnitCircle.normalized * Random.Range(radioMin, radioMax);
            CrearNube(centro + new Vector3(p.x, Random.Range(alturaMin, alturaMax), p.y), i);
        }

        if (cam != null)
        {
            Vector3 adelante = cam.transform.forward; adelante.y = 0f;
            if (adelante.sqrMagnitude < 0.01f) adelante = Vector3.forward;
            adelante.Normalize();
            Vector3 lado = Vector3.Cross(Vector3.up, adelante);
            for (int i = 0; i < nubesFrente; i++)
            {
                float d = Random.Range(radioMin, radioMin + 220f);
                float l = Mathf.Lerp(-260f, 260f, (i + 0.5f) / nubesFrente) + Random.Range(-40f, 40f);
                Vector3 pos = centro + adelante * d + lado * l;
                pos.y = Random.Range(alturaMin, alturaMax);
                CrearNube(pos, cantidad + i);
            }
        }
    }

    float sucio;

    void Update()
    {
        // Con más contaminación las nubes se ponen grises (como el cielo y la niebla de ClimaContaminacion)
        GameManager gm = GameManager.Instance;
        float objetivo = 0f;
        if (gm != null && gm.maxContaminacion > 0f && gm.estado == GameManager.Estado.Jugando)
            objetivo = Mathf.Clamp01(gm.contaminacion / gm.maxContaminacion);
        if (Mathf.Abs(sucio - objetivo) > 0.001f)
        {
            sucio = Mathf.MoveTowards(sucio, objetivo, 0.5f * Time.deltaTime);
            Color c = Color.Lerp(colorNube, colorSucio, sucio);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", c);
            else material.SetColor("_Color", c);
            material.SetColor("_EmissionColor", Color.Lerp(brilloPropio, brilloSucio, sucio));
        }

        Vector3 v = direccionViento.normalized * velocidad * Time.deltaTime;
        float limite = radioMax + 120f;
        for (int i = 0; i < nubes.Count; i++)
        {
            Transform t = nubes[i];
            t.position += v;
            Vector3 rel = t.position - centro; rel.y = 0f;
            if (rel.magnitude > limite)
            {
                // reaparece al otro lado, de donde viene el viento
                Vector3 nueva = centro - rel.normalized * (limite - 20f);
                nueva.y = t.position.y;
                t.position = nueva;
            }
            float s = 1f + Mathf.Sin(Time.time * 0.25f + fases[i]) * respiracion;
            t.localScale = escalas[i] * s;
        }
    }

    void CrearNube(Vector3 posicion, int indice)
    {
        GameObject go = new GameObject("Nube_" + indice);
        go.transform.SetParent(transform, false);
        go.transform.position = posicion;
        go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        float tam = Random.Range(tamanoMin, tamanoMax);
        go.AddComponent<MeshFilter>().sharedMesh = MallaNube(tam);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        nubes.Add(go.transform);
        fases.Add(Random.Range(0f, 10f));
        escalas.Add(Vector3.one);
    }

    // ---------- Forma de la nube ----------

    Mesh MallaNube(float tam)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        int bolitas = Random.Range(4, 8);
        float largo = tam * Random.Range(1.6f, 2.4f);

        // fila de abajo: bolitas más grandes al centro (forma de cúmulo)
        for (int i = 0; i < bolitas; i++)
        {
            float t = bolitas == 1 ? 0.5f : i / (float)(bolitas - 1);
            float r = tam * (0.45f + 0.45f * Mathf.Sin(Mathf.PI * t)) * Random.Range(0.85f, 1.1f);
            Vector3 c = new Vector3(Mathf.Lerp(-largo / 2f, largo / 2f, t) + Random.Range(-0.15f, 0.15f) * tam,
                                    r * 0.35f,
                                    Random.Range(-0.3f, 0.3f) * tam);
            AgregarBolita(verts, tris, c, r);
        }
        // copete de arriba: 1 a 3 bolitas sobre el centro
        int copete = Random.Range(1, 4);
        for (int i = 0; i < copete; i++)
        {
            float r = tam * Random.Range(0.45f, 0.65f);
            Vector3 c = new Vector3(Random.Range(-0.35f, 0.35f) * largo * 0.5f, tam * Random.Range(0.55f, 0.8f), Random.Range(-0.2f, 0.2f) * tam);
            AgregarBolita(verts, tris, c, r);
        }

        // base plana + aplastado
        for (int i = 0; i < verts.Count; i++)
        {
            Vector3 v = verts[i];
            if (v.y < 0f) v.y = Mathf.Lerp(0f, v.y, 0.08f);
            v.y *= aplastado;
            verts[i] = v;
        }

        // caras planas (low poly): cada triángulo con sus propios vértices
        var fv = new Vector3[tris.Count];
        var ft = new int[tris.Count];
        for (int i = 0; i < tris.Count; i++) { fv[i] = verts[tris[i]]; ft[i] = i; }

        Mesh m = new Mesh();
        m.name = "NubeLowPoly";
        if (fv.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = fv;
        m.triangles = ft;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void AgregarBolita(List<Vector3> verts, List<int> tris, Vector3 c, float r)
    {
        List<Vector3> v; List<int> t;
        Icosfera(out v, out t);
        int baseIdx = verts.Count;
        for (int i = 0; i < v.Count; i++)
        {
            float ruido = 1f + Random.Range(-irregularidad, irregularidad);
            verts.Add(c + v[i] * r * ruido);
        }
        for (int i = 0; i < t.Count; i++) tris.Add(baseIdx + t[i]);
    }

    static void Icosfera(out List<Vector3> v, out List<int> t)
    {
        float f = (1f + Mathf.Sqrt(5f)) / 2f;
        v = new List<Vector3> {
            new Vector3(-1, f, 0), new Vector3(1, f, 0), new Vector3(-1, -f, 0), new Vector3(1, -f, 0),
            new Vector3(0, -1, f), new Vector3(0, 1, f), new Vector3(0, -1, -f), new Vector3(0, 1, -f),
            new Vector3(f, 0, -1), new Vector3(f, 0, 1), new Vector3(-f, 0, -1), new Vector3(-f, 0, 1) };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        t = new List<int> {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };

        // una subdivisión: 80 caras, suficiente para verse redonda pero facetada
        var cache = new Dictionary<long, int>();
        var nt = new List<int>();
        for (int i = 0; i < t.Count; i += 3)
        {
            int a = t[i], b = t[i + 1], c = t[i + 2];
            int ab = Medio(v, cache, a, b), bc = Medio(v, cache, b, c), ca = Medio(v, cache, c, a);
            nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        t = nt;
    }

    static int Medio(List<Vector3> v, Dictionary<long, int> cache, int a, int b)
    {
        long k = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
        int idx;
        if (cache.TryGetValue(k, out idx)) return idx;
        v.Add(((v[a] + v[b]) * 0.5f).normalized);
        idx = v.Count - 1;
        cache[k] = idx;
        return idx;
    }

    // ---------- Material y cielo ----------

    Material CrearMaterial()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        bool urp = sh != null;
        if (!urp) sh = Shader.Find("Standard");
        Material m = new Material(sh);
        m.name = "Nube_LowPoly";
        if (urp)
        {
            m.SetColor("_BaseColor", colorNube);
            m.SetFloat("_Smoothness", 0f);
            m.SetFloat("_Metallic", 0f);
        }
        else
        {
            m.SetColor("_Color", colorNube);
            m.SetFloat("_Glossiness", 0f);
        }
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", brilloPropio);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return m;
    }
}
