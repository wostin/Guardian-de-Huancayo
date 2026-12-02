using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Guardián de Huancayo - Cámara seguidora (orbita con el mouse) y HUD completo:
/// zona, nivel, vidas, cronómetro, contaminación, mochila de residuos, tabla de
/// colores de la NTP 900.058-2019, menús de inicio / pausa / resultados y créditos.
/// </summary>
public class GuardianCameraHUD : MonoBehaviour
{
    private Transform jugador;
    private Transform cam;

    [Header("Camara")]
    public float sensibilidadMouse = 0.15f;
    /// <summary>Sensibilidad para mirar arriba y abajo. Va aparte porque conviene
    /// que el eje vertical sea algo mas suave que el horizontal.</summary>
    public float sensibilidadVertical = 0.11f;
    /// <summary>Marcado: subir el mouse baja la vista (estilo simulador).</summary>
    public bool invertirVertical;

    private float yaw;
    public static bool SeguirJugador;

    // ------------------------------------------------------------ MODOS DE CÁMARA
    /// <summary>
    /// 0 = PRIMERA PERSONA (ojos del Guardián, se ve la ciudad a su altura)
    /// 1 = AÉREA / cenital (vista de estratega: ubicar basura y contenedores)
    /// 2 = TERCERA PERSONA (por defecto: se ve al Guardián y su entorno)
    /// Teclas 1, 2, 3 o V para cambiar. Se guarda entre partidas.
    /// </summary>
    public static int Modo = 2;

    // Escala de la interfaz según la resolución.
    private static float escUI = 1f;
    private static float SW => Screen.width / escUI;
    private static float SH => Screen.height / escUI;
    public static bool PrimeraPersona => Modo == 0;
    public static readonly string[] NOMBRE_MODO = { "1ª persona", "Aérea", "3ª persona" };
    private int modoAplicado = -1;
    private float avisoModoHasta;
    private float pitchTercera = 33f;

    // Sacudida de cámara ("trauma"): sube con cada golpe y baja sola.
    private static float trauma;
    public static void Sacudir(float cantidad) { trauma = Mathf.Clamp01(trauma + cantidad); }

    // Puntaje "rodante" del HUD: sube contando, no salta.
    private float puntajeMostrado;
    private float contaminacionMostrada;
    private int puntajeAnterior;
    private float popPuntaje;

    /// <summary>
    /// Inclinacion de la camara en grados sobre el horizonte. Antes la camara
    /// SOLO giraba en redondo: el brazo era un vector fijo (0, 11, -11) y no
    /// habia forma de levantar o bajar la vista, asi que no se podia mirar el
    /// piso para ubicar un residuo ni levantar la vista a las fachadas ni a los
    /// cerros. Ahora el brazo se arma con yaw + pitch y el mouse maneja los dos.
    /// </summary>
    private float pitch = 33f;
    private const float PITCH_MIN = -14f;   // vista casi a ras de piso, mirando arriba
    private const float PITCH_MAX = 80f;    // vista casi cenital, para buscar basura

    /// <summary>Largo del brazo de la camara. La rueda del mouse acerca y aleja.</summary>
    private float distancia = 15.6f;
    private const float DIST_MIN = 6.0f;
    private const float DIST_MAX = 28f;

    /// <summary>TAB abre el plano grande de la ciudad.</summary>
    private bool mapaGrande;
    private bool tabAntes;

    private Texture2D texPanel, texVerde, texNaranja, texRojo, texVida, texVidaOff, texAccent;
    private Texture2D texFondo, texCard, texCaja, texBlanco, texSombra;
    private Texture2D[] texTipo;

    // Clase de UI (semana 12): fuentes y marco de hojas.
    private static Font fTitulo, fNumeros, fTexto;
    private Texture2D texMarcoHojas, texMarcoAzul;

    private bool verCreditos;

    // Modo foto: F9 esconde todo el HUD para sacar capturas limpias del informe.
    private bool hudVisible = true;

    // Contador de FPS (F10): sirve para medir el rendimiento en el informe.
    private bool verFps;
    private float fps = 60f;

    // Tic-tac de los últimos segundos.
    private float proximoTic;
    private static AudioClip clipTic;

    // Marcas en pantalla (dónde está el contenedor que necesitas)
    private Camera camara;
    private RecycleBin[] botes;
    private TrashItem[] residuos;
    private PuntoAcopioZona[] acopios;
    private float tRefresco;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianCameraHUD>() != null) return;
        if (GameObject.Find("GuardianAuto") != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianCameraHUD").AddComponent<GuardianCameraHUD>();
    }

    void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) jugador = p.transform;
        camara = Camera.main;
        if (camara != null) cam = camara.transform;

        texPanel   = Solido(new Color(0.05f, 0.07f, 0.10f, 0.72f));
        texVerde   = Solido(new Color(0.22f, 0.80f, 0.38f));
        texNaranja = Solido(new Color(0.96f, 0.66f, 0.12f));
        texRojo    = Solido(new Color(0.92f, 0.27f, 0.22f));
        texVida    = Solido(new Color(0.95f, 0.30f, 0.35f));
        texVidaOff = Solido(new Color(0.30f, 0.30f, 0.34f));
        texAccent  = Solido(new Color(0.30f, 0.85f, 0.55f));

        texFondo   = Solido(new Color(0.03f, 0.05f, 0.08f, 0.92f));
        texCard    = Solido(new Color(0.08f, 0.11f, 0.15f, 0.98f));
        texCaja    = Solido(new Color(0.14f, 0.18f, 0.24f, 0.95f));
        texBlanco  = Solido(new Color(0.95f, 0.95f, 0.95f));
        texSombra  = Solido(new Color(0.02f, 0.03f, 0.05f, 0.85f));

        fTitulo  = Resources.Load<Font>("GuardianFuentes/AlfaSlabOne-Regular");
        fNumeros = Resources.Load<Font>("GuardianFuentes/BebasNeue-Regular");
        fTexto   = Resources.Load<Font>("GuardianFuentes/FjallaOne-Regular");
        texMarcoHojas = Resources.Load<Texture2D>("GuardianUI/UI_Panel3");
        texMarcoAzul  = Resources.Load<Texture2D>("GuardianUI/UI_Panel1");

        texTipo = new Texture2D[Residuo.TIPOS];
        for (int i = 0; i < Residuo.TIPOS; i++)
            texTipo[i] = Solido(Residuo.Tinte(Residuo.Desde(i)));

        AplicarCalidad(PlayerPrefs.GetInt("guardian_calidad", Application.isMobilePlatform ? 0 : 2));
        AplicarVolumen(PlayerPrefs.GetFloat("guardian_volumen", 0.8f));
        Modo = Mathf.Clamp(PlayerPrefs.GetInt("guardian_camara", 2), 0, 2);
        invertirVertical = PlayerPrefs.GetInt("guardian_invertirY", invertirVertical ? 1 : 0) == 1;
        CambiarSensibilidad(0f);                                   // aplica la sensibilidad guardada
        if (jugador != null) yaw = jugador.eulerAngles.y;
    }

    private void CambiarModo(int m)
    {
        Modo = (m % 3 + 3) % 3;
        PlayerPrefs.SetInt("guardian_camara", Modo);
        avisoModoHasta = Time.unscaledTime + 1.8f;
        GuardianAudio.EnPantalla(GuardianAudio.Pitido(Modo == 0 ? 880f : (Modo == 1 ? 660f : 740f)), 0.25f);
    }

    /// <summary>En primera persona el cuerpo del Guardián solo proyecta sombra (no tapa la vista).</summary>
    private void AplicarModoAlCuerpo()
    {
        if (modoAplicado == Modo || jugador == null) return;
        modoAplicado = Modo;
        foreach (Renderer r in jugador.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            r.shadowCastingMode = PrimeraPersona ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                                                 : UnityEngine.Rendering.ShadowCastingMode.On;
        }
        if (Modo == 0) pitch = 6f;
        else if (Modo == 1) pitch = 62f;
        else pitch = pitchTercera;
    }

    /// <summary>
    /// Control de volumen general. El juego sintetiza toda su música y todos sus
    /// efectos, así que suena aunque la laptop no tenga nada instalado; pero no
    /// había manera de bajarle. Quien lo evalúe puede estar en un salón o con
    /// audífonos, así que se guarda su elección entre partidas.
    /// Con la tecla M se silencia y se vuelve a activar sin entrar al menú.
    /// </summary>
    private void AplicarVolumen(float v)
    {
        volumen = Mathf.Clamp01(v);
        AudioListener.volume = volumen;
        PlayerPrefs.SetFloat("guardian_volumen", volumen);
    }

    /// <summary>
    /// Tres niveles de calidad para que el juego corra también en una laptop
    /// modesta (que es donde lo va a abrir quien lo evalúe). Lo único que se
    /// toca son sombras, antialiasing y distancia de dibujado: el contenido del
    /// juego es exactamente el mismo.
    /// </summary>
    private void AplicarCalidad(int nivel)
    {
        calidad = Mathf.Clamp(nivel, 0, 2);
        PlayerPrefs.SetInt("guardian_calidad", calidad);
        GuardianIluminacion.AplicarCalidad(calidad);      // sombras URP + post-proceso

        switch (calidad)
        {
            case 0:   // Bajo
                QualitySettings.shadows = ShadowQuality.Disable;
                QualitySettings.shadowDistance = 20f;
                QualitySettings.antiAliasing = 0;
                if (camara != null) camara.farClipPlane = 420f;
                break;

            case 1:   // Medio
                QualitySettings.shadows = ShadowQuality.HardOnly;
                QualitySettings.shadowDistance = 60f;
                QualitySettings.antiAliasing = 2;
                if (camara != null) camara.farClipPlane = 700f;
                break;

            default:  // Alto
                QualitySettings.shadows = ShadowQuality.All;
                QualitySettings.shadowDistance = 120f;
                QualitySettings.antiAliasing = 4;
                if (camara != null) camara.farClipPlane = 1400f;
                break;
        }
    }

    private int calidad = 2;
    private static readonly string[] NOMBRE_CALIDAD = { "Bajo", "Medio", "Alto" };

    private float volumen = 0.8f;
    private float volumenAntesDeSilenciar = 0.8f;

    private Texture2D Solido(Color c)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c); t.Apply();
        return t;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (EscPresionado() && (gm.estado == GameManager.Estado.Jugando || gm.pausado))
            gm.TogglePausa();

        if (camara == null && Camera.main != null) { camara = Camera.main; cam = camara.transform; }

        if (F9Presionado()) hudVisible = !hudVisible;

        bool enJuego = gm.estado == GameManager.Estado.Jugando && !gm.pausado;
        if (enJuego)
        {
            int tecla = TeclaModo();
            if (tecla >= 0) CambiarModo(tecla);
            else if (TeclaV()) CambiarModo(Modo == 2 ? 0 : Modo + 1);
        }
        if (F10Presionado()) verFps = !verFps;
        if (MPresionada()) Silenciar();

        // Media suavizada, que el número no salte en cada cuadro.
        if (Time.unscaledDeltaTime > 0f)
            fps = Mathf.Lerp(fps, 1f / Time.unscaledDeltaTime, 0.08f);
        if (gm.modoRecorrido && CPresionada()) gm.DemoContaminacion();

        // Últimos 15 segundos: un tic por segundo. Se siente la presión sin texto.
        if (gm.estado == GameManager.Estado.Jugando && !gm.pausado
            && gm.tiempoRestante > 0f && gm.tiempoRestante < 15f
            && Time.unscaledTime > proximoTic)
        {
            proximoTic = Time.unscaledTime + 1f;
            AudioSource.PlayClipAtPoint(Tic(), cam != null ? cam.position : Vector3.zero, 0.35f);
        }

        if (Time.unscaledTime > tRefresco)
        {
            tRefresco = Time.unscaledTime + 1f;
            botes    = FindObjectsByType<RecycleBin>(FindObjectsSortMode.None);
            residuos = FindObjectsByType<TrashItem>(FindObjectsSortMode.None);
            acopios  = FindObjectsByType<PuntoAcopioZona>(FindObjectsSortMode.None);
        }
    }

    private int TeclaModo()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return -1;
        if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return 0;
        if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return 1;
        if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return 2;
        return -1;
#else
        if (Input.GetKeyDown(KeyCode.Alpha1)) return 0;
        if (Input.GetKeyDown(KeyCode.Alpha2)) return 1;
        if (Input.GetKeyDown(KeyCode.Alpha3)) return 2;
        return -1;
#endif
    }

    private bool TeclaV()
    {
#if ENABLE_INPUT_SYSTEM
        return (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame) || GuardianMovil.Camara;
#else
        return Input.GetKeyDown(KeyCode.V);
#endif
    }

    private bool CPresionada()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.C);
#endif
    }

    private bool F10Presionado()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F10);
#endif
    }

    private bool F9Presionado()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F9);
#endif
    }

    private bool MPresionada()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.M);
