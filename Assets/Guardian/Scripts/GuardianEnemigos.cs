using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - ENEMIGOS (bestiario) · versión 2 "animación profesional".
///
///  ENEMIGO            ZONA              PODERES                                         CÓMO SE VENCE
///  Rata Basurera      Todas             Te ve → se para y se ENCABRITA (aviso) →        Salta cerca de ella (Espacio): queda mareada
///                                       EMBESTIDA rápida en línea recta → si falla       con estrellitas y huye (+10). Esquiva la
///                                       derrapa. Si te alcanza te ROBA un residuo        embestida hacia un lado: derrapa y se cansa
///                                       y huye con él en la boca.
///  Humo Tóxico        Mercado, Ribera   Te sigue y te frena. Se hincha y ESCUPE un       Segrega bien cerca (+15). Sal del charco
///                                       globo tóxico que deja un CHARCO burbujeante     verde. Se disuelve sola a los 30 s
///                                       (frena y contamina).
///  Rey Basurón (JEFE) Ribera Shullcas   Emerge del suelo rugiendo. Fase 1: lanza        Cada residuo BIEN SEGREGADO le quita vida.
///                                       bolsas y da pisotones. Fase 2 (50 % de vida):   La onda verde se SALTA (Espacio).
///                                       se enfurece (vapor, ojos rojos), LLUVIA DE
///                                       BASURA (3 bolsas) y ONDA DE LIXIVIADO.
///
/// Principios de animación aplicados (todo procedural, sin assets externos):
///  anticipación (aviso antes de cada ataque), squash & stretch con resortes,
///  follow-through (cola en cadena, brazos con retraso), movimiento secundario
///  (orejas, ojos que parpadean y miran), impacto (hit-flash blanco, hit-stop,
///  sacudida), sombra de contacto bajo cada enemigo y animaciones de aparición
///  y muerte. Cada ataque se telegrafía en el suelo para que sea justo.
/// </summary>
public class GuardianEnemigos : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianEnemigos>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianEnemigos").AddComponent<GuardianEnemigos>();
    }

    public static GuardianEnemigos Instancia { get; private set; }
    public static float ultimoGolpe = -10f;

    public JefeBasuron Jefe { get; private set; }
    private readonly List<GameObject> vivos = new List<GameObject>();
    private string clave = "";
    private float tiempoAntes;
    private Transform jugador;
    private Texture2D blanco;

    // Barra del jefe: vida que baja suave + "trozo blanco" que la sigue con retraso.
    private float vidaVista = 1f, vidaRetraso = 1f;

    void Awake()
    {
        Instancia = this;
        blanco = new Texture2D(1, 1); blanco.SetPixel(0, 0, Color.white); blanco.Apply();
        GuardianEventos.Deposito += AlDepositar;
    }

    void OnDestroy() { GuardianEventos.Deposito -= AlDepositar; }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (jugador == null)
        {
            GameObject pj = GameObject.FindGameObjectWithTag("Player");
            if (pj != null) jugador = pj.transform;
        }

        if (gm.estado == GameManager.Estado.Menu) { if (vivos.Count > 0) Limpiar(); clave = ""; return; }
        if (gm.estado != GameManager.Estado.Jugando) return;

        string k = gm.partidaId + "_" + gm.nivel + "_" + gm.zonaActual + "_" + gm.modoRecorrido;
        if (k != clave)
        {
            clave = k;
            if (!gm.modoRecorrido) Generar(gm);
            else Limpiar();
        }
    }

    // ---------------------------------------------------------------- generación

    private void Limpiar()
    {
        foreach (GameObject g in vivos) if (g != null) Destroy(g);
        vivos.Clear();
        Jefe = null;
        foreach (CharcoToxico c in FindObjectsByType<CharcoToxico>(FindObjectsSortMode.None)) Destroy(c.gameObject);
        foreach (OndaLixiviado o in FindObjectsByType<OndaLixiviado>(FindObjectsSortMode.None)) Destroy(o.gameObject);
    }

    private void Generar(GameManager gm)
    {
        Limpiar();
        int z = gm.zonaActual;

        List<Vector3> basura = new List<Vector3>();
        foreach (TrashItem t in FindObjectsByType<TrashItem>(FindObjectsSortMode.None))
            if (t != null && t.gameObject.activeInHierarchy && t.zona == z) basura.Add(t.transform.position);
        Vector3 centro = Vector3.zero;
        foreach (Vector3 v in basura) centro += v;
        centro = basura.Count > 0 ? centro / basura.Count : (jugador != null ? jugador.position : Vector3.zero);

        int ratas = z == 0 ? 2 : 3;
        for (int i = 0; i < ratas; i++)
        {
            Vector3 p = basura.Count > 0 ? basura[(i * 3 + 1) % basura.Count] : centro;
            p += new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
            vivos.Add(EnemigoRata.Crear(Suelo(p)));
        }

        if (z >= 1)
        {
            for (int i = 0; i < 2; i++)
            {
                float ang = i * 180f + Random.Range(-40f, 40f);
                Vector3 p = centro + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 16f;
                vivos.Add(NubeToxica.Crear(Suelo(p)));
            }
        }

        if (z == 2)
        {
            Vector3 dir = jugador != null ? (centro - jugador.position) : Vector3.forward;
            dir.y = 0f; if (dir.sqrMagnitude < 1f) dir = Vector3.forward;
            Vector3 p = centro + dir.normalized * 10f;
            GameObject j = JefeBasuron.Crear(Suelo(p));
            Jefe = j.GetComponent<JefeBasuron>();
            vivos.Add(j);
            vidaVista = vidaRetraso = 1f;
            gm.AvisoPublico("¡Segrega para vencerlo!", new Color(1f, 0.55f, 0.3f), 4.5f, "rey", "flecha", "contenedor", "ok");
        }
    }

    /// <summary>Altura del piso real bajo un punto (el impacto más bajo, no el techo de un edificio).</summary>
    public static Vector3 Suelo(Vector3 p)
    {
        RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 40f, Vector3.down, 90f, ~0, QueryTriggerInteraction.Ignore);
        float y = float.MaxValue;
        foreach (RaycastHit h in hits)
        {
            if (h.collider == null || h.collider.CompareTag("Player")) continue;
            if (h.collider.GetComponentInParent<EnemigoBase>() != null) continue;
            if (h.point.y < y) y = h.point.y;
        }
        if (y == float.MaxValue) y = p.y;
        return new Vector3(p.x, y, p.z);
    }

    // ---------------------------------------------------------------- jefe

    private void AlDepositar(Vector3 p, TipoResiduo t, int n, int pts)
    {
        if (Jefe != null) Jefe.Danar(n, p, t);
        foreach (GameObject g in vivos)
        {
            if (g == null) continue;
            NubeToxica nube = g.GetComponent<NubeToxica>();
            if (nube != null && Vector3.Distance(nube.transform.position, p) < 18f) nube.Disolver(true);
        }
    }

    void OnGUI()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.estado != GameManager.Estado.Jugando || gm.pausado) return;
        if (Jefe == null || jugador == null || !Jefe.Emergio) return;
        if (Jefe.Muerto && Time.unscaledTime - Jefe.MuertoDesde > 5f) return;        // la barra se va tras la victoria
        if (Vector3.Distance(Jefe.transform.position, jugador.position) > 70f && !Jefe.Muerto) return;

        float esc = Mathf.Clamp(Mathf.Min(Screen.height / 800f, Screen.width / 1360f), 0.7f, 2.4f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(esc, esc, 1f));
        float sw = Screen.width / esc;

        float f = Jefe.VidaNormalizada;
        vidaVista = Mathf.MoveTowards(vidaVista, f, Time.unscaledDeltaTime * 1.5f);
        vidaRetraso = vidaRetraso > vidaVista ? Mathf.MoveTowards(vidaRetraso, vidaVista, Time.unscaledDeltaTime * 0.35f) : vidaVista;

        float w = 380f;
        Rect r = new Rect(sw / 2f - w / 2f + 20f, 76f, w, 18f);
        Pintar(new Rect(r.x - 58, r.y - 26, r.width + 66, r.height + 34), new Color(0.03f, 0.04f, 0.06f, 0.78f));

        // Retrato del jefe (icono) que tiembla al recibir daño.
        float temblor = Jefe.Temblor;
        Rect ico = new Rect(r.x - 54 + Random.Range(-1f, 1f) * temblor * 4f, r.y - 24, 46, 46);
        GuardianIconos.Dibujar(ico, "rey", Jefe.Furioso ? new Color(1f, 0.6f, 0.55f) : Color.white);

        GUIStyle st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, fontSize = 14 };
        st.normal.textColor = Jefe.Furioso ? new Color(1f, 0.45f, 0.35f) : new Color(1f, 0.72f, 0.35f);
        GUI.Label(new Rect(r.x, r.y - 24, r.width, 22), Jefe.Muerto ? "REY BASURÓN · DERROTADO"
                                                       : Jefe.Furioso ? "REY BASURÓN · ¡FURIOSO!" : "REY BASURÓN", st);

        // Cómo se le daña, en dibujo: tacho + ✔ = −1
        GuardianIconos.Dibujar(new Rect(r.xMax - 70, r.y - 25, 22, 22), "contenedor", new Color(0.5f, 0.9f, 0.6f));
        GuardianIconos.Dibujar(new Rect(r.xMax - 52, r.y - 20, 16, 16), "ok");
        GUIStyle st2 = new GUIStyle(st) { fontSize = 13, alignment = TextAnchor.MiddleRight };
        st2.normal.textColor = Color.white;
        GUI.Label(new Rect(r.xMax - 40, r.y - 24, 40, 22), "= −1", st2);

        Pintar(r, new Color(0.22f, 0.07f, 0.07f));
        Pintar(new Rect(r.x, r.y, r.width * vidaRetraso, r.height), new Color(1f, 0.95f, 0.85f, 0.9f));
        Color cBar = Color.Lerp(new Color(0.9f, 0.18f, 0.12f), new Color(1f, 0.62f, 0.2f), vidaVista);
        if (Jefe.Furioso) cBar = Color.Lerp(cBar, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 10f));
        Pintar(new Rect(r.x, r.y, r.width * vidaVista, r.height), cBar);
        Pintar(new Rect(r.x, r.y, r.width * vidaVista, 4f), new Color(1f, 1f, 1f, 0.25f));     // brillo superior
        // Marca de la fase 2 (50 %)
        Pintar(new Rect(r.x + r.width * 0.5f - 1f, r.y - 3f, 2f, r.height + 6f), new Color(1f, 1f, 1f, 0.6f));
        // Segmentos (uno por punto de vida)
        for (int i = 1; i < Jefe.VidaMax; i++)
            Pintar(new Rect(r.x + r.width * i / Jefe.VidaMax, r.y, 1f, r.height), new Color(0f, 0f, 0f, 0.35f));
    }

    private void Pintar(Rect r, Color c) { Color a = GUI.color; GUI.color = c; GUI.DrawTexture(r, blanco); GUI.color = a; }

    // ---------------------------------------------------------------- impacto: hit-stop y cámara lenta

    /// <summary>Congela el juego unos milisegundos al golpear: el golpe "pesa".</summary>
    public static void HitStop(float seg, float escala = 0.05f)
    {
        if (Instancia != null) Instancia.StartCoroutine(Instancia.CamaraLenta(seg, escala));
    }

    private IEnumerator CamaraLenta(float seg, float escala)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.pausado || Time.timeScale < 0.99f) yield break;
        Time.timeScale = escala;
        yield return new WaitForSecondsRealtime(seg);
        gm = GameManager.Instance;
        if (gm != null && !gm.pausado && Mathf.Approximately(Time.timeScale, escala)) Time.timeScale = 1f;
    }

    // ---------------------------------------------------------------- utilidades de modelado

    private static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

    public static Material Mat(Color c, bool brilla = false, float suave = 0.35f)
    {
        string k = ColorUtility.ToHtmlStringRGB(c) + brilla + suave;
        Material m;
        if (mats.TryGetValue(k, out m) && m != null) return m;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", suave);
        if (brilla)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.3f);
        }
        mats[k] = m;
        return m;
    }

    /// <summary>Material transparente (sombra de contacto, charcos, marcas de impacto).</summary>
    public static Material MatVFX(GuardianParticulas.Tex tex, bool aditivo, Color c)
    {
        string k = "vfx" + tex + aditivo + ColorUtility.ToHtmlStringRGBA(c);
        Material m;
        if (mats.TryGetValue(k, out m) && m != null) return m;
        m = new Material(GuardianParticulas.Material(tex, aditivo));
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
        mats[k] = m;
        return m;
    }

    public static Transform Pieza(Transform padre, PrimitiveType tipo, Vector3 pos, Vector3 esc, Material m, string nombre, Vector3 rot = default(Vector3))
    {
        GameObject g = GameObject.CreatePrimitive(tipo);
        g.name = nombre;
        Collider c = g.GetComponent<Collider>();
        if (c != null) Destroy(c);
        g.transform.SetParent(padre, false);
        g.transform.localPosition = pos;
        g.transform.localScale = esc;
        g.transform.localRotation = Quaternion.Euler(rot);
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g.transform;
    }

    /// <summary>Pivote vacío (articulación) para rotar extremidades desde su base.</summary>
    public static Transform Pivote(Transform padre, Vector3 pos, string nombre)
    {
        Transform t = new GameObject(nombre).transform;
        t.SetParent(padre, false);
        t.localPosition = pos;
        return t;
    }

    /// <summary>Disco plano en el suelo (sombra, charco, marca). Sin colisión.</summary>
    public static Transform Disco(Transform padre, Vector3 pos, float tam, Material m, string nombre)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad);
        g.name = nombre;
        Destroy(g.GetComponent<Collider>());
        if (padre != null) g.transform.SetParent(padre, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        g.transform.localScale = new Vector3(tam, tam, 1f);
        Renderer r = g.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g.transform;
    }

    // ---- curvas de animación ----
    public static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }
    public static float EaseInBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        t = Mathf.Clamp01(t);
        return c3 * t * t * t - c1 * t * t;
    }
}

