using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Guardián de Huancayo - MEJORAS DE JUEGO (se agrega solo al iniciar).
///
///  GAMEPLAY
///   · Cadena: depositar bien antes de 20 s del depósito anterior suma una cadena
///     con bonus creciente. Un error o dejar vaciar la barra la corta.
///   · Mochila pesada: cada residuo cargado te hace 5 % más lento; entregar la
///     mochila llena de un solo tipo da +50 % de puntos (riesgo y recompensa).
///   · Basura que se pudre: un orgánico que pasa 60 s en el suelo atrae moscas y
///     ensucia más la ciudad.
///  EDUCACIÓN
///   · Pregunta rápida cada 5 depósitos (8 s, cámara lenta). Acierto = +10 s.
///   · Aprendizaje adaptativo: las preguntas salen más del tipo en que fallas.
///   · Feedback: al tercer error con un mismo tipo te dice a qué tacho va y por qué.
///   · Pre-test y post-test de 5 preguntas (antes de la primera partida y al
///     completar la ciudad). Se guardan en resultados.csv para medir el aprendizaje.
///  PROGRESIÓN Y RETENCIÓN
///   · Reputación ambiental por zona: sube con aciertos, baja con errores. Con
///     reputación alta los vecinos ensucian menos.
///   · 3 misiones diarias (iguales para todos ese día).
///   · Medallas bronce/plata/oro por zona.
///  AUDIO
///   · Pájaros con la ciudad limpia y moscas cuando se ensucia.
///  MÓVIL
///   · 30 FPS en celular y menos cuadros en el menú (ahorro de batería).
/// </summary>
public class GuardianMejoras : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (FindAnyObjectByType<GuardianMejoras>() != null) return;
        GameObject go = new GameObject("GuardianMejoras");
        DontDestroyOnLoad(go);
        go.AddComponent<GuardianMejoras>();
    }

    private const int TIPOS = 5;
    private GameManager gm;
    private PlayerController pc;

    // ---------------- Cadena ----------------
    private const float VENTANA = 20f;
    private int cadena;
    private float ultimoDeposito = -100f;

    // ---------------- Aprendizaje ----------------
    private readonly int[] errores = new int[TIPOS];
    private readonly int[] erroresSeguidos = new int[TIPOS];
    private int depositosDesdePregunta;

    // ---------------- Preguntas ----------------
    private class Pregunta { public string objeto; public TipoResiduo correcta; public TipoResiduo[] opciones; }
    private Pregunta actual;
    private float preguntaHasta;
    private bool preguntaConTiempo;
    private string respuestaTexto = "";
    private float respuestaHasta;
    private Color respuestaColor;

    private enum Test { Ninguno, Pre, Post }
    private Test test = Test.Ninguno;
    private int testIndice, testBuenas;
    private readonly List<Pregunta> testPreguntas = new List<Pregunta>();

    private static readonly string[][] OBJETOS = {
        new[] { "Botella de gaseosa", "Táper de plástico", "Bolsa de plástico limpia", "Envase de yogur enjuagado" },
        new[] { "Frasco de mermelada", "Botella de vidrio", "Frasco de café vacío" },
        new[] { "Caja de cartón", "Periódico", "Cuaderno usado", "Caja de cereal" },
        new[] { "Lata de atún enjuagada", "Lata de gaseosa", "Chapitas de botella" },
        new[] { "Cáscara de plátano", "Restos de papa y verduras", "Cáscara de huevo", "Hojas secas" },
    };

    // ---------------- Reputación ----------------
    private readonly Dictionary<Ensuciador, Vector2> baseEnsuciador = new Dictionary<Ensuciador, Vector2>();
    private float relojEnsuciadores;

    // ---------------- Misiones diarias ----------------
    private struct Mision { public string texto; public int meta; public int clase; public TipoResiduo tipo; }
    private Mision[] misiones;
    private int[] progreso;
    private string hoy;
    private float mostrarMisionesHasta;

    // ---------------- Basura que se pudre ----------------
    private readonly Dictionary<TrashItem, float> edad = new Dictionary<TrashItem, float>();
    private readonly Dictionary<TrashItem, ParticleSystem> moscas = new Dictionary<TrashItem, ParticleSystem>();
    private TrashItem[] residuos = new TrashItem[0];
    private float relojBusqueda;
    private Material matParticula;
    private float proximoAvisoPodrido;
    private float cartelHasta;
    private ParticleSystem confeti;

    // ---------------- Audio ----------------
    private AudioSource srcPajaros, srcMoscas;

    // ---------------- Estado ----------------
    private GameManager.Estado estadoAnterior = GameManager.Estado.Menu;
    private string medallaTexto = "";
    private int ultimaPartida = -1;

    // ---- Acceso para las pruebas automáticas (GuardianPruebas) ----
    public static GuardianMejoras Instancia { get; private set; }
    public static int DeudaRio => deudaRio;
    public static bool ModoPrueba;       // la prueba automática no debe abrir la prueba final
    public int CuantosSucios => sucios.Count;
    public int CuantosDelRio { get { int n = 0; foreach (TrashItem t in delRio) if (t != null && t.gameObject.activeInHierarchy) n++; return n; } }
    public int CuantosDelJefe { get { int n = 0; foreach (TrashItem t in delJefe) if (t != null && t.gameObject.activeInHierarchy) n++; return n; } }
    public bool VictoriaMostrada => victoriaPedida;
    public TrashItem PrimerSucio() { foreach (TrashItem t in sucios) if (t != null && t.gameObject.activeInHierarchy) return t; return null; }
    private float medallaHasta;

    void OnEnable()
    {
        GuardianEventos.Deposito += AlDepositar;
        GuardianEventos.Error += AlError;
        GuardianEventos.FinNivel += AlTerminar;
        Ensuciador.Convencio += AlConvencer;
        ProyectilBasura.AlCaerBolsa += AlCaerBolsa;
    }

    void OnDisable()
    {
        GuardianEventos.Deposito -= AlDepositar;
        GuardianEventos.Error -= AlError;
        GuardianEventos.FinNivel -= AlTerminar;
        Ensuciador.Convencio -= AlConvencer;
        ProyectilBasura.AlCaerBolsa -= AlCaerBolsa;
    }

    void Start()
    {
        Instancia = this;
        if (Application.isMobilePlatform) Application.targetFrameRate = 30;
        PrepararMisiones();

        RecolorearVidrio();
        srcPajaros = Fuente(Pajaros());
        srcMoscas = Fuente(Moscas());
        SonidoRio();
    }

    private AudioSource Fuente(AudioClip c)
    {
        AudioSource a = gameObject.AddComponent<AudioSource>();
        a.clip = c; a.loop = true; a.spatialBlend = 0f; a.volume = 0f; a.playOnAwake = false;
        a.Play();
        return a;
    }

    // =====================================================================
    //  EVENTOS DE JUEGO
    // =====================================================================
    private void AlDepositar(Vector3 p, TipoResiduo t, int n, int pts)
    {
        if (gm == null || gm.modoRecorrido) return;

        // Cadena con ventana de tiempo
        cadena = (Time.time - ultimoDeposito <= VENTANA) ? cadena + 1 : 1;
        ultimoDeposito = Time.time;
        if (cadena >= 2)
        {
            int bonus = 5 * cadena;
            gm.SumarPuntos(bonus, "", Color.white);
            GuardianTextos.Mostrar(p + Vector3.up * 3.6f, "¡Cadena x" + cadena + "!  +" + bonus, new Color(1f, 0.85f, 0.3f), 30, 0.2f);
        }

        // Mochila llena de un solo tipo: +50 %
        if (n >= gm.capacidadCarga)
            gm.SumarPuntos(Mathf.Max(1, pts / 2), "¡Mochila completa de " + Residuo.Nombre(t) + "! +50 %", Residuo.Tinte(t));

        erroresSeguidos[(int)t] = 0;
        CambiarReputacion(+2f);
        Celebrar(p + Vector3.up * 1.2f, Residuo.Tinte(t), 25 + 10 * Mathf.Min(cadena, 4) + 5 * n);
        if (cadena >= 2 || n >= 3) StartCoroutine(Pausita(0.05f + 0.012f * Mathf.Min(cadena, 5)));
        Camera cam = Camera.main;
        if (cam != null) cam.fieldOfView += Mathf.Min(4f + cadena, 9f);
        AvanzarMision(0, t, n);
        AvanzarMision(1, t, cadena, true);

        if (++depositosDesdePregunta >= 5 && actual == null && test == Test.Ninguno)
        {
            depositosDesdePregunta = 0;
            AbrirPregunta(NuevaPregunta(), true);
        }
    }

    private void AlError(Vector3 p, TipoResiduo contenedor)
    {
        if (gm == null || gm.modoRecorrido) return;
        cadena = 0;
        CambiarReputacion(-3f);

        // Lo que llevaba no iba a ese tacho: se anota como error de cada tipo cargado.
        HashSet<TipoResiduo> vistos = new HashSet<TipoResiduo>();
        foreach (TipoResiduo t in gm.Carga)
        {
            if (!vistos.Add(t) || t == contenedor) continue;
            errores[(int)t]++;
            if (++erroresSeguidos[(int)t] >= 3)
            {
                erroresSeguidos[(int)t] = 0;
                gm.AvisoPublico(Residuo.Nombre(t) + " va al tacho " + Residuo.ColorNTP(t) + ". " + Residuo.PorQue(t),
                                Residuo.Tinte(t), 7f);
            }
        }
    }

    private void AlTerminar(bool gano)
    {
        if (gm == null || gm.modoRecorrido) return;
        cadena = 0;
        // Lo que quedó tirado en la Plaza o el Mercado baja por el Shullcas.
        if (Zona() < 2) deudaRio = Mathf.Min(deudaRio + gm.basuraEnSuelo, 8);
        if (!gano) return;

        int zona = Zona();
        int tasa = gm.TasaSegregacion;
        int med = (tasa >= 95 && gm.vidas >= gm.maxVidas) ? 3 : tasa >= 80 ? 2 : tasa >= 60 ? 1 : 0;
        string clave = "guardian_medalla_z" + zona;
        if (med > PlayerPrefs.GetInt(clave, 0)) PlayerPrefs.SetInt(clave, med);
        string[] nombres = { "Sin medalla (sube tu tasa a 60 %)", "Medalla de BRONCE", "Medalla de PLATA", "Medalla de ORO" };
        medallaTexto = nombres[med] + "  ·  " + tasa + " % bien segregado";
        medallaHasta = Time.unscaledTime + 6f;

        // Post-test al completar la ciudad, si ya hizo el pre-test.
        if (!ModoPrueba && gm.CompletoLaCiudad && PlayerPrefs.GetInt("guardian_pretest", -1) >= 0 && PlayerPrefs.GetInt("guardian_posttest", -1) < 0)
            EmpezarTest(Test.Post);
    }

    // =====================================================================
    //  BUCLE
    // =====================================================================
    void Update()
    {
        if (gm == null) gm = GameManager.Instance;
        if (gm == null) return;
        // F10 en el menú: borra las pruebas inicial y final (para volver a medir con otro alumno).
        if (gm.estado == GameManager.Estado.Menu && TeclaF10())
        {
            PlayerPrefs.DeleteKey("guardian_pretest"); PlayerPrefs.DeleteKey("guardian_posttest");
            respuestaTexto = "Pruebas reiniciadas: la próxima partida empieza con la prueba inicial.";
            respuestaColor = new Color(0.6f, 0.85f, 1f); respuestaHasta = Time.unscaledTime + 4f;
        }
        if (pc == null) { GameObject pj = GameObject.FindGameObjectWithTag("Player"); if (pj != null) pc = pj.GetComponent<PlayerController>(); }

        bool jugando = gm.estado == GameManager.Estado.Jugando && !gm.pausado;

        // Al empezar la primera partida de su vida: pre-test.
        if (gm.estado == GameManager.Estado.Jugando && (estadoAnterior != GameManager.Estado.Jugando || gm.partidaId != ultimaPartida))
        {
            ultimaPartida = gm.partidaId;
            if (test == Test.Post) { test = Test.Ninguno; actual = null; Time.timeScale = 1f; }   // no tapar la partida nueva
            cadena = 0;
            mostrarMisionesHasta = Time.unscaledTime + 8f;
            Ensuciador.Convencidos = 0;
            foreach (Ensuciador e in FindObjectsByType<Ensuciador>()) e.convencido = false;
            cartelHasta = Time.unscaledTime + 6f;
            try { PrepararNivel(); } catch (System.Exception e) { Registro("ERROR PrepararNivel: " + e); }
            if (!gm.modoRecorrido && PlayerPrefs.GetInt("guardian_pretest", -1) < 0) EmpezarTest(Test.Pre);
        }
        estadoAnterior = gm.estado;

        // Ahorro de batería en el menú (celular)
        if (Application.isMobilePlatform)
            OnDemandRendering.renderFrameInterval = gm.estado == GameManager.Estado.Menu ? 2 : 1;

        // Cadena que se vacía
        if (cadena > 0 && Time.time - ultimoDeposito > VENTANA) cadena = 0;

        // Mochila pesada (no pisa a las zapatillas ni al humo)
        if (jugando && pc != null && pc.multVelocidad <= 1.01f && pc.multVelocidad > 0.7f)
            pc.multVelocidad = Mathf.Min(pc.multVelocidad, 1f - 0.05f * gm.cargaActual);

        // Pregunta con tiempo
        if (actual != null && preguntaConTiempo && Time.unscaledTime > preguntaHasta)
            Responder(-1);

        // Responder también con el teclado: 1, 2 o 3 (izquierda, centro, derecha).
        if (actual != null)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Responder(0);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Responder(1);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Responder(2);
            }
