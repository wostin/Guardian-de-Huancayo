using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - PODERES (power-ups).
///
/// En cada zona aparecen 3 poderes flotando sobre la vereda (giran, laten y
/// tienen un haz de luz para verlos de lejos). Al tocarlos:
///   ZAPATILLAS  → corres 60 % más rápido durante 8 s.
///   IMÁN        → los residuos cercanos vuelan solos a tu mochila (10 s).
///   ESCUDO      → ni carros ni enemigos te quitan vida (10 s).
///   RELOJ +20   → 20 segundos más en el nivel.
/// Al recogerlos reaparecen en otro lugar a los 25 s. El HUD muestra los
/// poderes activos con su tiempo restante (icono + barra circular).
/// </summary>
public class GuardianPoderes : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianPoderes>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianPoderes").AddComponent<GuardianPoderes>();
    }

    public enum Tipo { Velocidad, Iman, Escudo, Tiempo }
    public static readonly string[] ICONO = { "p_velocidad", "p_iman", "p_escudo", "p_tiempo" };
    public static readonly float[] DURACION = { 8f, 10f, 10f, 0f };
    private static readonly Color[] COLOR = {
        new Color(1f, 0.55f, 0.25f), new Color(1f, 0.3f, 0.3f), new Color(0.35f, 0.65f, 1f), new Color(0.45f, 1f, 0.55f) };

    public static GuardianPoderes Instancia { get; private set; }
    private readonly float[] activoHasta = new float[4];
    public float Restante(Tipo t) => Mathf.Max(0f, activoHasta[(int)t] - Time.time);
    public bool Activo(Tipo t) => Time.time < activoHasta[(int)t];

    private Transform jugador;
    private PlayerController pc;
    private string clave = "";
    private float tiempoAntes;
    private readonly List<GameObject> recogibles = new List<GameObject>();
    private readonly List<Vector3> lugares = new List<Vector3>();
    private Texture2D blanco;
    private GameObject auraEscudo;

    void Awake() { Instancia = this; }

    void Start()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) { jugador = pj.transform; pc = pj.GetComponent<PlayerController>(); }
        blanco = new Texture2D(1, 1); blanco.SetPixel(0, 0, Color.white); blanco.Apply();
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || jugador == null) return;

        if (gm.estado == GameManager.Estado.Jugando)
        {
            string k = gm.partidaId + "_" + gm.nivel + "_" + gm.zonaActual + "_" + gm.modoRecorrido;
            if (k != clave) { clave = k; Generar(gm); }
        }
        else if (gm.estado == GameManager.Estado.Menu && clave != "") { clave = ""; Limpiar(); }

        if (gm.estado != GameManager.Estado.Jugando || gm.pausado) return;

        // Efectos activos.
        if (Activo(Tipo.Velocidad) && pc != null) pc.multVelocidad = Mathf.Max(pc.multVelocidad, 1.6f);
        if (Activo(Tipo.Iman)) Atraer(gm);
        if (Activo(Tipo.Escudo))
        {
            if (auraEscudo == null) CrearAura();
            auraEscudo.SetActive(true);
            float r = 2.6f + Mathf.Sin(Time.time * 6f) * 0.08f;
            auraEscudo.transform.position = jugador.position + Vector3.up * 1f;
            auraEscudo.transform.localScale = new Vector3(r, r * 1.1f, r);
            auraEscudo.transform.Rotate(0f, 90f * Time.deltaTime, 0f);
        }
        else if (auraEscudo != null) auraEscudo.SetActive(false);

        // Recoger por cercanía.
        for (int i = recogibles.Count - 1; i >= 0; i--)
        {
            GameObject g = recogibles[i];
            if (g == null || !g.activeSelf) continue;
            Vector3 d = g.transform.position - jugador.position; d.y = 0f;
            if (d.magnitude < 1.5f) Recoger(gm, g);
        }
    }

    // ------------------------------------------------------------ generación

    private void Limpiar()
    {
        foreach (GameObject g in recogibles) if (g != null) Destroy(g);
        recogibles.Clear();
        for (int i = 0; i < activoHasta.Length; i++) activoHasta[i] = 0f;
    }

    private void Generar(GameManager gm)
    {
        Limpiar();
        if (gm.modoRecorrido) return;
        lugares.Clear();
        foreach (TrashItem t in FindObjectsByType<TrashItem>(FindObjectsSortMode.None))
            if (t != null && t.zona == gm.zonaActual) lugares.Add(t.transform.position);
        if (lugares.Count == 0) return;

        // Uno de cada tipo; el escudo solo donde hay peligro (zonas con tráfico).
        List<Tipo> tipos = new List<Tipo> { Tipo.Velocidad, Tipo.Iman, Tipo.Tiempo };
        if (!gm.ZonaPeatonal) tipos.Add(Tipo.Escudo);
        for (int i = 0; i < tipos.Count; i++)
            recogibles.Add(Crear(tipos[i], Lugar(i * 3 + 1)));
    }

    private Vector3 Lugar(int semilla)
    {
        Vector3 p = lugares[(semilla * 7 + Random.Range(0, lugares.Count)) % lugares.Count];
        p += new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
        return GuardianEnemigos.Suelo(p);
    }

    private GameObject Crear(Tipo tipo, Vector3 pos)
    {
        GameObject g = new GameObject("Poder_" + tipo);
        g.transform.position = pos;
        g.AddComponent<PoderFlotante>().Configurar(tipo, COLOR[(int)tipo]);
        return g;
    }

    private void Recoger(GameManager gm, GameObject g)
    {
        PoderFlotante pf = g.GetComponent<PoderFlotante>();
        if (pf == null) return;
        Tipo t = pf.tipo;
        Color c = COLOR[(int)t];

        if (t == Tipo.Tiempo) { gm.SumarTiempo(20f); GuardianTextos.Mostrar(jugador.position + Vector3.up * 2.4f, "+20 s", c, 28); }
        else
        {
            activoHasta[(int)t] = Time.time + DURACION[(int)t];
            if (t == Tipo.Escudo) gm.ActivarEscudo(DURACION[(int)t]);
        }
        GuardianLogros.Sumar("poderes");
        GuardianParticulas.Rafaga(g.transform.position + Vector3.up, c, Color.white, 30, 6f, 0.8f, 0.4f, 0.2f, GuardianParticulas.Tex.Estrella, true, ParticleSystemShapeType.Sphere, 0.4f);
        GuardianParticulas.Anillo(jugador.position, c, 6f, 0.5f);
        GuardianAudio.EnPantalla(GuardianAudio.Bonus, 0.6f, 1.1f, 1.2f);
        GuardianCameraHUD.Sacudir(0.08f);
        string[] palabras = { "¡Velocidad!", "¡Imán!", "¡Escudo!", "+20 s" };
        gm.AvisoPublico(palabras[(int)t], c, 2.2f, ICONO[(int)t]);

        g.SetActive(false);
        StartCoroutine(Reaparecer(g));
    }

    private System.Collections.IEnumerator Reaparecer(GameObject g)
    {
        yield return new WaitForSeconds(25f);
        if (g == null || lugares.Count == 0) yield break;
        g.transform.position = Lugar(Random.Range(0, 99));
        PoderFlotante pf = g.GetComponent<PoderFlotante>();
        if (pf != null) pf.Reiniciar();
        g.SetActive(true);
    }

    // ------------------------------------------------------------ efectos

    /// <summary>Imán: atrae de a UNO (el residuo más cercano en 8 m), así ayuda sin hacer todo solo.</summary>
    private void Atraer(GameManager gm)
    {
        if (gm.cargaActual >= gm.capacidadCarga) return;
        TrashItem mejor = null; float md = 8f;
        foreach (TrashItem t in FindObjectsByType<TrashItem>(FindObjectsSortMode.None))
        {
            if (t == null || !t.gameObject.activeInHierarchy || t.zona != gm.zonaActual) continue;
            Collider col = t.GetComponentInChildren<Collider>();
            if (col != null && !col.enabled) continue;                 // ya está volando a la mochila
            float dist = Vector3.Distance(jugador.position, t.transform.position);
            if (dist < md) { md = dist; mejor = t; }
        }
        if (mejor == null) return;
        Vector3 d = jugador.position + Vector3.up * 0.8f - mejor.transform.position;
        if (d.magnitude < 1.3f)
        {
            if (gm.RecogerBasura(mejor.tipo))
            {
                GuardianFX.Efecto(mejor.transform.position, Residuo.Tinte(mejor.tipo), 660f);
                GuardianEventos.AvisarRecogio(mejor.transform.position, mejor.tipo);
                GuardianAnimaciones.RecogerResiduo(mejor.gameObject);
            }
            return;
        }
        mejor.transform.position += d.normalized * 7f * Time.deltaTime;
        mejor.transform.Rotate(0f, 400f * Time.deltaTime, 0f);
        if (Time.frameCount % 6 == 0)
            GuardianParticulas.Rafaga(mejor.transform.position, new Color(1f, 0.4f, 0.4f), Color.white, 2, 1f, 0.4f, 0.2f, 0f,
                GuardianParticulas.Tex.Estrella, true, ParticleSystemShapeType.Sphere, 0.2f);
    }

    private void CrearAura()
    {
        auraEscudo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        auraEscudo.name = "AuraEscudo";
        Destroy(auraEscudo.GetComponent<Collider>());
        Renderer r = auraEscudo.GetComponent<Renderer>();
        r.sharedMaterial = GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Anillo, true, new Color(0.4f, 0.7f, 1f, 0.55f));
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------ HUD

    /// <summary>Poderes activos: icono con aro que se vacía, abajo a la izquierda del panel.</summary>
    void OnGUI()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.estado != GameManager.Estado.Jugando || gm.pausado) return;
        float esc = Mathf.Clamp(Mathf.Min(Screen.height / 800f, Screen.width / 1360f), 0.7f, 2.4f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(esc, esc, 1f));
        float x = 20f, y = 228f;
        for (int i = 0; i < 3; i++)
        {
            Tipo t = (Tipo)i;
            if (!Activo(t)) continue;
            float f = Restante(t) / DURACION[i];
            Color c = COLOR[i];
            Color a0 = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(x, y, 52, 52), blanco);
            // Aro de puntos que se va vaciando.
            for (int k = 0; k < 20; k++)
            {
                float ang = k / 20f * Mathf.PI * 2f - Mathf.PI / 2f;
                GUI.color = k / 20f < f ? c : new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(new Rect(x + 26 + Mathf.Cos(ang) * 22f - 2f, y + 26 + Mathf.Sin(ang) * 22f - 2f, 4f, 4f), blanco);
            }
            GUI.color = a0;
            bool parpadea = Restante(t) < 2f && Mathf.Repeat(Time.time * 6f, 1f) < 0.5f;
            if (!parpadea) GuardianIconos.Dibujar(new Rect(x + 11, y + 11, 30, 30), ICONO[i]);
            x += 58f;
        }
    }
}