/// <summary>
/// Base común: jugador, piso, y el "kit de animación" que comparten todos:
/// resorte de squash & stretch, hit-flash, sombra de contacto y aparición.
/// </summary>
public abstract class EnemigoBase : MonoBehaviour
{
    protected Transform jugador;
    protected PlayerController pc;
    protected GameManager gm => GameManager.Instance;
    private float proxSuelo;
    protected float sueloY;

    // Visual que se deforma (squash & stretch). El root se mueve; esto se estira.
    protected Transform visual;
    protected Vector3 escVisual = Vector3.one;
    private float squash, squashV;          // >0 aplastado, <0 estirado
    protected float squashObjetivo;

    // Hit-flash
    private Renderer[] rends;
    private Color[] colOrig;
    private MaterialPropertyBlock mpb;
    private float flashHasta, flashDur = 0.12f;
    private Color flashCol = Color.white;

    // Sombra de contacto
    protected Transform sombra;
    protected float tamSombra = 1.2f;

    // Aparición
    protected float nacio;
    protected float durAparicion = 0.55f;

    protected virtual void Start()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) { jugador = pj.transform; pc = pj.GetComponent<PlayerController>(); }
        sueloY = transform.position.y;
        nacio = Time.time;
        if (visual != null) escVisual = visual.localScale;
        PrepararFlash();
        if (sombra == null)
            sombra = GuardianEnemigos.Disco(null, Vector3.zero, tamSombra,
                GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Suave, false, new Color(0f, 0f, 0f, 0.5f)), "Sombra_" + name);
    }

    protected virtual void OnDestroy() { if (sombra != null) Destroy(sombra.gameObject); }
    protected virtual void OnDisable() { if (sombra != null) sombra.gameObject.SetActive(false); }
    protected virtual void OnEnable() { if (sombra != null) sombra.gameObject.SetActive(true); }

    protected void PrepararFlash()
    {
        List<Renderer> lista = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (!(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)) lista.Add(r);
        rends = lista.ToArray();
        colOrig = new Color[rends.Length];
        for (int i = 0; i < rends.Length; i++)
        {
            Material m = rends[i].sharedMaterial;
            colOrig[i] = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
        }
        mpb = new MaterialPropertyBlock();
    }

    /// <summary>Destello de color sobre todo el cuerpo (impacto, aviso de ataque).</summary>
    public void Destello(Color c, float dur = 0.12f)
    {
        flashCol = c; flashDur = dur; flashHasta = Time.time + dur;
    }

    /// <summary>Golpe al resorte de squash: positivo aplasta, negativo estira.</summary>
    public void Impulso(float fuerza) { squashV += fuerza; }

    protected bool Activo => gm != null && gm.estado == GameManager.Estado.Jugando && !gm.pausado && jugador != null;

    protected float DistJugador
    {
        get { Vector3 d = jugador.position - transform.position; d.y = 0f; return d.magnitude; }
    }

    /// <summary>Animación común: aparición, resorte squash & stretch, flash y sombra.</summary>
    protected virtual void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Resorte críticamente amortiguado hacia squashObjetivo.
        float k = 220f, amort = 16f;
        squashV += (squashObjetivo - squash) * k * dt - squashV * amort * dt;
        squash += squashV * dt;
        squash = Mathf.Clamp(squash, -0.6f, 0.6f);

        // Aparición con rebote (EaseOutBack).
        float ap = GuardianEnemigos.EaseOutBack((Time.time - nacio) / durAparicion);
        if (visual != null)
        {
            float sx = 1f + squash * 0.5f, sy = 1f - squash;
            visual.localScale = new Vector3(escVisual.x * sx * ap, escVisual.y * sy * ap, escVisual.z * sx * ap);
        }

        // Hit-flash
        if (rends != null && mpb != null)
        {
            float f = Time.time < flashHasta ? Mathf.Clamp01((flashHasta - Time.time) / flashDur) : 0f;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (f > 0f)
                {
                    rends[i].GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", Color.Lerp(colOrig[i], flashCol, f));
                    rends[i].SetPropertyBlock(mpb);
                }
                else if (rends[i].HasPropertyBlock()) rends[i].SetPropertyBlock(null);
            }
        }

        // Sombra de contacto: se achica y aclara cuando el cuerpo sube.
        if (sombra != null)
        {
            float alto = Mathf.Max(0f, transform.position.y - sueloY);
            float s = tamSombra * transform.lossyScale.x * Mathf.Clamp(1f - alto * 0.12f, 0.4f, 1f) * ap;
            sombra.position = new Vector3(transform.position.x, sueloY + 0.04f, transform.position.z);
            sombra.localScale = new Vector3(s, s, 1f);
        }
    }

    protected void PegarAlSuelo()
    {
        if (Time.time > proxSuelo)
        {
            proxSuelo = Time.time + 0.2f;
            RaycastHit[] hits = Physics.RaycastAll(transform.position + Vector3.up * 1.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore);
            float mejor = float.MinValue;
            foreach (RaycastHit h in hits)
            {
                if (h.collider == null || h.collider.transform.IsChildOf(transform) || h.collider.CompareTag("Player")) continue;
                if (h.point.y > mejor && h.point.y < transform.position.y + 1.2f) mejor = h.point.y;
            }
            if (mejor > float.MinValue) sueloY = mejor;
        }
        Vector3 p = transform.position;
        p.y = Mathf.Lerp(p.y, sueloY, 10f * Time.deltaTime);
        transform.position = p;
    }

    protected void Mover(Vector3 hacia, float vel, float giro = 540f)
    {
        Vector3 d = hacia - transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.01f) return;
        Quaternion obj = Quaternion.LookRotation(d);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, obj, giro * Time.deltaTime);
        transform.position += transform.forward * vel * Time.deltaTime;
    }

    protected void Polvo(Vector3 p, int n = 4, float tam = 0.5f)
    {
        GuardianParticulas.Rafaga(p + Vector3.up * 0.1f, new Color(0.62f, 0.55f, 0.45f, 0.7f), new Color(0.5f, 0.45f, 0.38f, 0.5f),
            n, 1.6f, 0.55f, tam, -0.05f, GuardianParticulas.Tex.Suave, false, ParticleSystemShapeType.Circle, 0.2f, false, -0.5f);
    }
}

// ====================================================================== RATA BASURERA

/// <summary>
/// Rata Basurera. Máquina de estados:
/// Merodear → Alerta (se encabrita: ANTICIPACIÓN) → Embestida (dash) → Derrape
/// → Perseguir → Robar/Huir · Aturdida (si el Guardián salta cerca).
/// Animación: ciclo de patas en diagonal, cola en cadena con retraso, orejas
/// que se mueven, cabeza que mira al Guardián, olfateo, polvo al correr.
/// </summary>
public class EnemigoRata : EnemigoBase
{
    private enum Est { Merodear, Alerta, Embestida, Derrape, Perseguir, Huir, Aturdida }
    private Est est = Est.Merodear;
    private Vector3 casa, destino, dirEmbestida;
    private float reloj, proxDestino, proxEmbestida;

    private Transform cabeza, orejaI, orejaD, botin, estrellas;
    private Transform[] patas = new Transform[4];
    private Transform[] cola = new Transform[5];
    private float fase, velActual, yawAntes, giroSuave, cabeceo, proxPolvo, proxOreja;
    private Vector3 posAntes;