#else
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) Responder(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) Responder(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) Responder(2);
#endif
        }

        if (jugando) { Pudrir(); Lavar(); RevisarJefe(); }
        Reputacion();
        AudioAmbiente(jugando);
    }

    // =====================================================================
    //  NTP 900.058:2019 · el vidrio va en PLOMO (ámbito no municipal)
    // =====================================================================
    private void RecolorearVidrio()
    {
        Color plomo = Residuo.Tinte(TipoResiduo.Vidrio);
        foreach (RecycleBin b in FindObjectsByType<RecycleBin>(FindObjectsInactive.Include))
        {
            if (b.acepta != TipoResiduo.Vidrio) continue;
            foreach (Renderer r in b.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.materials)
                {
                    string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : m.HasProperty("_Color") ? "_Color" : null;
                    if (prop == null) continue;
                    Color c = m.GetColor(prop);
                    if (c.g > c.r + 0.12f && c.g > c.b + 0.08f) m.SetColor(prop, new Color(plomo.r, plomo.g, plomo.b, c.a));
                }
            }
            foreach (TextMesh t in b.GetComponentsInChildren<TextMesh>(true))
                t.text = t.text.Replace("VERDE", "PLOMO").Replace("Verde", "Plomo");
        }
        foreach (TextMesh t in FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
            if (t.text.Contains("VIDRIO") && t.text.Contains("VERDE")) t.text = t.text.Replace("VERDE", "PLOMO");
    }

    // =====================================================================
    //  RÍO CON MEMORIA y LIMPIO Y SECO
    // =====================================================================
    private static int deudaRio;
    private readonly List<TrashItem> delJefe = new List<TrashItem>();
    private bool victoriaPedida;
    private float victoriaHasta;
    private int puntajeFinal;
    private GuardianEnemigos enemigos;

    // ---- JEFE: sus bolsas revientan en residuos mezclados que hay que segregar ----
    private void AlCaerBolsa(Vector3 b)
    {
#if UNITY_EDITOR
        try { System.IO.File.AppendAllText("Logs/jefe.txt", "evento bolsa, gm " + (gm != null) + " estado " + (gm != null ? gm.estado.ToString() : "-") + "\n"); } catch { }
#endif
        if (gm == null || gm.estado != GameManager.Estado.Jugando) return;
        int antes = delJefe.Count;
#if UNITY_EDITOR
        try { System.IO.File.AppendAllText("Logs/jefe.txt", System.DateTime.Now.ToString("HH:mm:ss") + " bolsa en " + b + " estado " + gm.estado + "\n"); } catch { }
#endif
        try { SoltarResiduosJefe(b, 2); } catch (System.Exception e) { Registro("ERROR bolsa: " + e); }
        StartCoroutine(RespaldoBolsa(b, antes));
    }

    // Red de seguridad: si a los 0,5 s la bolsa no dejó sus 2 residuos, se crean igual.
    private System.Collections.IEnumerator RespaldoBolsa(Vector3 b, int antes)
    {
        yield return new WaitForSecondsRealtime(0.5f);
        int faltan = 2 - (delJefe.Count - antes);
        if (faltan > 0 && gm.estado == GameManager.Estado.Jugando) SoltarResiduosJefe(b, faltan, true);
    }

    // Respaldo continuo: si el jefe está vivo y no hay nada suyo que recoger por 6 s, sacude 2 residuos.
    private float jefeSinBasura;
    private void RespaldoJefe(JefeBasuron j)
    {
        if (j == null || !j.Emergio || j.Muerto) { jefeSinBasura = 0f; return; }
        if (CuantosDelJefe > 0) { jefeSinBasura = 0f; return; }
        jefeSinBasura += Time.deltaTime;
        if (jefeSinBasura < 6f) return;
        jefeSinBasura = 0f;
        Vector3 p = j.transform.position;
        if (jugador != null) p = Vector3.Lerp(j.transform.position, jugador.position, 0.6f);
        SoltarResiduosJefe(p, 2, true);
        gm.AvisoPublico("¡El Rey Basurón sacude su basura! Sepárala.", new Color(1f, 0.6f, 0.35f), 2.5f);
    }

    private Transform contenedorResiduos;
    private Transform Contenedor()
    {
        if (contenedorResiduos == null) contenedorResiduos = new GameObject("Residuos_RioYJefe").transform;
        return contenedorResiduos;
    }

    private static void Registro(string linea)
    {
#if UNITY_EDITOR
        try { System.IO.File.AppendAllText("Logs/jefe.txt", System.DateTime.Now.ToString("HH:mm:ss") + " " + linea + "\n"); } catch { }
#endif
    }

    private void SoltarResiduosJefe(Vector3 b, int cuantos, bool forzar = false)
    {
        int activos = 0;
        foreach (TrashItem t in delJefe) if (t != null && t.gameObject.activeInHierarchy) activos++;
        if (activos >= 8 && !forzar) return;

        TrashItem molde = null;
        foreach (TrashItem t in FindObjectsByType<TrashItem>(FindObjectsInactive.Include))
            if (t != null && t.zona == gm.zonaActual && !t.deReserva) { molde = t; break; }
        if (molde == null)
            foreach (TrashItem t in FindObjectsByType<TrashItem>(FindObjectsInactive.Include)) if (t != null) { molde = t; break; }
        if (molde == null) return;

        for (int i = 0; i < cuantos; i++)
        {
            Vector2 d = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.4f);
            Vector3 p = b + new Vector3(d.x, 3f, d.y);
            if (Physics.Raycast(p, Vector3.down, out RaycastHit h, 8f, ~0, QueryTriggerInteraction.Ignore)) p = h.point + Vector3.up * 0.15f;
            else p.y = b.y + 0.15f;
            TrashItem c = Instantiate(molde, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Contenedor());
            c.zona = gm.zonaActual;
            c.deReserva = false;
            c.tipo = (TipoResiduo)Random.Range(0, TIPOS);
            Collider col = c.GetComponent<Collider>(); if (col != null) col.enabled = true;
            c.gameObject.SetActive(true);
            gm.RegistrarBasura(c);
            gm.basuraTotal++;
            delJefe.Add(c);
            Celebrar(p + Vector3.up * 0.4f, Residuo.Tinte(c.tipo), 8);
        }
        Registro("jefe soltó " + cuantos + (forzar ? " (respaldo)" : "") + ", activos " + CuantosDelJefe);
    }

    // ---- JEFE: al caer, pantalla de victoria ----
    private void RevisarJefe()
    {
        if (enemigos == null) enemigos = FindAnyObjectByType<GuardianEnemigos>();
        if (jugador == null) { GameObject pj = GameObject.FindGameObjectWithTag("Player"); if (pj != null) jugador = pj.transform; }
        if (enemigos == null || victoriaPedida || gm.estado != GameManager.Estado.Jugando) return;
        JefeBasuron j = enemigos.Jefe;
        RespaldoJefe(j);
        if (j == null || !j.Muerto || Time.unscaledTime - j.MuertoDesde < 3f) return;
        victoriaPedida = true;
        gm.GanarPorJefe();
        puntajeFinal = gm.puntaje;
        victoriaHasta = Time.unscaledTime + 7f;
        if (jugador != null)
            for (int i = 0; i < 4; i++)
                Celebrar(jugador.position + Vector3.up * 2f + Random.insideUnitSphere * 2f, Residuo.Tinte((TipoResiduo)(i % TIPOS)), 60);
        StartCoroutine(Arpegio());
    }
    private readonly List<TrashItem> delRio = new List<TrashItem>();
    private readonly List<TrashItem> sucios = new List<TrashItem>();
    private readonly Dictionary<TrashItem, float> lavado = new Dictionary<TrashItem, float>();
    private MaterialPropertyBlock mpbSucio;
    private Transform jugador;

    private void PrepararNivel()
    {
        // 1) Lo de la partida anterior se limpia.
        foreach (TrashItem t in sucios) if (t != null) Ensuciar(t, false);
        sucios.Clear(); lavado.Clear();
        foreach (TrashItem t in delRio)
            if (t != null) { if (t.gameObject.activeSelf) gm.basuraTotal--; Destroy(t.gameObject); }
        delRio.Clear();
        foreach (TrashItem t in delJefe)
            if (t != null) { if (t.gameObject.activeSelf) gm.basuraTotal--; Destroy(t.gameObject); }
        delJefe.Clear();
        victoriaPedida = false;
        if (gm.nivel <= 1) deudaRio = 0;          // partida nueva

        List<TrashItem> zona = new List<TrashItem>();
        foreach (TrashItem t in FindObjectsByType<TrashItem>())
            if (t.gameObject.activeInHierarchy && t.zona == gm.zonaActual) zona.Add(t);
        if (zona.Count == 0) return;

        // 2) Ribera: aparece lo que dejaste en las zonas de arriba.
        if (gm.zonaActual == 2 && deudaRio > 0)
        {
            for (int i = 0; i < deudaRio; i++)
            {
                TrashItem baseT = zona[Random.Range(0, zona.Count)];
                Vector2 d = Random.insideUnitCircle.normalized * Random.Range(2f, 5f);
                Vector3 p = baseT.transform.position + new Vector3(d.x, 3f, d.y);
                if (Physics.Raycast(p, Vector3.down, out RaycastHit h, 10f, ~0, QueryTriggerInteraction.Ignore)) p = h.point + Vector3.up * 0.15f;
                else p.y = baseT.transform.position.y;
                TrashItem c = Instantiate(baseT, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Contenedor());
                c.zona = 2;
                c.tipo = (TipoResiduo)Random.Range(0, TIPOS);
                c.gameObject.SetActive(true);
                gm.RegistrarBasura(c);
                gm.basuraTotal++;
                delRio.Add(c);
                zona.Add(c);
            }
            gm.AvisoPublico("El río trajo " + deudaRio + " residuos que quedaron en la Plaza y el Mercado.", new Color(0.55f, 0.8f, 1f), 6f);
        }

        // 3) Limpio y seco: un tercio de los plásticos, vidrios y metales viene sucio
        //    (al menos 2, para que en cada zona se vea la mecánica).
        List<TrashItem> candidatos = new List<TrashItem>();
        foreach (TrashItem t in zona)
            if (t.tipo != TipoResiduo.Organico && t.tipo != TipoResiduo.Papel && !t.deReserva) candidatos.Add(t);
        foreach (TrashItem t in candidatos)
            if (Random.value < 0.33f) { Ensuciar(t, true); sucios.Add(t); lavado[t] = 0f; }
        for (int i = 0; i < candidatos.Count && sucios.Count < 2; i++)
            if (!sucios.Contains(candidatos[i])) { Ensuciar(candidatos[i], true); sucios.Add(candidatos[i]); lavado[candidatos[i]] = 0f; }
        Registro("nivel " + gm.nivel + " zona " + gm.zonaActual + ": " + zona.Count + " residuos, " + candidatos.Count + " candidatos, " + sucios.Count + " sucios, del río " + delRio.Count);
    }

    private void Ensuciar(TrashItem t, bool sucio)
    {
        Collider c = t.GetComponent<Collider>();
        if (c != null) c.enabled = !sucio;            // sucio no se puede recoger
        if (mpbSucio == null) mpbSucio = new MaterialPropertyBlock();
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (sucio)
            {
                mpbSucio.Clear();
                mpbSucio.SetColor("_BaseColor", new Color(0.42f, 0.32f, 0.2f));
                mpbSucio.SetColor("_Color", new Color(0.42f, 0.32f, 0.2f));
                r.SetPropertyBlock(mpbSucio);
            }
            else r.SetPropertyBlock(null);
        }
    }

    private void Lavar()
    {
        if (sucios.Count == 0) return;
        if (jugador == null) { GameObject pj = GameObject.FindGameObjectWithTag("Player"); if (pj != null) jugador = pj.transform; }
        if (jugador == null) return;
        for (int i = sucios.Count - 1; i >= 0; i--)
        {
            TrashItem t = sucios[i];
            if (t == null || !t.gameObject.activeInHierarchy) { sucios.RemoveAt(i); continue; }
            float d = Vector3.Distance(jugador.position, t.transform.position);
            float k = lavado[t];
            k = d < 2f ? k + Time.deltaTime / 1.5f : Mathf.Max(0f, k - Time.deltaTime * 0.5f);
            lavado[t] = k;
            if (k > 0.04f && lavado[t] - Time.deltaTime / 1.5f <= 0.04f)
                GuardianAudio.EnPunto(clipEnjuague, t.transform.position, 0.15f, 0.9f, 1.05f);
            if (k >= 1f)
            {
                Ensuciar(t, false);
                sucios.RemoveAt(i);
                Celebrar(t.transform.position + Vector3.up * 0.5f, new Color(0.45f, 0.75f, 1f), 18);
                GuardianAudio.EnPunto(clipEnjuague, t.transform.position, 0.15f, 1.25f, 1.35f);
                GuardianAudio.EnPunto(GuardianAudio.Pitido(1400f), t.transform.position, 0.25f);
                gm.AvisoPublico("Enjuagado. Limpio y seco sí se recicla.", new Color(0.55f, 0.85f, 1f), 2f);
                // Ya estaba a su lado: lo recoge al toque (si no, habría que salir y volver a entrar).
                if (d < 2f) t.Recoger(jugador.position);
            }
        }
    }

    // =====================================================================
    //  SENSACIÓN DE RECOMPENSA
    // =====================================================================
    private void AlConvencer(Ensuciador e)
    {
        if (gm == null) return;
        gm.SumarPuntos(20, "¡Vecino convencido! Ya no ensucia  +20", new Color(0.5f, 1f, 0.6f));
        Celebrar(e.transform.position + Vector3.up * 2f, new Color(0.45f, 1f, 0.55f), 35);
        CambiarReputacion(+4f);
        StartCoroutine(Arpegio());
    }

    private System.Collections.IEnumerator Arpegio()
    {
        float[] f = { 523f, 659f, 784f, 1046f };
        foreach (float x in f)
        {
            GuardianAudio.EnPantalla(GuardianAudio.Pitido(x), 0.22f, 1f, 1f);
            yield return new WaitForSecondsRealtime(0.08f);
        }
    }

    /// <summary>Congela el juego una fracción de segundo: el "golpe" se siente.</summary>
    private System.Collections.IEnumerator Pausita(float seg)
    {
        if (actual != null || gm.pausado || Time.timeScale < 0.99f) yield break;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(seg);
        if (!gm.pausado && actual == null && Time.timeScale < 0.1f) Time.timeScale = 1f;
    }

    private void Celebrar(Vector3 pos, Color tinte, int cantidad)
    {
        if (confeti == null)
        {
            GameObject go = new GameObject("Confeti");
            go.transform.SetParent(transform, false);
            confeti = go.AddComponent<ParticleSystem>();
            confeti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = confeti.main;
            m.playOnAwake = false; m.loop = false;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            m.gravityModifier = 1.1f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 400;
            var em = confeti.emission; em.rateOverTime = 0f;
            var sh = confeti.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.2f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var rot = confeti.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            if (matParticula == null)
            {
                Shader sd = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (sd == null) sd = Shader.Find("Sprites/Default");
                matParticula = new Material(sd);
            }
            go.GetComponent<ParticleSystemRenderer>().material = matParticula;
        }
        confeti.transform.position = pos;
        var ep = new ParticleSystem.EmitParams { applyShapeToPosition = true };
        for (int i = 0; i < cantidad; i++)
        {
            ep.startColor = (i % 3 == 0) ? Color.white : (i % 3 == 1 ? tinte : Color.Lerp(tinte, new Color(1f, 0.85f, 0.2f), 0.5f));
            confeti.Emit(ep, 1);
        }
    }

    private static bool TeclaF10()
    {
#if ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f10Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F10);
#endif
    }

    // =====================================================================
    //  PREGUNTAS (rápidas, pre-test y post-test)
    // =====================================================================
    private Pregunta NuevaPregunta()
    {
        // Adaptativo: el tipo con más errores tiene más chance de salir.
        float total = 0f;
        float[] peso = new float[TIPOS];
        for (int i = 0; i < TIPOS; i++) { peso[i] = 1f + 2f * errores[i]; total += peso[i]; }
        float r = Random.value * total;
        int tipo = 0;
        for (int i = 0; i < TIPOS; i++) { r -= peso[i]; if (r <= 0f) { tipo = i; break; } }
        return PreguntaDe((TipoResiduo)tipo);
    }

    private Pregunta PreguntaDe(TipoResiduo t)
    {
        string[] lista = OBJETOS[(int)t];
        List<TipoResiduo> ops = new List<TipoResiduo> { t };
        while (ops.Count < 3)
        {
            TipoResiduo o = (TipoResiduo)Random.Range(0, TIPOS);
            if (!ops.Contains(o)) ops.Add(o);
        }
        for (int i = 0; i < ops.Count; i++) { int j = Random.Range(i, ops.Count); (ops[i], ops[j]) = (ops[j], ops[i]); }
        return new Pregunta { objeto = lista[Random.Range(0, lista.Length)], correcta = t, opciones = ops.ToArray() };
    }

    private void AbrirPregunta(Pregunta p, bool conTiempo)
    {
        actual = p;
        preguntaConTiempo = conTiempo;
        preguntaHasta = Time.unscaledTime + 8f;
        if (conTiempo && !gm.pausado) Time.timeScale = 0.3f;
    }

    private void Responder(int opcion)
    {
        if (actual == null) return;
        bool bien = opcion >= 0 && actual.opciones[opcion] == actual.correcta;
        TipoResiduo t = actual.correcta;

        if (test != Test.Ninguno)
        {
            if (bien) testBuenas++;
            testIndice++;
            if (testIndice < testPreguntas.Count) { actual = testPreguntas[testIndice]; return; }
            TerminarTest();
            return;
        }

        if (bien)
        {
            gm.SumarTiempo(10f);
            gm.SumarPuntos(15, "", Color.white);
            respuestaTexto = "¡Correcto! +10 s.  " + actual.objeto + " va al tacho " + Residuo.ColorNTP(t) + ".";
            respuestaColor = new Color(0.45f, 0.95f, 0.5f);
            AvanzarMision(2, t, 1);
        }
        else
        {
            errores[(int)t]++;
            respuestaTexto = (opcion < 0 ? "Se acabó el tiempo. " : "No era ese. ") + actual.objeto + " va al tacho " + Residuo.ColorNTP(t) + ".";
            respuestaColor = new Color(1f, 0.6f, 0.45f);
        }
        respuestaHasta = Time.unscaledTime + 4f;
        actual = null;
        if (!gm.pausado) Time.timeScale = 1f;
    }

    private void EmpezarTest(Test cual)
    {
        test = cual;
        testIndice = 0; testBuenas = 0;
        testPreguntas.Clear();
        for (int i = 0; i < TIPOS; i++) testPreguntas.Add(PreguntaDe((TipoResiduo)i));
        actual = testPreguntas[0];
        preguntaConTiempo = false;
        Time.timeScale = 0f;
    }

    private void TerminarTest()
    {
        string clave = test == Test.Pre ? "guardian_pretest" : "guardian_posttest";
        PlayerPrefs.SetInt(clave, testBuenas);
        PlayerPrefs.Save();
        try
        {
            string ruta = System.IO.Path.Combine(Application.persistentDataPath, "resultados.csv");
            if (!System.IO.File.Exists(ruta)) System.IO.File.WriteAllText(ruta, "fecha,prueba,correctas,total\n");
            System.IO.File.AppendAllText(ruta, System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "," +
                (test == Test.Pre ? "pre" : "post") + "," + testBuenas + "," + TIPOS + "\n");
        }
        catch (System.Exception) { /* en WebGL no hay disco: queda en PlayerPrefs */ }

        if (test == Test.Pre)
            respuestaTexto = "Prueba inicial: " + testBuenas + " de " + TIPOS + ". Al terminar la ciudad la repetirás para ver cuánto aprendiste.";
        else
            respuestaTexto = "Prueba final: " + testBuenas + " de " + TIPOS + " (al inicio tenías " + PlayerPrefs.GetInt("guardian_pretest", 0) + ").";
        respuestaColor = new Color(0.6f, 0.85f, 1f);
        respuestaHasta = Time.unscaledTime + 6f;
        mostrarMisionesHasta = Time.unscaledTime + 10f;
        test = Test.Ninguno;
        actual = null;
        if (!gm.pausado) Time.timeScale = 1f;
    }

    // =====================================================================
    //  REPUTACIÓN AMBIENTAL
    // =====================================================================
    private int Zona() { return gm == null ? 0 : Mathf.Clamp(gm.nivel - 1, 0, 2); }
    private float Rep(int z) { return PlayerPrefs.GetFloat("guardian_rep_z" + z, 50f); }

    private void CambiarReputacion(float d)
    {
        int z = Zona();
        float antes = Rep(z), ahora = Mathf.Clamp(antes + d, 0f, 100f);
        PlayerPrefs.SetFloat("guardian_rep_z" + z, ahora);
        if (antes < 75f && ahora >= 75f)
            gm.AvisoPublico("Los vecinos confían en ti: ahora ensucian menos esta zona.", new Color(0.5f, 0.95f, 0.6f), 4f);
        if (antes >= 30f && ahora < 30f)
            gm.AvisoPublico("Los vecinos ven errores y se desaniman: ensucian más.", new Color(1f, 0.6f, 0.4f), 4f);
    }

    private void Reputacion()
    {
        if (Time.unscaledTime < relojEnsuciadores) return;
        relojEnsuciadores = Time.unscaledTime + 2f;
        float k = Mathf.Lerp(0.7f, 2.2f, Rep(Zona()) / 100f);   // más reputación = tiran basura con menos frecuencia
        k *= Zona() == 0 ? 0.6f : 1.6f;                          // la Plaza es la zona de los vecinos que ensucian
        foreach (Ensuciador e in FindObjectsByType<Ensuciador>())
        {
            if (!baseEnsuciador.TryGetValue(e, out Vector2 b)) { b = new Vector2(e.cadaMin, e.cadaMax); baseEnsuciador[e] = b; }
            e.cadaMin = b.x * k;
            e.cadaMax = b.y * k;
        }
    }

    // =====================================================================
    //  MISIONES DIARIAS
    // =====================================================================
    private void PrepararMisiones()
    {
        hoy = System.DateTime.Today.ToString("yyyyMMdd");
        System.Random rnd = new System.Random(int.Parse(hoy));
        TipoResiduo t = (TipoResiduo)rnd.Next(TIPOS);
        int cad = 3 + rnd.Next(3);
        misiones = new[] {
            new Mision { clase = 0, tipo = t, meta = 6 + rnd.Next(5), texto = "Deposita bien residuos de " + Residuo.Nombre(t) },
            new Mision { clase = 1, meta = cad, texto = "Logra una cadena x" + cad },
            new Mision { clase = 2, meta = 3, texto = "Responde bien 3 preguntas rápidas" },
        };
        misiones[0].texto += " (" + misiones[0].meta + ")";
        progreso = new int[3];
        for (int i = 0; i < 3; i++) progreso[i] = PlayerPrefs.GetInt("guardian_dia_" + hoy + "_" + i, 0);
    }

    private void AvanzarMision(int clase, TipoResiduo t, int cantidad, bool esMaximo = false)
    {
        if (misiones == null) return;
        for (int i = 0; i < misiones.Length; i++)
        {
            Mision m = misiones[i];
            if (m.clase != clase || progreso[i] >= m.meta) continue;
            if (clase == 0 && t != m.tipo) continue;
            progreso[i] = esMaximo ? Mathf.Max(progreso[i], cantidad) : progreso[i] + cantidad;
            progreso[i] = Mathf.Min(progreso[i], m.meta);
            PlayerPrefs.SetInt("guardian_dia_" + hoy + "_" + i, progreso[i]);
            if (progreso[i] >= m.meta)
            {
                gm.SumarPuntos(50, "MISIÓN DEL DÍA CUMPLIDA: " + m.texto + "  +50", new Color(0.55f, 0.85f, 1f));
                mostrarMisionesHasta = Time.unscaledTime + 5f;
            }
        }
    }

    // =====================================================================
    //  BASURA QUE SE PUDRE
    // =====================================================================
    private void Pudrir()
    {
        if (Time.time > relojBusqueda)
        {
            relojBusqueda = Time.time + 1.5f;
            residuos = FindObjectsByType<TrashItem>();
        }
        float dt = Time.deltaTime;
        foreach (TrashItem t in residuos)
        {
            if (t == null || t.tipo != TipoResiduo.Organico) continue;
            Collider c = t.GetComponent<Collider>();
            bool enSuelo = t.gameObject.activeInHierarchy && (c == null || c.enabled);
            if (!enSuelo) { edad.Remove(t); ApagarMoscas(t); continue; }

            edad.TryGetValue(t, out float e);
            e += dt;
            edad[t] = e;
            bool mercado = Zona() == 1;
            if (e > (mercado ? 25f : 60f))
            {
                if (!moscas.ContainsKey(t))
                {
                    moscas[t] = CrearMoscas(t.transform);
                    if (mercado && Time.time > proximoAvisoPodrido)
                    {
                        proximoAvisoPodrido = Time.time + 8f;
                        gm.AvisoPublico("¡Se pudrió un orgánico! Recoge primero lo marrón.", new Color(0.85f, 0.6f, 0.3f), 2.5f);
                    }
                }
                gm.SumarContaminacion((mercado ? 0.08f : 0.04f) * dt);
            }
        }
    }

    private void ApagarMoscas(TrashItem t)
    {
        if (moscas.TryGetValue(t, out ParticleSystem ps)) { if (ps != null) Destroy(ps.gameObject); moscas.Remove(t); }
    }

    private ParticleSystem CrearMoscas(Transform padre)
    {
        GameObject go = new GameObject("Moscas");
        go.transform.SetParent(padre, false);
        go.transform.localPosition = Vector3.up * 0.4f;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.startLifetime = 1.6f; m.startSpeed = 0.25f; m.startSize = 0.07f;
        m.startColor = new Color(0.08f, 0.08f, 0.08f, 1f);
        m.simulationSpace = ParticleSystemSimulationSpace.Local;
        m.maxParticles = 12;
        var em = ps.emission; em.rateOverTime = 7f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.35f;
        var no = ps.noise; no.enabled = true; no.strength = 0.8f; no.frequency = 2.5f;
        if (matParticula == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            matParticula = new Material(s);
        }
        go.GetComponent<ParticleSystemRenderer>().material = matParticula;
        ps.Play();
        return ps;
    }

    // =====================================================================
    //  AUDIO AMBIENTE (pájaros / moscas)
    // =====================================================================
    private void AudioAmbiente(bool jugando)
    {
        float k = (gm != null && gm.maxContaminacion > 0f) ? gm.contaminacion / gm.maxContaminacion : 0f;
        float g = GuardianMezcla.Ganancia(GuardianMezcla.Bus.Ambiente);
        float vp = jugando ? Mathf.Clamp01(1f - k * 1.6f) * 0.22f * g : 0f;
        float vm = jugando ? Mathf.InverseLerp(0.45f, 1f, k) * 0.20f * g : 0f;
        float paso = Time.unscaledDeltaTime * 0.5f;
        srcPajaros.volume = Mathf.MoveTowards(srcPajaros.volume, vp, paso);
        srcMoscas.volume = Mathf.MoveTowards(srcMoscas.volume, vm, paso);
    }

    private AudioClip clipEnjuague;
    private AudioSource srcRio;

    /// <summary>Agua corriendo en el Shullcas (sonido 3D: se oye más cerca del río).</summary>
    private void SonidoRio()
    {
        clipEnjuague = Enjuague();
        Transform rio = null;
        AguaRio a = FindAnyObjectByType<AguaRio>();
        if (a != null) rio = a.transform;
        if (rio == null) { GameObject g = GameObject.Find("Rio_Shullcas"); if (g != null) rio = g.transform; }
        if (rio == null) return;

        // Una fuente cada ~25 m a lo largo del río, para que suene en toda la orilla.
        Renderer r = rio.GetComponentInChildren<Renderer>();
        Bounds b = r != null ? r.bounds : new Bounds(rio.position, Vector3.one * 50f);
        bool enX = b.size.x >= b.size.z;
        float largo = enX ? b.size.x : b.size.z;
        int n = Mathf.Clamp(Mathf.CeilToInt(largo / 25f), 1, 12);
        AudioClip agua = Agua();
        for (int i = 0; i < n; i++)
        {
            float f = (i + 0.5f) / n;
            Vector3 p = enX ? new Vector3(Mathf.Lerp(b.min.x, b.max.x, f), b.center.y, b.center.z)
                            : new Vector3(b.center.x, b.center.y, Mathf.Lerp(b.min.z, b.max.z, f));
            AudioSource s = new GameObject("SonidoRio_" + i).AddComponent<AudioSource>();
            s.transform.SetParent(transform, false);
            s.transform.position = p;
            s.clip = agua; s.loop = true; s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 6f; s.maxDistance = 45f;
            s.dopplerLevel = 0f;
            s.volume = 0.15f * GuardianMezcla.Ganancia(GuardianMezcla.Bus.Ambiente);
            s.time = Random.Range(0f, agua.length * 0.9f);
            s.Play();
            if (srcRio == null) srcRio = s;
        }
    }

    // Ruido marrón (rumor del agua) con burbujas que suben de tono.
    private static AudioClip Agua()
    {
        const int SR = 22050; int n = SR * 4;
        float[] d = new float[n];
        System.Random r = new System.Random(11);
        float marron = 0f;
        for (int i = 0; i < n; i++)
        {
            marron = (marron + 0.02f * ((float)r.NextDouble() * 2f - 1f)) / 1.02f;
            float t = i / (float)SR;
            d[i] = marron * 3.5f * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.5f * t));
        }
        for (int k = 0; k < 70; k++)
        {
            int i0 = r.Next(n - 2000);
            float f0 = 350f + (float)r.NextDouble() * 650f;
            for (int i = 0; i < 1800 && i0 + i < n; i++)
            {
                float t = i / (float)SR;
                d[i0 + i] += Mathf.Sin(2f * Mathf.PI * f0 * (1f + 2.5f * t) * t) * Mathf.Exp(-t * 45f) * 0.25f;
            }
        }
        // Que el final empalme con el inicio (loop sin clic).
        int fade = SR / 10;
        for (int i = 0; i < fade; i++) { float a = i / (float)fade; d[i] = d[i] * a + d[n - fade + i] * (1f - a); }
        return Clip("rio", d, SR);
    }

    // Chorro corto de agua: ruido que se apaga + un par de burbujas.
    private static AudioClip Enjuague()
    {
        const int SR = 22050; int n = (int)(SR * 0.7f);
        float[] d = new float[n];
        System.Random r = new System.Random(5);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            lp += 0.35f * (((float)r.NextDouble() * 2f - 1f) - lp);
            d[i] = lp * Mathf.Min(1f, t * 40f) * Mathf.Exp(-t * 4f);
        }
        for (int k = 0; k < 6; k++)
        {
            int i0 = r.Next(n / 2);
            float f0 = 500f + (float)r.NextDouble() * 500f;
            for (int i = 0; i < 1500 && i0 + i < n; i++)
            {
                float t = i / (float)SR;
                d[i0 + i] += Mathf.Sin(2f * Mathf.PI * f0 * (1f + 3f * t) * t) * Mathf.Exp(-t * 40f) * 0.4f;
            }
        }
        return Clip("enjuague", d, SR);
    }

    private static AudioClip Pajaros()
    {
        const int SR = 22050; int n = SR * 6;
        float[] d = new float[n];
        System.Random r = new System.Random(7);
        for (int k = 0; k < 14; k++)
        {
            int i0 = r.Next(n - SR / 2);
            float f0 = 2600f + (float)r.NextDouble() * 1600f, sube = (float)r.NextDouble() > 0.5 ? 1f : -1f;
            int notas = 1 + r.Next(3);
            for (int q = 0; q < notas; q++)
            {
                int ini = i0 + q * (int)(SR * 0.11f);
                for (int i = 0; i < SR * 0.08f && ini + i < n; i++)
                {
                    float t = i / (float)SR;
                    float env = Mathf.Sin(Mathf.PI * t / 0.08f);
                    d[ini + i] += Mathf.Sin(2f * Mathf.PI * (f0 + sube * 9000f * t) * t) * env * 0.5f;
                }
            }
        }
        return Clip("pajaros", d, SR);
    }

    private static AudioClip Moscas()
    {
        const int SR = 22050; int n = SR * 3;
        float[] d = new float[n];
        float fase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float f = 205f + 18f * Mathf.Sin(2f * Mathf.PI * 0.33333f * t) + 7f * Mathf.Sin(2f * Mathf.PI * 2f * t);
            fase += f / SR;
            float saw = 2f * (fase - Mathf.Floor(fase + 0.5f));
            float am = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 1.3333333f * t);
            d[i] = saw * am * 0.35f;
        }
        return Clip("moscas", d, SR);
    }

    private static AudioClip Clip(string nombre, float[] d, int sr)
    {
        float max = 0.001f;
        foreach (float v in d) max = Mathf.Max(max, Mathf.Abs(v));
        for (int i = 0; i < d.Length; i++) d[i] = d[i] / max * 0.8f;
        AudioClip c = AudioClip.Create(nombre, d.Length, 1, sr, false);
        c.SetData(d, 0);
        return c;
    }

    // =====================================================================
    //  INTERFAZ
    // =====================================================================
    private GUIStyle est;
    private Texture2D fondo;

    private GUIStyle E(int tam, Color c, TextAnchor a, bool negrita = true)
    {
        if (est == null) est = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
        GUIStyle s = new GUIStyle(est) { fontSize = tam, alignment = a, fontStyle = negrita ? FontStyle.Bold : FontStyle.Normal };
        s.normal.textColor = c;
        return s;
    }

    private void Caja(Rect r, float alfa = 0.82f)
    {
        if (fondo == null) { fondo = new Texture2D(1, 1); fondo.SetPixel(0, 0, Color.white); fondo.Apply(); }
        Color c = GUI.color;
        GUI.color = new Color(0.08f, 0.1f, 0.14f, alfa);
        GUI.DrawTexture(r, fondo);
        GUI.color = c;
    }

    void OnGUI()
    {
        if (gm == null) return;
        GUI.depth = -50;
        float s = Mathf.Clamp(Screen.height / 800f, 0.7f, 2.2f);
        float W = Screen.width, H = Screen.height;
        bool jugando = gm.estado == GameManager.Estado.Jugando;

        // ---- Cadena (barra arriba al centro) ----
        if (jugando && cadena >= 1 && actual == null)
        {
            float k = Mathf.Clamp01(1f - (Time.time - ultimoDeposito) / VENTANA);
            Rect r = new Rect(W * 0.5f - 110 * s, 96 * s, 220 * s, 34 * s);
            Caja(r, 0.7f);
            Color c = GUI.color; GUI.color = new Color(1f, 0.8f, 0.25f, 0.95f);
            GUI.DrawTexture(new Rect(r.x + 4 * s, r.yMax - 8 * s, (r.width - 8 * s) * k, 4 * s), fondo);
            GUI.color = c;
            GUI.Label(new Rect(r.x, r.y, r.width, r.height - 6 * s), "CADENA x" + cadena, E(Mathf.RoundToInt(16 * s), new Color(1f, 0.9f, 0.5f), TextAnchor.MiddleCenter));
        }

        // ---- ¡VICTORIA! (después de vencer al Rey Basurón) ----
        if (Time.unscaledTime < victoriaHasta)
        {
            float a = Mathf.Clamp01((victoriaHasta - Time.unscaledTime) / 0.8f);
            float pulso = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 6f);
            Rect r = new Rect(W * 0.5f - 320 * s, H * 0.12f, 640 * s, 150 * s);
            Caja(r, 0.75f * a);
            GUI.Label(new Rect(r.x, r.y + 8 * s, r.width, 80 * s), "¡VICTORIA!",
                E(Mathf.RoundToInt(64 * s * pulso), new Color(1f, 0.85f, 0.3f, a), TextAnchor.MiddleCenter));
            GUI.Label(new Rect(r.x, r.y + 88 * s, r.width, 30 * s), "El Rey Basurón cayó y el Shullcas vuelve a correr limpio",
                E(Mathf.RoundToInt(17 * s), new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, false));
            GUI.Label(new Rect(r.x, r.y + 116 * s, r.width, 28 * s), "Puntaje final: " + puntajeFinal,
                E(Mathf.RoundToInt(20 * s), new Color(0.55f, 1f, 0.6f, a), TextAnchor.MiddleCenter));
        }

        // ---- Cartel de la zona: qué la hace distinta ----
        if (jugando && Time.unscaledTime < cartelHasta && actual == null)
        {
            string[] tit = { "PLAZA CONSTITUCIÓN", "MERCADO MAYORISTA EL TAMBO", "RIBERA DEL SHULLCAS" };
            string[] des = {
                "Hay vecinos que botan basura. Alcánzalos a tiempo y los convences.",
                "Los orgánicos se pudren en 25 segundos. Recoge primero lo marrón.",
                "Vence al Rey Basurón: sus bolsas revientan en residuos, llévalos al tacho correcto." };
            int z = Zona();
            float a = Mathf.Clamp01((cartelHasta - Time.unscaledTime) / 0.6f);
            Rect r = new Rect(W * 0.5f - 300 * s, H * 0.20f, 600 * s, 92 * s);
            Caja(r, 0.8f * a);
            GUI.Label(new Rect(r.x, r.y + 6 * s, r.width, 30 * s), tit[z], E(Mathf.RoundToInt(22 * s), new Color(1f, 0.85f, 0.35f, a), TextAnchor.MiddleCenter));
            GUI.Label(new Rect(r.x + 10 * s, r.y + 36 * s, r.width - 20 * s, 26 * s), des[z], E(Mathf.RoundToInt(15 * s), new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, false));
            GUI.Label(new Rect(r.x, r.y + 62 * s, r.width, 24 * s), "Solo pierdes si la contaminación llega al 100 %", E(Mathf.RoundToInt(12 * s), new Color(0.7f, 0.85f, 1f, a), TextAnchor.MiddleCenter, false));
        }

        // ---- Plaza: vecinos convencidos ----
        if (jugando && Zona() == 0 && Ensuciador.Convencidos > 0 && actual == null)
        {
            Rect r = new Rect(W * 0.5f - 110 * s, 134 * s, 220 * s, 26 * s);
            Caja(r, 0.6f);
            GUI.Label(r, "Vecinos convencidos: " + Ensuciador.Convencidos, E(Mathf.RoundToInt(13 * s), new Color(0.55f, 1f, 0.6f), TextAnchor.MiddleCenter));
        }

        // ---- Residuos sucios: etiqueta y barra de enjuague ----
        if (jugando && sucios.Count > 0 && Camera.main != null && actual == null)
        {
            Camera cam = Camera.main;
            foreach (TrashItem t in sucios)
            {
                if (t == null) continue;
                Vector3 sp = cam.WorldToScreenPoint(t.transform.position + Vector3.up * 0.9f);
                if (sp.z <= 0f || sp.z > 18f) continue;
                float y = H - sp.y;
                Rect r = new Rect(sp.x - 46 * s, y - 14 * s, 92 * s, 22 * s);
                Caja(r, 0.7f);
                float k = lavado.TryGetValue(t, out float v) ? v : 0f;
                Color c0 = GUI.color; GUI.color = new Color(0.45f, 0.75f, 1f, 0.9f);
                GUI.DrawTexture(new Rect(r.x + 2 * s, r.yMax - 4 * s, (r.width - 4 * s) * k, 3 * s), fondo);
                GUI.color = c0;
                GUI.Label(r, k > 0.01f ? "ENJUAGANDO" : "SUCIO · acércate", E(Mathf.RoundToInt(11 * s), new Color(1f, 0.85f, 0.6f), TextAnchor.MiddleCenter));
            }
        }

        // ---- Misiones del día (al empezar o al cumplir una) ----
        if (jugando && Time.unscaledTime < mostrarMisionesHasta && misiones != null && actual == null)
        {
            Rect r = new Rect(14 * s, H * 0.36f, 420 * s, 108 * s);
            Caja(r);
            GUI.Label(new Rect(r.x + 12 * s, r.y + 6 * s, r.width, 22 * s), "MISIONES DE HOY", E(Mathf.RoundToInt(15 * s), new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft));
            for (int i = 0; i < misiones.Length; i++)
            {
                bool ok = progreso[i] >= misiones[i].meta;
                string linea = (ok ? "LISTO  " : "") + misiones[i].texto + "   " + progreso[i] + "/" + misiones[i].meta;
                GUI.Label(new Rect(r.x + 14 * s, r.y + (30 + i * 24) * s, r.width - 20 * s, 24 * s), linea,
                    E(Mathf.RoundToInt(13 * s), ok ? new Color(0.5f, 0.95f, 0.55f) : Color.white, TextAnchor.MiddleLeft, false));
            }
        }

        // ---- Pregunta / test ----
        if (actual != null)
        {
            Rect r = new Rect(W * 0.5f - 300 * s, H * 0.42f - 150 * s, 600 * s, 300 * s);
            Caja(r, 0.93f);
            string cab = test == Test.Pre ? "PRUEBA INICIAL  " + (testIndice + 1) + "/" + TIPOS
                       : test == Test.Post ? "PRUEBA FINAL  " + (testIndice + 1) + "/" + TIPOS
                       : "PREGUNTA RÁPIDA  ·  " + Mathf.CeilToInt(Mathf.Max(0f, preguntaHasta - Time.unscaledTime)) + " s";
            GUI.Label(new Rect(r.x, r.y + 10 * s, r.width, 26 * s), cab, E(Mathf.RoundToInt(16 * s), new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter));
            GUI.Label(new Rect(r.x, r.y + 52 * s, r.width, 56 * s), "¿A qué tacho va?\n" + actual.objeto,
                E(Mathf.RoundToInt(20 * s), Color.white, TextAnchor.MiddleCenter));

            for (int i = 0; i < 3; i++)
            {
                TipoResiduo o = actual.opciones[i];
                Rect b = new Rect(r.x + 30 * s + i * 186 * s, r.y + 125 * s, 166 * s, 150 * s);
                if (GUI.Button(b, "")) { Responder(i); break; }
                GuardianIconos.Contenedor(new Rect(b.center.x - 40 * s, b.y + 12 * s, 80 * s, 80 * s), o);
                GUI.Label(new Rect(b.x, b.y + 98 * s, b.width, 44 * s), Residuo.ColorNTP(o) + "\n" + Residuo.Nombre(o),
                    E(Mathf.RoundToInt(13 * s), Color.white, TextAnchor.MiddleCenter));
            }
        }

        // ---- Respuesta / medalla ----
        if (Time.unscaledTime < respuestaHasta && actual == null)
        {
            Rect r = new Rect(W * 0.5f - 300 * s, H * 0.22f, 600 * s, 60 * s);
            Caja(r);
            GUI.Label(new Rect(r.x + 10 * s, r.y, r.width - 20 * s, r.height), respuestaTexto, E(Mathf.RoundToInt(15 * s), respuestaColor, TextAnchor.MiddleCenter));
        }
        if (Time.unscaledTime < medallaHasta)
        {
            Rect r = new Rect(W * 0.5f - 230 * s, 60 * s, 460 * s, 44 * s);
            Caja(r);
            GUI.Label(r, medallaTexto, E(Mathf.RoundToInt(17 * s), new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleCenter));
        }
    }
}
