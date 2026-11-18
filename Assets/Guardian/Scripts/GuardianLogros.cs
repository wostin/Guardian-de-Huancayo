using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - LOGROS (medallas), como en un juego publicado.
///
/// 12 medallas que se guardan en el equipo (PlayerPrefs). Al desbloquear una
/// aparece una notificación arriba con su icono. En el menú, el botón LOGROS
/// muestra todas (las que faltan salen en gris con lo que hay que hacer).
///
/// Otros scripts avisan con GuardianLogros.Sumar("id") (quemas, ratas, jefe,
/// poderes, recorrido); lo demás (aciertos, racha, perfecta, ciudad, acopio)
/// se detecta solo mirando el GameManager y los eventos.
/// </summary>
public class GuardianLogros : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianLogros>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianLogros").AddComponent<GuardianLogros>();
    }

    public class Logro
    {
        public string id, nombre, desc, icono, contador;
        public int meta;
        public Logro(string i, string n, string d, string ic, string cont, int m) { id = i; nombre = n; desc = d; icono = ic; contador = cont; meta = m; }
    }

    public static readonly Logro[] LISTA = {
        new Logro("primero",   "Primer paso",          "Segrega tu primer residuo",          "ok",          "aciertos", 1),
        new Logro("racha5",    "En racha",             "Racha de 5 aciertos seguidos",       "fuego",       "racha",    5),
        new Logro("racha10",   "Imparable",            "Racha de 10 aciertos seguidos",      "fuego",       "racha",    10),
        new Logro("cien",      "Cien residuos",        "Segrega 100 residuos en total",      "reciclaje",   "aciertos", 100),
        new Logro("perfecta",  "Segregación perfecta", "Termina una zona sin errores",       "estrella",    "perfecta", 1),
        new Logro("bombero",   "Bombero verde",        "Apaga 3 quemas de basura",           "fuego",       "quemas",   3),
        new Logro("ratas",     "Espantarratas",        "Espanta 5 ratas saltando",           "rata",        "ratas",    5),
        new Logro("rey",       "Rey destronado",       "Vence al Rey Basurón",               "rey",         "rey",      1),
        new Logro("ciudad",    "Ciudad limpia",        "Limpia las 3 zonas",                 "trofeo",      "ciudad",   1),
        new Logro("poderes",   "Superguardián",        "Usa 10 poderes",                     "p_velocidad", "poderes",  10),
        new Logro("acopio",    "Ruta de acopio",       "Entrega 5 jornadas en el acopio",    "camion",      "acopio",   5),
        new Logro("sabio",     "Sabio del reciclaje",  "Acierta 5 preguntas bonus",          "info",        "quiz",     5),
    };

    private static GuardianLogros inst;
    private readonly Queue<Logro> cola = new Queue<Logro>();
    private Logro mostrando;
    private float mostrandoDesde;
    private int aciertosAntes;
    private GameManager.Estado estadoAntes;
    private Texture2D blanco;
    private Font fNum;

    public static int Valor(string contador) => PlayerPrefs.GetInt("logro_c_" + contador, 0);
    public static bool Tiene(string id) => PlayerPrefs.GetInt("logro_" + id, 0) == 1;
    public static int Desbloqueados { get { int n = 0; foreach (Logro l in LISTA) if (Tiene(l.id)) n++; return n; } }

    /// <summary>Suma al contador y desbloquea las medallas que lleguen a su meta.</summary>
    /// <summary>Si se usaron las teclas de prueba del editor (F2/F3/F11), no se cuentan logros.</summary>
    public static bool Bloqueado;

    public static void Sumar(string contador, int n = 1)
    {
        if (Bloqueado) return;
        PlayerPrefs.SetInt("logro_c_" + contador, Valor(contador) + n);
        Revisar(contador);
    }

    /// <summary>Para contadores de "máximo" (la racha): guarda el mayor valor.</summary>
    public static void Maximo(string contador, int v)
    {
        if (Bloqueado || v <= Valor(contador)) return;
        PlayerPrefs.SetInt("logro_c_" + contador, v);
        Revisar(contador);
    }

    private static void Revisar(string contador)
    {
        foreach (Logro l in LISTA)
        {
            if (l.contador != contador || Tiene(l.id) || Valor(contador) < l.meta) continue;
            PlayerPrefs.SetInt("logro_" + l.id, 1);
            PlayerPrefs.Save();
            if (inst != null) inst.cola.Enqueue(l);
        }
    }

    void Awake() { inst = this; }

    void Start()
    {
        // Una sola vez: borra lo que se haya contado mientras se probaba el sistema.
        if (PlayerPrefs.GetInt("logros_reset_v1", 0) == 0)
        {
            foreach (Logro l in LISTA) { PlayerPrefs.DeleteKey("logro_" + l.id); PlayerPrefs.DeleteKey("logro_c_" + l.contador); }
            PlayerPrefs.SetInt("logros_reset_v1", 1);
            PlayerPrefs.Save();
        }
        blanco = new Texture2D(1, 1); blanco.SetPixel(0, 0, Color.white); blanco.Apply();
        fNum = Resources.Load<Font>("GuardianFuentes/BebasNeue-Regular");
        GuardianEventos.FinNivel += AlTerminar;
    }

    void OnDestroy() { GuardianEventos.FinNivel -= AlTerminar; }

    private void AlTerminar(bool gano)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gano || gm.modoRecorrido) return;
        Sumar("acopio");
        if (gm.Perfecta) Sumar("perfecta");
        if (gm.CompletoLaCiudad) Sumar("ciudad");
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (gm.estado == GameManager.Estado.Jugando)
        {
            if (estadoAntes != GameManager.Estado.Jugando) aciertosAntes = gm.aciertos;
            if (gm.aciertos > aciertosAntes) { Sumar("aciertos", gm.aciertos - aciertosAntes); aciertosAntes = gm.aciertos; }
            if (gm.aciertos < aciertosAntes) aciertosAntes = gm.aciertos;          // reinicio de nivel
            Maximo("racha", gm.racha);
        }
        estadoAntes = gm.estado;

        if (mostrando == null && cola.Count > 0)
        {
            mostrando = cola.Dequeue();
            mostrandoDesde = Time.unscaledTime;
            GuardianAudio.EnPantalla(GuardianAudio.Bonus, 0.6f, 1.25f, 1.3f);
        }
        if (mostrando != null && Time.unscaledTime - mostrandoDesde > 3.4f) mostrando = null;
    }

    /// <summary>Notificación "¡Logro desbloqueado!" que baja desde arriba.</summary>
    void OnGUI()
    {
        if (mostrando == null) return;
        GUI.depth = -50;
        float esc = Mathf.Clamp(Mathf.Min(Screen.height / 800f, Screen.width / 1360f), 0.7f, 2.4f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(esc, esc, 1f));
        float SW = Screen.width / esc;

        float e = Time.unscaledTime - mostrandoDesde;
        float entra = GuardianIconos.EaseOutBack(Mathf.Clamp01(e / 0.45f));
        float sale = Mathf.Clamp01((3.4f - e) / 0.35f);
        float y = Mathf.Lerp(-90f, 112f, entra) - (1f - sale) * 200f;     // debajo de la barra del jefe
        Rect r = new Rect(SW / 2f - 190f, y, 380f, 72f);

        Color a0 = GUI.color;
        GUI.color = new Color(0.05f, 0.07f, 0.09f, 0.92f);
        GUI.DrawTexture(r, blanco);
        GUI.color = new Color(1f, 0.82f, 0.3f);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 4f), blanco);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 2f, r.width, 2f), blanco);
        GUI.color = a0;

        float brillo = 1f + Mathf.Sin(Time.unscaledTime * 8f) * 0.06f;
        GuardianIconos.Dibujar(GuardianIconos.Escalar(new Rect(r.x + 10, r.y + 10, 52, 52), brillo), "trofeo");
        GuardianIconos.Dibujar(new Rect(r.x + 42, r.y + 38, 26, 26), mostrando.icono);

        GUIStyle t1 = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        t1.normal.textColor = new Color(1f, 0.82f, 0.35f);
        GUI.Label(new Rect(r.x + 76, r.y + 6, 290, 20), "¡LOGRO DESBLOQUEADO!", t1);
        GUIStyle t2 = new GUIStyle(t1) { fontSize = 24, fontStyle = FontStyle.Normal };
        if (fNum != null) t2.font = fNum;
        t2.normal.textColor = Color.white;
        GUI.Label(new Rect(r.x + 76, r.y + 24, 300, 28), mostrando.nombre.ToUpper(), t2);
        GUIStyle t3 = new GUIStyle(t1) { fontSize = 11, fontStyle = FontStyle.Normal };
        t3.normal.textColor = new Color(0.8f, 0.85f, 0.9f);
        GUI.Label(new Rect(r.x + 76, r.y + 50, 300, 18), mostrando.desc, t3);
    }
}