    public static GameObject Crear(Vector3 pos)
    {
        GameObject g = new GameObject("Enemigo_RataBasurera");
        g.transform.position = pos;
        Transform c = new GameObject("Cuerpo").transform; c.SetParent(g.transform, false);
        Material piel  = GuardianEnemigos.Mat(new Color(0.36f, 0.31f, 0.28f), false, 0.2f);
        Material panza = GuardianEnemigos.Mat(new Color(0.55f, 0.49f, 0.44f), false, 0.2f);
        Material rosa  = GuardianEnemigos.Mat(new Color(0.93f, 0.62f, 0.66f));
        Material ojo   = GuardianEnemigos.Mat(new Color(1f, 0.15f, 0.1f), true);
        Material diente = GuardianEnemigos.Mat(new Color(0.98f, 0.95f, 0.8f));

        GuardianEnemigos.Pieza(c, PrimitiveType.Capsule, new Vector3(0, 0.38f, 0), new Vector3(0.55f, 0.42f, 0.55f), piel, "Torso", new Vector3(90, 0, 0));
        GuardianEnemigos.Pieza(c, PrimitiveType.Sphere, new Vector3(0, 0.3f, 0.05f), new Vector3(0.42f, 0.3f, 0.7f), panza, "Panza");

        Transform cab = GuardianEnemigos.Pivote(c, new Vector3(0, 0.48f, 0.42f), "Cabeza");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(0, 0.02f, 0.14f), new Vector3(0.42f, 0.38f, 0.5f), piel, "Craneo");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(0, -0.04f, 0.42f), new Vector3(0.12f, 0.12f, 0.12f), rosa, "Nariz");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Cube, new Vector3(0, -0.14f, 0.36f), new Vector3(0.1f, 0.07f, 0.03f), diente, "Dientes");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(-0.11f, 0.12f, 0.34f), Vector3.one * 0.09f, ojo, "OjoI");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(0.11f, 0.12f, 0.34f), Vector3.one * 0.09f, ojo, "OjoD");
        Transform oi = GuardianEnemigos.Pivote(cab, new Vector3(-0.15f, 0.2f, 0.08f), "OrejaI");
        Transform od = GuardianEnemigos.Pivote(cab, new Vector3(0.15f, 0.2f, 0.08f), "OrejaD");
        GuardianEnemigos.Pieza(oi, PrimitiveType.Sphere, new Vector3(0, 0.08f, 0), new Vector3(0.2f, 0.22f, 0.06f), rosa, "Oreja");
        GuardianEnemigos.Pieza(od, PrimitiveType.Sphere, new Vector3(0, 0.08f, 0), new Vector3(0.2f, 0.22f, 0.06f), rosa, "Oreja");
        // Bigotes
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 2; i++)
                GuardianEnemigos.Pieza(cab, PrimitiveType.Cube, new Vector3(s * 0.12f, -0.03f + i * 0.04f, 0.38f), new Vector3(0.22f, 0.006f, 0.006f), diente, "Bigote", new Vector3(0, s * 15f, s * (i == 0 ? -8f : 8f)));

        // Patas con pivote en la cadera: el ciclo las balancea desde arriba.
        RataBotin(cab, out Transform bot);
        EnemigoRata r = g.AddComponent<EnemigoRata>();
        for (int i = 0; i < 4; i++)
        {
            Transform cad = GuardianEnemigos.Pivote(c, new Vector3(i < 2 ? -0.18f : 0.18f, 0.24f, i % 2 == 0 ? 0.28f : -0.28f), "Cadera" + i);
            GuardianEnemigos.Pieza(cad, PrimitiveType.Capsule, new Vector3(0, -0.1f, 0), new Vector3(0.09f, 0.12f, 0.09f), piel, "Pata");
            GuardianEnemigos.Pieza(cad, PrimitiveType.Sphere, new Vector3(0, -0.2f, 0.04f), new Vector3(0.11f, 0.05f, 0.15f), rosa, "Pie");
            r.patas[i] = cad;
        }
        // Cola en cadena de 5 eslabones (follow-through).
        Transform prev = GuardianEnemigos.Pivote(c, new Vector3(0, 0.36f, -0.5f), "Cola0");
        for (int i = 0; i < 5; i++)
        {
            float grosor = Mathf.Lerp(0.07f, 0.03f, i / 4f);
            GuardianEnemigos.Pieza(prev, PrimitiveType.Capsule, new Vector3(0, 0, -0.1f), new Vector3(grosor, 0.11f, grosor), rosa, "Eslabon", new Vector3(90, 0, 0));
            r.cola[i] = prev;
            if (i < 4) prev = GuardianEnemigos.Pivote(prev, new Vector3(0, 0, -0.2f), "Cola" + (i + 1));
        }
        // Estrellitas de mareo (ocultas).
        Transform est = GuardianEnemigos.Pivote(cab, new Vector3(0, 0.42f, 0.1f), "Mareo");
        Material amarillo = GuardianEnemigos.Mat(new Color(1f, 0.88f, 0.2f), true);
        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f * Mathf.Deg2Rad;
            GuardianEnemigos.Pieza(est, PrimitiveType.Sphere, new Vector3(Mathf.Sin(a) * 0.32f, 0, Mathf.Cos(a) * 0.32f), Vector3.one * 0.11f, amarillo, "Estrella");
        }
        est.gameObject.SetActive(false);

        g.transform.localScale = Vector3.one * 1.5f;          // rata "gigante": se lee de lejos
        r.visual = c; r.cabeza = cab; r.orejaI = oi; r.orejaD = od; r.botin = bot; r.estrellas = est;
        r.tamSombra = 1.3f;
        return g;
    }

    private static void RataBotin(Transform cab, out Transform bot)
    {
        bot = GuardianEnemigos.Pieza(cab, PrimitiveType.Cube, new Vector3(0, -0.16f, 0.5f), new Vector3(0.22f, 0.2f, 0.22f),
                                     GuardianEnemigos.Mat(Color.white), "Botin", new Vector3(10, 25, 5));
        bot.gameObject.SetActive(false);
    }

    protected override void Start()
    {
        base.Start();
        casa = transform.position;
        destino = casa;
        posAntes = transform.position;
        yawAntes = transform.eulerAngles.y;
        proxEmbestida = Time.time + 2f;
        Polvo(transform.position, 8, 0.8f);                     // sale de una alcantarilla
    }

    void Update()
    {
        if (!Activo) return;
        reloj -= Time.deltaTime;
        float d = DistJugador;

        // ¡Salto cerca = espanto! (el Guardián cae sobre ella)
        if (est != Est.Aturdida && est != Est.Huir && pc != null && pc.EnElAire && d < 2.6f && Time.time - nacio > 3f)
        {
            est = Est.Aturdida; reloj = 1.6f;
            Destello(Color.white, 0.15f);
            Impulso(9f);
            squashObjetivo = 0.35f;                               // queda aplastada
            if (estrellas != null) estrellas.gameObject.SetActive(true);
            GuardianParticulas.Rafaga(transform.position + Vector3.up * 1.2f, new Color(1f, 0.9f, 0.3f), Color.white, 14, 3f, 0.8f, 0.45f, 0f, GuardianParticulas.Tex.Estrella, true, ParticleSystemShapeType.Circle, 0.4f);
            GuardianTextos.Mostrar(transform.position + Vector3.up * 2f, "+10", new Color(1f, 0.9f, 0.4f), 26);
            GuardianAudio.EnPunto(GuardianAudio.Pitido(2100f), transform.position, 0.5f, 0.9f, 1.2f, 25f);
            GuardianCameraHUD.Sacudir(0.12f);
            gm.SumarPuntos(10, null, Color.white);
            GuardianLogros.Sumar("ratas");
        }

        switch (est)
        {
            case Est.Merodear:
                if (Time.time > proxDestino || (destino - transform.position).sqrMagnitude < 0.5f)
                {
                    proxDestino = Time.time + Random.Range(2f, 4f);
                    destino = casa + new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-5f, 5f));
                }
                Mover(destino, 2.2f);
                if (gm.cargaActual > 0 && d < 10f)
                {
                    est = Est.Alerta; reloj = 0.55f;
                    GuardianTextos.Mostrar(transform.position + Vector3.up * 2.2f, "!", new Color(1f, 0.3f, 0.2f), 40);
                    GuardianAudio.EnPunto(GuardianAudio.Pitido(1700f), transform.position, 0.45f, 1f, 1.3f, 25f);
                    Destello(new Color(1f, 0.35f, 0.25f), 0.3f);
                }
                break;

            case Est.Alerta:
                // ANTICIPACIÓN: se frena, mira al Guardián, se agacha y "carga".
                {
                    Vector3 dd = jugador.position - transform.position; dd.y = 0f;
                    if (dd.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dd), 720f * Time.deltaTime);
                    squashObjetivo = 0.28f;
                    if (reloj <= 0f)
                    {
                        dirEmbestida = dd.normalized;
                        est = Est.Embestida; reloj = 0.38f;
                        squashObjetivo = 0f; Impulso(-10f);            // se estira al salir disparada
                        Polvo(transform.position, 8, 0.7f);
                        GuardianAudio.EnPunto(GuardianAudio.Pitido(2600f), transform.position, 0.35f, 1.2f, 1.4f, 25f);
                    }
                }
                break;

            case Est.Embestida:
                // PODER: dash en línea recta (se puede esquivar de costado).
                transform.position += dirEmbestida * 12f * Time.deltaTime;
                squashObjetivo = -0.22f;
                if (Time.time > proxPolvo) { proxPolvo = Time.time + 0.05f; Polvo(transform.position, 2, 0.5f); }
                if (d < 1.2f) Robar();
                else if (reloj <= 0f)
                {
                    est = Est.Derrape; reloj = 0.7f; squashObjetivo = 0.15f;
                    Polvo(transform.position + transform.forward * 0.5f, 10, 0.8f);
                }
                break;

            case Est.Derrape:
                transform.position += dirEmbestida * Mathf.Lerp(0f, 6f, reloj / 0.7f) * Time.deltaTime;
                transform.Rotate(0f, 260f * Time.deltaTime * (reloj / 0.7f), 0f);
                if (reloj <= 0f) { est = Est.Perseguir; squashObjetivo = 0f; proxEmbestida = Time.time + Random.Range(3.5f, 5f); }
                break;

            case Est.Perseguir:
                Mover(jugador.position, 5.6f, 720f);                   // el Guardián corre a 7.75: se puede escapar
                if (gm.cargaActual == 0 || d > 16f || Vector3.Distance(transform.position, casa) > 25f) { est = Est.Huir; reloj = 3f; }
                else if (d < 1.1f) Robar();
                else if (Time.time > proxEmbestida && d > 3f && d < 9f) { est = Est.Alerta; reloj = 0.45f; Destello(new Color(1f, 0.35f, 0.25f), 0.3f); }
                break;

            case Est.Huir:
                Vector3 lejos = transform.position + (transform.position - jugador.position).normalized * 5f;
                Mover(lejos, 5f);
                if (reloj <= 0f)
                {
                    est = Est.Merodear; casa = transform.position;
                    if (botin != null) botin.gameObject.SetActive(false);
                }
                break;

            case Est.Aturdida:
                transform.Rotate(0f, 240f * Time.deltaTime, 0f);
                if (estrellas != null) estrellas.Rotate(0f, 540f * Time.deltaTime, 0f);
                if (reloj <= 0f)
                {
                    est = Est.Huir; reloj = 4f; squashObjetivo = 0f; Impulso(-6f);
                    if (estrellas != null) estrellas.gameObject.SetActive(false);
                }
                break;
        }

        Animar();
        PegarAlSuelo();
    }

    private void Robar()
    {
        TipoResiduo t;
        Vector3 donde = transform.position - transform.forward * 1.5f;
        if (gm.RobarResiduo(GuardianEnemigos.Suelo(donde), out t))
        {
            GuardianTextos.Mostrar(jugador.position + Vector3.up * 2.4f, "¡Te robó!", new Color(1f, 0.55f, 0.35f), 24);
            GuardianParticulas.Rafaga(transform.position + Vector3.up * 0.6f, Residuo.Tinte(t), Color.white, 14, 3f, 0.6f, 0.25f, 0.5f);
            GuardianAudio.EnPunto(GuardianAudio.Pitido(2400f), transform.position, 0.55f, 1.1f, 1.3f, 25f);
            GuardianCameraHUD.Sacudir(0.25f);
            GuardianIluminacion.Destello(new Color(1f, 0.5f, 0.1f), 0.3f);
            if (botin != null)
            {
                botin.gameObject.SetActive(true);
                Renderer br = botin.GetComponent<Renderer>();
                br.sharedMaterial = GuardianEnemigos.Mat(Residuo.Tinte(t));
            }
            Impulso(-8f);
        }
        est = Est.Huir; reloj = 5f; squashObjetivo = 0f;
    }

    /// <summary>Animación procedural de la rata, ajustada a la velocidad real.</summary>
    private void Animar()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 mov = transform.position - posAntes; mov.y = 0f;
        posAntes = transform.position;
        float vel = mov.magnitude / dt;
        velActual = Mathf.Lerp(velActual, vel, 10f * dt);
        float m01 = Mathf.Clamp01(velActual / 5f);

        // Velocidad de giro → inclinación lateral (banking) y latigazo de la cola.
        float yaw = transform.eulerAngles.y;
        float giro = Mathf.DeltaAngle(yawAntes, yaw) / dt;
        yawAntes = yaw;
        giroSuave = Mathf.Lerp(giroSuave, giro, 8f * dt);

        fase += dt * (6f + velActual * 3.2f);
        float s = Mathf.Sin(fase);

        // Patas en diagonal (0 y 3 juntas, 1 y 2 juntas).
        float amp = 38f * m01 + 4f;
        for (int i = 0; i < 4; i++)
        {
            if (patas[i] == null) continue;
            float f = (i == 0 || i == 3) ? s : -s;
            patas[i].localRotation = Quaternion.Euler(f * amp, 0f, 0f);
        }

        // Cuerpo: rebote, cabeceo y banking.
        if (visual != null)
        {
            float rebote = Mathf.Abs(Mathf.Cos(fase)) * 0.07f * m01;
            float objCabeceo = est == Est.Alerta ? -22f : est == Est.Embestida ? 10f : Mathf.Sin(fase * 2f) * 3f * m01;
            cabeceo = Mathf.Lerp(cabeceo, objCabeceo, 12f * dt);
            visual.localPosition = new Vector3(0f, rebote, 0f);
            visual.localRotation = Quaternion.Euler(cabeceo, 0f, Mathf.Clamp(-giroSuave * 0.05f, -18f, 18f));
        }

        // Cabeza: mira al Guardián si está alerta/persiguiendo; olfatea si está quieta.
        if (cabeza != null)
        {
            Quaternion obj = Quaternion.identity;
            if (est == Est.Perseguir || est == Est.Alerta || est == Est.Huir)
            {
                Vector3 local = transform.InverseTransformDirection(jugador.position - cabeza.position);
                float yawC = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -50f, 50f);
                if (est == Est.Huir) yawC = -yawC * 0.5f;
                obj = Quaternion.Euler(0f, yawC, 0f);
            }
            if (m01 < 0.3f && est == Est.Merodear)
                obj *= Quaternion.Euler(Mathf.Sin(Time.time * 22f) * 3f, Mathf.Sin(Time.time * 1.3f) * 15f, 0f);   // olfateo
            cabeza.localRotation = Quaternion.Slerp(cabeza.localRotation, obj, 10f * dt);
        }

        // Orejas: aplastadas hacia atrás al correr, tic nervioso de vez en cuando.
        float orejaBase = Mathf.Lerp(0f, -55f, m01);
        if (Time.time > proxOreja) proxOreja = Time.time + Random.Range(1.2f, 3f);
        float tic = (proxOreja - Time.time) < 0.12f ? 25f : 0f;
        if (orejaI != null) orejaI.localRotation = Quaternion.Euler(orejaBase + tic, -15f, -20f);
        if (orejaD != null) orejaD.localRotation = Quaternion.Euler(orejaBase, 15f, 20f);

        // Cola: onda que viaja por los eslabones + latigazo contrario al giro.
        for (int i = 0; i < cola.Length; i++)
        {
            if (cola[i] == null) continue;
            float retraso = i * 0.55f;
            float onda = Mathf.Sin(fase * 0.6f - retraso) * Mathf.Lerp(10f, 22f, m01);
            float latigo = Mathf.Clamp(-giroSuave * 0.03f, -25f, 25f) * (i + 1) * 0.35f;
            float alza = i == 0 ? -12f - 10f * m01 : 4f;
            cola[i].localRotation = Quaternion.Euler(alza, onda + latigo, 0f);
        }

        // Polvo en los pies al correr.
        if (velActual > 4f && Time.time > proxPolvo)
        {
            proxPolvo = Time.time + 0.16f;
            Polvo(transform.position - transform.forward * 0.4f, 2, 0.4f);
        }
    }
}

