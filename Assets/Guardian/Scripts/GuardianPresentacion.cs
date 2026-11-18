using UnityEngine;

/// <summary>
/// Guardián de Huancayo - PRESENTACIÓN Y TRANSICIONES (acabado de juego publicado).
///
///  · Pantalla de presentación al abrir el juego: logo que entra con rebote,
///    título, autor y universidad. Se salta con cualquier tecla o clic.
///  · Fundido a negro suave cada vez que empieza una partida, se reinicia o
///    se cambia de zona (nada aparece "de golpe").
///  · Consejo ilustrado durante el fundido (residuo → tacho de su color).
///
/// Se dibuja por encima de todo (GUI.depth bajo). Se crea solo al dar Play.
/// </summary>
public class GuardianPresentacion : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianPresentacion>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianPresentacion").AddComponent<GuardianPresentacion>();
    }

    private const float DUR_INTRO = 4.2f, DUR_FUNDIDO = 0.9f;
    private float inicio, fundidoDesde = -100f;
    private bool introTerminada;
    private string clave = "";
    private Texture2D negro, logo;
    private Font fTitulo, fTexto;
    private int consejo;

    void Start()
    {
        inicio = Time.unscaledTime;
        negro = new Texture2D(1, 1); negro.SetPixel(0, 0, Color.white); negro.Apply();
        logo = Resources.Load<Texture2D>("GuardianIconos/logo");
        fTitulo = Resources.Load<Font>("GuardianFuentes/AlfaSlabOne-Regular");
        fTexto = Resources.Load<Font>("GuardianFuentes/FjallaOne-Regular");
    }

    void Update()
    {
        // La intro empieza cuando el juego ya corre fluido (los primeros frames
        // tienen tirones de carga y la intro se "comería" sin verse).
        if (!introLista)
        {
            if (Time.unscaledDeltaTime < 0.1f) framesEstables++; else framesEstables = 0;
            if (framesEstables >= 15) { introLista = true; inicio = Time.unscaledTime; }
        }
        if (!introTerminada && introLista)
        {
            bool saltar = false;
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.anyKey.wasPressedThisFrame) saltar = true;
            if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame) saltar = true;
            if (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame) saltar = true;
#else
            saltar = Input.anyKeyDown;
