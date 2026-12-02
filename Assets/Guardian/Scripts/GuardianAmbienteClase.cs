using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - AMBIENTACIÓN DEL MAPA con lo trabajado en clase.
///
///  · Semana 10 (VFX / Sistema de partículas): se reutilizan los prefabs de la
///    clase (Fire, SmokePuff, Dust, Fireflies, Snow y la textura de Rain) que
///    están en Assets/Guardian/Resources/ClaseVFX/.
///      - QUEMA DE BASURA (Mercado y Ribera): fuego + humo negro que suben la
///        contaminación. Párate al lado 2 s para apagarla (+20). Es un problema
///        real de Huancayo: quemar residuos contamina el aire.
///      - Vapor de las carretillas de emoliente y humo de cocina en el mercado.
///      - Polvo que levanta el viento en el mercado.
///      - Luciérnagas en la ribera del Shullcas al caer la tarde.
///      - Nieve que cae sobre los nevados (los cerros más altos del valle).
///      - Lluvia de la temporada de lluvias (aleatoria en Mercado/Ribera).
///  · Clase de Iluminación: ATARDECER. El sol baja mientras corre el tiempo del
///    nivel (luz cálida, sombras largas) y los 126 faroles de la ciudad se
///    encienden: foco emisivo en todos y luz puntual real solo en los más
///    cercanos a la cámara (para no cargar la GPU).
///
/// Se crea solo al dar Play. No hay que arrastrar nada a la escena.
/// </summary>
public class GuardianAmbienteClase : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianAmbienteClase>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianAmbienteClase").AddComponent<GuardianAmbienteClase>();
    }

    public static GuardianAmbienteClase Instancia { get; private set; }

    /// <summary>0 = media tarde · 1 = anochecer. Lo usan otros scripts si quieren.</summary>
    public static float Atardecer { get; private set; }
    public static bool Lloviendo { get; private set; }

    // ---- prefabs de la clase ----
    private GameObject pFuego, pHumo, pPolvo, pLuciernagas, pNieve;
    private Material mLluvia;

    // ---- estado ----
    private Transform jugador;
    private Camera cam;
    private Light sol;
    private Quaternion solRotIni;
    private string clave = "";
    private float tiempoIni = 180f, tiempoAntes;
    private readonly List<GameObject> deZona = new List<GameObject>();
    private ParticleSystem lluvia, luciernagas;
    private float lluviaObjetivo, lluviaActual;

    // ---- faroles ----
    private struct Farol { public Vector3 foco; public Renderer bombilla; public Light luz; }
    private readonly List<Farol> faroles = new List<Farol>();
    private Material matFocoOn, matFocoOff;
    private float proxFaroles;
    private const int LUCES_MAX = 10;
    private bool focosEncendidos;

    void Awake() { Instancia = this; }

    void Start()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) jugador = pj.transform;
        cam = Camera.main;

        pFuego       = Resources.Load<GameObject>("ClaseVFX/Fire/Fire_ParticleSystem_Prefab");
        pHumo        = Resources.Load<GameObject>("ClaseVFX/SmokePuff/SmokePuff_ParticleSystem_Prefab");
        pPolvo       = Resources.Load<GameObject>("ClaseVFX/Dust/Dust_ParticleSystem_Prefab");
        pLuciernagas = Resources.Load<GameObject>("ClaseVFX/Fireflies/Fireflies_ParticleSystem_Prefab");
        pNieve       = Resources.Load<GameObject>("ClaseVFX/Snow/Snow_ParticleSystem_Prefab");
        mLluvia      = Resources.Load<Material>("ClaseVFX/Rain/RaindropMaterial");

        foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && l.name != "Luz_Relleno_Cielo") { sol = l; break; }
        if (sol != null) solRotIni = sol.transform.rotation;

        PrepararFaroles();
        CrearNevados();
        CrearVaporEmoliente();
        CrearLluvia();
    }

    void OnDestroy()
    {
        if (sol != null) sol.transform.rotation = solRotIni;
        Atardecer = 0f; Lloviendo = false;
    }

    // ================================================================ ciclo

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // ¿Nueva zona / nivel / reinicio? → regenerar lo propio de la zona.
        if (gm.estado == GameManager.Estado.Jugando)
        {
            string k = gm.partidaId + "_" + gm.nivel + "_" + gm.zonaActual + "_" + gm.modoRecorrido;
            if (k != clave)
            {
                clave = k;
                tiempoIni = Mathf.Max(30f, gm.tiempoRestante);
                GenerarZona(gm);
            }
            tiempoAntes = gm.tiempoRestante;
        }
        else if (gm.estado == GameManager.Estado.Menu && clave != "")
        {
            clave = "";
            LimpiarZona();
            lluviaObjetivo = 0f;
        }

        // Progreso de la tarde.
        float objetivo;
        if (gm.estado == GameManager.Estado.Menu) objetivo = 0.35f;          // menú con luz dorada bonita
        else if (gm.modoRecorrido) objetivo = Mathf.PingPong(Time.time / 120f, 1f) * 0.9f;
        else objetivo = Mathf.Clamp01(1f - gm.tiempoRestante / tiempoIni) * 0.92f;
        Atardecer = Mathf.MoveTowards(Atardecer, objetivo, Time.deltaTime * 0.25f);

        // Lluvia
        lluviaActual = Mathf.MoveTowards(lluviaActual, lluviaObjetivo, Time.deltaTime * 0.25f);
        Lloviendo = lluviaActual > 0.2f;
        if (lluvia != null)
        {
            var em = lluvia.emission;
            int cal = PlayerPrefs.GetInt("guardian_calidad", 2);
            em.rateOverTime = (cal == 0 ? 1000f : cal == 1 ? 2200f : 3800f) * lluviaActual;
            var colis = lluvia.collision; colis.enabled = false;             // la colisión de miles de gotas trababa el juego
            if (cam != null) { Vector3 f = cam.transform.forward; f.y = 0f; lluvia.transform.position = cam.transform.position + Vector3.up * 26f + f.normalized * 30f; }
        }

        // Luciérnagas: solo con poca luz.
        if (luciernagas != null)
        {
            var em = luciernagas.emission;
            em.rateOverTimeMultiplier = Atardecer > 0.45f ? Mathf.InverseLerp(0.45f, 0.8f, Atardecer) * 25f : 0f;
        }

        if (Time.time > proxFaroles) { proxFaroles = Time.time + 0.4f; ActualizarFaroles(); }
    }

    /// <summary>
    /// Va DESPUÉS de ClimaContaminacion (que fija sol, niebla y ambiente en
    /// Update): aquí solo se multiplica y se inclina el sol, así los dos
    /// efectos se suman sin pelearse.
    /// </summary>
    // Valores "base" (los que dejó ClimaContaminacion) y los que escribimos
    // nosotros: ClimaContaminacion NO escribe todos los frames, así que si el
    // valor actual es el que dejamos nosotros, la base sigue siendo la anterior
    // (si no, multiplicaríamos encima y se iría oscureciendo sin fin).
    private float baseSolInt, escSolInt = -1f, baseDens, escDens = -1f;
    private Color baseSolCol, escSolCol, baseAmb, escAmb, baseNiebla, escNiebla;
    private bool bases;

    void LateUpdate()
    {
        if (!bases)
        {
            bases = true;
            if (sol != null) { baseSolInt = sol.intensity; baseSolCol = sol.color; }
            baseAmb = RenderSettings.ambientLight; baseNiebla = RenderSettings.fogColor; baseDens = RenderSettings.fogDensity;
        }
        if (sol != null)
        {
            if (sol.intensity != escSolInt) baseSolInt = sol.intensity;
            if (sol.color != escSolCol) baseSolCol = sol.color;
        }
        if (RenderSettings.ambientLight != escAmb) baseAmb = RenderSettings.ambientLight;
        if (RenderSettings.fogColor != escNiebla) baseNiebla = RenderSettings.fogColor;
        if (RenderSettings.fogDensity != escDens) baseDens = RenderSettings.fogDensity;

        float a = Atardecer;
        float a2 = a * a;
        float lluviaK = lluviaActual;
        if (sol != null)
        {
            Vector3 e = solRotIni.eulerAngles;
            float elev = Mathf.Lerp(Mathf.Clamp(e.x, 20f, 60f), 7f, Mathf.SmoothStep(0f, 1f, a));
            sol.transform.rotation = Quaternion.Euler(elev, e.y + a * 25f, 0f);
            Color tarde = Color.Lerp(Color.white, new Color(1f, 0.58f, 0.32f), Mathf.SmoothStep(0f, 1f, a));
            sol.color = escSolCol = baseSolCol * tarde;
            sol.intensity = escSolInt = baseSolInt * Mathf.Lerp(1f, 0.5f, a2) * Mathf.Lerp(1f, 0.6f, lluviaK);
        }
        RenderSettings.ambientLight = escAmb = baseAmb * Color.Lerp(Color.white, new Color(0.74f, 0.66f, 0.84f), a2) * Mathf.Lerp(1f, 0.75f, lluviaK);
        Color n = Color.Lerp(baseNiebla, new Color(0.85f, 0.55f, 0.45f), a2 * 0.55f);
        RenderSettings.fogColor = escNiebla = Color.Lerp(n, new Color(0.45f, 0.5f, 0.55f), lluviaK * 0.6f);
        RenderSettings.fogDensity = escDens = baseDens * (1f + lluviaK * 0.8f);

        // Cielo: el skybox procedural ya se pone naranja solo porque el sol baja;
        // aquí solo se oscurece un poco (exposición) al anochecer y con lluvia.
        Material cielo = RenderSettings.skybox;
        if (cielo != null && cielo.HasProperty("_Exposure"))
        {
            float ex = cielo.GetFloat("_Exposure");
            if (ex != escExpo) baseExpo = ex;
            cielo.SetFloat("_Exposure", escExpo = baseExpo * Mathf.Lerp(1f, 0.55f, a2) * Mathf.Lerp(1f, 0.7f, lluviaK));
        }
    }
    private float baseExpo = 1f, escExpo = -1f;

    // ================================================================ zona

    private void LimpiarZona()
    {
        foreach (GameObject g in deZona) if (g != null) Destroy(g);
        deZona.Clear();
        luciernagas = null;
    }

    private void GenerarZona(GameManager gm)
    {
        LimpiarZona();
        int z = gm.zonaActual;

        List<Vector3> basura = new List<Vector3>();
        foreach (TrashItem t in FindObjectsByType<TrashItem>(FindObjectsSortMode.None))
            if (t != null && t.zona == z) basura.Add(t.transform.position);
        Vector3 centro = Vector3.zero;
        foreach (Vector3 v in basura) centro += v;
        centro = basura.Count > 0 ? centro / basura.Count : (jugador != null ? jugador.position : Vector3.zero);

        // Temporada de lluvias en el valle: a veces llueve en Mercado o Ribera.
        lluviaObjetivo = (z >= 1 && !gm.modoRecorrido && Random.value < 0.45f) ? 1f : 0f;

        if (z >= 1 && !gm.modoRecorrido && pFuego != null)
        {
            // Dos quemas de basura cerca de donde hay residuos.
            for (int i = 0; i < 2 && basura.Count > 0; i++)
            {
                Vector3 p = basura[(i * 5 + 2) % basura.Count] + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
                deZona.Add(QuemaBasura.Crear(GuardianEnemigos.Suelo(p), pFuego, pHumo).gameObject);
            }
        }

        if (z == 1)
        {
            // Polvo del mercado.
            if (pPolvo != null)
            {
                GameObject g = Instanciar(pPolvo, centro + Vector3.up * 1f, 2.2f, "Ambiente_PolvoMercado");
                if (g != null) deZona.Add(g);
            }
            // Humo de cocina (chicharronería, pollería) sobre algunos puestos.
            int n = 0;
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (n >= 3 || t == null || !t.name.StartsWith("PuestoMercado_z")) continue;
                if (pHumo == null) break;
                GameObject g = Instanciar(pHumo, t.position + Vector3.up * 2.6f, 0.6f, "Ambiente_HumoCocina");
                if (g != null) { Tenir(g, new Color(0.9f, 0.9f, 0.9f, 0.55f)); deZona.Add(g); n++; }
            }
        }

        if (z == 2 && pLuciernagas != null)
        {
            // Luciérnagas en la ribera (aparecen al atardecer).
            GameObject rio = GameObject.Find("Ribera_Shullcas") ?? GameObject.Find("Rio_Shullcas");
            Vector3 p = rio != null ? rio.transform.position : centro;
            GameObject g = Instanciar(pLuciernagas, GuardianEnemigos.Suelo(p) + Vector3.up * 1.5f, 3f, "Ambiente_Luciernagas");
            if (g != null)
            {
                deZona.Add(g);
                luciernagas = g.GetComponentInChildren<ParticleSystem>();
            }
        }
    }

    // ================================================================ global

    /// <summary>Nieve sobre los 3 cerros más altos: los nevados de la cordillera (Huaytapallana).</summary>
    private void CrearNevados()
    {
        if (pNieve == null) return;
        List<Renderer> cerros = new List<Renderer>();
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r != null && r.name.StartsWith("Cerro_") && !(r is ParticleSystemRenderer)) cerros.Add(r);
        cerros.Sort((x, y) => y.bounds.max.y.CompareTo(x.bounds.max.y));
        for (int i = 0; i < Mathf.Min(3, cerros.Count); i++)
        {
            Bounds b = cerros[i].bounds;
            Instanciar(pNieve, new Vector3(b.center.x, b.max.y + 6f, b.center.z), Mathf.Clamp(b.size.x / 12f, 2f, 8f), "Ambiente_Nevado_" + i);
        }
    }

    /// <summary>Vapor de las carretillas de emoliente (bebida caliente de Huancayo).</summary>
    private void CrearVaporEmoliente()
    {
        if (pHumo == null) return;
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t == null || !t.name.StartsWith("CarretillaEmoliente_")) continue;
            GameObject g = Instanciar(pHumo, t.position + Vector3.up * 1.6f, 0.35f, "Ambiente_VaporEmoliente");
            if (g != null) { g.transform.SetParent(t, true); Tenir(g, new Color(1f, 1f, 1f, 0.6f)); }
        }
    }

    /// <summary>Lluvia que sigue a la cámara (textura de gota de la clase de VFX).</summary>
    private void CrearLluvia()
    {
        GameObject g = new GameObject("Ambiente_Lluvia");
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.duration = 1f;
        main.startLifetime = 1.25f;
        main.startSpeed = 26f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.05f);
        main.startColor = new Color(0.85f, 0.9f, 1f, 0.38f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 6000;
        var em = ps.emission; em.rateOverTime = 0f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(150f, 150f, 0.5f);   // lluvia en todo el valle, no en un cuadro
        sh.rotation = new Vector3(90f, 0f, 0f);
        var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World;
        col.mode = ParticleSystemCollisionMode.Collision3D; col.lifetimeLoss = 1f; col.quality = ParticleSystemCollisionQuality.Low;
        // Salpicadura al tocar el suelo.
        var sub = ps.subEmitters; sub.enabled = true;
        GameObject gs = new GameObject("Salpicadura");
        gs.transform.SetParent(g.transform, false);
        ParticleSystem salp = gs.AddComponent<ParticleSystem>();
        salp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m2 = salp.main; m2.startLifetime = 0.25f; m2.startSpeed = 1.5f; m2.startSize = 0.12f; m2.gravityModifier = 1f;
        m2.startColor = new Color(0.85f, 0.9f, 1f, 0.6f); m2.simulationSpace = ParticleSystemSimulationSpace.World; m2.maxParticles = 600;
        var e2 = salp.emission; e2.rateOverTime = 0f; e2.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });
        var s2 = salp.shape; s2.shapeType = ParticleSystemShapeType.Hemisphere; s2.radius = 0.05f;
        salp.GetComponent<ParticleSystemRenderer>().sharedMaterial = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, false);
        sub.AddSubEmitter(salp, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);

        var r = g.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 1.2f; r.velocityScale = 0.025f;
        r.sharedMaterial = mLluvia != null ? mLluvia : GuardianParticulas.Material(GuardianParticulas.Tex.Suave, false);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        lluvia = ps;
    }

    // ================================================================ faroles

    private void PrepararFaroles()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        matFocoOn = new Material(sh);
        matFocoOn.SetColor("_BaseColor", new Color(1f, 0.85f, 0.55f));
        matFocoOn.EnableKeyword("_EMISSION");
        matFocoOn.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.38f) * 4f);
        matFocoOff = new Material(sh);
        matFocoOff.SetColor("_BaseColor", new Color(0.75f, 0.75f, 0.7f));

        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t == null || !t.name.StartsWith("Props_Street Light")) continue;
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            // El foco está en la punta del brazo: el extremo de la caja opuesto al poste.
            Vector3 basePoste = t.position;
            Vector3 haciaBrazo = b.center - basePoste; haciaBrazo.y = 0f;
            Vector3 foco = basePoste + haciaBrazo * 2f;
            foco.y = b.max.y - 0.45f;

            GameObject bom = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bom.name = "Foco";
            Destroy(bom.GetComponent<Collider>());
            bom.transform.SetParent(t, true);
            bom.transform.position = foco;
            bom.transform.localScale = Vector3.one * 0.45f / Mathf.Max(0.01f, t.lossyScale.x);
            Renderer br = bom.GetComponent<Renderer>();
            br.sharedMaterial = matFocoOff;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject gl = new GameObject("LuzFarol");
            gl.transform.SetParent(t, true);
            gl.transform.position = foco - Vector3.up * 0.4f;
            Light l = gl.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 15f;
            l.intensity = 0f;
            l.color = new Color(1f, 0.72f, 0.42f);
            l.shadows = LightShadows.None;
            l.enabled = false;

            faroles.Add(new Farol { foco = foco, bombilla = br, luz = l });
        }
    }

    private void ActualizarFaroles()
    {
        float k = Mathf.InverseLerp(0.5f, 0.75f, Atardecer);
        if (Lloviendo) k = Mathf.Max(k, 0.6f);                     // con lluvia se prenden antes
        bool on = k > 0.01f;
        if (on != focosEncendidos)
        {
            focosEncendidos = on;
            foreach (Farol f in faroles) if (f.bombilla != null) f.bombilla.sharedMaterial = on ? matFocoOn : matFocoOff;
        }
        if (faroles.Count == 0) return;

        // Luz real solo en los LUCES_MAX faroles más cercanos a la cámara.
        Vector3 c = cam != null ? cam.transform.position : (jugador != null ? jugador.position : Vector3.zero);
        int[] idx = new int[faroles.Count];
        float[] dist = new float[faroles.Count];
        for (int i = 0; i < faroles.Count; i++) { idx[i] = i; dist[i] = (faroles[i].foco - c).sqrMagnitude; }
        System.Array.Sort(dist, idx);
        for (int j = 0; j < idx.Length; j++)
        {
            Light l = faroles[idx[j]].luz;
            if (l == null) continue;
            bool usar = on && j < LUCES_MAX;
            l.enabled = usar;
            if (usar) l.intensity = 6.5f * k;
        }
    }

    // ================================================================ utilidades

    private GameObject Instanciar(GameObject prefab, Vector3 pos, float escala, string nombre)
    {
        if (prefab == null) return null;
        GameObject g = Instantiate(prefab, pos, Quaternion.identity);
        g.name = nombre;
        g.transform.localScale = Vector3.one * escala;
        foreach (ParticleSystem ps in g.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ps.Play();
        }
        return g;
    }

    private static void Tenir(GameObject g, Color c)
    {
        foreach (ParticleSystem ps in g.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startColor = c;
        }
    }
}