// ====================================================================== HUMO TÓXICO

/// <summary>
/// Humo Tóxico: nube de smog con cara (ojos que parpadean y miran, boca).
/// Se arrastra hacia el Guardián y respira (late). PODER: se hincha,
/// abre la boca y ESCUPE un globo tóxico en arco que deja un CHARCO.
/// </summary>
public class NubeToxica : EnemigoBase
{
    private const float RADIO = 3.2f;
    private float vida = 30f;
    private bool disolviendo;
    private ParticleSystem ps;
    private float proxAviso, proxEscupe, carga, proxParpadeo;
    private Transform ojoI, ojoD, boca, cara;

    public static GameObject Crear(Vector3 pos)
    {
        GameObject g = new GameObject("Enemigo_HumoToxico");
        g.transform.position = pos + Vector3.up * 1.2f;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.duration = 2f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.6f, 4.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.10f, 0.11f, 0.08f, 0.85f), new Color(0.24f, 0.28f, 0.12f, 0.75f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 110;
        main.prewarm = true;
        var em = ps.emission; em.rateOverTime = 22f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = RADIO * 0.7f;
        var col = ps.colorOverLifetime; col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        var rol = ps.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.4f; noise.scrollSpeed = 0.3f;
        var r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, false);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();

        // Cara: ojos verdes con pupila + boca que se abre al escupir.
        Transform cara = new GameObject("Cara").transform; cara.SetParent(g.transform, false);
        Material ojo = GuardianEnemigos.Mat(new Color(0.45f, 0.95f, 0.1f), true);
        Material pupila = GuardianEnemigos.Mat(new Color(0.05f, 0.06f, 0.04f));
        Material negro = GuardianEnemigos.Mat(new Color(0.03f, 0.04f, 0.02f));
        Transform oi = GuardianEnemigos.Pieza(cara, PrimitiveType.Sphere, new Vector3(-0.4f, 0.35f, 1.1f), new Vector3(0.36f, 0.3f, 0.2f), ojo, "OjoI");
        Transform od = GuardianEnemigos.Pieza(cara, PrimitiveType.Sphere, new Vector3(0.4f, 0.35f, 1.1f), new Vector3(0.36f, 0.3f, 0.2f), ojo, "OjoD");
        GuardianEnemigos.Pieza(oi, PrimitiveType.Sphere, new Vector3(0, -0.05f, 0.4f), new Vector3(0.4f, 0.5f, 0.4f), pupila, "Pupila");
        GuardianEnemigos.Pieza(od, PrimitiveType.Sphere, new Vector3(0, -0.05f, 0.4f), new Vector3(0.4f, 0.5f, 0.4f), pupila, "Pupila");
        // Cejas enojadas
        GuardianEnemigos.Pieza(cara, PrimitiveType.Cube, new Vector3(-0.4f, 0.6f, 1.1f), new Vector3(0.4f, 0.07f, 0.08f), negro, "CejaI", new Vector3(0, 0, -20));
        GuardianEnemigos.Pieza(cara, PrimitiveType.Cube, new Vector3(0.4f, 0.6f, 1.1f), new Vector3(0.4f, 0.07f, 0.08f), negro, "CejaD", new Vector3(0, 0, 20));
        Transform bo = GuardianEnemigos.Pieza(cara, PrimitiveType.Sphere, new Vector3(0, -0.15f, 1.12f), new Vector3(0.5f, 0.08f, 0.15f), negro, "Boca");

        NubeToxica n = g.AddComponent<NubeToxica>();
        n.ps = ps; n.ojoI = oi; n.ojoD = od; n.boca = bo; n.cara = cara; n.visual = cara;
        n.tamSombra = 4f;
        return g;
    }

    protected override void Start()
    {
        base.Start();
        sueloY = GuardianEnemigos.Suelo(transform.position).y;
        proxEscupe = Time.time + Random.Range(4f, 6f);
        durAparicion = 0.8f;
    }

    void Update()
    {
        if (!Activo || disolviendo) return;
        vida -= Time.deltaTime;
        if (vida <= 0f) { Disolver(false); return; }

        float d = DistJugador;

        // Se arrastra hacia el Guardián (lento). Mientras carga el escupitajo, se queda quieta.
        Vector3 obj = jugador.position + Vector3.up * 1.2f;
        Vector3 dd = obj - transform.position; dd.y = 0f;
        if (dd.sqrMagnitude > 0.1f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dd), 3f * Time.deltaTime);
            if (carga <= 0f) transform.position += dd.normalized * 1.6f * Time.deltaTime;
        }
        Vector3 p = transform.position; p.y = Mathf.Lerp(p.y, sueloY + 1.2f + Mathf.Sin(Time.time * 1.5f) * 0.3f, 2f * Time.deltaTime);
        transform.position = p;
        if (Time.frameCount % 15 == 0) sueloY = GuardianEnemigos.Suelo(transform.position).y;

        // --- PODER: escupitajo tóxico con anticipación de 0.8 s ---
        if (carga > 0f)
        {
            carga -= Time.deltaTime;
            float k = 1f - carga / 0.8f;
            squashObjetivo = -0.25f * k;                                  // se hincha hacia arriba
            if (boca != null) boca.localScale = new Vector3(0.5f, Mathf.Lerp(0.08f, 0.35f, k), 0.15f);
            if (ps != null) { var main = ps.main; main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.15f, 0.3f, 0.05f, 0.85f), new Color(0.3f, 0.5f, 0.1f, 0.75f)); }
            if (carga <= 0f) Escupir();
        }
        else if (Time.time > proxEscupe && d > 5f && d < 20f)
        {
            carga = 0.8f;
            Destello(new Color(0.6f, 1f, 0.2f), 0.8f);
            GuardianAudio.EnPunto(GuardianAudio.Pitido(140f), transform.position, 0.45f, 0.6f, 0.7f, 30f);
        }
        else
        {
            // Respiración: late suave.
            squashObjetivo = Mathf.Sin(Time.time * 2.2f) * 0.06f;
            if (boca != null) boca.localScale = Vector3.Lerp(boca.localScale, new Vector3(0.5f, 0.08f, 0.15f), 8f * Time.deltaTime);
        }

        // Ojos: parpadeo + entrecerrados cuando el Guardián está cerca.
        if (Time.time > proxParpadeo) proxParpadeo = Time.time + Random.Range(2f, 4.5f);
        float parp = (proxParpadeo - Time.time) < 0.12f ? 0.1f : 1f;
        float enojo = d < RADIO + 2f ? 0.6f : 1f;
        float hy = 0.3f * parp * enojo;
        if (ojoI != null) ojoI.localScale = new Vector3(0.36f, hy, 0.2f);
        if (ojoD != null) ojoD.localScale = new Vector3(0.36f, hy, 0.2f);

        if (d < RADIO)
        {
            if (pc != null) pc.multVelocidad = Mathf.Min(pc.multVelocidad, 0.5f);
            gm.SumarContaminacion(1.2f * Time.deltaTime);
            if (Time.time > proxAviso)
            {
                proxAviso = Time.time + 3f;
                GuardianTextos.Mostrar(jugador.position + Vector3.up * 2.3f, "¡Sal del humo!", new Color(0.7f, 1f, 0.3f), 22);
                GuardianIluminacion.Destello(new Color(0.4f, 0.6f, 0.1f), 0.35f);
            }
        }
    }

    private void Escupir()
    {
        proxEscupe = Time.time + Random.Range(5.5f, 7.5f) / GameManager.FactorEnemigos;
        Impulso(12f);                                                     // recoil: se aplasta al disparar
        if (ps != null) { var main = ps.main; main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.10f, 0.11f, 0.08f, 0.85f), new Color(0.24f, 0.28f, 0.12f, 0.75f)); }
        Vector3 destino = jugador.position;
        CharacterController cc = jugador.GetComponent<CharacterController>();
        if (cc != null) destino += new Vector3(cc.velocity.x, 0f, cc.velocity.z) * 0.7f;
        Vector3 boc = boca != null ? boca.position : transform.position;
        ProyectilBasura.Lanzar(boc, GuardianEnemigos.Suelo(destino), true);
        GuardianParticulas.Rafaga(boc, new Color(0.5f, 1f, 0.2f), new Color(0.2f, 0.5f, 0.05f), 12, 4f, 0.5f, 0.35f, 0.3f);
        GuardianAudio.EnPunto(GuardianAudio.Pitido(320f), transform.position, 0.45f, 0.5f, 0.6f, 30f);
    }

    /// <summary>La nube se deshace en espiral (por aire limpio = premio, o por tiempo) y reaparece lejos.</summary>
    public void Disolver(bool porAireLimpio)
    {
        if (disolviendo) return;
        disolviendo = true;
        carga = 0f;
        if (porAireLimpio)
        {
            GuardianTextos.Mostrar(transform.position + Vector3.up, "+15", new Color(0.6f, 1f, 0.8f), 26);
            GuardianParticulas.Rafaga(transform.position, new Color(0.7f, 1f, 0.9f), Color.white, 30, 5f, 1f, 0.35f, -0.2f, GuardianParticulas.Tex.Estrella, true, ParticleSystemShapeType.Sphere, 2f);
            GuardianParticulas.Anillo(GuardianEnemigos.Suelo(transform.position), new Color(0.7f, 1f, 0.85f), 9f, 0.7f);
            if (gm != null) gm.SumarPuntos(15, null, Color.white);
        }
        if (ps != null) { var em = ps.emission; em.rateOverTime = 0f; }
        StartCoroutine(Espiral());
    }

    private IEnumerator Espiral()
    {
        float t = 0f;
        while (t < 0.6f && cara != null)
        {
            t += Time.deltaTime;
            float k = GuardianEnemigos.EaseInBack(t / 0.6f);
            cara.localScale = Vector3.one * Mathf.Max(0.001f, 1f - k);
            cara.Rotate(0f, 0f, 720f * Time.deltaTime);
            yield return null;
        }
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) if (!(r is ParticleSystemRenderer)) r.enabled = false;
        if (sombra != null) sombra.gameObject.SetActive(false);
        Invoke(nameof(Reaparecer), 9f);
    }

    private void Reaparecer()
    {
        if (jugador == null) return;
        float ang = Random.Range(0f, 360f);
        transform.position = GuardianEnemigos.Suelo(jugador.position + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 22f) + Vector3.up * 1.2f;
        sueloY = transform.position.y - 1.2f;
        vida = 30f; disolviendo = false;
        if (cara != null) { cara.localRotation = Quaternion.identity; cara.localScale = Vector3.one; }
        if (ps != null) { var em = ps.emission; em.rateOverTime = 22f; }
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = true;
        if (sombra != null) sombra.gameObject.SetActive(true);
        nacio = Time.time;                                                 // vuelve a "aparecer" con rebote
        proxEscupe = Time.time + 4f;
    }

    protected override void LateUpdate()
    {
        if (disolviendo) return;                                           // la espiral manda
        base.LateUpdate();
    }
}

