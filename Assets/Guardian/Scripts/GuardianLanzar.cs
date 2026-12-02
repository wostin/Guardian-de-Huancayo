using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - LANZAR AL TACHO (mecánica nueva, más dinámica).
///
/// Antes había que entrar caminando al contenedor. Ahora:
///  1. Al recoger un residuo aparece sobre el Guardián el color del tacho al que va
///     ("→ AZUL · papel y cartón"), así se aprende la regla en el momento.
///  2. Cerca de un tacho del color correcto (hasta 10 m) se ve la parábola de tiro y
///     el aviso "F · ¡Lánzalo!". Con F el residuo (modelo 3D) vuela en arco al tacho.
///  3. Tiro largo (más de 5 m) = "¡Triple!" con puntos extra. Si se lanza al tacho
///     equivocado, rebota y cae al suelo: hay que recogerlo otra vez.
/// Caminar hasta el tacho sigue funcionando igual que antes.
/// </summary>
public class GuardianLanzar : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        if (FindFirstObjectByType<GuardianLanzar>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianLanzar").AddComponent<GuardianLanzar>();
    }

    private const float ALCANCE = 10f;
    private Transform pj;
    private RecycleBin objetivo;
    private LineRenderer arco;
    private GameObject[] modelos;            // residuos 3D para lanzar
    private bool lanzando;
    private string avisoTipo; private Color avisoColor; private float avisoHasta;
    private static MethodInfo mDepositar;
    private static GuardianLanzar inst;
    /// <summary>El piloto automático (modo demo) también lanza.</summary>
    public static bool PuedeLanzar => inst != null && inst.objetivo != null && !inst.lanzando;
    public static void LanzarAhora() { if (PuedeLanzar) inst.StartCoroutine(inst.Lanzar(inst.objetivo, Vector3.Distance(inst.objetivo.transform.position, inst.pj.position))); }

    void Start()
    {
        inst = this;
        List<GameObject> l = new List<GameObject>();
        foreach (string n in new[] { "res_pet", "res_lata", "res_bolsa" })
        {
            GameObject g = Resources.Load<GameObject>("Enemigos3D/Residuos/" + n);
            if (g != null) l.Add(g);
        }
        modelos = l.ToArray();
        mDepositar = typeof(RecycleBin).GetMethod("Depositar", BindingFlags.Instance | BindingFlags.NonPublic);

        GameObject ga = new GameObject("ArcoDeTiro");
        arco = ga.AddComponent<LineRenderer>();
        arco.positionCount = 24; arco.widthMultiplier = 0.09f; arco.numCapVertices = 4;
        arco.material = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, true);
        arco.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arco.enabled = false;

        GuardianEventos.Recogio += AlRecoger;
    }

    void OnDestroy() { GuardianEventos.Recogio -= AlRecoger; }

    private void AlRecoger(Vector3 p, TipoResiduo t)
    {
        avisoTipo = "→ " + Residuo.ColorNTP(t).ToUpper() + " · " + Residuo.Nombre(t).ToLower();
        avisoColor = Residuo.Tinte(t);
        avisoHasta = Time.time + 2.2f;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (pj == null) { GameObject g = GameObject.FindGameObjectWithTag("Player"); if (g != null) pj = g.transform; }
        objetivo = null;
        if (gm == null || pj == null || gm.estado != GameManager.Estado.Jugando || gm.pausado || gm.cargaActual == 0 || lanzando)
        { arco.enabled = false; return; }

        // Tacho del color correcto más cercano dentro del alcance.
        float dm = ALCANCE;
        foreach (RecycleBin b in FindObjectsByType<RecycleBin>(FindObjectsInactive.Exclude))
        {
            if (b.zona != gm.zonaActual || gm.CuantosLlevo(b.acepta) <= 0) continue;
            float d = Vector3.Distance(b.transform.position, pj.position);
            if (d < dm) { dm = d; objetivo = b; }
        }
        if (objetivo == null || dm < 1.6f) { arco.enabled = false; return; }

        Vector3 a = pj.position + Vector3.up * 1.4f, c = objetivo.transform.position + Vector3.up * 1.3f;
        arco.enabled = true;
        Color tc = Residuo.Tinte(objetivo.acepta);
        arco.startColor = new Color(tc.r, tc.g, tc.b, 0.9f); arco.endColor = new Color(1f, 1f, 1f, 0.4f);
        for (int i = 0; i < arco.positionCount; i++) arco.SetPosition(i, Parabola(a, c, i / (arco.positionCount - 1f)));

#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool f = kb != null && kb.fKey.wasPressedThisFrame;
#else
        bool f = Input.GetKeyDown(KeyCode.F);
#endif
        if (f) StartCoroutine(Lanzar(objetivo, dm));
    }

    private static Vector3 Parabola(Vector3 a, Vector3 c, float t)
    {
        float alto = Mathf.Clamp(Vector3.Distance(a, c) * 0.35f, 1.2f, 4f);
        return Vector3.Lerp(a, c, t) + Vector3.up * (4f * alto * t * (1f - t));
    }

    private IEnumerator Lanzar(RecycleBin bin, float dist)
    {
        lanzando = true;
        arco.enabled = false;
        GameManager gm = GameManager.Instance;
        int cuantos = Mathf.Max(1, gm.CuantosLlevo(bin.acepta));
        Vector3 a = pj.position + Vector3.up * 1.4f, c = bin.transform.position + Vector3.up * 1.3f;
        if (pj.GetComponent<PlayerController>() is PlayerController pc) pc.Accion(0.5f, "throw", "lanzar", "pick");
        Vector3 mira = c - pj.position; mira.y = 0f;
        if (mira.sqrMagnitude > 0.01f) pj.rotation = Quaternion.LookRotation(mira);

        GuardianAudio.EnPantalla(GuardianAudio.Pitido(520f), 0.25f);
        float dur = Mathf.Lerp(0.45f, 0.9f, dist / ALCANCE);
        List<Transform> vuelan = new List<Transform>();
        for (int k = 0; k < Mathf.Min(cuantos, 3); k++)
        {
            Transform t = Proyectil(bin.acepta);
            vuelan.Add(t);
        }
        float t0 = Time.time;
        while (Time.time - t0 < dur + 0.16f)
        {
            for (int k = 0; k < vuelan.Count; k++)
            {
                float u = Mathf.Clamp01((Time.time - t0 - k * 0.08f) / dur);
                if (vuelan[k] == null) continue;
                vuelan[k].position = Parabola(a, c, u);
                vuelan[k].Rotate(new Vector3(400f, 260f, 0f) * Time.deltaTime, Space.Self);
            }
            yield return null;
        }
        foreach (Transform t in vuelan) if (t != null) Destroy(t.gameObject);

        // Cae dentro del tacho: se deposita igual que entrando caminando.
        if (bin != null && mDepositar != null) mDepositar.Invoke(bin, new object[] { false });
        if (dist > 5f)
        {
            gm.SumarPuntos(5, "¡TRIPLE! +5", new Color(1f, 0.85f, 0.3f));
            GuardianTextos.Mostrar(bin.transform.position + Vector3.up * 2.6f, "¡TRIPLE!", new Color(1f, 0.85f, 0.3f), 34);
        }
        GuardianAnimaciones.Rebote(bin.transform, 0.25f, 0.5f);
        lanzando = false;
    }

    private Transform Proyectil(TipoResiduo tipo)
    {
        GameObject g;
        if (modelos.Length > 0)
        {
            GameObject pf = modelos[tipo == TipoResiduo.Plastico ? 0 : tipo == TipoResiduo.Metal ? Mathf.Min(1, modelos.Length - 1) : modelos.Length - 1];
            g = Instantiate(pf);
            Bounds b = new Bounds(g.transform.position, Vector3.zero); bool hay = false;
            foreach (Renderer r in g.GetComponentsInChildren<Renderer>()) { if (!hay) { b = r.bounds; hay = true; } else b.Encapsulate(r.bounds); }
            float m = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (m > 1e-4f) g.transform.localScale *= 0.45f / m;
            foreach (Collider c in g.GetComponentsInChildren<Collider>()) Destroy(c);
        }
        else g = new GameObject("Residuo");
        g.name = "ResiduoLanzado";
        TrailRenderer tr = g.AddComponent<TrailRenderer>();
        tr.time = 0.25f; tr.widthMultiplier = 0.12f;
        tr.material = GuardianParticulas.Material(GuardianParticulas.Tex.Suave, true);
        Color c2 = Residuo.Tinte(tipo); tr.startColor = c2; tr.endColor = new Color(c2.r, c2.g, c2.b, 0f);
        return g.transform;
    }

    void OnGUI()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.estado != GameManager.Estado.Jugando || gm.pausado) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        float k = Mathf.Clamp(Screen.height / 900f, 0.7f, 2.4f);
        GUIStyle st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(20 * k) };

        // Aviso del color al recoger, sobre la cabeza del Guardián.
        if (Time.time < avisoHasta && pj != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(pj.position + Vector3.up * 2.4f);
            if (sp.z > 0f)
            {
                float y = Screen.height - sp.y - (2.2f - (avisoHasta - Time.time)) * 18f;
                Rect r = new Rect(sp.x - 220 * k, y - 18 * k, 440 * k, 36 * k);
                st.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
                GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), avisoTipo, st);
                st.normal.textColor = Color.Lerp(avisoColor, Color.white, 0.25f);
                GUI.Label(r, avisoTipo, st);
            }
        }

        // "F · ¡Lánzalo!" sobre el tacho al que se puede lanzar.
        if (objetivo != null && !lanzando)
        {
            Vector3 sp = cam.WorldToScreenPoint(objetivo.transform.position + Vector3.up * 3f);
            if (sp.z > 0f)
            {
                Rect r = new Rect(sp.x - 120 * k, Screen.height - sp.y - 20 * k, 240 * k, 40 * k);
                GUI.color = new Color(0f, 0f, 0f, 0.65f);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
                st.fontSize = Mathf.RoundToInt(18 * k);
                st.normal.textColor = new Color(1f, 0.9f, 0.4f);
                GUI.Label(r, "F · ¡Lánzalo!", st);
            }
        }
    }
}