/// <summary>Un poder flotando: gira, sube y baja, late, con haz de luz y destellos.</summary>
public class PoderFlotante : MonoBehaviour
{
    public GuardianPoderes.Tipo tipo;
    private Transform icono, haz, base_;
    private Color color;
    private float nacio;

    public void Configurar(GuardianPoderes.Tipo t, Color c)
    {
        tipo = t; color = c;
        // Icono como "carta" doble cara que gira.
        icono = new GameObject("Icono").transform;
        icono.SetParent(transform, false);
        Texture2D tex = GuardianIconos.Get(GuardianPoderes.ICONO[(int)t]);
        for (int cara = 0; cara < 2; cara++)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(icono, false);
            q.transform.localRotation = Quaternion.Euler(0f, cara * 180f, 0f);
            Material m = new Material(GuardianParticulas.Material(GuardianParticulas.Tex.Suave, false));
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            Renderer r = q.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        icono.localScale = Vector3.one * 1.3f;

        // Disco brillante en el suelo + haz vertical.
        base_ = GuardianEnemigos.Disco(transform, Vector3.up * 0.05f, 2.2f,
            GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Anillo, true, new Color(c.r, c.g, c.b, 0.9f)), "Base");
        GameObject h = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(h.GetComponent<Collider>());
        h.name = "Haz";
        h.transform.SetParent(transform, false);
        h.transform.localPosition = Vector3.up * 4f;
        h.transform.localScale = new Vector3(0.5f, 4f, 0.5f);
        Renderer hr = h.GetComponent<Renderer>();
        hr.sharedMaterial = GuardianEnemigos.MatVFX(GuardianParticulas.Tex.Suave, true, new Color(c.r, c.g, c.b, 0.25f));
        hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        haz = h.transform;