#endif
            if (saltar && Time.unscaledTime - inicio > 0.4f) inicio = Mathf.Min(inicio, Time.unscaledTime - (DUR_INTRO - 0.5f));
            if (Time.unscaledTime - inicio > DUR_INTRO) introTerminada = true;
        }

        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        string k = gm.estado == GameManager.Estado.Jugando ? gm.partidaId + "_" + gm.zonaActual + "_" + gm.modoRecorrido : "x";
        if (k != clave && k != "x")
        {
            fundidoDesde = Time.unscaledTime;
            consejo = Random.Range(0, Residuo.TIPOS);
        }
        clave = k;
    }
    private float tiempoAntes;
    private bool introLista;
    private int framesEstables;

    void OnGUI()
    {
        GUI.depth = -100;
        float esc = Mathf.Clamp(Mathf.Min(Screen.height / 800f, Screen.width / 1360f), 0.7f, 2.4f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(esc, esc, 1f));
        float SW = Screen.width / esc, SH = Screen.height / esc;

        if (!introTerminada)
        {
            Intro(SW, SH);
            // El clic para saltar la intro no debe "atravesar" y pulsar JUGAR.
            Event ev = Event.current;
            if (ev != null && (ev.type == EventType.MouseDown || ev.type == EventType.MouseUp)) ev.Use();
            return;
        }

        float e = Time.unscaledTime - fundidoDesde;
        if (e >= 0f && e < DUR_FUNDIDO)
        {
            float a = 1f - Mathf.SmoothStep(0f, 1f, e / DUR_FUNDIDO);
            Pintar(new Rect(0, 0, SW, SH), new Color(0.02f, 0.03f, 0.04f, a));
            // Consejo ilustrado mientras se aclara.
            TipoResiduo t = Residuo.Desde(consejo);
            Color c = new Color(1f, 1f, 1f, a);
            float s = 70f, y = SH / 2f - s / 2f;
            GuardianIconos.Dibujar(new Rect(SW / 2f - s * 1.9f, y, s, s), GuardianIconos.NombreResiduo(t), c);
            GuardianIconos.Dibujar(new Rect(SW / 2f - s * 0.5f, y + 14f, s, s * 0.6f), "flecha", new Color(1f, 0.85f, 0.4f, a));
            GuardianIconos.Dibujar(new Rect(SW / 2f + s * 0.9f, y, s, s), "contenedor", new Color(Residuo.Tinte(t).r, Residuo.Tinte(t).g, Residuo.Tinte(t).b, a));
        }
    }

    private void Intro(float SW, float SH)
    {
        float e = introLista ? Time.unscaledTime - inicio : 0f;
        float salida = Mathf.Clamp01((DUR_INTRO - e) / 0.6f);           // se desvanece al final
        Pintar(new Rect(0, 0, SW, SH), new Color(0.03f, 0.06f, 0.06f, salida));

        // Logo con rebote.
        float kl = GuardianIconos.EaseOutBack(Mathf.Clamp01((e - 0.2f) / 0.7f));
        float s = 230f * Mathf.Max(0.001f, kl);
        if (logo != null)
        {
            Color a0 = GUI.color; GUI.color = new Color(1f, 1f, 1f, salida);
            GUI.DrawTexture(new Rect(SW / 2f - s / 2f, SH * 0.36f - s / 2f, s, s), logo, ScaleMode.ScaleToFit, true);
            GUI.color = a0;
        }

        // Título y créditos que aparecen después.
        float kt = Mathf.Clamp01((e - 0.9f) / 0.5f) * salida;
        GUIStyle st = Estilo(fTitulo, 46, new Color(1f, 1f, 1f, kt));
        GUI.Label(new Rect(0, SH * 0.36f + 128f, SW, 60f), "GUARDIÁN DE HUANCAYO", st);
        float kc = Mathf.Clamp01((e - 1.4f) / 0.5f) * salida;
        GUI.Label(new Rect(0, SH * 0.36f + 186f, SW, 28f), "Valle del Mantaro · Junín",
            Estilo(fTexto, 20, new Color(1f, 0.85f, 0.45f, kc)));
        GUI.Label(new Rect(0, SH * 0.36f + 214f, SW, 24f), "Universidad Continental · Huancayo, Perú · ODS 11",
            Estilo(fTexto, 15, new Color(0.7f, 0.85f, 0.8f, kc)));

        // Barra de franjas NTP que se llena (sensación de "cargando").
        float kb = Mathf.Clamp01((e - 0.3f) / (DUR_INTRO - 1.2f));
        float w = 300f, x0 = SW / 2f - w / 2f, yb = SH * 0.86f;
        Pintar(new Rect(x0, yb, w, 6f), new Color(1f, 1f, 1f, 0.12f * salida));
        for (int i = 0; i < Residuo.TIPOS; i++)
        {
            float seg = w / Residuo.TIPOS;
            float lleno = Mathf.Clamp01(kb * Residuo.TIPOS - i);
            Color c = Residuo.Tinte(Residuo.Desde(i)); c.a = salida;
            Pintar(new Rect(x0 + i * seg, yb, seg * lleno, 6f), c);
        }
        if (e > 1.6f)
            GUI.Label(new Rect(0, yb + 12f, SW, 20f), "Pulsa cualquier tecla",
                Estilo(fTexto, 13, new Color(1f, 1f, 1f, (0.4f + 0.3f * Mathf.Sin(Time.unscaledTime * 4f)) * salida)));
    }

    private GUIStyle Estilo(Font f, int tam, Color c)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = tam };
        if (f != null) s.font = f; else s.fontStyle = FontStyle.Bold;
        s.normal.textColor = c;
        return s;
    }

    private void Pintar(Rect r, Color c)
    {
        Color a = GUI.color; GUI.color = c; GUI.DrawTexture(r, negro); GUI.color = a;
    }
}