/// <summary>Charco tóxico burbujeante: frena y contamina mientras se está dentro.</summary>
public class CharcoToxico : MonoBehaviour
{
    private float vida = 5f, radio = 1.8f, t0;
    private Transform disco, brillo;
    private Transform jugador;
    private PlayerController pc;
    private ParticleSystem burbujas;

    public static void Crear(Vector3 p)
    {
        GameObject g = new GameObject("Charco_Toxico");
        g.transform.position = p;
        CharcoToxico c = g.AddComponent<CharcoToxico>();
        c.disco = GuardianEnemigos.Disco(g.transform, Vector3.up * 0.05f, 0.1f,
            GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Suave, false, new Color(0.25f, 0.55f, 0.08f, 0.85f)), "Liquido");
        c.brillo = GuardianEnemigos.Disco(g.transform, Vector3.up * 0.06f, 0.1f,
            GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Anillo, true, new Color(0.5f, 1f, 0.2f, 0.7f)), "Borde");

        // Burbujas que suben y revientan.
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true; main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 1f, 0.2f, 0.9f), new Color(0.3f, 0.7f, 0.1f, 0.8f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.1f;
        var em = ps.emission; em.rateOverTime = 14f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.4f; sh.rotation = new Vector3(-90f, 0f, 0f);
        var r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = GuardianParticulas.Material(GuardianParticulas.Tex.Anillo, true);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        c.burbujas = ps;
    }

    void Start()
    {
        t0 = Time.time;
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) { jugador = pj.transform; pc = pj.GetComponent<PlayerController>(); }
    }

    void Update()
    {
        float edad = Time.time - t0;
        float aparece = GuardianEnemigos.EaseOutBack(edad / 0.35f);
        float desaparece = Mathf.Clamp01((vida - edad) / 0.6f);
        float s = radio * 2f * aparece * desaparece;
        float ondula = 1f + Mathf.Sin(Time.time * 6f) * 0.03f;
        if (disco != null) disco.localScale = new Vector3(s * ondula, s / ondula, 1f);
        if (brillo != null) brillo.localScale = new Vector3(s * 1.05f, s * 1.05f, 1f);
        if (edad > vida - 0.6f && burbujas != null) { var em = burbujas.emission; em.rateOverTime = 0f; }
        if (edad > vida) { Destroy(gameObject); return; }

        GameManager gm = GameManager.Instance;
        if (jugador == null || gm == null || gm.estado != GameManager.Estado.Jugando) return;
        Vector3 d = jugador.position - transform.position; d.y = 0f;
        if (d.magnitude < radio && desaparece > 0.5f)
        {
            if (pc != null) pc.multVelocidad = Mathf.Min(pc.multVelocidad, 0.55f);
            gm.SumarContaminacion(0.8f * Time.deltaTime);
        }
    }
}

// ====================================================================== JEFE: REY BASURÓN

/// <summary>
/// Rey Basurón (jefe de la Ribera del Shullcas). Un montón de bolsas y latas
/// que cobró vida. EMERGE del suelo rugiendo. Telegrafía cada ataque:
///  - LANZAR bolsa en arco (marca roja que se llena hasta el impacto).
///  - PISOTÓN si estás muy cerca: onda que empuja y quita vida.
///  FASE 2 (≤ 50 % de vida, FURIOSO: vapor, ojos rojos, más rápido):
///  - LLUVIA DE BASURA: 3 bolsas en abanico.
///  - ONDA DE LIXIVIADO: anillo verde que crece por el suelo → hay que SALTARLO.
/// No se le pega: se le vence SEGREGANDO BIEN. Muere hinchándose y estallando
/// en residuos reciclables de los 5 colores de la NTP.
/// </summary>
public class JefeBasuron : EnemigoBase
{
    public int VidaMax = 6;
    public int Vida { get; private set; }
    public bool Muerto { get; private set; }
    public bool Furioso { get; private set; }
    public bool Emergio { get; private set; }
    public float MuertoDesde { get; private set; } = -1f;
    public float VidaNormalizada => VidaMax > 0 ? (float)Vida / VidaMax : 0f;
    public float Temblor => Mathf.Clamp01((tiempoTemblor - Time.time) / 0.4f);

    private enum Ataque { Lanzar, Pisoton, Lluvia, Onda }
    private Ataque ataque;
    private Vector3 casa;
    private float proxAtaque, telegrafo, durTelegrafo = 0.9f, aturdido, tiempoTemblor, faseCaminar, proxPaso, recule;
    private Transform brazoI, brazoD, cabeza, raiz;
    private Material ojos;
    private ParticleSystem vapor;
    private float brazoIVel, brazoDVel, brazoIAng, brazoDAng;
    private Vector3 posAntes;