        Light l = new GameObject("Luz").AddComponent<Light>();
        l.transform.SetParent(transform, false);
        l.transform.localPosition = Vector3.up * 1.5f;
        l.type = LightType.Point; l.color = c; l.range = 5f; l.intensity = 2f; l.shadows = LightShadows.None;
        Reiniciar();
    }

    public void Reiniciar() { nacio = Time.time; }

    void Update()
    {
        float ap = GuardianEnemigos.EaseOutBack((Time.time - nacio) / 0.5f);
        if (icono != null)
        {
            icono.localPosition = Vector3.up * (1.5f + Mathf.Sin(Time.time * 2.5f) * 0.25f);
            // Mira siempre a la cámara (desde la vista aérea un cartel vertical no se veía)
            // y se balancea un poco para que se note que es algo "vivo".
            Camera cam = Camera.main;
            if (cam != null)
                icono.rotation = Quaternion.LookRotation(icono.position - cam.transform.position)
                               * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 3f) * 12f);
            icono.localScale = Vector3.one * 1.3f * ap * (1f + Mathf.Sin(Time.time * 5f) * 0.05f);
        }
        if (base_ != null)
        {
            float s = 2.2f * ap * (1f + Mathf.Sin(Time.time * 3f) * 0.1f);
            base_.localScale = new Vector3(s, s, 1f);
        }
        if (haz != null) haz.localScale = new Vector3(0.5f * ap, 4f, 0.5f * ap);
        if (Time.frameCount % 20 == 0)
            GuardianParticulas.Rafaga(transform.position + Vector3.up * 1.5f, color, Color.white, 2, 1.2f, 0.7f, 0.18f, -0.3f,
                GuardianParticulas.Tex.Estrella, true, ParticleSystemShapeType.Sphere, 0.6f);
    }
}