#endif
    }

    /// <summary>Silencia el juego, o lo devuelve al volumen que tenía antes.</summary>
    private void Silenciar()
    {
        if (volumen > 0.001f)
        {
            volumenAntesDeSilenciar = volumen;
            AplicarVolumen(0f);
        }
        else AplicarVolumen(volumenAntesDeSilenciar > 0.05f ? volumenAntesDeSilenciar : 0.8f);
    }

    private static AudioClip Tic()
    {
        if (clipTic != null) return clipTic;
        int sr = 44100;
        int len = Mathf.RoundToInt(sr * 0.05f);
        float[] d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / sr;
            d[i] = Mathf.Sin(2f * Mathf.PI * 1400f * t) * Mathf.Exp(-t * 90f) * 0.8f;
        }
        clipTic = AudioClip.Create("tic", len, 1, sr, false);
        clipTic.SetData(d, 0);
        return clipTic;
    }

    void LateUpdate()
    {
        if (jugador == null || cam == null) return;

        GameManager gm = GameManager.Instance;
        bool jugando = gm != null && gm.estado == GameManager.Estado.Jugando && !gm.pausado;
        bool enMenu  = gm != null && gm.estado == GameManager.Estado.Menu;
        AplicarModoAlCuerpo();

        if (jugando)
        {
            yaw += LeerMouseX() * sensibilidadMouse;
            // Piloto automático: la cámara de 3ª persona va detrás del Guardián.
            if (SeguirJugador && Modo == 2)
            {
                yaw = Mathf.LerpAngle(yaw, jugador.eulerAngles.y, 1.8f * Time.deltaTime);
                pitch = Mathf.Lerp(pitch, 20f, 1.5f * Time.deltaTime);
            }

            // Vertical: el mouse hacia arriba levanta la vista.
            float dy = LeerMouseY() * sensibilidadVertical;
            float pmin = PrimeraPersona ? -70f : (Modo == 1 ? 45f : PITCH_MIN);
            float pmax = PrimeraPersona ?  75f : (Modo == 1 ? 85f : PITCH_MAX);
            pitch = Mathf.Clamp(pitch + (invertirVertical ? dy : -dy), pmin, pmax);
            if (Modo == 2) pitchTercera = pitch;

            // Rueda del mouse: acerca y aleja la camara.
            float rueda = LeerRueda();
            if (Mathf.Abs(rueda) > 0.01f)
                distancia = Mathf.Clamp(distancia - rueda * 0.012f, DIST_MIN, DIST_MAX);

            // TAB: plano grande de la ciudad.
            bool tabAhora = TabPresionado();
            if (tabAhora && !tabAntes) mapaGrande = !mapaGrande;
            tabAntes = tabAhora;
        }

        Camera c = camara != null ? camara : cam.GetComponent<Camera>();
        float fovObjetivo = 60f;

        // ---------------------------------------------------------- VICTORIA: cámara que gira alrededor del Guardián
        if (gm != null && gm.estado == GameManager.Estado.Ganado && GuardianCelebracion.EnCelebracion)
        {
            float k = GuardianCelebracion.Progreso;
            Vector3 centro = jugador.position + Vector3.up * 1.3f;
            float ang = yaw * Mathf.Deg2Rad + k * Mathf.PI * 0.9f;
            float r = Mathf.Lerp(8.5f, 5.2f, Mathf.SmoothStep(0f, 1f, k));
            Vector3 p = centro + new Vector3(Mathf.Sin(ang) * r, Mathf.Lerp(3.2f, 1.6f, k), Mathf.Cos(ang) * r);
            cam.position = Vector3.Lerp(cam.position, p, 4f * Time.unscaledDeltaTime);
            cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(centro - cam.position), 6f * Time.unscaledDeltaTime);
            if (c != null) c.fieldOfView = Mathf.Lerp(c.fieldOfView, 48f, 3f * Time.unscaledDeltaTime);
            return;
        }

        // ---------------------------------------------------------- MENÚ: vuelo lento
        if (enMenu)
        {
            // Detrás del menú la cámara sobrevuela la ciudad: el menú "respira".
            float t = Time.unscaledTime * 0.06f;
            Vector3 centro = jugador.position + Vector3.up * 2f;
            Vector3 p = centro + new Vector3(Mathf.Sin(t) * 46f, 26f + Mathf.Sin(t * 1.7f) * 4f, Mathf.Cos(t) * 46f);
            cam.position = Vector3.Lerp(cam.position, p, 2f * Time.unscaledDeltaTime);
            // Mira un poco por encima del Guardián para que el tercio de arriba sea cielo con nubes (NubesCielo).
            Vector3 miraMenu = centro + Vector3.up * 13f;
            cam.rotation = Quaternion.Slerp(cam.rotation, Quaternion.LookRotation(miraMenu - cam.position), 3f * Time.unscaledDeltaTime);
            if (c != null) c.fieldOfView = Mathf.Lerp(c.fieldOfView, 55f, 2f * Time.unscaledDeltaTime);
            yaw = cam.eulerAngles.y;
            return;
        }

        Vector3 deseada;
        Vector3 mira = jugador.position + Vector3.up * 1.4f;

        if (PrimeraPersona)
        {
            // ------------------------------------------------ 1ª PERSONA: ojos del Guardián
            Vector3 ojos = jugador.position + Vector3.up * 1.62f;
            // Balanceo de cabeza al caminar (head bob): sensación de pasos.
            CharacterController ccj = jugador.GetComponent<CharacterController>();
            float velJ = ccj != null ? new Vector3(ccj.velocity.x, 0f, ccj.velocity.z).magnitude : 0f;
            Quaternion soloYaw = Quaternion.Euler(0f, yaw, 0f);
            if (velJ > 0.5f && ccj.isGrounded)
            {
                bob += Time.deltaTime * velJ * 1.9f;
                ojos += Vector3.up * Mathf.Sin(bob * 2f) * 0.045f + (soloYaw * Vector3.right) * Mathf.Cos(bob) * 0.03f;
            }
            cam.position = ojos + (soloYaw * Vector3.forward) * 0.18f;
            cam.rotation = Quaternion.Euler(pitch, yaw, 0f);
            modoAplicadoPrevio = Modo;
            AplicarSacudida(c, 72f, 0.5f);
            return;
        }

        if (Modo == 1)
        {
            // ------------------------------------------------ AÉREA: vista de estratega
            float alto = Mathf.Clamp(distancia * 2.1f, 22f, 48f);
            deseada = mira + Quaternion.Euler(pitch, yaw, 0f) * new Vector3(0f, 0f, -alto);
            fovObjetivo = 50f;
        }
        else
        {
            // ------------------------------------------------ 3ª PERSONA
            deseada = mira + Quaternion.Euler(pitch, yaw, 0f) * new Vector3(0f, 0f, -distancia);

            // Si hay una pared entre el Guardián y la cámara, la cámara se acerca:
            // antes se metía dentro de los edificios y no se veía nada.
            Vector3 d = deseada - mira;
            float dist = d.magnitude;
            if (dist > 0.05f)
            {
                Vector3 dirCam = d / dist;
                bool qht = Physics.queriesHitTriggers;
                Physics.queriesHitTriggers = false;

                RaycastHit[] golpes = Physics.SphereCastAll(mira, 0.42f, dirCam, dist,
                                                            ~0, QueryTriggerInteraction.Ignore);
                float libre = dist;
                for (int i = 0; i < golpes.Length; i++)
                {
                    RaycastHit h = golpes[i];
                    if (h.distance < 0.05f) continue;
                    if (h.collider == null) continue;
                    if (h.collider.transform.IsChildOf(jugador)) continue;
                    if (h.distance < libre) libre = h.distance;
                }
                Physics.queriesHitTriggers = qht;

                deseada = mira + dirCam * Mathf.Max(2.6f, libre - 0.25f);
            }

            // Correr abre un poco el campo de visión: se siente la velocidad.
            CharacterController ccj = jugador.GetComponent<CharacterController>();
            float velJ = ccj != null ? new Vector3(ccj.velocity.x, 0f, ccj.velocity.z).magnitude : 0f;
            fovObjetivo = 60f + Mathf.Clamp01((velJ - 5.5f) / 3f) * 7f;
        }

        // Que no se entierre en el piso cuando la vista baja del todo.
        float piso = jugador.position.y;
        RaycastHit suelo;
        if (Physics.Raycast(deseada + Vector3.up * 30f, Vector3.down, out suelo, 80f,
                            ~0, QueryTriggerInteraction.Ignore))
            piso = Mathf.Max(piso, suelo.point.y);
        if (Modo == 2 && deseada.y < piso + 0.85f) deseada.y = piso + 0.85f;

        // Al cambiar de modo la cámara viaja suave a su nueva posición.
        if (modoAplicadoPrevio != Modo) { transicion = 1f; modoAplicadoPrevio = Modo; }
        transicion = Mathf.MoveTowards(transicion, 0f, Time.deltaTime * 1.5f);
        float suave = Mathf.Lerp(11f, 3.5f, transicion);
        cam.position = Vector3.Lerp(cam.position, deseada, suave * Time.deltaTime);
        cam.LookAt(mira);
        AplicarSacudida(c, fovObjetivo, 1f);
    }

    private int modoAplicadoPrevio = -1;
    private float transicion;
    private float bob;

    /// <summary>Sacudida por "trauma" (ruido Perlin, no azar puro: no marea) + FOV suave.</summary>
    private void AplicarSacudida(Camera c, float fov, float escala)
    {
        if (c != null) c.fieldOfView = Mathf.Lerp(c.fieldOfView, fov, 6f * Time.deltaTime);
        if (trauma <= 0.001f) return;
        float s = trauma * trauma * escala;
        float t = Time.unscaledTime * 25f;
        cam.position += cam.right * (Mathf.PerlinNoise(t, 0f) - 0.5f) * 0.9f * s
                      + cam.up    * (Mathf.PerlinNoise(0f, t) - 0.5f) * 0.9f * s;
        cam.rotation *= Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(t, t) - 0.5f) * 8f * s);
        trauma = Mathf.MoveTowards(trauma, 0f, Time.unscaledDeltaTime * 1.6f);
    }

    private float LeerMouseX()
    {
        if (GuardianMovil.Activo) return GuardianMovil.Mirar.x;    // arrastre táctil
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.delta.ReadValue().x : 0f;
#else
        return Input.GetAxis("Mouse X") * 10f;
#endif
    }

    private float LeerMouseY()
    {
        if (GuardianMovil.Activo) return GuardianMovil.Mirar.y;
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.delta.ReadValue().y : 0f;
#else
        return Input.GetAxis("Mouse Y") * 10f;
#endif
    }

    private float LeerRueda()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
        return Input.GetAxis("Mouse ScrollWheel") * 120f;