    public static GameObject Crear(Vector3 pos)
    {
        GameObject g = new GameObject("Jefe_ReyBasuron");
        g.transform.position = pos;
        Transform raiz = new GameObject("Raiz").transform; raiz.SetParent(g.transform, false);   // emerge / se inclina
        Transform c = new GameObject("Cuerpo").transform; c.SetParent(raiz, false);              // squash & stretch
        Material bolsa  = GuardianEnemigos.Mat(new Color(0.08f, 0.09f, 0.1f), false, 0.75f);
        Material bolsa2 = GuardianEnemigos.Mat(new Color(0.16f, 0.2f, 0.14f), false, 0.7f);
        Material lata   = GuardianEnemigos.Mat(new Color(0.85f, 0.72f, 0.2f), false, 0.8f);
        Material botella = GuardianEnemigos.Mat(new Color(0.3f, 0.75f, 0.45f), false, 0.9f);
        Material carton = GuardianEnemigos.Mat(new Color(0.55f, 0.4f, 0.25f), false, 0.1f);
        Material diente = GuardianEnemigos.Mat(new Color(0.9f, 0.86f, 0.6f));
        Material ojo    = new Material(GuardianEnemigos.Mat(new Color(0.7f, 1f, 0.2f), true));

        GuardianEnemigos.Pieza(c, PrimitiveType.Sphere, new Vector3(0, 1.3f, 0), new Vector3(2.6f, 2.2f, 2.2f), bolsa, "Panza");
        GuardianEnemigos.Pieza(c, PrimitiveType.Sphere, new Vector3(0.9f, 0.7f, 0.3f), new Vector3(1.2f, 1.1f, 1.1f), bolsa2, "BolsaD");
        GuardianEnemigos.Pieza(c, PrimitiveType.Sphere, new Vector3(-0.9f, 0.7f, -0.2f), new Vector3(1.3f, 1f, 1.1f), bolsa, "BolsaI");
        // Nudo de bolsa arriba de la panza (detalle que la hace leer como "bolsa").
        GuardianEnemigos.Pieza(c, PrimitiveType.Sphere, new Vector3(0, 2.25f, -0.7f), new Vector3(0.4f, 0.5f, 0.4f), bolsa, "Nudo");

        Transform cab = GuardianEnemigos.Pivote(c, new Vector3(0, 2.6f, 0.2f), "Cabeza");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(0, 0.15f, 0), new Vector3(1.4f, 1.2f, 1.3f), bolsa2, "Craneo");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(-0.3f, 0.25f, 0.6f), Vector3.one * 0.3f, ojo, "OjoI");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(0.3f, 0.25f, 0.6f), Vector3.one * 0.3f, ojo, "OjoD");
        GuardianEnemigos.Pieza(cab, PrimitiveType.Cube, new Vector3(-0.3f, 0.48f, 0.6f), new Vector3(0.4f, 0.08f, 0.1f), bolsa, "CejaI", new Vector3(0, 0, -22));
        GuardianEnemigos.Pieza(cab, PrimitiveType.Cube, new Vector3(0.3f, 0.48f, 0.6f), new Vector3(0.4f, 0.08f, 0.1f), bolsa, "CejaD", new Vector3(0, 0, 22));
        // Boca con dientes de tapitas.
        GuardianEnemigos.Pieza(cab, PrimitiveType.Sphere, new Vector3(0, -0.15f, 0.58f), new Vector3(0.7f, 0.2f, 0.2f), GuardianEnemigos.Mat(new Color(0.02f, 0.02f, 0.02f)), "Boca");
        for (int i = 0; i < 4; i++)
            GuardianEnemigos.Pieza(cab, PrimitiveType.Cube, new Vector3(-0.22f + i * 0.15f, -0.08f, 0.66f), new Vector3(0.09f, 0.09f, 0.05f), diente, "Diente");
        // Corona de latas.
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad;
            GuardianEnemigos.Pieza(cab, PrimitiveType.Cylinder, new Vector3(Mathf.Sin(a) * 0.5f, 0.85f, Mathf.Cos(a) * 0.5f), new Vector3(0.22f, 0.22f, 0.22f), lata, "Lata" + i, new Vector3(Mathf.Cos(a) * 12f, 0, -Mathf.Sin(a) * 12f));
        }
        // Basura incrustada.
        GuardianEnemigos.Pieza(c, PrimitiveType.Capsule, new Vector3(0.7f, 1.6f, 1f), new Vector3(0.25f, 0.4f, 0.25f), botella, "Botella", new Vector3(30, 0, 60));
        GuardianEnemigos.Pieza(c, PrimitiveType.Cube, new Vector3(-0.8f, 1.8f, 0.8f), new Vector3(0.6f, 0.5f, 0.1f), carton, "Carton", new Vector3(10, 30, 15));
        GuardianEnemigos.Pieza(c, PrimitiveType.Cylinder, new Vector3(0.2f, 0.9f, 1.1f), new Vector3(0.2f, 0.18f, 0.2f), lata, "LataPanza", new Vector3(90, 0, 20));
        // Brazos: hombro (pivote) + antebrazo + puño.
        Transform bi = GuardianEnemigos.Pivote(c, new Vector3(-1.3f, 1.9f, 0), "BrazoI");
        Transform bd = GuardianEnemigos.Pivote(c, new Vector3(1.3f, 1.9f, 0), "BrazoD");
        foreach (Transform b in new[] { bi, bd })
        {
            GuardianEnemigos.Pieza(b, PrimitiveType.Capsule, new Vector3(0, -0.7f, 0), new Vector3(0.6f, 0.8f, 0.6f), bolsa2, "Brazo");
            GuardianEnemigos.Pieza(b, PrimitiveType.Sphere, new Vector3(0, -1.5f, 0.05f), new Vector3(0.75f, 0.65f, 0.75f), bolsa, "Puno");
        }
        // Piernas cortas (dan peso al caminar).
        GuardianEnemigos.Pieza(c, PrimitiveType.Capsule, new Vector3(-0.6f, 0.2f, 0), new Vector3(0.7f, 0.35f, 0.7f), bolsa2, "PiernaI");
        GuardianEnemigos.Pieza(c, PrimitiveType.Capsule, new Vector3(0.6f, 0.2f, 0), new Vector3(0.7f, 0.35f, 0.7f), bolsa2, "PiernaD");

        // Vapor de furia (fase 2): apagado al inicio.
        GameObject gv = new GameObject("Vapor");
        gv.transform.SetParent(cab, false);
        gv.transform.localPosition = new Vector3(0, 0.9f, 0);
        ParticleSystem v = gv.AddComponent<ParticleSystem>();
        v.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = v.main; main.loop = true; main.startLifetime = 1.2f; main.startSpeed = 2.5f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.4f, 0.3f, 0.6f), new Color(0.9f, 0.9f, 0.9f, 0.5f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = v.emission; em.rateOverTime = 18f;
        var sh = v.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.3f; sh.rotation = new Vector3(-90f, 0f, 0f);
        var col = v.colorOverLifetime; col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                   new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        var vr = gv.GetComponent<ParticleSystemRenderer>();
        vr.sharedMaterial = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, false);
        vr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        g.transform.localScale = Vector3.one * 1.35f;

        JefeBasuron j = g.AddComponent<JefeBasuron>();
        j.brazoI = bi; j.brazoD = bd; j.visual = c; j.cabeza = cab; j.raiz = raiz; j.ojos = ojo; j.vapor = v;
        j.tamSombra = 4.2f;
        return g;
    }

    protected override void Start()
    {
        durAparicion = 0.01f;                     // la entrada es el "emerger", no el rebote
        base.Start();
        Vida = VidaMax;
        casa = transform.position;
        posAntes = transform.position;
        proxAtaque = Time.time + 7f;
        StartCoroutine(Emerger());
    }

    /// <summary>ENTRADA: sube del suelo temblando, con polvo y rugido.</summary>
    private IEnumerator Emerger()
    {
        float dur = 2.2f, t = 0f;
        if (raiz != null) raiz.localPosition = new Vector3(0f, -4.5f, 0f);
        GuardianAudio.EnPunto(GuardianAudio.Pitido(70f), transform.position, 0.7f, 0.6f, 0.7f, 60f);
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = GuardianEnemigos.EaseOutBack(t / dur);
            if (raiz != null) raiz.localPosition = new Vector3(Mathf.Sin(t * 60f) * 0.08f, Mathf.Lerp(-4.5f, 0f, k), 0f);
            if (Time.frameCount % 6 == 0) Polvo(transform.position + Random.insideUnitSphere * 2f, 4, 1.2f);
            GuardianCameraHUD.Sacudir(0.04f);
            yield return null;
        }
        if (raiz != null) raiz.localPosition = Vector3.zero;
        Emergio = true;
        Impulso(14f);
        GuardianParticulas.Anillo(transform.position, new Color(0.6f, 0.45f, 0.3f), 16f, 0.7f);
        Rugir();
    }

    private void Rugir()
    {
        GuardianCameraHUD.Sacudir(0.45f);
        GuardianAudio.EnPunto(GuardianAudio.Pitido(90f), transform.position, 0.8f, 0.5f, 0.6f, 70f);
        GuardianParticulas.Rafaga(cabeza != null ? cabeza.position + transform.forward : transform.position + Vector3.up * 3f,
            new Color(0.6f, 0.7f, 0.3f, 0.7f), new Color(0.3f, 0.35f, 0.2f, 0.5f), 18, 6f, 0.8f, 1f, -0.1f,
            GuardianParticulas.Tex.Suave, false, ParticleSystemShapeType.Cone, 0.3f);
        Destello(new Color(1f, 0.6f, 0.4f), 0.25f);
    }

    /// <summary>Un residuo bien segregado = un golpe al jefe.</summary>
    public void Danar(int n) { Danar(n, transform.position + transform.forward * 3f, TipoResiduo.Plastico); }

    public void Danar(int n, Vector3 desde, TipoResiduo tipo)
    {
        if (Muerto || !Emergio) return;
        Vida = Mathf.Max(0, Vida - n);
        tiempoTemblor = Time.time + 0.4f;

        // REACCIÓN AL GOLPE: flash blanco, hit-stop, se aplasta y recula.
        Destello(Color.white, 0.18f);
        Impulso(16f);
        recule = 1f;
        aturdido = 0.6f; telegrafo = 0f;                                     // interrumpe el ataque
        if (Vida > 0) GuardianEnemigos.HitStop(0.07f);
        GuardianCameraHUD.Sacudir(0.25f);
        // Rayo del aire limpio desde el contenedor al jefe.
        RayoLimpio(desde, transform.position + Vector3.up * 3.5f, Residuo.Tinte(tipo));
        // Le saltan pedazos de basura.
        GuardianParticulas.Rafaga(transform.position + Vector3.up * 3f, new Color(0.3f, 0.3f, 0.3f), Residuo.Tinte(tipo), 34, 7f, 1.1f, 0.45f, 1.2f, GuardianParticulas.Tex.Cuadro, false, ParticleSystemShapeType.Sphere, 1f, true);
        GuardianTextos.Mostrar(transform.position + Vector3.up * 5.5f, "−" + n, new Color(1f, 0.75f, 0.3f), 34);
        GuardianAudio.EnPunto(GuardianAudio.Pitido(180f), transform.position, 0.6f, 0.7f, 0.8f, 60f);

        if (Vida <= 0) { StartCoroutine(Morir()); return; }
        if (!Furioso && VidaNormalizada <= 0.5f) StartCoroutine(Enfurecer());
    }

    private void RayoLimpio(Vector3 a, Vector3 b, Color c)
    {
        GameObject g = new GameObject("VFX_RayoLimpio");
        LineRenderer lr = g.AddComponent<LineRenderer>();
        lr.positionCount = 12;
        for (int i = 0; i < 12; i++)
        {
            float t = i / 11f;
            Vector3 p = Vector3.Lerp(a + Vector3.up * 1.5f, b, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 4f;
            if (i > 0 && i < 11) p += Random.insideUnitSphere * 0.35f;
            lr.SetPosition(i, p);
        }
        lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.5f, 0.5f), new Keyframe(1f, 0.25f));
        lr.material = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, true);
        Color cc = Color.Lerp(c, Color.white, 0.4f);
        lr.startColor = cc; lr.endColor = Color.white;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.AddComponent<DesvanecerLinea>();
    }

    /// <summary>FASE 2: ruge, se pone rojo, suelta vapor y ataca más rápido.</summary>
    private IEnumerator Enfurecer()
    {
        Furioso = true;
        aturdido = 1.4f;
        yield return new WaitForSeconds(0.5f);
        if (Muerto) yield break;
        Impulso(-14f);
        Rugir();
        if (vapor != null) vapor.Play();
        if (gm != null) gm.AvisoPublico("¡Salta la onda!", new Color(1f, 0.45f, 0.35f), 3.5f, "rey", "fuego", "saltar");
        proxAtaque = Time.time + 1.2f;
    }

    /// <summary>MUERTE: se infla temblando, cámara lenta y estalla en reciclables.</summary>
    private IEnumerator Morir()
    {
        Muerto = true;
        MuertoDesde = Time.unscaledTime;
        GuardianLogros.Sumar("rey");
        GuardianReacciones.Celebrar(transform.position);
        if (vapor != null) vapor.Stop();
        GuardianEnemigos.HitStop(1.1f, 0.3f);
        float t = 0f;
        while (t < 1.1f)
        {
            t += Time.unscaledDeltaTime;
            float k = t / 1.1f;
            squashObjetivo = -0.35f * k;
            if (raiz != null) raiz.localPosition = Random.insideUnitSphere * 0.15f * k;
            if (Time.frameCount % 4 == 0) Destello(Color.Lerp(Color.white, new Color(0.6f, 1f, 0.5f), k), 0.06f);
            GuardianCameraHUD.Sacudir(0.05f + k * 0.08f);
            yield return null;
        }
        GuardianCameraHUD.Sacudir(0.7f);
        GuardianIluminacion.Destello(new Color(0.7f, 1f, 0.8f), 0.6f);
        Vector3 centro = transform.position + Vector3.up * 3f;
        for (int i = 0; i < 5; i++)
            GuardianParticulas.FuegoArtificial(centro + Vector3.up * (1f + i * 0.6f) + Random.insideUnitSphere * 3f, Residuo.Tinte(Residuo.Desde(i)));
        GuardianParticulas.Humo(transform.position + Vector3.up * 2f, new Color(0.3f, 0.3f, 0.3f, 0.8f), 40, 3f);
        GuardianParticulas.Anillo(transform.position, new Color(0.7f, 1f, 0.8f), 20f, 0.9f);
        // Estalla en residuos reciclables de los 5 colores (con física) que luego se desvanecen.
        for (int i = 0; i < 15; i++)
        {
            TipoResiduo tt = Residuo.Desde(i % Residuo.TIPOS);
            GameObject r = GameObject.CreatePrimitive(i % 3 == 0 ? PrimitiveType.Cylinder : i % 3 == 1 ? PrimitiveType.Cube : PrimitiveType.Sphere);
            r.name = "Reciclable_" + tt;
            r.transform.position = centro + Random.insideUnitSphere;
            r.transform.localScale = Vector3.one * Random.Range(0.35f, 0.6f);
            r.GetComponent<Renderer>().sharedMaterial = GuardianEnemigos.Mat(Residuo.Tinte(tt), true);
            Rigidbody rb = r.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.linearVelocity = (Random.insideUnitSphere + Vector3.up * 1.6f).normalized * Random.Range(6f, 11f);
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            r.AddComponent<DesvanecerObjeto>().vida = 4f;
        }
        GuardianAudio.EnPantalla(GuardianAudio.Ganaste, 0.7f);
        if (gm != null)
        {
            gm.SumarPuntos(150, "¡Derrotaste al REY BASURÓN! +150", new Color(0.5f, 1f, 0.7f));
            gm.SumarContaminacion(-25f);
        }
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        if (sombra != null) sombra.gameObject.SetActive(false);
    }

    void Update()
    {
        if (Muerto || !Activo || !Emergio) return;

        gm.SumarContaminacion((Furioso ? 0.2f : 0.12f) * Time.deltaTime);

        float d = DistJugador;
        float velCaminar = Furioso ? 2.1f : 1.4f;
        bool camina = false;
        if (aturdido > 0f) aturdido -= Time.deltaTime;
        else if (telegrafo <= 0f && d > 5f && d < 40f && Vector3.Distance(transform.position, casa) < 14f)
        {
            Mover(jugador.position, velCaminar, 90f);
            camina = true;
        }
        else
        {
            Vector3 dd = jugador.position - transform.position; dd.y = 0f;
            if (dd.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dd), 120f * Time.deltaTime);
        }

        AnimarCuerpo(camina);

        // --- Ataques con TELEGRAFIADO ---
        if (telegrafo > 0f)
        {
            telegrafo -= Time.deltaTime;
            float k = 1f - telegrafo / durTelegrafo;
            if (ojos != null) { ojos.SetColor("_BaseColor", Color.red); ojos.SetColor("_EmissionColor", Color.red * (1f + k * 3f)); }
            squashObjetivo = ataque == Ataque.Pisoton || ataque == Ataque.Onda ? -0.18f * k : 0.1f * k;   // se estira hacia arriba antes de golpear
            if (Time.frameCount % 10 == 0) Destello(new Color(1f, 0.3f, 0.2f), 0.08f);
            if (telegrafo <= 0f) Atacar();
        }
        else if (aturdido <= 0f)
        {
            Color normal = Furioso ? new Color(1f, 0.25f, 0.15f) : new Color(0.7f, 1f, 0.2f);
            if (ojos != null) { ojos.SetColor("_BaseColor", normal); ojos.SetColor("_EmissionColor", normal * (1.3f + Mathf.Sin(Time.time * 6f) * 0.4f)); }
            squashObjetivo = 0f;

            if (Time.time > proxAtaque && d < 32f)
            {
                if (d < 4.5f) ataque = Ataque.Pisoton;
                else if (Furioso) ataque = Random.value < 0.5f ? Ataque.Lluvia : Ataque.Onda;
                else ataque = Ataque.Lanzar;
                durTelegrafo = ataque == Ataque.Lluvia ? 1.1f : ataque == Ataque.Onda ? 1f : 0.9f;
                telegrafo = durTelegrafo;
                float baseCd = ataque == Ataque.Pisoton ? 2.5f : Mathf.Lerp(2.4f, 4f, VidaNormalizada);
                proxAtaque = Time.time + durTelegrafo + baseCd * (Furioso ? 0.75f : 1f) / GameManager.FactorEnemigos;
                GuardianAudio.EnPunto(GuardianAudio.Pitido(ataque == Ataque.Pisoton ? 110f : 160f), transform.position, 0.6f, 0.8f, 0.9f, 50f);
                if (ataque == Ataque.Onda)
                    GuardianParticulas.Anillo(transform.position, new Color(0.5f, 1f, 0.2f), 6f, durTelegrafo);   // aviso en el suelo
                if (ataque == Ataque.Pisoton)
                    GuardianParticulas.Anillo(transform.position, new Color(1f, 0.25f, 0.15f), 10f, durTelegrafo); // radio del pisotón: ¡sal de ahí!
            }
        }
        PegarAlSuelo();
    }

    /// <summary>Respiración, pasos con peso, brazos con resorte (follow-through) y retroceso al ser golpeado.</summary>
    private void AnimarCuerpo(bool camina)
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 mov = transform.position - posAntes; mov.y = 0f;
        posAntes = transform.position;
        float vel = mov.magnitude / dt;

        if (camina) faseCaminar += dt * (Furioso ? 7f : 5f);
        float paso = Mathf.Sin(faseCaminar);
        // Paso pesado: al bajar el pie, polvo + temblor si el Guardián está cerca.
        if (camina && Mathf.Abs(paso) > 0.97f && Time.time > proxPaso)
        {
            proxPaso = Time.time + 0.3f;
            Impulso(5f);
            Polvo(transform.position + transform.right * (paso > 0 ? 0.8f : -0.8f), 5, 0.9f);
            if (jugador != null && DistJugador < 14f) GuardianCameraHUD.Sacudir(0.05f);
        }

        recule = Mathf.MoveTowards(recule, 0f, dt * 2.5f);
        if (raiz != null)
        {
            float balanceo = camina ? paso * 6f : Mathf.Sin(Time.time * 1.6f) * 2f;
            float inclinar = -recule * 18f + (camina ? 4f : 0f);
            raiz.localRotation = Quaternion.Euler(inclinar, 0f, balanceo);
        }
        if (telegrafo <= 0f && aturdido <= 0f && !camina)
            squashObjetivo = Mathf.Sin(Time.time * 2f) * 0.04f;                // respira

        // Cabeza: mira al Guardián con un poco de retraso.
        if (cabeza != null && jugador != null)
        {
            Vector3 local = transform.InverseTransformDirection(jugador.position - cabeza.position);
            float yawC = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -35f, 35f);
            float pitchC = telegrafo > 0f && (ataque == Ataque.Pisoton || ataque == Ataque.Onda) ? -15f : 5f;
            cabeza.localRotation = Quaternion.Slerp(cabeza.localRotation, Quaternion.Euler(pitchC, yawC, 0f), 6f * dt);
        }

        // Brazos: objetivo según la acción y un RESORTE que los hace pesar (overshoot).
        float objI, objD;
        if (telegrafo > 0f)
        {
            float k = 1f - telegrafo / durTelegrafo;
            switch (ataque)
            {
                case Ataque.Lanzar: objI = -15f; objD = Mathf.Lerp(0f, 160f, k); break;
                case Ataque.Lluvia: objI = -Mathf.Lerp(0f, 170f, k); objD = Mathf.Lerp(0f, 170f, k); break;
                default:            objI = -Mathf.Lerp(0f, 150f, k); objD = Mathf.Lerp(0f, 150f, k); break;   // pisotón / onda
            }
        }
        else if (camina) { objI = -10f + paso * 22f; objD = 10f + paso * 22f; }
        else { objI = -10f + Mathf.Sin(Time.time * 1.6f) * 6f; objD = 10f - Mathf.Sin(Time.time * 1.6f) * 6f; }

        Resorte(ref brazoIAng, ref brazoIVel, objI, dt);
        Resorte(ref brazoDAng, ref brazoDVel, objD, dt);
        if (brazoI != null) brazoI.localRotation = Quaternion.Euler(0f, 0f, brazoIAng);
        if (brazoD != null) brazoD.localRotation = Quaternion.Euler(0f, 0f, brazoDAng);
    }

    private static void Resorte(ref float x, ref float v, float obj, float dt)
    {
        v += (obj - x) * 90f * dt - v * 10f * dt;
        x += v * dt;
    }

    private void Atacar()
    {
        // Follow-through: los brazos bajan de golpe (el resorte hace el rebote).
        brazoIVel += 900f; brazoDVel -= 900f;
        Impulso(ataque == Ataque.Pisoton || ataque == Ataque.Onda ? 18f : 6f);

        switch (ataque)
        {
            case Ataque.Pisoton:
                GuardianParticulas.Anillo(transform.position, new Color(0.6f, 0.45f, 0.3f), 14f, 0.6f);
                GuardianParticulas.Rafaga(transform.position + Vector3.up * 0.3f, new Color(0.55f, 0.48f, 0.38f, 0.8f), new Color(0.4f, 0.35f, 0.3f, 0.6f),
                                          40, 8f, 1f, 1.2f, 0.2f, GuardianParticulas.Tex.Suave, false, ParticleSystemShapeType.Circle, 1.5f, false, -0.5f);
                GuardianCameraHUD.Sacudir(0.5f);
                if (DistJugador < 5f) { GolpearJugador(transform.position, 13f); proxAtaque += 1.5f; }
                break;

            case Ataque.Lanzar:
                LanzarA(Prediccion(0.6f));
                break;

            case Ataque.Lluvia:
                // Abanico de 3 bolsas: una donde estás, dos a los lados.
                Vector3 c = Prediccion(0.5f);
                Vector3 lado = Vector3.Cross(Vector3.up, (c - transform.position).normalized);
                LanzarA(c);
                LanzarA(c + lado * 3.5f);
                LanzarA(c - lado * 3.5f);
                GuardianCameraHUD.Sacudir(0.2f);
                break;

            case Ataque.Onda:
                GuardianCameraHUD.Sacudir(0.55f);
                GuardianParticulas.Rafaga(transform.position + Vector3.up * 0.3f, new Color(0.5f, 1f, 0.2f, 0.8f), new Color(0.2f, 0.5f, 0.05f, 0.6f),
                                          40, 9f, 0.9f, 0.9f, 0.1f, GuardianParticulas.Tex.Suave, true, ParticleSystemShapeType.Circle, 1.5f);
                OndaLixiviado.Crear(transform.position, 22f, 8f);
                break;
        }
    }

    private Vector3 Prediccion(float seg)
    {
        Vector3 destino = jugador.position;
        CharacterController cc = jugador.GetComponent<CharacterController>();
        if (cc != null) destino += new Vector3(cc.velocity.x, 0f, cc.velocity.z) * seg;
        return destino;
    }

    private void LanzarA(Vector3 p)
    {
        Vector3 mano = brazoD != null ? brazoD.position + Vector3.up * 1.5f : transform.position + Vector3.up * 3.6f + transform.right * 1.6f;
        ProyectilBasura.Lanzar(mano, GuardianEnemigos.Suelo(p));
    }

    public static void GolpearJugador(Vector3 desde, float empuje)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || Time.time - GuardianEnemigos.ultimoGolpe < 2.5f) return;   // 2.5 s de invulnerabilidad tras un golpe
        if (gm.TieneEscudo)
        {
            // El escudo del poder rebota el golpe.
            GuardianEnemigos.ultimoGolpe = Time.time - 1.5f;
            GameObject pjE = GameObject.FindGameObjectWithTag("Player");
            if (pjE != null) GuardianParticulas.Anillo(pjE.transform.position, new Color(0.4f, 0.7f, 1f), 5f, 0.4f);
            return;
        }
        GuardianEnemigos.ultimoGolpe = Time.time;
        gm.PerderVida();
        GuardianEventos.AvisarGolpe(desde);
        GuardianEnemigos.HitStop(0.08f);
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        PlayerController pc = pj != null ? pj.GetComponent<PlayerController>() : null;
        if (pc != null) { Vector3 d = pj.transform.position - desde; d.y = 0f; pc.Empujar(d.normalized, empuje); }
    }
}