/// <summary>
/// QUEMA DE BASURA: montón de bolsas ardiendo (fuego y humo de la clase de VFX).
/// Mientras arde sube la contaminación. El Guardián la apaga quedándose al lado
/// 2 segundos (barra circular encima). Al apagarse: vapor blanco y +20.
/// </summary>
public class QuemaBasura : MonoBehaviour
{
    private const float RADIO = 2.6f, TIEMPO_APAGAR = 2f;
    private float progreso;
    private bool apagada;
    private Light luz;
    private GameObject fuego, humo;
    private Transform jugador;
    private Texture2D blanco;

    public static QuemaBasura Crear(Vector3 pos, GameObject pFuego, GameObject pHumo)
    {
        GameObject g = new GameObject("QuemaBasura");
        g.transform.position = pos;

        // Montón de bolsas negras y cartón.
        Material bolsa = GuardianEnemigos.Mat(new Color(0.07f, 0.07f, 0.08f), false, 0.75f);
        Material carton = GuardianEnemigos.Mat(new Color(0.35f, 0.24f, 0.14f), false, 0.1f);
        Material ceniza = GuardianEnemigos.Mat(new Color(0.18f, 0.17f, 0.16f), false, 0.05f);
        GuardianEnemigos.Pieza(g.transform, PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0), new Vector3(2.6f, 0.02f, 2.6f), ceniza, "Ceniza");
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            GuardianEnemigos.Pieza(g.transform, PrimitiveType.Sphere, new Vector3(Mathf.Sin(a) * 0.55f, 0.3f, Mathf.Cos(a) * 0.55f),
                new Vector3(0.7f, 0.55f, 0.7f), i % 2 == 0 ? bolsa : carton, "Bolsa", new Vector3(0, i * 40f, 0));
        }
        GuardianEnemigos.Pieza(g.transform, PrimitiveType.Sphere, new Vector3(0, 0.6f, 0), new Vector3(0.8f, 0.6f, 0.8f), bolsa, "Bolsa");

        QuemaBasura q = g.AddComponent<QuemaBasura>();
        if (pFuego != null)
        {
            q.fuego = Instantiate(pFuego, pos + Vector3.up * 0.4f, Quaternion.identity, g.transform);
            q.fuego.transform.localScale = Vector3.one * 0.8f;
        }
        if (pHumo != null)
        {
            q.humo = Instantiate(pHumo, pos + Vector3.up * 2.2f, Quaternion.identity, g.transform);
            q.humo.transform.localScale = Vector3.one * 1.1f;
            foreach (ParticleSystem ps in q.humo.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.startColor = new Color(0.12f, 0.12f, 0.12f, 0.8f);       // humo negro: es basura quemándose
            }
        }
        foreach (ParticleSystem ps in g.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main; main.scalingMode = ParticleSystemScalingMode.Hierarchy; ps.Play();
        }

        GameObject gl = new GameObject("LuzFuego");
        gl.transform.SetParent(g.transform, false);
        gl.transform.localPosition = Vector3.up * 1.2f;
        q.luz = gl.AddComponent<Light>();
        q.luz.type = LightType.Point;
        q.luz.color = new Color(1f, 0.55f, 0.2f);
        q.luz.range = 9f;
        q.luz.shadows = LightShadows.None;
        return q;
    }

    void Start()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) jugador = pj.transform;
        blanco = new Texture2D(1, 1); blanco.SetPixel(0, 0, Color.white); blanco.Apply();
    }

    void Update()
    {
        if (apagada) return;
        // Parpadeo del fuego (luz que respira con ruido).
        if (luz != null) luz.intensity = 2.2f + Mathf.PerlinNoise(Time.time * 6f, transform.position.x) * 1.8f;

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.estado != GameManager.Estado.Jugando || gm.pausado || jugador == null) return;
        gm.SumarContaminacion(0.18f * Time.deltaTime);

        Vector3 d = jugador.position - transform.position; d.y = 0f;
        bool cerca = d.magnitude < RADIO;
        progreso = cerca ? progreso + Time.deltaTime : Mathf.Max(0f, progreso - Time.deltaTime * 0.5f);
        if (progreso >= TIEMPO_APAGAR) Apagar(gm);
    }

    private void Apagar(GameManager gm)
    {
        apagada = true;
        if (fuego != null) foreach (ParticleSystem ps in fuego.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (humo != null) foreach (ParticleSystem ps in humo.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (luz != null) luz.enabled = false;
        GuardianParticulas.Rafaga(transform.position + Vector3.up * 1f, new Color(0.95f, 0.97f, 1f, 0.8f), new Color(0.8f, 0.85f, 0.9f, 0.6f),
            30, 3f, 1.4f, 1.4f, -0.15f, GuardianParticulas.Tex.Suave, false, ParticleSystemShapeType.Sphere, 0.6f, false, -0.8f);
        GuardianParticulas.Anillo(transform.position, new Color(0.6f, 0.9f, 1f), 6f, 0.6f);
        GuardianTextos.Mostrar(transform.position + Vector3.up * 2.2f, "+20", new Color(0.6f, 1f, 0.8f), 28);
        GuardianAudio.EnPunto(GuardianAudio.Pitido(900f), transform.position, 0.4f, 0.7f, 0.8f, 25f);
        gm.SumarPuntos(20, null, Color.white);
        gm.SumarContaminacion(-4f);
        GuardianLogros.Sumar("quemas");
        GuardianReacciones.Celebrar(transform.position);
        gm.AvisoPublico("¡Quema apagada! +20", new Color(0.6f, 1f, 0.8f), 3f, "fuego", "ok", "humo", "error");
        Destroy(gameObject, 4f);
    }

    /// <summary>Barra circular de "apagando..." sobre la quema + icono de fuego cuando estás cerca.</summary>
    void OnGUI()
    {
        if (apagada || jugador == null) return;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.estado != GameManager.Estado.Jugando || gm.pausado) return;
        Camera c = Camera.main;
        if (c == null) return;
        float dist = Vector3.Distance(c.transform.position, transform.position);
        if (dist > 45f) return;
        Vector3 sp = c.WorldToScreenPoint(transform.position + Vector3.up * 3.2f);
        if (sp.z < 0f) return;
        float x = sp.x, y = Screen.height - sp.y;
        float s = Mathf.Lerp(54f, 30f, dist / 45f) * Mathf.Clamp(Screen.height / 800f, 0.7f, 2f);

        GuardianIconos.Dibujar(new Rect(x - s / 2f, y - s / 2f, s, s), "fuego",
            new Color(1f, 1f, 1f, 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f)));
        if (progreso > 0.01f)
        {
            // Arco de progreso hecho con puntitos alrededor del icono.
            int n = 24;
            float f = progreso / TIEMPO_APAGAR;
            Color antes = GUI.color;
            for (int i = 0; i < n; i++)
            {
                float a = (i / (float)n) * Mathf.PI * 2f - Mathf.PI / 2f;
                bool lleno = i / (float)n <= f;
                GUI.color = lleno ? new Color(0.45f, 0.9f, 1f) : new Color(0f, 0f, 0f, 0.5f);
                float r = s * 0.7f, p = s * 0.12f;
                GUI.DrawTexture(new Rect(x + Mathf.Cos(a) * r - p / 2f, y + Mathf.Sin(a) * r - p / 2f, p, p), blanco);
            }
            GUI.color = antes;
        }
    }
}