#endif
    }

    private bool TabPresionado()
    {
#if ENABLE_INPUT_SYSTEM
        return (Keyboard.current != null && Keyboard.current.tabKey.isPressed) || GuardianMovil.Mapa;
#else
        return Input.GetKey(KeyCode.Tab);
#endif
    }

    /// <summary>
    /// Pausa con ESC o con P. Van las dos porque el Game View del editor se queda
    /// con la tecla ESC (la usa para soltar el foco), así que probando dentro de
    /// Unity la pausa parecía no funcionar aunque en el .exe sí funcione. Con P
    /// se puede comprobar en los dos lados, y de paso ESC queda libre para quien
    /// lo use por costumbre.
    /// </summary>
    private bool EscPresionado()
    {
#if ENABLE_INPUT_SYSTEM
        if (GuardianMovil.Pausa) return true;
        if (Keyboard.current == null) return false;
        return Keyboard.current.escapeKey.wasPressedThisFrame
            || Keyboard.current.pKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
#endif
    }

    void OnGUI()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // La interfaz se ESCALA con la resolución: en Full HD o 4K ya no sale
        // diminuta (se diseñó para ~760 px de alto).
        escUI = Mathf.Clamp(Mathf.Min(Screen.height / 800f, Screen.width / 1360f), 0.7f, 2.4f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(escUI, escUI, 1f));
        EstiloBotones();

        if (verFps)
        {
            Color fc = fps >= 50f ? new Color(0.45f, 1f, 0.62f)
                     : fps >= 30f ? new Color(1f, 0.85f, 0.35f)
                                  : new Color(1f, 0.5f, 0.45f);
            GUI.Label(new Rect(SW - 130, 2, 120, 22),
                Mathf.RoundToInt(fps) + " FPS",
                Txt(15, FontStyle.Bold, fc, TextAnchor.MiddleRight));
        }

        if (!hudVisible)
        {
            // Modo foto (F9): solo un recordatorio chiquito en la esquina.
            GUI.Label(new Rect(SW - 150, SH - 26, 140, 20), "F9 = ver HUD",
                Txt(11, FontStyle.Normal, new Color(1f, 1f, 1f, 0.45f), TextAnchor.MiddleRight));
            return;
        }

        if (gm.pausado) { Pausa(gm); return; }

        switch (gm.estado)
        {
            case GameManager.Estado.Menu: Menu(gm); break;
            case GameManager.Estado.Jugando: HUD(gm); break;
            default: Fin(gm); break;
        }
    }

    // ============================ HUD ============================

    private void HUD(GameManager gm)
    {
        // Borde rojo latiendo: la ciudad está por colapsar de basura.
        float peligro = gm.maxContaminacion > 0f
            ? Mathf.InverseLerp(gm.maxContaminacion * 0.78f, gm.maxContaminacion, gm.contaminacion)
            : 0f;
        if (peligro > 0.01f)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0.92f, 0.16f, 0.12f,
                                  peligro * (0.22f + 0.18f * Mathf.Sin(Time.unscaledTime * 5f)));
            const float g = 26f;
            GUI.DrawTexture(new Rect(0, 0, SW, g), texBlanco);
            GUI.DrawTexture(new Rect(0, SH - g, SW, g), texBlanco);
            GUI.DrawTexture(new Rect(0, 0, g, SH), texBlanco);
            GUI.DrawTexture(new Rect(SW - g, 0, g, SH), texBlanco);
            GUI.color = prev;
        }

        // ---------- Panel izquierdo: TODO con iconos, casi sin palabras ----------
        GUI.DrawTexture(new Rect(14, 12, 320, 206), texPanel);
        GUI.DrawTexture(new Rect(14, 12, 320, 4), texAccent);

        // Fila 1: pin + nombre de la zona + chip de nivel
        Ico(new Rect(22, 20, 24, 24), "pin");
        GUIStyle stZona = Txt(gm.ZonaNombre.Length > 24 ? 13 : 15, FontStyle.Bold, new Color(0.8f, 0.95f, 0.85f), TextAnchor.MiddleLeft);
        stZona.wordWrap = false; stZona.clipping = TextClipping.Clip;
        GUI.Label(new Rect(50, 20, 222, 24), gm.ZonaNombre, stZona);
        Rect chipNv = new Rect(274, 22, 52, 20);
        GUI.DrawTexture(chipNv, texCaja);
        GUI.Label(chipNv, "Nv " + gm.nivel,
            Txt(12, FontStyle.Bold, new Color(0.6f, 0.95f, 0.7f), TextAnchor.MiddleCenter));

        // Fila 2: señal de la zona (peatón verde = segura · carro naranja = tráfico)
        string icoZona = gm.modoRecorrido ? "mapa" : gm.ZonaPeatonal ? "peaton" : "carro";
        string txtZona = gm.modoRecorrido ? "Recorrido libre"
                       : gm.ZonaPeatonal ? "Zona segura" : "¡Cuidado, tráfico!";
        Color badgeCol = gm.modoRecorrido ? new Color(0.62f, 0.90f, 1f)
                       : gm.ZonaPeatonal  ? new Color(0.50f, 0.90f, 0.65f)
                                          : new Color(0.98f, 0.68f, 0.20f);
        float kz = gm.ZonaPeatonal || gm.modoRecorrido ? 1f : GuardianIconos.Latido(5f, 0.10f);
        Ico(GuardianIconos.Escalar(new Rect(22, 47, 24, 24), kz), icoZona);
        GUI.Label(new Rect(50, 47, 260, 24), txtZona,
            Txt(13, FontStyle.Bold, badgeCol, TextAnchor.MiddleLeft));

        // Fila 3: reloj + tiempo  ·  estrella + puntaje
        if (gm.esperandoAcopio)
        {
            float k = GuardianIconos.Latido(6f, 0.12f);
            Ico(GuardianIconos.Escalar(new Rect(22, 76, 28, 28), k), "flecha", new Color(0.55f, 1f, 0.78f));
            GUI.Label(new Rect(54, 76, 120, 28), "ACOPIO",
                Txt(17, FontStyle.Bold, new Color(0.55f, 1f, 0.78f), TextAnchor.MiddleLeft));
        }
        else if (gm.modoRecorrido)
        {
            Ico(new Rect(22, 76, 28, 28), "reloj");
            GUI.Label(new Rect(54, 76, 120, 28), "LIBRE",
                Txt(22, FontStyle.Bold, new Color(0.62f, 0.90f, 1f), TextAnchor.MiddleLeft));
        }
        else
        {
            int min = (int)(gm.tiempoRestante / 60f);
            int seg = (int)(gm.tiempoRestante % 60f);
            bool urge = gm.tiempoRestante < 20f;
            Color tCol = urge ? new Color(1f, 0.5f, 0.5f) : Color.white;
            float k = urge ? GuardianIconos.Latido(9f, 0.14f) : 1f;
            Ico(GuardianIconos.Escalar(new Rect(22, 76, 28, 28), k), "reloj");
            GUI.Label(new Rect(54, 74, 110, 32), string.Format("{0:0}:{1:00}", min, seg),
                TxtF(fNumeros, 26, tCol, TextAnchor.MiddleLeft));
        }

        // Puntaje que CUENTA hacia arriba y "salta" al ganar puntos.
        if (gm.puntaje != puntajeAnterior)
        {
            if (gm.puntaje > puntajeAnterior) popPuntaje = 1f;
            puntajeAnterior = gm.puntaje;
        }
        puntajeMostrado = Mathf.MoveTowards(puntajeMostrado, gm.puntaje,
            Mathf.Max(20f, Mathf.Abs(gm.puntaje - puntajeMostrado) * 4f) * Time.unscaledDeltaTime);
        popPuntaje = Mathf.MoveTowards(popPuntaje, 0f, Time.unscaledDeltaTime * 2.5f);
        Ico(GuardianIconos.Escalar(new Rect(170, 76, 28, 28), 1f + popPuntaje * 0.35f), "estrella");
        GUI.Label(new Rect(202, 74, 130, 32), Mathf.RoundToInt(puntajeMostrado).ToString(),
            TxtF(fNumeros, 26 + Mathf.RoundToInt(popPuntaje * 8f),
                Color.Lerp(Color.white, new Color(0.5f, 1f, 0.6f), popPuntaje), TextAnchor.MiddleLeft));

        // Fila 4: reciclaje + recicladas  ·  fuego + racha
        Ico(new Rect(22, 108, 28, 28), "reciclaje");
        GUI.Label(new Rect(54, 106, 110, 32), gm.recicladas + " / " + gm.basuraTotal,
            TxtF(fNumeros, 24, Color.white, TextAnchor.MiddleLeft));

        // Racha de segregacion: llama que crece y late al sumar.
        if (gm.racha >= 2)
        {
            int multi = Mathf.Clamp(1 + (gm.racha - 1) / 3, 1, 5);
            float desde = Time.unscaledTime - gm.ultimoAcierto;
            float latido = Mathf.Clamp01(1f - desde * 2.2f);           // se apaga en medio segundo
            Color tono = (multi >= 4) ? new Color(1f, 0.78f, 0.25f)
                       : (multi >= 2) ? new Color(0.55f, 1f, 0.72f)
                                      : new Color(0.75f, 0.88f, 1f);
            float tam = 26f + Mathf.Min(multi, 5) * 2f + latido * 8f;
            Ico(new Rect(184 - tam / 2f, 122 - tam / 2f, tam, tam), "fuego");
            GUI.Label(new Rect(202, 108, 130, 28),
                gm.racha + (multi > 1 ? "  x" + multi : ""),
                Txt(Mathf.RoundToInt(17 + latido * 3f), FontStyle.Bold, tono, TextAnchor.MiddleLeft));
        }

        // Fila 5: mochila con los residuos que llevas (dibujo + cantidad)
        bool llena = gm.cargaActual >= gm.capacidadCarga;
        float km = llena ? GuardianIconos.Latido(7f, 0.12f) : 1f;
        Ico(GuardianIconos.Escalar(new Rect(20, 140, 32, 32), km), "mochila");
        GUI.Label(new Rect(52, 156, 40, 18), gm.cargaActual + "/" + gm.capacidadCarga,
            Txt(11, FontStyle.Bold, llena ? new Color(1f, 0.6f, 0.4f) : new Color(0.85f, 0.88f, 0.92f),
                TextAnchor.MiddleLeft));
        float fx = 92f;
        for (int i = 0; i < Residuo.TIPOS; i++)
        {
            TipoResiduo t = Residuo.Desde(i);
            int n = gm.CuantosLlevo(t);
            if (n <= 0) continue;
            Rect ficha = new Rect(fx, 140, 44, 32);
            Color antesF = GUI.color;
            GUI.color = new Color(Residuo.Tinte(t).r, Residuo.Tinte(t).g, Residuo.Tinte(t).b, 0.9f);
            GUI.DrawTexture(new Rect(ficha.x, ficha.yMax - 5f, ficha.width, 5f), texBlanco);
            GUI.color = antesF;
            GuardianIconos.Residuo(new Rect(ficha.x, ficha.y, 28, 28), t);
            GUI.Label(new Rect(ficha.x + 24, ficha.y + 6, 22, 20), "x" + n,
                Txt(13, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft));
            fx += 46f;
        }

        // Fila 6: CONTAMINACIÓN (la única forma de perder). Reemplaza a los
        // corazones: un golpe ya no quita vida, solo hace caer un residuo.
        contaminacionMostrada = Mathf.Lerp(contaminacionMostrada,
            Mathf.Clamp01(gm.contaminacion / gm.maxContaminacion), Time.unscaledDeltaTime * 4f);
        float f = contaminacionMostrada;          // la barra se desliza, no salta
        float kg = f > 0.8f ? GuardianIconos.Latido(8f, 0.15f) : 1f;
        Ico(GuardianIconos.Escalar(new Rect(20, 178, 32, 32), kg), "contaminacion");
        Rect barra = new Rect(58, 187, 200, 14);
        GUI.DrawTexture(barra, texVidaOff);
        Texture2D col = f < 0.5f ? texVerde : (f < 0.8f ? texNaranja : texRojo);
        GUI.DrawTexture(new Rect(barra.x, barra.y, barra.width * f, barra.height), col);
        GUI.Label(new Rect(barra.xMax + 8, 180, 70, 28), Mathf.RoundToInt(f * 100f) + " %",
            Txt(17, FontStyle.Bold, f < 0.5f ? new Color(0.6f, 1f, 0.65f) : f < 0.8f ? new Color(1f, 0.75f, 0.35f) : new Color(1f, 0.45f, 0.4f), TextAnchor.MiddleLeft));

        TablaColores();
        Minimapa(gm);
        Marcas(gm);

        // Barra de controles: teclas dibujadas + icono de lo que hacen.
        if (!GuardianMovil.Activo && !gm.HayLeccion && HudCompleto(gm))
            BarraTeclas(SW - 14f, SH - 38f, ATAJOS_HUD);

        // Chip de cámara arriba al centro + aviso grande al cambiar.
        Rect chip = new Rect(SW / 2f - 70f, 10f, 140f, 26f);
        GUI.DrawTexture(chip, texPanel);
        Ico(new Rect(chip.x + 6, chip.y + 2, 22, 22), "camara");
        GUI.Label(new Rect(chip.x + 30, chip.y, chip.width - 34, chip.height), NOMBRE_MODO[Modo],
            Txt(12, FontStyle.Bold, new Color(0.8f, 0.92f, 1f), TextAnchor.MiddleCenter));
        if (Time.unscaledTime < avisoModoHasta)
        {
            float a = Mathf.Clamp01((avisoModoHasta - Time.unscaledTime) / 0.5f);
            Ico(new Rect(SW / 2f - 32f, SH * 0.30f - 64f, 64f, 64f), "camara", new Color(1f, 1f, 1f, a));
            GUI.Label(new Rect(0, SH * 0.30f, SW, 50), NOMBRE_MODO[Modo].ToUpper(),
                Txt(34, FontStyle.Bold, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter));
        }
        if (PrimeraPersona)
        {
            // Mira central en primera persona.
            Color antes = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.DrawTexture(new Rect(SW / 2f - 1f, SH / 2f - 7f, 2f, 14f), texBlanco);
            GUI.DrawTexture(new Rect(SW / 2f - 7f, SH / 2f - 1f, 14f, 2f), texBlanco);
            GUI.color = antes;
        }

        TarjetaZona(gm);
        if (HudCompleto(gm)) Pista(gm);
        if (gm.HayAviso) Aviso(gm);
        if (gm.HayLeccion) Leccion(gm);
    }

    /// <summary>
    /// Señala en pantalla el contenedor que hace falta (con la distancia) y los
    /// residuos cercanos. Sin esto, buscar el color correcto sería a ciegas.
    /// </summary>
    private void Marcas(GameManager gm)
    {
        if (camara == null || jugador == null) return;

        if (botes != null)
        {
            for (int i = 0; i < botes.Length; i++)
            {
                RecycleBin b = botes[i];
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                if (gm.CuantosLlevo(b.acepta) <= 0) continue;

                Vector2 p; bool dentro;
                if (!Proyectar(b.transform.position + Vector3.up * 3.4f, out p, out dentro)) continue;

                float d = Vector3.Distance(jugador.position, b.transform.position);
                Color c = Residuo.Tinte(b.acepta);

                Rect r = new Rect(p.x - 36f, p.y - 13f, 72f, 26f);
                Color antes = GUI.color;
                GUI.color = c;
                GUI.DrawTexture(r, texBlanco);
                GUI.color = antes;
                GUI.Label(r, (dentro ? "" : "> ") + Mathf.RoundToInt(d) + " m",
                    Txt(12, FontStyle.Bold, ContrasteSobre(c), TextAnchor.MiddleCenter));
            }
        }

        // Cuando falta entregar en el acopio, ese es EL objetivo: marca grande.
        if (gm.esperandoAcopio && acopios != null)
        {
            for (int i = 0; i < acopios.Length; i++)
            {
                PuntoAcopioZona a = acopios[i];
                if (a == null || !a.gameObject.activeInHierarchy) continue;
                if (a.zona != gm.zonaActual) continue;

                Vector2 p; bool dentro;
                if (!Proyectar(a.transform.position + Vector3.up * 4.2f, out p, out dentro)) continue;

                float d = Vector3.Distance(jugador.position, a.transform.position);
                Rect r = new Rect(p.x - 92f, p.y - 17f, 184f, 34f);

                Color antes = GUI.color;
                GUI.color = new Color(0.30f, 0.95f, 0.60f);
                GUI.DrawTexture(r, texBlanco);
                GUI.color = antes;

                GUI.Label(r, (dentro ? "PUNTO DE ACOPIO  " : "> PUNTO DE ACOPIO  ")
                           + Mathf.RoundToInt(d) + " m",
                    Txt(14, FontStyle.Bold, new Color(0.05f, 0.14f, 0.09f), TextAnchor.MiddleCenter));
            }
        }

        if (residuos != null && gm.cargaActual < gm.capacidadCarga)
        {
            for (int i = 0; i < residuos.Length; i++)
            {
                TrashItem t = residuos[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (Vector3.Distance(jugador.position, t.transform.position) > 45f) continue;

                Vector2 p; bool dentro;
                if (!Proyectar(t.transform.position + Vector3.up * 1.3f, out p, out dentro)) continue;
                if (!dentro) continue;

                Color antes = GUI.color;
                GUI.color = Residuo.Tinte(t.tipo);
                GUI.DrawTexture(new Rect(p.x - 5f, p.y - 5f, 10f, 10f), texBlanco);
                GUI.color = antes;
            }
        }
    }

    /// <summary>
    /// Minimapa (radar) del lado derecho: el Guardián al centro, los contenedores
    /// con el color de la norma y los residuos como puntitos. Arriba del mapa es
    /// siempre hacia donde mira la cámara. Sin esto la ciudad es grande y uno
    /// termina dando vueltas buscando el contenedor correcto.
    /// </summary>
    /// <summary>
    /// Minimapa.
    ///
    /// Antes era una caja oscura con cuadritos de colores flotando: sin calles ni
    /// nada de referencia no se entendia donde quedaba nada, y leia como ruido.
    /// Ahora dibuja PRIMERO la cuadricula de calles —que ya viene horneada en
    /// RedVial— y encima los marcadores. Con las calles de fondo el mapa se lee
    /// de un vistazo: se ve la manzana en la que estas y hacia donde doblar.
    ///
    /// El truco para las calles es rotar la GUI entera alrededor del centro: las
    /// vias corren en X o en Z del mundo, asi que dibujadas sin rotar son
    /// rectangulos rectos, y la rotacion las orienta con la camara de una sola vez.
    /// </summary>
    // HUD limpio para el video: minimapa, tutorial y barra de teclas se ven los
    // primeros 10 s de cada nivel y después se esconden (TAB muestra el plano).
    private int hudPartida = -1;
    private float hudHasta;
    private bool HudCompleto(GameManager gm)
    {
        if (gm.partidaId != hudPartida) { hudPartida = gm.partidaId; hudHasta = Time.unscaledTime + 10f; }
        return Time.unscaledTime < hudHasta;
    }

    private void Minimapa(GameManager gm)
    {
        if (jugador == null) return;

        // TAB abre el plano grande. El radar de la esquina servia para orientarse
        // a la vuelta de la esquina, pero para ubicar un contenedor al otro lado
        // de la ciudad quedaba corto, y en una ventana angosta ni se alcanzaba a
        // ver. El plano grande abarca el doble de ciudad y se centra en pantalla.
        if (mapaGrande)
        {
            float G = Mathf.Clamp(Mathf.Min(SW, SH) * 0.76f, 240f, 720f);
            DibujarMapa(gm, new Rect((SW - G) * 0.5f, (SH - G) * 0.5f, G, G), 160f);
            return;
        }

        if (!HudCompleto(gm)) return;      // a los 10 s se esconde: TAB abre el plano grande

        // Tamano segun la ventana, y SIEMPRE dentro de la pantalla: antes eran
        // 200 px fijos pegados al borde y en ventanas chicas el mapa se cortaba.
        float S = Mathf.Clamp(Mathf.Min(SW, SH) * 0.26f, 128f, 200f);
        float mx = Mathf.Max(8f, SW  - S - 14f);
        float my = Mathf.Clamp(150f, 8f, Mathf.Max(8f, SH - S - 12f));
        DibujarMapa(gm, new Rect(mx, my, S, S), 75f);
    }

    // ---- Sensibilidad del mouse (ajustable y guardada) ----
    private float sensBaseX = -1f, sensBaseY;
    private float FactorSens => PlayerPrefs.GetFloat("guardian_sens", 1f);
    private void CambiarSensibilidad(float d)
    {
        if (sensBaseX < 0f) { sensBaseX = sensibilidadMouse; sensBaseY = sensibilidadVertical; }
        float f = Mathf.Clamp(FactorSens + d, 0.3f, 2.5f);
        PlayerPrefs.SetFloat("guardian_sens", f);
        sensibilidadMouse = sensBaseX * f; sensibilidadVertical = sensBaseY * f;
    }

    private float proxPeligros;
    private readonly List<KeyValuePair<Transform, string>> peligros = new List<KeyValuePair<Transform, string>>();

    private void DibujarMapa(GameManager gm, Rect marco, float alcance)
    {
        float S = marco.width;

        GUI.DrawTexture(marco, texCard);                 // fondo: las manzanas
        GUI.DrawTexture(new Rect(marco.x, marco.y, marco.width, 3f), texAccent);

        GUI.BeginGroup(marco);                           // nada se sale del recuadro

        Vector2 c = new Vector2(S / 2f, S / 2f + 9f);
        float esc = (S / 2f - 14f) / alcance;
        float radio = S / 2f - 14f;

        float ry = yaw * Mathf.Deg2Rad;
        float sn = Mathf.Sin(ry), cs = Mathf.Cos(ry);
        Color guardado = GUI.color;

        // ---------- Calles de fondo ----------
        RedVial rv = RedVial.Instancia;
        if (rv != null && rv.centros != null)
        {
            Matrix4x4 antes = GUI.matrix;
            // Rotación alrededor del centro del mapa. Se arma a mano (en vez de
            // GUIUtility.RotateAroundPivot) para que funcione con la GUI escalada.
            Vector3 piv = new Vector3(marco.x + c.x, marco.y + c.y, 0f);
            GUI.matrix = antes * Matrix4x4.Translate(piv)
                               * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -yaw))
                               * Matrix4x4.Translate(-piv);

            float mt = rv.medioTramo * esc;              // media longitud del tramo
            float mc = rv.mediaCalzada * esc;            // media anchura de calzada

            // OPACO a proposito. Con transparencia, cada losa de calle se sumaba
            // a la de al lado y los cruces salian mas claros que los tramos: el
            // mapa se veia apelmazado, como manchas, en vez de una cuadricula.
            // Con color solido el solape no acumula y la trama queda limpia.
            GUI.color = new Color(0.34f, 0.37f, 0.42f, 1f);
            int n = Mathf.Min(rv.centros.Count, rv.ejes.Count);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = rv.centros[i] - jugador.position;
                if (Mathf.Abs(d.x) > alcance + 20f || Mathf.Abs(d.z) > alcance + 20f) continue;

                float px = c.x + d.x * esc;
                float py = c.y - d.z * esc;               // el norte del mundo va arriba

                if ((rv.ejes[i] & 1) != 0)                // corre en X
                    GUI.DrawTexture(new Rect(px - mt, py - mc, mt * 2f, mc * 2f), texBlanco);
                if ((rv.ejes[i] & 2) != 0)                // corre en Z
                    GUI.DrawTexture(new Rect(px - mc, py - mt, mc * 2f, mt * 2f), texBlanco);
            }

            // Eje de la calzada, apenas insinuado: da sensacion de calle.
            GUI.color = new Color(0.46f, 0.49f, 0.54f, 1f);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = rv.centros[i] - jugador.position;
                if (Mathf.Abs(d.x) > alcance + 20f || Mathf.Abs(d.z) > alcance + 20f) continue;

                float px = c.x + d.x * esc;
                float py = c.y - d.z * esc;

                if ((rv.ejes[i] & 1) != 0)
                    GUI.DrawTexture(new Rect(px - mt, py - 0.5f, mt * 2f, 1f), texBlanco);
                if ((rv.ejes[i] & 2) != 0)
                    GUI.DrawTexture(new Rect(px - 0.5f, py - mt, 1f, mt * 2f), texBlanco);
            }

            GUI.color = guardado;
            GUI.matrix = antes;
        }

        // ---------- Residuos tirados ----------
        if (residuos != null)
            for (int i = 0; i < residuos.Length; i++)
            {
                TrashItem t = residuos[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                Vector2 q;
                if (!EnRadar(t.transform.position, c, esc, alcance, sn, cs, out q)) continue;

                GUI.color = new Color(0f, 0f, 0f, 0.55f);         // sombra, para que resalte
                GUI.DrawTexture(new Rect(q.x - 3.5f, q.y - 3.5f, 7f, 7f), texBlanco);
                GUI.color = Residuo.Tinte(t.tipo);
                GUI.DrawTexture(new Rect(q.x - 2.5f, q.y - 2.5f, 5f, 5f), texBlanco);
                GUI.color = guardado;
            }

        // ---------- Contenedores ----------
        if (botes != null)
            for (int i = 0; i < botes.Length; i++)
            {
                RecycleBin b = botes[i];
                if (b == null || !b.gameObject.activeInHierarchy) continue;

                Vector2 q;
                bool dentro = EnRadar(b.transform.position, c, esc, alcance, sn, cs, out q);
                bool util = gm.CuantosLlevo(b.acepta) > 0;
                float t = util ? 14f : 10f;

                // El que hace falta AHORA late, para encontrarlo sin pensarlo.
                if (util)
                {
                    float pulso = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                    GUI.color = new Color(1f, 1f, 1f, 0.45f + 0.45f * pulso);
                    GUI.DrawTexture(new Rect(q.x - t / 2f - 3f, q.y - t / 2f - 3f, t + 6f, t + 6f), texBlanco);
                }

                // Icono del tacho pintado con su color NTP (antes era un cuadradito).
                GUI.color = guardado;
                float ti = t * 1.6f;
                GuardianIconos.Contenedor(new Rect(q.x - ti / 2f, q.y - ti / 2f, ti, ti), b.acepta);

                // Fuera del alcance: una flechita en el borde en vez de nada.
                if (!dentro)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.5f);
                    GUI.DrawTexture(new Rect(q.x - 1.5f, q.y - 1.5f, 3f, 3f), texBlanco);
                }
                GUI.color = guardado;
            }

        // ---------- Bicicletas ----------
        Bicicleta[] bicis = FindObjectsByType<Bicicleta>(FindObjectsSortMode.None);
        for (int i = 0; i < bicis.Length; i++)
        {
            if (bicis[i] == null) continue;
            Vector2 q;
            if (!EnRadar(bicis[i].transform.position, c, esc, alcance, sn, cs, out q)) continue;

            GUI.color = guardado;
            Ico(new Rect(q.x - 8f, q.y - 8f, 16f, 16f), "bici");
        }

        // ---------- Punto de acopio ----------
        if (acopios != null)
            for (int i = 0; i < acopios.Length; i++)
            {
                PuntoAcopioZona a = acopios[i];
                if (a == null || !a.gameObject.activeInHierarchy) continue;
                if (!gm.modoRecorrido && a.zona != gm.zonaActual) continue;

                Vector2 q;
                EnRadar(a.transform.position, c, esc, alcance, sn, cs, out q);
                float t = gm.esperandoAcopio ? 16f : 11f;

                GUI.color = guardado;
                float tp = t * 1.7f * (gm.esperandoAcopio ? GuardianIconos.Latido(6f, 0.15f) : 1f);
                Ico(new Rect(q.x - tp / 2f, q.y - tp, tp, tp), "pin",
                    gm.esperandoAcopio ? Color.white : new Color(0.75f, 0.8f, 0.85f));
            }

        // ---------- Peligros: enemigos y quemas de basura ----------
        if (Time.unscaledTime > proxPeligros)
        {
            proxPeligros = Time.unscaledTime + 1f;
            peligros.Clear();
            foreach (EnemigoRata e in FindObjectsByType<EnemigoRata>(FindObjectsSortMode.None)) peligros.Add(new KeyValuePair<Transform, string>(e.transform, "rata"));
            foreach (NubeToxica e in FindObjectsByType<NubeToxica>(FindObjectsSortMode.None)) peligros.Add(new KeyValuePair<Transform, string>(e.transform, "humo"));
            foreach (JefeBasuron e in FindObjectsByType<JefeBasuron>(FindObjectsSortMode.None)) if (!e.Muerto) peligros.Add(new KeyValuePair<Transform, string>(e.transform, "rey"));
            foreach (QuemaBasura e in FindObjectsByType<QuemaBasura>(FindObjectsSortMode.None)) peligros.Add(new KeyValuePair<Transform, string>(e.transform, "fuego"));
        }
        foreach (KeyValuePair<Transform, string> pe in peligros)
        {
            if (pe.Key == null || !pe.Key.gameObject.activeInHierarchy) continue;
            Vector2 q;
            if (!EnRadar(pe.Key.position, c, esc, alcance, sn, cs, out q)) continue;
            float tm = pe.Value == "rey" ? 22f : 14f;
            Ico(new Rect(q.x - tm / 2f, q.y - tm / 2f, tm, tm), pe.Value);
        }
        GUI.color = guardado;

        // ---------- El Guardián: flecha al centro ----------
        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(c.x - 5f, c.y - 5f, 10f, 10f), texBlanco);
        GUI.color = new Color(0.35f, 0.95f, 0.60f);
        GUI.DrawTexture(new Rect(c.x - 3.5f, c.y - 3.5f, 7f, 7f), texBlanco);
        for (int k = 0; k < 7; k++)                       // punta triangular hacia arriba
        {
            float w = 7f - k;
            GUI.DrawTexture(new Rect(c.x - w / 2f, c.y - 6f - k, w, 1f), texBlanco);
        }
        GUI.color = guardado;

        // ---------- Norte ----------
        Vector2 nte = new Vector2(c.x - sn * radio * 0.92f, c.y - cs * radio * 0.92f);
        GUI.Label(new Rect(nte.x - 8f, nte.y - 8f, 16f, 16f), "N",
            Txt(11, FontStyle.Bold, new Color(1f, 0.85f, 0.45f), TextAnchor.MiddleCenter));

        // Marco interior, para que el mapa no se funda con el fondo del juego.
        GUI.color = new Color(1f, 1f, 1f, 0.16f);
        GUI.DrawTexture(new Rect(0f, S - 1f, S, 1f), texBlanco);
        GUI.DrawTexture(new Rect(0f, 0f, 1f, S), texBlanco);
        GUI.DrawTexture(new Rect(S - 1f, 0f, 1f, S), texBlanco);
        GUI.color = guardado;

        GUI.DrawTexture(new Rect(0f, 3f, S, 19f), texSombra);
        GUI.Label(new Rect(10f, 4f, S - 20f, 18f),
            "MAPA · " + (int)alcance + " m" + (mapaGrande ? "  ·  TAB cierra" : "  ·  TAB"),
            Txt(11, FontStyle.Bold, new Color(0.80f, 0.90f, 1f), TextAnchor.MiddleLeft));

        GUI.EndGroup();
    }

    private bool EnRadar(Vector3 mundo, Vector2 c, float esc, float alcance,
                         float sn, float cs, out Vector2 q)
    {
        Vector3 d = mundo - jugador.position;
        float adelante = d.x * sn + d.z * cs;       // eje hacia donde mira la cámara
        float lado     = d.x * cs - d.z * sn;

        Vector2 v = new Vector2(lado, adelante);
        bool dentro = v.magnitude <= alcance;
        if (!dentro && v.sqrMagnitude > 0.0001f) v = v.normalized * alcance;

        q = new Vector2(c.x + v.x * esc, c.y - v.y * esc);
        return dentro;
    }

    private bool Proyectar(Vector3 mundo, out Vector2 p, out bool dentro)
    {
        Vector3 sp = camara.WorldToScreenPoint(mundo);
        sp.x /= escUI; sp.y /= escUI;            // píxeles reales → unidades de la GUI escalada
        bool detras = sp.z <= 0f;
        p = new Vector2(sp.x, SH - sp.y);
        if (detras) { p.x = SW - sp.x; p.y = SH - 86f; }

        const float mx = 48f, my = 74f;
        dentro = !detras && p.x > mx && p.x < SW - mx
                          && p.y > my && p.y < SH - my;
        p.x = Mathf.Clamp(p.x, mx, SW - mx);
        p.y = Mathf.Clamp(p.y, my, SH - my);
        return true;
    }

    /// <summary>
    /// Tabla NTP 900.058-2019 siempre visible, ahora en dibujos:
    /// tacho de cada color = el residuo que va dentro.
    /// </summary>
    private void TablaColores()
    {
        float w = 232f, h = 134f;
        Rect r = new Rect(SW - w - 14, 12, w, h);
        GUI.DrawTexture(r, texPanel);
        Ico(new Rect(r.x + 8, r.y + 4, 20, 20), "reciclaje");
        GUI.Label(new Rect(r.x + 32, r.y + 4, w - 40, 20), "NTP 900.058",
            Txt(12, FontStyle.Bold, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleLeft));

        // Cinco columnas: tacho pintado arriba, residuo abajo. Se ilumina el
        // tacho que te sirve para lo que llevas en la mochila.
        GameManager gm = GameManager.Instance;
        float cw = (w - 12f) / Residuo.TIPOS;
        for (int i = 0; i < Residuo.TIPOS; i++)
        {
            TipoResiduo t = Residuo.Desde(i);
            float x = r.x + 6f + i * cw;
            bool llevo = gm != null && gm.CuantosLlevo(t) > 0;
            if (llevo)
            {
                Color antes = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.12f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f));
                GUI.DrawTexture(new Rect(x + 1, r.y + 26, cw - 2, h - 30), texBlanco);
                GUI.color = antes;
            }
            float k = llevo ? GuardianIconos.Latido(6f, 0.08f) : 1f;
            GuardianIconos.Contenedor(GuardianIconos.Escalar(new Rect(x + 2, r.y + 26, cw - 4, 50), k), t);
            GuardianIconos.Residuo(new Rect(x + 4, r.y + 82, cw - 8, 44), t);
        }
    }

    /// <summary>
    /// Tutorial del primer nivel como TIRA DE DIBUJOS:
    /// 1) teclas + basura → mochila · 2) mochila → tacho de su color · 3) ✔ + estrella.
    /// </summary>
    private void Pista(GameManager gm)
    {
        if (string.IsNullOrEmpty(gm.pista)) return;

        float w = 460f, h = 76f;
        Rect r = new Rect(SW / 2f - w / 2f, SH - 196f, w, h);
        GUI.DrawTexture(r, texSombra);
        Color antes = GUI.color;
        GUI.color = new Color(1f, 0.85f, 0.35f);
        GUI.DrawTexture(new Rect(r.x, r.y, 5f, r.height), texBlanco);
        GUI.color = antes;

        // El residuo de ejemplo va cambiando: se ven los cinco tipos.
        TipoResiduo ej = Residuo.Desde(Mathf.FloorToInt(Time.unscaledTime / 1.2f) % Residuo.TIPOS);
        if (gm.cargaActual > 0) ej = gm.Carga[0];
        float k = GuardianIconos.Latido(5f, 0.08f);
        float x = r.x + 16f, y = r.y + 8f, s = 42f;

        switch (gm.PasoTutorial)
        {
            case 0:
                if (GuardianMovil.Activo) Ico(new Rect(x, y, s, s), "peaton");
                else { Tecla(new Rect(x, y + 8f, 58f, 26f), "WASD"); x += 16f; }
                x += s + 4f;
                Ico(new Rect(x, y + 6f, 28f, 30f), "flecha", new Color(1f, 0.9f, 0.55f)); x += 34f;
                GuardianIconos.Residuo(GuardianIconos.Escalar(new Rect(x, y, s, s), k), ej); x += s + 4f;
                Ico(new Rect(x, y + 6f, 28f, 30f), "flecha", new Color(1f, 0.9f, 0.55f)); x += 34f;
                Ico(new Rect(x, y, s, s), "mochila"); x += s + 8f;
                break;
            case 1:
                Ico(new Rect(x, y, s, s), "mochila"); x += s + 4f;
                Ico(new Rect(x, y + 6f, 28f, 30f), "flecha", new Color(1f, 0.9f, 0.55f)); x += 34f;
                GuardianIconos.ContenedorCon(GuardianIconos.Escalar(new Rect(x, y - 2f, s + 4f, s + 4f), k), ej); x += s + 8f;
                Ico(new Rect(x, y + 4f, 34f, 34f), "mapa"); x += 40f;
                break;
            case 2:
                Ico(GuardianIconos.Escalar(new Rect(x, y, s, s), k), "ok"); x += s + 6f;
                Ico(GuardianIconos.Escalar(new Rect(x, y, s, s), k), "estrella"); x += s + 8f;
                break;
            default:
                Ico(new Rect(x, y, s, s), "info"); x += s + 8f;
                break;
        }
        GUI.Label(new Rect(x, r.y, r.xMax - x - 10f, h - 14f), gm.pista,
            Txt(17, FontStyle.Bold, new Color(1f, 0.90f, 0.55f), TextAnchor.MiddleLeft));
        // Puntitos de progreso del tutorial
        for (int i = 0; i < 3; i++)
        {
            Color c = i <= gm.PasoTutorial ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 1f, 1f, 0.25f);
            Color a0 = GUI.color; GUI.color = c;
            GUI.DrawTexture(new Rect(r.center.x - 24f + i * 18f, r.yMax - 10f, 10f, 4f), texBlanco);
            GUI.color = a0;
        }
    }

    /// <summary>
    /// Aviso de la acción como PICTOGRAMA (residuo → tacho, ✔/✖).
    /// Si el aviso no tiene dibujo (racha cortada, jefe, etc.) se muestra el texto.
    /// </summary>
    private void Aviso(GameManager gm)
    {
        if (gm.picto == GameManager.Picto.Ninguno)
        {
            float w0 = 640f, h0 = 40f;
            Rect r0 = new Rect(SW / 2f - w0 / 2f, SH - 108f, w0, h0);
            GUI.DrawTexture(r0, texSombra);
            Color a0 = GUI.color;
            GUI.color = gm.avisoColor;
            GUI.DrawTexture(new Rect(r0.x, r0.y, 5f, r0.height), texBlanco);
            GUI.color = a0;
            GUI.Label(r0, gm.aviso, Txt(17, FontStyle.Bold, gm.avisoColor, TextAnchor.MiddleCenter));
            return;
        }

        float w = 380f, h = 64f, s = 50f;
        Rect r = new Rect(SW / 2f - w / 2f, SH - 120f, w, h);
        GUI.DrawTexture(r, texSombra);
        Color antes = GUI.color;
        GUI.color = gm.avisoColor;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 4f), texBlanco);
        GUI.color = antes;

        float y = r.y + 8f, x;
        TipoResiduo res = gm.pictoResiduo, bote = gm.pictoBote;
        float k = GuardianIconos.Latido(7f, 0.07f);
        GUIStyle grande = Txt(22, FontStyle.Bold, gm.avisoColor, TextAnchor.MiddleLeft);

        switch (gm.picto)
        {
            case GameManager.Picto.Recoger:
                // botella → tacho BLANCO
                x = r.x + 40f;
                GuardianIconos.Residuo(new Rect(x, y, s, s), res); x += s + 8f;
                Ico(new Rect(x, y + 10f, 36f, 30f), "flecha", Residuo.Tinte(bote)); x += 44f;
                GuardianIconos.Contenedor(GuardianIconos.Escalar(new Rect(x, y - 2f, s + 4f, s + 4f), k), bote); x += s + 14f;
                GUI.Label(new Rect(x, r.y, r.xMax - x - 8f, h), Residuo.ColorNTP(bote), grande);
                break;

            case GameManager.Picto.Acierto:
                x = r.x + 30f;
                GuardianIconos.ContenedorCon(new Rect(x, y - 2f, s + 4f, s + 4f), bote); x += s + 10f;
                Ico(GuardianIconos.Escalar(new Rect(x, y + 4f, 42f, 42f), k), "ok"); x += 50f;
                Ico(new Rect(x, y + 8f, 34f, 34f), "estrella"); x += 38f;
                GUI.Label(new Rect(x, r.y, 120f, h), "+" + gm.pictoNum
                    + (gm.pictoMulti > 1 ? "  x" + gm.pictoMulti : ""), grande);
                break;

            case GameManager.Picto.Error:
                // lata → tacho AZUL ✖   ·   va en → tacho AMARILLO ✔
                w = 480f;
                r = new Rect(SW / 2f - w / 2f, r.y, w, h);
                GUI.DrawTexture(r, texSombra);
                GUI.color = new Color(1f, 0.4f, 0.35f);
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, 4f), texBlanco);
                GUI.color = antes;
                x = r.x + 18f;
                GuardianIconos.Residuo(new Rect(x, y, s, s), res); x += s + 4f;
                Ico(new Rect(x, y + 10f, 30f, 28f), "flecha", new Color(1f, 0.6f, 0.55f)); x += 34f;
                GuardianIconos.Contenedor(new Rect(x, y, s, s), bote);
                Ico(GuardianIconos.Escalar(new Rect(x + s - 22f, y + s - 24f, 26f, 26f), k), "error"); x += s + 22f;
                // separador
                GUI.color = new Color(1f, 1f, 1f, 0.25f);
                GUI.DrawTexture(new Rect(x - 10f, r.y + 10f, 2f, h - 20f), texBlanco);
                GUI.color = antes;
                GuardianIconos.Residuo(new Rect(x, y, s, s), res); x += s + 4f;
                Ico(new Rect(x, y + 10f, 30f, 28f), "flecha", new Color(0.55f, 1f, 0.65f)); x += 34f;
                GuardianIconos.ContenedorCon(GuardianIconos.Escalar(new Rect(x, y - 2f, s + 4f, s + 4f), k), res);
                Ico(new Rect(x + s - 18f, y + s - 22f, 26f, 26f), "ok"); x += s + 14f;
                GUI.Label(new Rect(x, r.y, r.xMax - x - 6f, h), Residuo.ColorNTP(res),
                    Txt(16, FontStyle.Bold, Color.Lerp(Residuo.Tinte(res), Color.white, 0.35f), TextAnchor.MiddleLeft));
                break;

            case GameManager.Picto.Tira:
            {
                string[] tira = gm.pictoTira ?? new string[0];
                GUIStyle stT = Txt(19, FontStyle.Bold, gm.avisoColor, TextAnchor.MiddleLeft);
                float anchoTxt = stT.CalcSize(new GUIContent(gm.aviso)).x;
                float s2 = 44f, total = tira.Length * (s2 + 6f) + anchoTxt + 30f;
                w = Mathf.Max(260f, total + 24f);
                r = new Rect(SW / 2f - w / 2f, r.y, w, h);
                GUI.DrawTexture(r, texSombra);
                GUI.color = gm.avisoColor;
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, 4f), texBlanco);
                GUI.color = antes;
                x = r.x + (w - total) / 2f + 6f;
                float edad = Time.unscaledTime - gm.avisoDesde;
                for (int i = 0; i < tira.Length; i++)
                {
                    // Cada icono entra con un rebote, uno detrás de otro.
                    float ki = GuardianIconos.EaseOutBack(Mathf.Clamp01((edad - i * 0.07f) / 0.3f));
                    Rect ri = GuardianIconos.Escalar(new Rect(x, y + 2f, s2, s2), Mathf.Max(0.001f, ki));
                    IcoToken(ri, tira[i]);
                    x += s2 + 6f;
                }
                GUI.Label(new Rect(x + 6f, r.y, anchoTxt + 20f, h), gm.aviso, stT);
                break;
            }

            case GameManager.Picto.Lleno:
                x = r.x + 70f;
                Ico(GuardianIconos.Escalar(new Rect(x, y, s, s), k), "mochila");
                Ico(new Rect(x + s - 20f, y + s - 24f, 26f, 26f), "error"); x += s + 14f;
                Ico(new Rect(x, y + 10f, 36f, 30f), "flecha", new Color(1f, 0.85f, 0.4f)); x += 44f;
                Ico(new Rect(x, y, s, s), "contenedor", new Color(0.7f, 0.9f, 0.75f)); x += s + 10f;
                GUI.Label(new Rect(x, r.y, r.xMax - x - 6f, h), "¡Llena!", grande);
                break;
        }
    }

    /// <summary>
    /// Tarjeta con el POR QUÉ detrás del error: dibujo del residuo + frase corta.
    /// </summary>
    private void Leccion(GameManager gm)
    {
        float w = 620f, h = 50f;
        Rect r = new Rect(SW / 2f - w / 2f, SH - 52f, w, h);

        GUI.DrawTexture(r, texCaja);
        Color antes = GUI.color;
        GUI.color = new Color(1f, 0.84f, 0.35f);
        GUI.DrawTexture(new Rect(r.x, r.y, 5f, r.height), texBlanco);
        GUI.color = antes;

        Ico(new Rect(r.x + 12f, r.y + 7f, 36f, 36f), "info");
        GUI.Label(new Rect(r.x + 56f, r.y + 3f, r.width - 66f, r.height - 6f), gm.leccion,
            Txt(13, FontStyle.Normal, new Color(0.90f, 0.92f, 0.95f), TextAnchor.MiddleLeft));
    }

    // ============================ MENÚ ============================

    private void Menu(GameManager gm)
    {
        // Fondo: la ciudad sobrevolada por la cámara, con viñeta suave.
        Color fondoAntes = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.42f);
        GUI.DrawTexture(new Rect(0, 0, SW, SH), texFondo);
        GUI.color = fondoAntes;

        if (verCreditos) { Creditos(); return; }
        GUI.enabled = !verAjustes && !verLogros;  // con un panel abierto, el menú no responde

        // Residuos que flotan y suben despacio por detrás (vida en el menú).
        for (int i = 0; i < 14; i++)
        {
            float vel = 18f + (i * 7) % 13;
            float y = SH + 60f - ((Time.unscaledTime * vel + i * 97f) % (SH + 140f));
            float x = ((i * 173f) % SW) + Mathf.Sin(Time.unscaledTime * 0.6f + i) * 30f;
            float t = 34f + (i % 4) * 8f;
            GuardianIconos.Dibujar(new Rect(x, y, t, t), i % 3 == 0 ? "reciclaje" : GuardianIconos.NombreResiduo(Residuo.Desde(i % Residuo.TIPOS)),
                new Color(1f, 1f, 1f, 0.28f));
        }

        if (!verAjustes && !verLogros) CintaDatos();

        // Tarjeta central con marco de hojas (clase de UI) y franja roja y blanca (identidad wanka).
        Rect card = C(0, 26, 760, 572);
        Marco9(new Rect(card.x - 34, card.y - 30, card.width + 68, card.height + 62), texMarcoHojas, 398, 415, 396, 339, 0.2f);
        GUI.DrawTexture(card, texCard);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 7), texRojo);
        GUI.DrawTexture(new Rect(card.x, card.y + 7, card.width, 3), texBlanco);
        GUI.DrawTexture(new Rect(card.x, card.yMax - 4, card.width, 4), texRojo);

        // Insignia del logo sobre el borde superior (flota un poco).
        Texture2D logo = GuardianIconos.Get("logo");
        float flota = Mathf.Sin(Time.unscaledTime * 1.6f) * 4f;
        if (logo != null) GUI.DrawTexture(C(0, -258 + flota, 112, 112), logo, ScaleMode.ScaleToFit, true);

        int tamTitulo = Mathf.RoundToInt(42f + Mathf.Sin(Time.unscaledTime * 2.2f) * 1.2f);
        GUI.Label(C(3, -175, 740, 56), "GUARDIÁN DE HUANCAYO", TxtF(fTitulo, tamTitulo, new Color(0f, 0f, 0f, 0.6f), TextAnchor.MiddleCenter));
        GUI.Label(C(0, -178, 740, 56), "GUARDIÁN DE HUANCAYO", TxtF(fTitulo, tamTitulo, Color.white, TextAnchor.MiddleCenter));
        GUI.Label(C(0, -140, 740, 24), "Valle del Mantaro · Junín · Perú",
            Txt(16, FontStyle.Bold, new Color(0.96f, 0.74f, 0.36f), TextAnchor.MiddleCenter));
        GUI.Label(C(0, -119, 740, 20), "ODS 11 · Ciudades y Comunidades Sostenibles",
            Txt(13, FontStyle.Normal, new Color(0.50f, 0.88f, 0.68f), TextAnchor.MiddleCenter));

        // Cómo se juega, en dibujos: basura → mochila → tacho de su color ✔
        Rect caja = C(0, -62, 660, 76);
        GUI.DrawTexture(caja, texCaja);
        {
            TipoResiduo ej = Residuo.Desde(Mathf.FloorToInt(Time.unscaledTime / 1.1f) % Residuo.TIPOS);
            float k = GuardianIconos.Latido(4f, 0.07f);
            float s = 50f, y = caja.y + 4f, x = caja.x + 110f;
            if (GuardianMovil.Activo) Ico(new Rect(x, y, s, s), "peaton");
            else Tecla(new Rect(x - 6f, y + 12f, 66f, 28f), "WASD");
            x += s + 18f;
            Ico(new Rect(x, y + 12f, 34f, 28f), "flecha", new Color(1f, 0.85f, 0.4f)); x += 46f;
            GuardianIconos.Residuo(GuardianIconos.Escalar(new Rect(x, y, s, s), k), ej); x += s + 12f;
            Ico(new Rect(x, y + 12f, 34f, 28f), "flecha", new Color(1f, 0.85f, 0.4f)); x += 46f;
            Ico(new Rect(x, y, s, s), "mochila"); x += s + 12f;
            Ico(new Rect(x, y + 12f, 34f, 28f), "flecha", new Color(1f, 0.85f, 0.4f)); x += 46f;
            GuardianIconos.ContenedorCon(GuardianIconos.Escalar(new Rect(x, y - 2f, s + 4f, s + 4f), k), ej); x += s + 12f;
            Ico(new Rect(x, y + 6f, 38f, 38f), "ok");
            GUI.Label(new Rect(caja.x, caja.yMax - 21f, caja.width, 20f), "Cada residuo a SU color",
                Txt(13, FontStyle.Bold, new Color(1f, 0.88f, 0.5f), TextAnchor.MiddleCenter));
        }

        // Leyenda NTP
        float total = Residuo.TIPOS * 132f;
        float x0 = SW / 2f - total / 2f;
        for (int i = 0; i < Residuo.TIPOS; i++)
        {
            TipoResiduo t = Residuo.Desde(i);
            Rect chip = new Rect(x0 + i * 132f, SH / 2f - 6f, 124f, 50f);
            GUI.DrawTexture(chip, texCaja);
            Color antesC = GUI.color; GUI.color = Residuo.Tinte(t);
            GUI.DrawTexture(new Rect(chip.x, chip.yMax - 5f, chip.width, 5f), texBlanco);
            GUI.color = antesC;
            GuardianIconos.Contenedor(new Rect(chip.x + 2, chip.y + 4, 32, 38), t);
            GuardianIconos.Residuo(new Rect(chip.x + 30, chip.y + 8, 28, 30), t);
            GUIStyle et = Txt(10, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            et.wordWrap = false;
            GUI.Label(new Rect(chip.x + 58, chip.y + 4, chip.width - 58, 40), Residuo.Nombre(t).Replace(" Y ", "\ny "), et);
        }

        // Récords con iconos
        {
            Rect fila = C(0, 64, 520, 28);
            float x = fila.x + 20f;
            Ico(new Rect(x, fila.y, 26, 26), "trofeo");
            GUI.Label(new Rect(x + 30, fila.y - 2, 120, 30), gm.Record.ToString(), TxtF(fNumeros, 24, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleLeft));
            x += 180f;
            Ico(new Rect(x, fila.y, 26, 26), "reciclaje");
            GUI.Label(new Rect(x + 30, fila.y - 2, 120, 30), gm.MejorTasa + " %", TxtF(fNumeros, 24, new Color(0.55f, 1f, 0.7f), TextAnchor.MiddleLeft));
            x += 170f;
            Ico(new Rect(x, fila.y, 26, 26), "pin");
            GUI.Label(new Rect(x + 30, fila.y - 2, 120, 30), "ZONA " + gm.NivelMaximo, TxtF(fNumeros, 24, new Color(0.75f, 0.88f, 1f), TextAnchor.MiddleLeft));
        }

        // JUGAR: botón grande con halo que late.
        Rect jugar = C(0, 124, 300, 58);
        float pulso = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
        Color aJ = GUI.color;
        GUI.color = new Color(0.35f, 1f, 0.6f, 0.18f + 0.22f * pulso);
        GUI.DrawTexture(new Rect(jugar.x - 6f - pulso * 4f, jugar.y - 6f - pulso * 4f, jugar.width + 12f + pulso * 8f, jugar.height + 12f + pulso * 8f), texBlanco);
        GUI.color = aJ;
        GUIStyle bJ = new GUIStyle(GUI.skin.button) { fontSize = 26 };
        if (fNumeros != null) { bJ.font = fNumeros; bJ.fontStyle = FontStyle.Normal; }
        if (GUI.Button(jugar, "       JUGAR", bJ)) gm.Empezar();
        Ico(new Rect(jugar.x + 72, jugar.y + 13, 32, 32), "play");

        // Zonas: tarjetas ilustradas (pin + nombre + qué hay en cada una).
        string[] zonas = { "Centro", "Mercado", "Ribera" };
        string[][] peligro = { new[] { "peaton", "rata" }, new[] { "carro", "fuego" }, new[] { "rio", "rey" } };
        for (int i = 0; i < 3; i++)
        {
            Rect b = C(-200 + i * 200f, 204, 186, 62);
            bool alcanzada = gm.NivelMaximo >= i + 1;
            if (GUI.Button(b, "")) gm.EmpezarEn(i + 1);
            Ico(new Rect(b.x + 8, b.y + 8, 26, 26), "pin", alcanzada ? Color.white : new Color(0.6f, 0.6f, 0.6f));
            GUI.Label(new Rect(b.x + 36, b.y + 4, 140, 30), (i + 1) + " · " + zonas[i].ToUpper(),
                TxtF(fNumeros, 22, alcanzada ? Color.white : new Color(0.7f, 0.72f, 0.75f), TextAnchor.MiddleLeft));
            for (int k = 0; k < peligro[i].Length; k++)
                Ico(new Rect(b.x + 38 + k * 30, b.y + 34, 24, 24), peligro[i][k], new Color(1f, 1f, 1f, alcanzada ? 1f : 0.5f));
            if (alcanzada)
                for (int k = 0; k < 3; k++)
                    Ico(new Rect(b.xMax - 66 + k * 18, b.y + 38, 16, 16), "estrella", new Color(1f, 1f, 1f, 0.85f));
        }

        // Fila inferior: recorrido libre y ajustes.
        Rect rec = C(-200, 268, 240, 32);
        if (GUI.Button(rec, "      RECORRIDO LIBRE")) gm.EmpezarRecorrido();
        Ico(new Rect(rec.x + 14, rec.y + 4, 24, 24), "mapa");
        Rect lo = C(25, 268, 190, 32);
        if (GUI.Button(lo, "      LOGROS  " + GuardianLogros.Desbloqueados + "/" + GuardianLogros.LISTA.Length)) verLogros = !verLogros;
        Ico(new Rect(lo.x + 14, lo.y + 4, 24, 24), "trofeo");
        Rect aj = C(222, 268, 180, 32);
        if (GUI.Button(aj, "      AJUSTES")) verAjustes = !verAjustes;
        Ico(new Rect(aj.x + 18, aj.y + 4, 24, 24), "calidad");

        GUI.Label(new Rect(16, SH - 34, 200, 22), "v" + Application.version,
            Txt(12, FontStyle.Normal, new Color(0.8f, 0.85f, 0.9f, 0.6f), TextAnchor.MiddleLeft));

        GUI.enabled = true;
        if (verAjustes) Ajustes();
        else if (verLogros) Logros();
    }

    private bool verAjustes, verLogros;

    // ======================== EDUCATIVO ========================
    private int quizClave = -1;

    /// <summary>
    /// A los lados de la tarjeta de resultados: ¿SABÍAS QUE...? (dato real con
    /// fuente) a la izquierda y la PREGUNTA BONUS a la derecha.
    /// </summary>
    private void PanelesEducativos(GameManager gm, Rect card)
    {
        if (quizClave != gm.partidaId) { quizClave = gm.partidaId; GuardianEducacion.NuevaPregunta(); }
        float w = 232f, h = 330f;
        float xi = card.x - 34f - 10f - w, xd = card.xMax + 34f + 10f;
        if (xi < 4f || xd + w > SW - 4f) return;                     // pantalla angosta: no caben
        Rect izq = new Rect(xi, SH / 2f - h / 2f, w, h);
        Rect der = new Rect(xd, SH / 2f - h / 2f, w, h);

        // ---- ¿Sabías que...? ----
        GuardianEducacion.Dato dato = GuardianEducacion.DatoAzar(gm.partidaId * 7 + gm.nivel);
        GUI.DrawTexture(izq, texCard);
        GUI.DrawTexture(new Rect(izq.x, izq.y, izq.width, 4), texAccent);
        GUI.Label(new Rect(izq.x, izq.y + 10, w, 30), "¿SABÍAS QUE...?", TxtF(fNumeros, 26, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter));
        Ico(new Rect(izq.center.x - 36, izq.y + 50, 72, 72), dato.icono);
        GUIStyle tx = Txt(15, FontStyle.Normal, Color.white, TextAnchor.UpperCenter);
        tx.wordWrap = true;
        GUI.Label(new Rect(izq.x + 14, izq.y + 132, w - 28, 150), dato.texto, tx);
        GUI.Label(new Rect(izq.x + 10, izq.yMax - 30, w - 20, 20), "Fuente: " + dato.fuente,
            Txt(11, FontStyle.Italic, new Color(0.65f, 0.72f, 0.8f), TextAnchor.MiddleCenter));

        // ---- Pregunta bonus ----
        GUI.DrawTexture(der, texCard);
        GUI.DrawTexture(new Rect(der.x, der.y, der.width, 4), texAccent);
        GUI.Label(new Rect(der.x, der.y + 10, w, 30), "PREGUNTA BONUS", TxtF(fNumeros, 26, new Color(0.55f, 1f, 0.75f), TextAnchor.MiddleCenter));
        GUIStyle q = Txt(15, FontStyle.Normal, Color.white, TextAnchor.UpperCenter);
        q.wordWrap = true;
        GUI.Label(new Rect(der.x + 12, der.y + 48, w - 24, 66), "¿En qué tacho va " + GuardianEducacion.Pregunta.nombre + "?", q);

        int resp = GuardianEducacion.Respondida;
        // Teclado: 1 / 2 / 3 también responden (accesible y rápido).
        if (resp < 0 && Event.current.type == EventType.KeyDown)
        {
            KeyCode kc = Event.current.keyCode;
            int idx = kc == KeyCode.Alpha1 || kc == KeyCode.Keypad1 ? 0 : kc == KeyCode.Alpha2 || kc == KeyCode.Keypad2 ? 1 : kc == KeyCode.Alpha3 || kc == KeyCode.Keypad3 ? 2 : -1;
            if (idx >= 0) { GuardianEducacion.Responder(idx); Event.current.Use(); resp = GuardianEducacion.Respondida; }
        }
        for (int i = 0; i < 3; i++)
        {
            TipoResiduo t = GuardianEducacion.Opciones[i];
            Rect b = new Rect(der.x + 14 + i * 70f, der.y + 120, 64, 92);
            bool correcta = t == GuardianEducacion.Pregunta.tipo;
            if (resp >= 0)
            {
                Color an = GUI.color;
                GUI.color = correcta ? new Color(0.35f, 1f, 0.55f) : (i == resp ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 1f, 1f, 0.15f));
                GUI.DrawTexture(new Rect(b.x - 3, b.y - 3, b.width + 6, b.height + 6), texBlanco);
                GUI.color = an;
            }
            // Clic manual (más robusto que GUI.Button sobre esta tarjeta).
            Event ev = Event.current;
            bool encima = b.Contains(ev.mousePosition);
            GUI.Box(b, GUIContent.none, GUI.skin.button);
            if (encima && resp < 0)
            {
                Color an2 = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(b, texBlanco); GUI.color = an2;
            }
            if (resp < 0 && ev.type == EventType.MouseDown && encima) { GuardianEducacion.Responder(i); ev.Use(); }
            float k = resp >= 0 && correcta ? GuardianIconos.Latido(6f, 0.08f) : 1f;
            GuardianIconos.Contenedor(GuardianIconos.Escalar(new Rect(b.x + 8, b.y + 6, 48, 52), k), t);
            GUI.Label(new Rect(b.x, b.y + 62, b.width, 24), Residuo.ColorNTP(t), Txt(11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
        }

        if (resp >= 0)
        {
            bool ok = GuardianEducacion.Acerto;
            TipoResiduo bien = GuardianEducacion.Pregunta.tipo;
            Ico(new Rect(der.x + 14, der.y + 224, 34, 34), ok ? "ok" : "error");
            GUI.Label(new Rect(der.x + 54, der.y + 222, w - 60, 38), ok ? "¡Correcto!" : "Va en el " + Residuo.ColorNTP(bien),
                TxtF(fNumeros, 24, ok ? new Color(0.55f, 1f, 0.7f) : new Color(1f, 0.6f, 0.5f), TextAnchor.MiddleLeft));
            GUIStyle ex = Txt(12, FontStyle.Normal, new Color(0.82f, 0.87f, 0.92f), TextAnchor.UpperCenter);
            ex.wordWrap = true;
            GUI.Label(new Rect(der.x + 12, der.y + 264, w - 24, 60),
                Residuo.Nombre(bien) + ": " + Residuo.Clave(bien) + ".", ex);
        }
        else
            GUI.Label(new Rect(der.x + 10, der.y + 236, w - 20, 40), "Elige un tacho  (1 · 2 · 3)",
                Txt(13, FontStyle.Normal, new Color(0.7f, 0.78f, 0.86f, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 4f)), TextAnchor.MiddleCenter));
    }

    /// <summary>Cinta "¿Sabías que...?" arriba del menú: un dato real cada 9 s.</summary>
    private void CintaDatos()
    {
        float periodo = 9f;
        int idx = Mathf.FloorToInt(Time.unscaledTime / periodo);
        float t = Time.unscaledTime % periodo;
        float a = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((periodo - t) / 0.5f);
        GuardianEducacion.Dato d = GuardianEducacion.DatoAzar(idx);
        float w = Mathf.Min(SW - 40f, 900f);
        Rect r = new Rect(SW / 2f - w / 2f, 10f, w, 34f);
        Color an = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f * a);
        GUI.DrawTexture(r, texBlanco);
        GUI.color = an;
        Ico(new Rect(r.x + 8, r.y + 4, 26, 26), d.icono, new Color(1f, 1f, 1f, a));
        GUI.Label(new Rect(r.x + 40, r.y, 140, r.height), "¿SABÍAS QUE...?", TxtF(fNumeros, 20, new Color(1f, 0.85f, 0.4f, a), TextAnchor.MiddleLeft));
        GUIStyle st = Txt(13, FontStyle.Normal, new Color(1f, 1f, 1f, a), TextAnchor.MiddleLeft);
        st.clipping = TextClipping.Clip;
        GUI.Label(new Rect(r.x + 170, r.y, w - 180, r.height), d.texto, st);
    }

    /// <summary>Panel de logros: 12 medallas (en gris las que faltan, con su progreso).</summary>
    private void Logros()
    {
        Color a0 = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(0, 0, SW, SH), texBlanco);
        GUI.color = a0;

        Rect p = C(0, 20, 700, 470);
        Marco9(new Rect(p.x - 26, p.y - 24, p.width + 52, p.height + 48), texMarcoHojas, 398, 415, 396, 339, 0.16f);
        GUI.DrawTexture(p, texCard);
        GUI.Label(new Rect(p.x, p.y + 8, p.width, 40), "LOGROS  " + GuardianLogros.Desbloqueados + " / " + GuardianLogros.LISTA.Length,
            TxtF(fTitulo, 28, Color.white, TextAnchor.MiddleCenter));

        var L = GuardianLogros.LISTA;
        for (int i = 0; i < L.Length; i++)
        {
            int col = i % 3, fila = i / 3;
            Rect c = new Rect(p.x + 20 + col * 222f, p.y + 58 + fila * 86f, 214, 78);
            bool tiene = GuardianLogros.Tiene(L[i].id);
            GUI.DrawTexture(c, texCaja);
            if (tiene)
            {
                Color an = GUI.color; GUI.color = new Color(1f, 0.82f, 0.3f);
                GUI.DrawTexture(new Rect(c.x, c.y, 4, c.height), texBlanco);
                GUI.color = an;
            }
            Color tinte = tiene ? Color.white : new Color(0.35f, 0.38f, 0.42f, 0.9f);
            Ico(new Rect(c.x + 10, c.y + 12, 44, 44), "trofeo", tinte);
            Ico(new Rect(c.x + 34, c.y + 38, 26, 26), L[i].icono, tinte);
            GUI.Label(new Rect(c.x + 66, c.y + 6, c.width - 70, 26), L[i].nombre.ToUpper(),
                TxtF(fNumeros, 19, tiene ? Color.white : new Color(0.65f, 0.68f, 0.72f), TextAnchor.MiddleLeft));
            GUIStyle d = Txt(11, FontStyle.Normal, new Color(0.78f, 0.82f, 0.88f), TextAnchor.UpperLeft);
            d.wordWrap = true;
            GUI.Label(new Rect(c.x + 66, c.y + 30, c.width - 72, 30), L[i].desc, d);
            if (!tiene && L[i].meta > 1)
            {
                float f = Mathf.Clamp01(GuardianLogros.Valor(L[i].contador) / (float)L[i].meta);
                Rect bar = new Rect(c.x + 66, c.yMax - 12, c.width - 80, 5);
                GUI.DrawTexture(bar, texVidaOff);
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * f, bar.height), texVerde);
            }
        }
        if (GUI.Button(new Rect(p.center.x - 90, p.yMax - 50, 180, 38), "VOLVER")) verLogros = false;
    }

    /// <summary>Panel de ajustes (como en un juego publicado): calidad, sonido, cámara, mouse y pantalla.</summary>
    private void Ajustes()
    {
        Color a0 = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(0, 0, SW, SH), texBlanco);
        GUI.color = a0;

        Rect p = C(0, 20, 560, 376);
        Marco9(new Rect(p.x - 26, p.y - 24, p.width + 52, p.height + 48), texMarcoHojas, 398, 415, 396, 339, 0.16f);
        GUI.DrawTexture(p, texCard);
        GUI.Label(new Rect(p.x, p.y + 10, p.width, 40), "AJUSTES", TxtF(fTitulo, 30, Color.white, TextAnchor.MiddleCenter));

        float y = p.y + 66f, lx = p.x + 40f;
        // Calidad
        Ico(new Rect(lx, y, 28, 28), "calidad");
        for (int i = 0; i < 3; i++)
        {
            Rect b = new Rect(lx + 50 + i * 104f, y, 96, 28);
            Color an = GUI.color;
            if (i == calidad) GUI.color = new Color(0.55f, 1f, 0.75f);
            if (GUI.Button(b, NOMBRE_CALIDAD[i])) AplicarCalidad(i);
            GUI.color = an;
        }
        // Sonido
        y += 46f;
        BotonesVolumen(new Rect(lx + 4, y, 150, 28));
        // Cámara
        y += 46f;
        Ico(new Rect(lx, y, 28, 28), "camara");
        for (int i = 0; i < 3; i++)
        {
            Rect b = new Rect(lx + 50 + i * 136f, y, 128, 28);
            Color an = GUI.color;
            if (i == Modo) GUI.color = new Color(0.55f, 1f, 0.75f);
            if (GUI.Button(b, (i + 1) + " · " + NOMBRE_MODO[i])) { Modo = i; PlayerPrefs.SetInt("guardian_camara", i); }
            GUI.color = an;
        }
        // Mouse
        y += 46f;
        Ico(new Rect(lx, y, 28, 28), "raton");
        if (GUI.Button(new Rect(lx + 50, y, 32, 28), "-")) CambiarSensibilidad(-0.1f);
        GUI.Label(new Rect(lx + 84, y, 60, 28), Mathf.RoundToInt(FactorSens * 100f) + " %", Txt(14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
        if (GUI.Button(new Rect(lx + 146, y, 32, 28), "+")) CambiarSensibilidad(0.1f);
        Color ay = GUI.color;
        if (invertirVertical) GUI.color = new Color(0.55f, 1f, 0.75f);
        if (GUI.Button(new Rect(lx + 190, y, 80, 28), "Inv. Y")) { invertirVertical = !invertirVertical; PlayerPrefs.SetInt("guardian_invertirY", invertirVertical ? 1 : 0); }
        GUI.color = ay;
        if (!Application.isMobilePlatform && GUI.Button(new Rect(lx + 282, y, 170, 28), Screen.fullScreen ? "Ventana" : "Pantalla completa"))
            Screen.fullScreen = !Screen.fullScreen;

        // Dificultad (se aplica al empezar la próxima partida).
        y += 46f;
        Ico(new Rect(lx, y, 28, 28), "corazon");
        for (int i = 0; i < 3; i++)
        {
            Rect b = new Rect(lx + 50 + i * 104f, y, 96, 28);
            Color an = GUI.color;
            if (i == GameManager.Dificultad) GUI.color = i == 0 ? new Color(0.55f, 1f, 0.75f) : i == 1 ? new Color(1f, 0.9f, 0.5f) : new Color(1f, 0.6f, 0.55f);
            if (GUI.Button(b, GameManager.NOMBRE_DIFICULTAD[i])) GameManager.Dificultad = i;
            GUI.color = an;
        }
        string[] notaDif = { "5 vidas · más tiempo", "3 vidas", "2 vidas · menos tiempo" };
        GUI.Label(new Rect(lx + 366, y, 140, 28), notaDif[GameManager.Dificultad],
            Txt(11, FontStyle.Normal, new Color(0.75f, 0.8f, 0.86f), TextAnchor.MiddleLeft));

        if (GUI.Button(new Rect(p.center.x - 90, p.yMax - 52, 180, 38), "LISTO")) verAjustes = false;
    }

    private void Creditos()
    {
        Rect card = C(0, 0, 800, 520);
        GUI.DrawTexture(card, texCard);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 6), texRojo);

        GUI.Label(C(0, -216, 780, 40), "CRÉDITOS",
            Txt(28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));

        string[] lineas = {
            "Universidad Continental · Huancayo",
            "",
            "Curso: Desarrollo de Videojuegos · Prof. Guillermo Peña García",
            "Proyecto académico · ODS 11 Ciudades y Comunidades Sostenibles",
            "",
            "Segregación según la NTP 900.058-2019 (Norma Técnica Peruana)",
            "Motor: Unity 6 (URP)",
            "",
            "Agradecimientos: modelos y sonidos gratuitos de la Unity Asset Store",
            "(SimplePoly City, CityPeople, Church 3D, The Sound Guild y otros)",
        };
        for (int i = 0; i < lineas.Length; i++)
            GUI.Label(C(0, -172 + i * 22, 760, 22), lineas[i],
                Txt(14, i == 0 || i == 1 ? FontStyle.Bold : FontStyle.Normal,
                    i == 0 || i == 1 ? new Color(0.96f, 0.74f, 0.36f) : new Color(0.86f, 0.9f, 0.94f),
                    TextAnchor.MiddleCenter));

        if (GUI.Button(C(0, 206, 200, 40), "VOLVER")) verCreditos = false;
    }

    // ============================ RESULTADOS ============================

    private void Fin(GameManager gm)
    {
        // Primero la celebración (baile + cohetes); los resultados vienen después.
        if (gm.estado == GameManager.Estado.Ganado && GuardianCelebracion.EnCelebracion)
        {
            float k = GuardianCelebracion.Progreso;
            float entra = GuardianIconos.EaseOutBack(Mathf.Clamp01(k * 4f));
            float sale = Mathf.Clamp01((1f - k) * 6f);
            Color a0 = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.45f * sale);
            GUI.DrawTexture(new Rect(0, SH * 0.12f, SW, 120f), texBlanco);
            GUI.color = a0;
            int tam = Mathf.RoundToInt(54f * Mathf.Max(0.05f, entra));
            string txt = gm.CompletoLaCiudad ? "¡CIUDAD LIMPIA!" : "¡ZONA LIMPIA!";
            GUI.Label(new Rect(4, SH * 0.12f + 4f, SW, 90f), txt, TxtF(fTitulo, tam, new Color(0f, 0.15f, 0.05f, 0.7f * sale), TextAnchor.MiddleCenter));
            GUI.Label(new Rect(0, SH * 0.12f, SW, 90f), txt, TxtF(fTitulo, tam, new Color(0.55f, 1f, 0.65f, sale), TextAnchor.MiddleCenter));
            for (int i = 0; i < 5; i++)
            {
                float ki = GuardianIconos.EaseOutBack(Mathf.Clamp01(k * 4f - 0.3f - i * 0.12f));
                float x = SW / 2f - 2f * 52f + i * 52f;
                Ico(GuardianIconos.Escalar(new Rect(x - 22f, SH * 0.12f + 84f, 44f, 44f), Mathf.Max(0.001f, ki)), "estrella", new Color(1f, 1f, 1f, sale));
            }
            return;
        }

        GUI.DrawTexture(new Rect(0, 0, SW, SH), texFondo);
        bool gano = gm.estado == GameManager.Estado.Ganado;
        bool completo = gm.CompletoLaCiudad;

        string titulo = completo ? "¡CIUDAD LIMPIA!"
                      : gano ? "¡NIVEL " + gm.nivel + " COMPLETADO!"
                      : (gm.perdioPorTiempo ? "SE ACABÓ EL TIEMPO" : "PERDISTE");
        Color c = gano ? new Color(0.3f, 1f, 0.5f) : new Color(1f, 0.45f, 0.4f);

        Rect card = C(0, 0, 760, 580);
        PanelesEducativos(gm, card);
        Marco9(new Rect(card.x - 34, card.y - 30, card.width + 68, card.height + 62), texMarcoHojas, 398, 415, 396, 339, 0.2f);
        GUI.DrawTexture(card, texCard);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 6), gano ? texVerde : texRojo);

        GUI.Label(C(0, -208, 740, 60), titulo, TxtF(fTitulo, 38, c, TextAnchor.MiddleCenter));
        GUI.Label(C(0, -172, 740, 30),
            completo ? "Limpiaste las tres zonas: el Shullcas te lo agradece"
            : gano ? "¡Huancayo está más limpia!" : "El río Shullcas necesita tu ayuda",
            Txt(19, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter));

        // Tabla de resultados
        // Rango del Guardian: lo primero que se ve al terminar. Pesa la
        // segregacion, no el puntaje, porque recoger mucho y separar mal es
        // exactamente lo que el juego no debe premiar.
        Rect banda = C(0, -134, 520, 40);
        GUI.DrawTexture(banda, texSombra);
        Color tonoRango = gm.ColorRango();
        Color antesR = GUI.color;
        GUI.color = tonoRango;
        GUI.DrawTexture(new Rect(banda.x, banda.y, banda.width, 3f), texBlanco);
        GUI.DrawTexture(new Rect(banda.x, banda.yMax - 3f, banda.width, 3f), texBlanco);
        GUI.color = antesR;
        GUI.Label(banda, gm.Rango(), Txt(21, FontStyle.Bold, tonoRango, TextAnchor.MiddleCenter));

        Rect caja = C(0, -68, 620, 92);
        GUI.DrawTexture(caja, texCaja);
        Dato(caja, 0, "estrella",  "Puntaje", gm.puntaje.ToString());
        Dato(caja, 1, "reciclaje", "Reciclados", gm.recicladas + " / " + gm.basuraTotal);
        Dato(caja, 2, "ok",        "Bien segregados", gm.aciertos.ToString());
        Dato(caja, 3, "error",     "Errores", gm.errores.ToString());
        Dato(caja, 4, "fuego",     "Mejor racha", gm.mejorRacha.ToString());
        Dato(caja, 5, "trofeo",    "Récord", gm.Record.ToString());

        // Detalle por color: cuántos residuos de cada tipo se segregaron bien.
        float cw = 118f, chh = 42f;
        float cx0 = SW / 2f - (Residuo.TIPOS * cw) / 2f;
        float cy0 = SH / 2f - 18f;
        for (int i = 0; i < Residuo.TIPOS; i++)
        {
            TipoResiduo tt = Residuo.Desde(i);
            Rect fic = new Rect(cx0 + i * cw + 4f, cy0, cw - 8f, chh);
            GUI.DrawTexture(fic, texCaja);
            Color antesF = GUI.color; GUI.color = Residuo.Tinte(tt);
            GUI.DrawTexture(new Rect(fic.x, fic.yMax - 4f, fic.width, 4f), texBlanco);
            GUI.color = antesF;
            GuardianIconos.ContenedorCon(new Rect(fic.x + 8, fic.y + 2, 38, 38), tt);
            GUI.Label(new Rect(fic.x + 50, fic.y, fic.width - 54, chh), "x" + gm.AciertosDe(tt),
                Txt(19, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft));
        }

        int tasa = gm.TasaSegregacion;
        Color tc = tasa >= 90 ? new Color(0.4f, 1f, 0.6f)
                 : tasa >= 60 ? new Color(0.98f, 0.8f, 0.3f)
                              : new Color(1f, 0.55f, 0.5f);
        // Tasa como barra grande con el icono de reciclaje
        {
            Rect b = C(20, 60, 420, 22);
            Ico(new Rect(b.x - 40, b.y - 6, 32, 32), "reciclaje");
            GUI.DrawTexture(b, texVidaOff);
            Color a0 = GUI.color; GUI.color = tc;
            bool sinIntentos = gm.aciertos + gm.errores == 0;     // no segregó nada: no hay tasa que mostrar
            if (!sinIntentos) GUI.DrawTexture(new Rect(b.x, b.y, b.width * tasa / 100f, b.height), texBlanco);
            GUI.color = a0;
            GUI.Label(b, sinIntentos ? "—" : tasa + " %", Txt(16, FontStyle.Bold,
                sinIntentos ? Color.white : new Color(0.05f, 0.08f, 0.1f), TextAnchor.MiddleCenter));
        }

        // Equivalencia en peso: hace tangible lo que se acaba de hacer.
        float kg = gm.recicladas * 0.5f;
        {
            Rect fila = C(0, 90, 420, 28);
            Ico(new Rect(fila.x + 40, fila.y - 2, 30, 30), "contaminacion");
            GUI.Label(new Rect(fila.x + 76, fila.y, 320, 28),
                kg.ToString("0.0") + " kg fuera del Shullcas",
                Txt(16, FontStyle.Bold, new Color(0.55f, 0.88f, 1f), TextAnchor.MiddleLeft));
        }
        if (gano && gm.Perfecta)
        {
            float kk = GuardianIconos.Latido(4f, 0.1f);
            Ico(GuardianIconos.Escalar(C(-150, 116, 28, 28), kk), "estrella");
            GUI.Label(C(0, 116, 260, 26), "¡PERFECTA!  +50",
                Txt(17, FontStyle.Bold, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter));
            Ico(GuardianIconos.Escalar(C(150, 116, 28, 28), kk), "estrella");
        }

        // Mensaje educativo (ODS 11)
        GUI.Label(C(0, 128, 740, 22), Leccion(tasa),
            Txt(14, FontStyle.Normal, new Color(0.72f, 0.86f, 0.96f), TextAnchor.MiddleCenter));

        if (!string.IsNullOrEmpty(gm.ultimoRegistro))
            GUI.Label(C(0, 232, 740, 18), "Resultados guardados en: " + gm.ultimoRegistro,
                Txt(10, FontStyle.Normal, new Color(0.58f, 0.64f, 0.70f), TextAnchor.MiddleCenter));

        if (completo)
        {
            GUI.Label(C(0, 154, 740, 20),
                "De acá en adelante se repiten las zonas, pero con menos tiempo y más basura",
                Txt(13, FontStyle.Normal, new Color(0.70f, 0.78f, 0.86f), TextAnchor.MiddleCenter));
            if (GUI.Button(C(-135, 188, 260, 50), "SEGUIR JUGANDO")) gm.SiguienteNivel();
            if (GUI.Button(C( 135, 188, 240, 50), "VOLVER AL INICIO")) gm.VolverAlMenu();
        }
        else if (gano)
        {
            GUI.Label(C(0, 150, 740, 20), "Siguiente: " + gm.NombreDeNivel(gm.nivel + 1),
                Txt(13, FontStyle.Normal, new Color(0.70f, 0.78f, 0.86f), TextAnchor.MiddleCenter));
            if (GUI.Button(C(0, 188, 260, 50), "SIGUIENTE NIVEL")) gm.SiguienteNivel();
        }
        else
        {
            if (GUI.Button(C(-135, 188, 240, 50), "REINTENTAR")) gm.ReiniciarNivel();
            if (GUI.Button(C( 135, 188, 240, 50), "VOLVER AL INICIO")) gm.VolverAlMenu();
        }
    }

    private void Dato(Rect caja, int fila, string icono, string etiqueta, string valor)
    {
        // Dos columnas de tres filas: icono + palabra + número.
        float colW = caja.width / 2f;
        float x = caja.x + (fila / 3) * colW;
        float y = caja.y + 6f + (fila % 3) * 28f;
        Ico(new Rect(x + 16, y, 24, 24), icono);
        GUI.Label(new Rect(x + 46, y, colW * 0.6f, 24), etiqueta,
            Txt(14, FontStyle.Normal, new Color(0.82f, 0.87f, 0.92f), TextAnchor.MiddleLeft));
        GUI.Label(new Rect(x + colW * 0.55f, y, colW * 0.40f, 24), valor,
            Txt(16, FontStyle.Bold, Color.white, TextAnchor.MiddleRight));
    }

    private string Leccion(int tasa)
    {
        if (tasa >= 90)
            return "Bien segregado en la fuente, el residuo llega limpio al punto de acopio y se reaprovecha.";
        if (tasa >= 60)
            return "Revisa la tabla de colores: cada residuo tiene su contenedor (NTP 900.058-2019).";
        return "Lo que se mezcla ya no se puede reaprovechar: termina en el botadero o en el río.";
    }

    /// <summary>
    /// Pantalla de pausa. Antes solo tenía REANUDAR y REINICIAR; ahora además
    /// recuerda los controles y la regla del juego, deja bajarle el volumen y
    /// permite volver al menú. Quien evalúa el trabajo lo abre por primera vez
    /// y necesita poder recordar cómo se juega sin salir de la partida.
    /// </summary>
    private void Pausa(GameManager gm)
    {
        GUI.DrawTexture(new Rect(0, 0, SW, SH), texFondo);

        Rect card = C(0, 20, 760, 540);
        Marco9(new Rect(card.x - 34, card.y - 30, card.width + 68, card.height + 62), texMarcoHojas, 398, 415, 396, 339, 0.2f);
        GUI.DrawTexture(card, texCard);
        GUI.DrawTexture(new Rect(card.x, card.y, card.width, 5), texAccent);

        GUI.Label(C(0, -190, 740, 46), "PAUSA",
            TxtF(fTitulo, 36, Color.white, TextAnchor.MiddleCenter));
        GUI.Label(C(0, -156, 740, 22),
            "Zona " + (gm.zonaActual + 1) + " · " + gm.ZonaNombre + "   —   " +
            gm.recicladas + " de " + gm.basuraTotal + " residuos segregados",
            Txt(14, FontStyle.Normal, new Color(0.72f, 0.80f, 0.88f), TextAnchor.MiddleCenter));

        // Columna izquierda: controles como TECLAS DIBUJADAS + icono.
        GUI.DrawTexture(C(-182, -18, 330, 222), texCaja);
        Ico(C(-182, -112, 26, 22), "raton");
        if (GuardianMovil.Activo)
        {
            GUI.Label(C(-182, -40, 300, 80), "Joystick: mover\nArrastra: mirar\nSALTAR: espantar ratas",
                Txt(14, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
        }
        else
        {
            for (int i = 0; i < ATAJOS_PAUSA.Length; i++)
            {
                Rect celda = C(-262 + (i % 2) * 160f, -86 + (i / 2) * 32f, 150, 28);
                Tecla(new Rect(celda.x, celda.y + 2, 70, 24), ATAJOS_PAUSA[i].tecla);
                Ico(new Rect(celda.x + 76, celda.y, 28, 28), ATAJOS_PAUSA[i].icono);
                GUI.Label(new Rect(celda.x + 106, celda.y, 50, 28), ATAJOS_PAUSA[i].palabra,
                    Txt(10, FontStyle.Normal, new Color(0.82f, 0.87f, 0.92f), TextAnchor.MiddleLeft));
            }
        }

        // Columna derecha: la regla del juego en dibujos (NTP 900.058-2019).
        GUI.DrawTexture(C(182, -26, 330, 206), texCaja);
        {
            Rect cab = C(182, -100, 300, 44);
            TipoResiduo ej = Residuo.Desde(Mathf.FloorToInt(Time.unscaledTime / 1.1f) % Residuo.TIPOS);
            float x = cab.x + 40f;
            GuardianIconos.Residuo(new Rect(x, cab.y, 44, 44), ej); x += 50f;
            Ico(new Rect(x, cab.y + 10, 28, 24), "flecha", new Color(1f, 0.85f, 0.4f)); x += 34f;
            Ico(new Rect(x, cab.y, 44, 44), "mochila"); x += 50f;
            Ico(new Rect(x, cab.y + 10, 28, 24), "flecha", new Color(1f, 0.85f, 0.4f)); x += 34f;
            GuardianIconos.ContenedorCon(new Rect(x, cab.y - 2, 48, 48), ej);
        }
        float cw5 = 300f / Residuo.TIPOS;
        Rect zonaT = C(182, -4, 300, 110);
        for (int i = 0; i < Residuo.TIPOS; i++)
        {
            TipoResiduo t = Residuo.Desde(i);
            float x = zonaT.x + i * cw5;
            GuardianIconos.Contenedor(new Rect(x + 4, zonaT.y, cw5 - 8, 50), t);
            GuardianIconos.Residuo(new Rect(x + 8, zonaT.y + 54, cw5 - 16, 40), t);
            GUI.Label(new Rect(x - 4, zonaT.y + 92, cw5 + 8, 16), Residuo.Nombre(t).Split(' ')[0],
                Txt(9, FontStyle.Bold, new Color(0.85f, 0.9f, 0.95f), TextAnchor.MiddleCenter));
        }
        GUI.Label(C(182, 68, 306, 18), "NTP 900.058-2019",
            Txt(10, FontStyle.Normal, new Color(0.62f, 0.70f, 0.78f), TextAnchor.MiddleCenter));

        // Volumen, para poder bajarle sin salir de la partida.
        // Ajustes como en un juego publicado: volumen, sensibilidad del mouse
        // (se guarda), invertir eje Y y pantalla completa.
        BotonesVolumen(C(-210, 104, 150, 24));
        {
            Rect fila = C(30, 104, 210, 24);
            Ico(new Rect(fila.x, fila.y, 24, 24), "raton");
            if (GUI.Button(new Rect(fila.x + 28, fila.y, 30, 24), "-")) CambiarSensibilidad(-0.1f);
            GUI.Label(new Rect(fila.x + 60, fila.y, 50, 24), Mathf.RoundToInt(FactorSens * 100f) + " %",
                Txt(13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
            if (GUI.Button(new Rect(fila.x + 112, fila.y, 30, 24), "+")) CambiarSensibilidad(0.1f);
            Color a0 = GUI.color;
            if (invertirVertical) GUI.color = new Color(0.55f, 1f, 0.75f);
            if (GUI.Button(new Rect(fila.x + 148, fila.y, 58, 24), "Inv. Y")) { invertirVertical = !invertirVertical; PlayerPrefs.SetInt("guardian_invertirY", invertirVertical ? 1 : 0); }
            GUI.color = a0;
        }
        if (!Application.isMobilePlatform)
        {
            Rect bF = C(285, 104, 140, 24);
            if (GUI.Button(bF, Screen.fullScreen ? "Ventana" : "Pantalla completa")) Screen.fullScreen = !Screen.fullScreen;
        }

        // Mezclador: un control por BUS de audio (ver GuardianMezcla / F8).
        GUI.Label(C(0, 134, 700, 18), "MEZCLADOR (buses de audio)",
            Txt(11, FontStyle.Bold, new Color(1f, 0.85f, 0.4f), TextAnchor.MiddleCenter));
        for (int i = 0; i < 4; i++)
        {
            GuardianMezcla.Bus bus = (GuardianMezcla.Bus)i;
            Rect zona = C(-261 + i * 174, 156, 166, 22);
            GUI.Label(new Rect(zona.x, zona.y, 70, 22), GuardianMezcla.NOMBRES[i],
                Txt(11, FontStyle.Bold, new Color(0.85f, 0.9f, 0.95f), TextAnchor.MiddleLeft));
            float v0 = GuardianMezcla.Volumen(bus);
            float v1 = GUI.HorizontalSlider(new Rect(zona.x + 70, zona.y + 6, 92, 16), v0, 0f, 1f);
            if (Mathf.Abs(v1 - v0) > 0.001f) GuardianMezcla.FijarVolumen(bus, v1);
        }

        Rect bRe = C(-240, 208, 220, 46);
        if (GUI.Button(bRe, "      REANUDAR")) gm.TogglePausa();
        Ico(new Rect(bRe.x + 34, bRe.y + 11, 24, 24), "play");
        if (GUI.Button(C(0, 208, 220, 46), "REINICIAR NIVEL")) { gm.TogglePausa(); gm.ReiniciarNivel(); }
        if (GUI.Button(C(240, 208, 220, 46), "VOLVER AL MENÚ")) gm.VolverAlMenu();


    }

    // ---- Estilo de botones (una sola vez) ----
    private bool skinListo;

    /// <summary>
    /// Botones con esquinas redondeadas, borde superior claro y 3 estados
    /// (normal / encima / presionado): el jugador ve que el botón responde.
    /// </summary>
    private void EstiloBotones()
    {
        if (skinListo) return;
        skinListo = true;
        GUIStyle b = GUI.skin.button;
        b.normal.background   = Boton(new Color(0.16f, 0.22f, 0.30f), new Color(0.30f, 0.85f, 0.55f, 0.55f));
        b.hover.background    = Boton(new Color(0.20f, 0.42f, 0.34f), new Color(0.45f, 1f, 0.70f, 0.9f));
        b.active.background   = Boton(new Color(0.10f, 0.30f, 0.22f), new Color(0.30f, 0.85f, 0.55f, 1f));
        b.focused.background  = b.normal.background;
        b.normal.textColor = new Color(0.92f, 0.95f, 0.98f);
        b.hover.textColor  = Color.white;
        b.active.textColor = new Color(0.75f, 1f, 0.85f);
        b.fontStyle = FontStyle.Bold;
        b.fontSize = 14;
        if (fTexto != null) { b.font = fTexto; b.fontStyle = FontStyle.Normal; b.fontSize = 15; }
        b.border = new RectOffset(6, 6, 6, 6);
        b.alignment = TextAnchor.MiddleCenter;

        GUIStyle sl = GUI.skin.horizontalSlider;
        sl.normal.background = Solido(new Color(0.25f, 0.30f, 0.38f));
        sl.fixedHeight = 6;
        GUIStyle th = GUI.skin.horizontalSliderThumb;
        th.normal.background = Solido(new Color(0.40f, 0.95f, 0.65f));
        th.hover.background  = Solido(new Color(0.60f, 1f, 0.80f));
        th.active.background = th.hover.background;
        th.fixedWidth = 12; th.fixedHeight = 14;
    }

    private Texture2D Boton(Color fondo, Color borde)
    {
        const int n = 16;
        Texture2D t = new Texture2D(n, n);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // esquinas redondeadas (radio 4)
                float dx = Mathf.Max(0f, Mathf.Max(4f - x, x - (n - 5f)));
                float dy = Mathf.Max(0f, Mathf.Max(4f - y, y - (n - 5f)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(4.5f - d);
                Color c = (y >= n - 2 || d > 3.2f) ? Color.Lerp(fondo, borde, borde.a) : fondo;
                if (y <= 1) c = Color.Lerp(fondo, Color.black, 0.35f);          // sombra inferior
                c.a = a;
                t.SetPixel(x, y, c);
            }
        t.Apply();
        return t;
    }

    // ---- Iconos y teclas dibujadas (menos texto, más imágenes) ----
    private struct Atajo
    {
        public string tecla, icono, palabra;
        public Atajo(string t, string i, string p = "") { tecla = t; icono = i; palabra = p; }
    }

    private static readonly Atajo[] ATAJOS_HUD = {
        new Atajo("WASD", "peaton"), new Atajo("Shift", "correr"), new Atajo("Espacio", "saltar"),
        new Atajo("V", "camara"), new Atajo("G", "flecha"), new Atajo("TAB", "mapa"),
        new Atajo("M", "sonido"), new Atajo("ESC", "pausa") };

    private static readonly Atajo[] ATAJOS_PAUSA = {
        new Atajo("W A S D", "peaton", "caminar"), new Atajo("Shift", "correr", "correr"),
        new Atajo("Mouse", "raton", "mirar"),      new Atajo("Espacio", "saltar", "saltar"),
        new Atajo("1 2 3 · V", "camara", "cámara"), new Atajo("G", "flecha", "guía"),
        new Atajo("TAB", "mapa", "mapa"),          new Atajo("M · F8", "sonido", "audio"),
        new Atajo("F9", "info", "ocultar"),        new Atajo("ESC · P", "pausa", "pausa") };

    private static void Ico(Rect r, string nombre) { GuardianIconos.Dibujar(r, nombre); }
    private static void Ico(Rect r, string nombre, Color c) { GuardianIconos.Dibujar(r, nombre, c); }

    /// <summary>Tecla de teclado dibujada (gris claro con borde inferior oscuro).</summary>
    private void Tecla(Rect r, string texto)
    {
        Color antes = GUI.color;
        GUI.color = new Color(0.20f, 0.23f, 0.28f, antes.a);
        GUI.DrawTexture(new Rect(r.x, r.y + 3f, r.width, r.height - 3f), texBlanco);
        GUI.color = new Color(0.90f, 0.92f, 0.95f, antes.a);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, r.height - 4f), texBlanco);
        GUI.color = antes;
        GUI.Label(new Rect(r.x, r.y, r.width, r.height - 4f), texto,
            Txt(11, FontStyle.Bold, new Color(0.12f, 0.14f, 0.18f), TextAnchor.MiddleCenter));
    }

    /// <summary>Icono de una tira: "r:N" residuo, "c:N" tacho del color N, o nombre de icono.</summary>
    private static void IcoToken(Rect r, string tok)
    {
        if (string.IsNullOrEmpty(tok)) return;
        int n;
        if (tok.Length > 2 && tok[1] == ':' && int.TryParse(tok.Substring(2), out n))
        {
            if (tok[0] == 'r') { GuardianIconos.Residuo(r, Residuo.Desde(n)); return; }
            if (tok[0] == 'c') { GuardianIconos.Contenedor(r, Residuo.Desde(n)); return; }
        }
        GuardianIconos.Dibujar(r, tok);
    }

    /// <summary>
    /// Tarjeta de presentación de la zona (estilo título de película):
    /// franja que entra deslizándose, pin que cae con rebote, nombre grande y
    /// "NIVEL n". Dura 3 s y sale sola. Le da ritmo al cambio de zona.
    /// </summary>
    private float tarjetaPedida = -100f, tarjetaInicio = -100f;
    private bool tarjetaPendiente;

    private void TarjetaZona(GameManager gm)
    {
        // Si al entrar a la zona hay diálogo, la tarjeta espera a que termine.
        if (gm.tarjetaZonaDesde != tarjetaPedida) { tarjetaPedida = gm.tarjetaZonaDesde; tarjetaPendiente = true; }
        const float DUR = 3.2f;
        // Si empieza un diálogo con la tarjeta a medias, se vuelve a mostrar completa después.
        if (GuardianConversacion.Hablando && Time.unscaledTime - tarjetaInicio < DUR) tarjetaPendiente = true;
        if (tarjetaPendiente && !GuardianConversacion.Hablando && Time.unscaledTime - gm.tarjetaZonaDesde > 0.4f)
        { tarjetaPendiente = false; tarjetaInicio = Time.unscaledTime; }
        float e = Time.unscaledTime - tarjetaInicio;
        if (tarjetaPendiente || e < 0f || e > DUR) return;

        float entra = GuardianIconos.EaseOutBack(Mathf.Clamp01(e / 0.45f));
        float sale = Mathf.Clamp01((DUR - e) / 0.4f);
        float a = Mathf.Min(1f, sale);
        float alto = 110f;
        float y = SH * 0.24f;

        // Franja negra que se abre desde el centro.
        float ancho = SW * Mathf.Clamp01(e / 0.35f);
        Color antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.62f * a);
        GUI.DrawTexture(new Rect(SW / 2f - ancho / 2f, y, ancho, alto), texBlanco);
        // Filetes rojo y blanco (identidad wanka).
        GUI.color = new Color(0.92f, 0.27f, 0.22f, a);
        GUI.DrawTexture(new Rect(SW / 2f - ancho / 2f, y, ancho, 4f), texBlanco);
        GUI.DrawTexture(new Rect(SW / 2f - ancho / 2f, y + alto - 4f, ancho, 4f), texBlanco);
        GUI.color = new Color(1f, 1f, 1f, a);
        GUI.DrawTexture(new Rect(SW / 2f - ancho / 2f, y + 4f, ancho, 2f), texBlanco);
        GUI.color = antes;

        // Pin que cae desde arriba con rebote.
        float caida = Mathf.Lerp(-80f, 0f, entra);
        Ico(new Rect(SW / 2f - 26f, y - 34f + caida, 52f, 52f), "pin", new Color(1f, 1f, 1f, a));

        // Texto: se desliza desde la izquierda (NIVEL) y la derecha (nombre).
        float dx = (1f - entra) * 120f;
        GUI.Label(new Rect(dx * -1f, y + 14f, SW, 30f), "NIVEL " + gm.nivel,
            TxtF(fNumeros, 24, new Color(1f, 0.85f, 0.4f, a), TextAnchor.MiddleCenter));
        GUI.Label(new Rect(dx + 3f, y + 45f, SW, 50f), gm.ZonaNombre.ToUpper(),
            TxtF(fTitulo, 34, new Color(0f, 0f, 0f, 0.6f * a), TextAnchor.MiddleCenter));
        GUI.Label(new Rect(dx, y + 42f, SW, 50f), gm.ZonaNombre.ToUpper(),
            TxtF(fTitulo, 34, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter));
    }

    /// <summary>Fila de atajos alineada a la derecha: [tecla] icono  [tecla] icono ...</summary>
    private void BarraTeclas(float derecha, float y, Atajo[] atajos)
    {
        GUIStyle medir = Txt(11, FontStyle.Bold, Color.black, TextAnchor.MiddleCenter);
        float x = derecha;
        for (int i = atajos.Length - 1; i >= 0; i--)
        {
            float wt = Mathf.Max(22f, medir.CalcSize(new GUIContent(atajos[i].tecla)).x + 12f);
            x -= 26f;
            Ico(new Rect(x, y, 24f, 24f), atajos[i].icono, new Color(1f, 1f, 1f, 0.9f));
            x -= wt + 3f;
            Tecla(new Rect(x, y + 2f, wt, 22f), atajos[i].tecla);
            x -= 12f;
        }
    }

    /// <summary>Parlante (silenciar) + − / % / +.</summary>
    private void BotonesVolumen(Rect r)
    {
        Rect bS = new Rect(r.x, r.y, 34, r.height);
        if (GUI.Button(bS, "")) Silenciar();
        Ico(new Rect(bS.x + 5, bS.y + 2, 24, r.height - 4), volumen <= 0.001f ? "sonido_off" : "sonido");
        if (GUI.Button(new Rect(r.x + 38, r.y, 30, r.height), "-")) AplicarVolumen(volumen - 0.1f);
        GUI.Label(new Rect(r.x + 70, r.y, 44, r.height), Mathf.RoundToInt(volumen * 100f) + " %",
            Txt(13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter));
        if (GUI.Button(new Rect(r.x + 116, r.y, 30, r.height), "+")) AplicarVolumen(volumen + 0.1f);
    }

    // ---- Utilidades ----
    private Color ContrasteSobre(Color fondo)
    {
        float l = 0.299f * fondo.r + 0.587f * fondo.g + 0.114f * fondo.b;
        return l > 0.6f ? new Color(0.08f, 0.10f, 0.12f) : Color.white;
    }

    private Rect C(float dx, float dy, float w, float h)
    {
        return new Rect(SW / 2f - w / 2f + dx, SH / 2f - h / 2f + dy, w, h);
    }
    /// <summary>Estilo con fuente de la clase de UI (Alfa Slab One / Bebas Neue).</summary>
    private GUIStyle TxtF(Font f, int size, Color c, TextAnchor anchor)
    {
        GUIStyle s = Txt(size, f != null ? FontStyle.Normal : FontStyle.Bold, c, anchor);
        if (f != null) s.font = f;
        return s;
    }

    /// <summary>
    /// Dibuja un panel "9-slice" (las esquinas no se deforman) a partir de los
    /// paneles de la clase de UI. bordes = píxeles de la textura (izq, abajo, der, arriba).
    /// </summary>
    private static void Marco9(Rect r, Texture2D t, float l, float b, float rr, float tp, float esc)
    {
        if (t == null) return;
        float W = t.width, H = t.height;
        float L = l * esc, R = rr * esc, T = tp * esc, B = b * esc;
        float[] xs = { r.x, r.x + L, r.xMax - R, r.xMax };
        float[] ys = { r.y, r.y + T, r.yMax - B, r.yMax };
        float[] us = { 0f, l / W, 1f - rr / W, 1f };
        float[] vs = { 1f, 1f - tp / H, b / H, 0f };          // v crece hacia arriba
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
            {
                Rect pos = new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
                Rect uv = new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]);
                if (pos.width > 0f && pos.height > 0f) GUI.DrawTextureWithTexCoords(pos, t, uv, true);
            }
    }

    private GUIStyle Fila() { return Txt(16, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft); }
    private GUIStyle Txt(int size, FontStyle fs, Color c, TextAnchor anchor)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label);
        s.fontSize = size; s.fontStyle = fs; s.normal.textColor = c; s.alignment = anchor;
        // Tipografía del juego: Fjalla One (clase de UI). Es condensada y ya es
        // gruesa, así que se sube un punto y no se le aplica "negrita" sintética.
        if (fTexto != null) { s.font = fTexto; s.fontStyle = FontStyle.Normal; s.fontSize = size + 1; }
        return s;
    }
}