/// <summary>
/// ONDA DE LIXIVIADO (fase 2 del jefe): anillo verde que crece por el suelo.
/// Si te alcanza con los pies en el piso te golpea → hay que SALTARLA.
/// </summary>
public class OndaLixiviado : MonoBehaviour
{
    private float radio = 1f, radioMax, vel;
    private LineRenderer lr, lrBrillo;
    private bool yaGolpeo;
    private Transform jugador;
    private PlayerController pc;
    private const int N = 64;

    public static void Crear(Vector3 centro, float radioMax, float vel)
    {
        GameObject g = new GameObject("Onda_Lixiviado");
        g.transform.position = centro + Vector3.up * 0.25f;
        OndaLixiviado o = g.AddComponent<OndaLixiviado>();
        o.radioMax = radioMax; o.vel = vel;
        o.lr = o.Linea(g.transform, 0.9f, new Color(0.35f, 0.85f, 0.1f, 0.95f), false);
        o.lrBrillo = o.Linea(g.transform, 1.8f, new Color(0.6f, 1f, 0.3f, 0.5f), true);
    }

    private LineRenderer Linea(Transform padre, float ancho, Color c, bool aditivo)
    {
        GameObject g = new GameObject(aditivo ? "Brillo" : "Anillo");
        g.transform.SetParent(padre, false);
        LineRenderer l = g.AddComponent<LineRenderer>();
        l.loop = true;
        l.positionCount = N;
        l.useWorldSpace = true;
        l.widthMultiplier = ancho;
        l.material = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, aditivo);
        l.startColor = c; l.endColor = c;
        l.alignment = LineAlignment.TransformZ;
        g.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return l;
    }

    void Start()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) { jugador = pj.transform; pc = pj.GetComponent<PlayerController>(); }
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.estado != GameManager.Estado.Jugando) { Destroy(gameObject); return; }
        radio += vel * Time.deltaTime;
        float a = Mathf.Clamp01((radioMax - radio) / 4f);
        Vector3 c = transform.position;
        for (int i = 0; i < N; i++)
        {
            float ang = i * Mathf.PI * 2f / N;
            float ond = Mathf.Sin(ang * 6f + Time.time * 8f) * 0.15f;
            Vector3 p = c + new Vector3(Mathf.Cos(ang) * (radio + ond), Mathf.Sin(ang * 5f + Time.time * 10f) * 0.12f, Mathf.Sin(ang) * (radio + ond));
            lr.SetPosition(i, p);
            lrBrillo.SetPosition(i, p);
        }
        Color c1 = new Color(0.35f, 0.85f, 0.1f, 0.95f * a), c2 = new Color(0.6f, 1f, 0.3f, 0.5f * a);
        lr.startColor = lr.endColor = c1;
        lrBrillo.startColor = lrBrillo.endColor = c2;
        if (Time.frameCount % 3 == 0)
        {
            float ang = Random.value * Mathf.PI * 2f;
            GuardianParticulas.Rafaga(c + new Vector3(Mathf.Cos(ang) * radio, 0f, Mathf.Sin(ang) * radio), new Color(0.5f, 1f, 0.2f, 0.8f), new Color(0.3f, 0.6f, 0.1f, 0.6f),
                3, 2f, 0.4f, 0.3f, 0.5f, GuardianParticulas.Tex.Suave, true, ParticleSystemShapeType.Sphere, 0.2f);
        }

        if (!yaGolpeo && jugador != null)
        {
            Vector3 d = jugador.position - c; d.y = 0f;
            if (Mathf.Abs(d.magnitude - radio) < 0.7f)
            {
                if (pc != null && pc.EnElAire)
                {
                    yaGolpeo = true;                                          // ¡lo saltó!
                    GuardianTextos.Mostrar(jugador.position + Vector3.up * 2.4f, "¡Salto!", new Color(0.6f, 1f, 0.7f), 26);
                }
                else
                {
                    yaGolpeo = true;
                    JefeBasuron.GolpearJugador(c, 10f);
                    if (gm != null) gm.SumarContaminacion(2f);
                }
            }
        }
        if (radio >= radioMax) Destroy(gameObject);
    }
}

/// <summary>Bolsa de basura (o globo tóxico) lanzado en arco. La marca del suelo se LLENA hasta el impacto.</summary>
public class ProyectilBasura : MonoBehaviour
{
    private Vector3 a, b;
    private float t, dur = 1.25f, altura = 5f;
    private bool toxico;
    private Transform marca, relleno;

    public static event System.Action<Vector3> AlCaerBolsa;
    public static void Lanzar(Vector3 desde, Vector3 hasta) { Lanzar(desde, hasta, false); }

    public static void Lanzar(Vector3 desde, Vector3 hasta, bool esToxico)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = esToxico ? "Proyectil_Toxico" : "Proyectil_Bolsa";
        Destroy(g.GetComponent<Collider>());
        g.transform.position = desde;
        g.transform.localScale = esToxico ? Vector3.one * 0.7f : new Vector3(0.8f, 0.7f, 0.8f);
        g.GetComponent<Renderer>().sharedMaterial = esToxico
            ? GuardianEnemigos.Mat(new Color(0.45f, 0.95f, 0.15f), true)
            : GuardianEnemigos.Mat(new Color(0.07f, 0.07f, 0.08f), false, 0.8f);
        if (!esToxico)
        {
            // Nudo de la bolsa: se lee como bolsa y no como bola.
            Transform nudo = GuardianEnemigos.Pieza(g.transform, PrimitiveType.Sphere, new Vector3(0, 0.55f, 0), new Vector3(0.35f, 0.45f, 0.35f),
                                                    GuardianEnemigos.Mat(new Color(0.07f, 0.07f, 0.08f), false, 0.8f), "Nudo");
        }
        // Estela
        TrailRenderer tr = g.AddComponent<TrailRenderer>();
        tr.time = 0.35f;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, esToxico ? 0.6f : 0.7f), new Keyframe(1f, 0f));
        tr.material = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, esToxico);
        Color ct = esToxico ? new Color(0.5f, 1f, 0.2f, 0.8f) : new Color(0.25f, 0.25f, 0.25f, 0.6f);
        tr.startColor = ct; tr.endColor = new Color(ct.r, ct.g, ct.b, 0f);
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ProyectilBasura p = g.AddComponent<ProyectilBasura>();
        p.a = desde; p.b = hasta; p.toxico = esToxico;
        if (esToxico) { p.dur = 1.0f; p.altura = 3.5f; }

        // Marca de impacto: aro exterior fijo + disco interior que se LLENA (cuenta regresiva visual).
        Color cm = esToxico ? new Color(0.5f, 1f, 0.2f, 0.9f) : new Color(1f, 0.2f, 0.12f, 0.9f);
        p.marca = GuardianEnemigos.Disco(null, Vector3.zero, 3.2f, GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Anillo, true, cm), "Marca_Impacto");
        p.marca.position = hasta + Vector3.up * 0.06f;
        p.relleno = GuardianEnemigos.Disco(null, Vector3.zero, 0.1f,
            GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Suave, false, new Color(cm.r, cm.g, cm.b, 0.45f)), "Marca_Relleno");
        p.relleno.position = hasta + Vector3.up * 0.05f;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.estado != GameManager.Estado.Jugando) { Limpiar(); return; }
        t += Time.deltaTime / dur;
        Vector3 p = Vector3.Lerp(a, b, t);
        p.y += Mathf.Sin(t * Mathf.PI) * altura;
        transform.position = p;
        transform.Rotate(300f * Time.deltaTime, 200f * Time.deltaTime, 0f);
        // Se estira en la dirección del movimiento (stretch) cerca del final.
        float st = 1f + Mathf.Clamp01(t * 2f - 1f) * 0.35f;
        transform.localScale = (toxico ? Vector3.one * 0.7f : new Vector3(0.8f, 0.7f, 0.8f)) * 1f;
        transform.localScale = new Vector3(transform.localScale.x / Mathf.Sqrt(st), transform.localScale.y * st, transform.localScale.z / Mathf.Sqrt(st));

        if (marca != null)
        {
            float lat = 1f + Mathf.Sin(Time.time * (10f + t * 20f)) * 0.06f;
            marca.localScale = new Vector3(3.2f * lat, 3.2f * lat, 1f);
        }
        if (relleno != null)
        {
            float s = Mathf.Lerp(0.1f, 3.0f, t);
            relleno.localScale = new Vector3(s, s, 1f);
        }
        if (t >= 1f) Impactar(gm);
    }

    private void Impactar(GameManager gm)
    {
        if (toxico)
        {
            GuardianParticulas.Rafaga(b + Vector3.up * 0.3f, new Color(0.5f, 1f, 0.2f), new Color(0.2f, 0.5f, 0.05f), 24, 5f, 0.7f, 0.35f, 1f,
                                      GuardianParticulas.Tex.Suave, true, ParticleSystemShapeType.Hemisphere, 0.3f);
            CharcoToxico.Crear(b);
            GuardianAudio.EnPunto(GuardianAudio.Pitido(260f), b, 0.4f, 0.5f, 0.6f, 25f);
        }
        else
        {
            GuardianParticulas.Rafaga(b + Vector3.up * 0.3f, new Color(0.15f, 0.15f, 0.15f), new Color(0.5f, 0.45f, 0.3f), 30, 6f, 0.9f, 0.35f, 1.2f,
                                      GuardianParticulas.Tex.Cuadro, false, ParticleSystemShapeType.Hemisphere, 0.3f, true);
            GuardianParticulas.Anillo(b, new Color(0.9f, 0.3f, 0.2f), 4f, 0.4f);
            GuardianAudio.EnPunto(GuardianAudio.Error, b, 0.5f, 0.7f, 0.8f, 30f);
            // Mancha de basura que queda unos segundos en el piso.
            Transform mancha = GuardianEnemigos.Disco(null, Vector3.zero, 2.4f,
                GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Suave, false, new Color(0.12f, 0.1f, 0.08f, 0.75f)), "Mancha_Basura");
            mancha.position = b + Vector3.up * 0.04f;
            mancha.gameObject.AddComponent<DesvanecerObjeto>().vida = 3.5f;
            GuardianCameraHUD.Sacudir(0.12f);
        }
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null)
        {
            Vector3 d = pj.transform.position - b; d.y = 0f;
            if (d.magnitude < 1.9f)
            {
                if (toxico) { if (gm != null) gm.SumarContaminacion(2f); }
                else JefeBasuron.GolpearJugador(b, 8f);
            }
        }
        if (gm != null && !toxico) gm.SumarContaminacion(1f);
        if (!toxico) AlCaerBolsa?.Invoke(b);     // la bolsa revienta y deja residuos que se pueden recoger
        Limpiar();
    }

    private void Limpiar()
    {
        if (marca != null) Destroy(marca.gameObject);
        if (relleno != null) Destroy(relleno.gameObject);
        Destroy(gameObject);
    }
}

/// <summary>Achica y destruye un objeto al final de su vida (restos, manchas).</summary>
public class DesvanecerObjeto : MonoBehaviour
{
    public float vida = 3f;
    private float t0;
    private Vector3 esc0;
    void Start() { t0 = Time.time; esc0 = transform.localScale; }
    void Update()
    {
        float e = Time.time - t0;
        if (e > vida - 0.6f) transform.localScale = esc0 * Mathf.Clamp01((vida - e) / 0.6f);
        if (e > vida) Destroy(gameObject);
    }
}

/// <summary>Línea (rayo) que se adelgaza y desaparece.</summary>
public class DesvanecerLinea : MonoBehaviour
{
    private LineRenderer lr;
    private float t0, w0;
    void Start() { lr = GetComponent<LineRenderer>(); t0 = Time.time; w0 = lr != null ? lr.widthMultiplier : 1f; }
    void Update()
    {
        float k = 1f - (Time.time - t0) / 0.45f;
        if (lr != null) lr.widthMultiplier = w0 * Mathf.Max(0f, k);
        if (k <= 0f) Destroy(gameObject);
    }
}
