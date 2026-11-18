using System.Collections;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Pulido de animación y sonido.
///
/// Se agrega solo al iniciar (no hay que tocar la escena):
///  ANIMACIÓN (procedural, encima del Animator, en LateUpdate)
///   - El Guardián se inclina al doblar y se echa hacia adelante al correr.
///   - Mira con la cabeza el residuo más cercano que tiene delante.
///   - Respira cuando está quieto.
///   - Se aplasta un poco al aterrizar de un salto (squash) y levanta polvo.
///   - Suelta polvo de los pies cuando corre.
///  SONIDO
///   - Recoger seguido sube de nota (escala pentatónica, como un combo).
///   - Depositar bien toca un arpegio corto según cuántos residuos entregó.
///   - Latido de corazón cuando queda 1 vida, poco tiempo o mucha contaminación.
///   - Tic-tac en los últimos 10 segundos.
///   - Golpe de carro y pausa: el sonido se ahoga (filtro pasa-bajos), salvo en WebGL.
/// </summary>
public class GuardianPulido : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (FindAnyObjectByType<GuardianPulido>() != null) return;
        GameObject go = new GameObject("GuardianPulido");
        DontDestroyOnLoad(go);
        go.AddComponent<GuardianPulido>();
    }

    // ---------- referencias ----------
    private Transform jugador;
    private PlayerController pc;
    private Animator anim;
    private Transform hips, spine, chest, head;
    private float buscarJugador;
    private Vector3 escalaHips = Vector3.one;

    // ---------- estado de animación ----------
    private Vector3 posAnterior;
    private float yawAnterior;
    private float rapidez, inclinLado, inclinFrente, pesoMirada;
    private bool estabaEnAire;
    private float tiempoEnAire;
    private float squash;              // 0 = normal, 1 = aplastado al máximo
    private float relojPolvo;
    private Transform objetivoMirada;
    private float buscarResiduo;
    private TrashItem[] residuos;

    // ---------- polvo ----------
    private ParticleSystem polvo;
    private bool avisoAterrizaje, avisoCorrer;

    // ---------- sonido ----------
    private static readonly float[] PENTA = { 523f, 587f, 659f, 784f, 880f, 1046f, 1175f, 1318f, 1568f };
    private int pasoCombo;
    private float ultimoRecoger = -10f;
    private AudioSource corazon;
    private int ultimoSegundo = -1;
    private AudioLowPassFilter filtro;
#pragma warning disable 0414
    private float ahogo;               // 0 = limpio, 1 = muy ahogado
#pragma warning restore 0414

    void OnEnable()
    {
        GuardianEventos.Recogio += AlRecoger;
        GuardianEventos.Deposito += AlDepositar;
        GuardianEventos.Golpe += AlGolpe;
    }

    void OnDisable()
    {
        GuardianEventos.Recogio -= AlRecoger;
        GuardianEventos.Deposito -= AlDepositar;
        GuardianEventos.Golpe -= AlGolpe;
    }

    void Start()
    {
        corazon = gameObject.AddComponent<AudioSource>();
        corazon.clip = Latido();
        corazon.loop = true;
        corazon.playOnAwake = false;
        corazon.spatialBlend = 0f;
        corazon.volume = 0f;
        corazon.priority = 60;
    }

    // =====================================================================
    //  BÚSQUEDA DEL JUGADOR
    // =====================================================================
    private bool TenerJugador()
    {
        if (jugador != null && anim != null) return true;
        if (Time.unscaledTime < buscarJugador) return false;
        buscarJugador = Time.unscaledTime + 1f;

        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj == null) return false;
        jugador = pj.transform;
        pc = pj.GetComponent<PlayerController>();
        anim = pj.GetComponentInChildren<Animator>();
        posAnterior = jugador.position;
        yawAnterior = jugador.eulerAngles.y;

        if (anim != null && anim.isHuman)
        {
            hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = spine;
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (hips != null) escalaHips = hips.localScale;
        }
        CrearPolvo();
        Debug.Log("[GuardianPulido] listo: humanoide=" + (anim != null && anim.isHuman) + " columna=" + (spine != null) + " cabeza=" + (head != null) + " cadera=" + (hips != null) + " polvo=" + (polvo != null));
        return anim != null;
    }

    // =====================================================================
    //  ANIMACIÓN PROCEDURAL
    // =====================================================================
    void LateUpdate()
    {
        if (!TenerJugador()) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Rapidez horizontal y giro real del personaje
        Vector3 delta = jugador.position - posAnterior; delta.y = 0f;
        posAnterior = jugador.position;
        rapidez = Mathf.Lerp(rapidez, delta.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
        float yaw = jugador.eulerAngles.y;
        float giro = Mathf.DeltaAngle(yawAnterior, yaw) / dt;      // grados por segundo
        yawAnterior = yaw;

        float vBase = pc != null ? pc.velocidad : 5f;
        float corre = Mathf.InverseLerp(vBase * 1.05f, vBase * 1.5f, rapidez);

        // Inclinación: hacia el lado de la curva y hacia adelante al correr
        float ladoObj = Mathf.Clamp(-giro * 0.025f, -11f, 11f) * Mathf.Clamp01(rapidez / vBase);
        float frenteObj = Mathf.Clamp01(rapidez / vBase) * 4f + corre * 7f;
        inclinLado = Mathf.Lerp(inclinLado, ladoObj, 1f - Mathf.Exp(-6f * dt));
        inclinFrente = Mathf.Lerp(inclinFrente, frenteObj, 1f - Mathf.Exp(-5f * dt));

        if (spine != null)
        {
            spine.rotation = Quaternion.AngleAxis(inclinLado, jugador.forward)
                           * Quaternion.AngleAxis(inclinFrente, jugador.right)
                           * spine.rotation;
        }

        // Respiración cuando está quieto
        if (chest != null && rapidez < 0.3f)
        {
            float r = Mathf.Sin(Time.time * 2f * Mathf.PI * 0.28f) * 1.6f;
            chest.rotation = Quaternion.AngleAxis(r, jugador.right) * chest.rotation;
        }

        MirarResiduo(dt);
        Aterrizaje(dt);
        PolvoAlCorrer(dt, corre);
    }

    private void MirarResiduo(float dt)
    {
        if (head == null) return;

        if (Time.time > buscarResiduo)
        {
            buscarResiduo = Time.time + 0.4f;
            if (residuos == null || Random.value < 0.15f)
                residuos = FindObjectsByType<TrashItem>();

            objetivoMirada = null;
            float mejor = 9f;
            foreach (TrashItem t in residuos)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                Collider c = t.GetComponent<Collider>();
                if (c != null && !c.enabled) continue;
                Vector3 a = t.transform.position - jugador.position;
                float d = a.magnitude;
                if (d < mejor && Vector3.Dot(jugador.forward, a.normalized) > 0.25f)
                { mejor = d; objetivoMirada = t.transform; }
            }
        }

        pesoMirada = Mathf.MoveTowards(pesoMirada, objetivoMirada != null ? 0.75f : 0f, 2.5f * dt);
        if (pesoMirada <= 0.001f || objetivoMirada == null) return;

        Vector3 dir = (objetivoMirada.position - head.position).normalized;
        Quaternion giroCabeza = Quaternion.FromToRotation(jugador.forward, dir);
        // Limita a 55 grados para que no se tuerza el cuello
        giroCabeza.ToAngleAxis(out float ang, out Vector3 eje);
        if (ang > 180f) ang -= 360f;
        ang = Mathf.Clamp(ang, -55f, 55f);
        head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(ang, eje), pesoMirada) * head.rotation;
    }

    private void Aterrizaje(float dt)
    {
        bool aire = pc != null && pc.EnElAire;
        if (aire) tiempoEnAire += dt;

        if (estabaEnAire && !aire && tiempoEnAire > 0.3f)
        {
            squash = Mathf.Clamp01(tiempoEnAire * 1.4f);
            if (polvo != null)
            {
                polvo.transform.position = jugador.position + Vector3.up * 0.05f;
                polvo.Emit(10 + Mathf.RoundToInt(squash * 8f));
            }
            if (!avisoAterrizaje) { avisoAterrizaje = true; Debug.Log("[GuardianPulido] aterrizaje: polvo y aplaste OK"); }
            GuardianAudio.EnPunto(GuardianAudio.Pitido(110f), jugador.position, 0.35f * squash, 0.8f, 0.9f);
        }
        if (!aire) tiempoEnAire = 0f;
        estabaEnAire = aire;

        if (squash > 0.001f && hips != null)
        {
            // Resorte amortiguado: se aplasta y rebota un poquito
            float k = squash;
            float sy = 1f - 0.12f * k;
            float sx = 1f + 0.06f * k;
            float altura = hips.position.y - jugador.position.y;
            hips.localScale = Vector3.Scale(escalaHips, new Vector3(sx, sy, sx));
            hips.position -= Vector3.up * altura * (1f - sy);
            squash = Mathf.MoveTowards(squash, 0f, 4f * dt);
            if (squash <= 0.001f) hips.localScale = escalaHips;
        }
    }

    private void PolvoAlCorrer(float dt, float corre)
    {
        if (polvo == null || pc == null || pc.EnElAire || corre < 0.5f) return;
        relojPolvo -= dt;
        if (relojPolvo > 0f) return;
        relojPolvo = 0.16f;
        polvo.transform.position = jugador.position - jugador.forward * 0.25f + Vector3.up * 0.05f;
        polvo.Emit(2);
        if (!avisoCorrer) { avisoCorrer = true; Debug.Log("[GuardianPulido] corriendo: polvo OK"); }
    }

    private void CrearPolvo()
    {
        if (polvo != null) return;
        GameObject go = new GameObject("Polvo_Guardian");
        go.transform.SetParent(transform, false);
        polvo = go.AddComponent<ParticleSystem>();
        polvo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = polvo.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startColor = new Color(0.72f, 0.64f, 0.52f, 0.55f);
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        var em = polvo.emission; em.rateOverTime = 0f;
        var sh = polvo.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 0.35f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        var col = polvo.colorOverLifetime; col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = polvo.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.6f));

        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        Material m = new Material(s);
        m.mainTexture = Bolita();
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);   // transparente
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        go.GetComponent<ParticleSystemRenderer>().material = m;
    }

    private static Texture2D Bolita()
    {
        const int N = 32;
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                float a = Mathf.Clamp01(1f - d); a *= a;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    // =====================================================================
    //  SONIDO
    // =====================================================================
    private void AlRecoger(Vector3 p, TipoResiduo t)
    {
        pasoCombo = (Time.time - ultimoRecoger < 2.5f) ? Mathf.Min(pasoCombo + 1, PENTA.Length - 1) : 0;
        ultimoRecoger = Time.time;
        GuardianAudio.EnPantalla(GuardianAudio.Pitido(PENTA[pasoCombo]), 0.22f, 1f, 1f);
    }

    private void AlDepositar(Vector3 p, TipoResiduo t, int n, int pts)
    {
        pasoCombo = 0;
        StartCoroutine(Arpegio(Mathf.Clamp(n + 1, 2, 6)));
    }

    private IEnumerator Arpegio(int notas)
    {
        for (int i = 0; i < notas; i++)
        {
            GuardianAudio.EnPantalla(GuardianAudio.Pitido(PENTA[Mathf.Min(i * 2, PENTA.Length - 1)]), 0.18f, 1f, 1f);
            yield return new WaitForSecondsRealtime(0.07f);
        }
    }

    private void AlGolpe(Vector3 p)
    {
        ahogo = 1f;
        GuardianAudio.EnPantalla(GuardianAudio.Pitido(90f), 0.5f, 0.9f, 1f);
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        bool jugando = gm != null && gm.estado == GameManager.Estado.Jugando && !gm.pausado;

        // --- Latido: sube con el peligro ---
        float peligro = 0f;
        if (jugando)
        {
            if (gm.vidas == 1) peligro = Mathf.Max(peligro, 0.7f);
            peligro = Mathf.Max(peligro, Mathf.InverseLerp(20f, 5f, gm.tiempoRestante));
            peligro = Mathf.Max(peligro, Mathf.InverseLerp(0.75f, 0.95f, gm.contaminacion / Mathf.Max(1f, gm.maxContaminacion)));
        }
        if (corazon != null)
        {
            float objetivo = peligro * 0.55f * GuardianMezcla.Ganancia(GuardianMezcla.Bus.Interfaz);
            corazon.volume = Mathf.MoveTowards(corazon.volume, objetivo, Time.unscaledDeltaTime * 0.8f);
            corazon.pitch = 0.9f + peligro * 0.45f;
            if (corazon.volume > 0.01f && !corazon.isPlaying) corazon.Play();
            else if (corazon.volume <= 0.01f && corazon.isPlaying) corazon.Stop();
        }

        // --- Tic-tac en los últimos 10 s ---
        if (jugando && gm.tiempoRestante <= 10.5f && gm.tiempoRestante > 0f)
        {
            int s = Mathf.CeilToInt(gm.tiempoRestante);
            if (s != ultimoSegundo)
            {
                ultimoSegundo = s;
                GuardianAudio.EnPantalla(GuardianAudio.Pitido(s <= 3 ? 1760f : 1320f), s <= 3 ? 0.35f : 0.22f, 1f, 1f);
            }
        }
        else ultimoSegundo = -1;

        // --- Sonido ahogado al recibir golpe o en pausa ---
#if !UNITY_WEBGL
        if (filtro == null)
        {
            AudioListener l = FindAnyObjectByType<AudioListener>();
            if (l != null)
            {
                filtro = l.GetComponent<AudioLowPassFilter>();
                if (filtro == null) filtro = l.gameObject.AddComponent<AudioLowPassFilter>();
                filtro.cutoffFrequency = 22000f;
            }
        }
        if (filtro != null)
        {
            ahogo = Mathf.MoveTowards(ahogo, 0f, Time.unscaledDeltaTime * 1.2f);
            float base_ = (gm != null && gm.pausado) ? 0.85f : 0f;
            float k = Mathf.Max(ahogo, base_);
            filtro.cutoffFrequency = Mathf.Lerp(22000f, 700f, Mathf.Sqrt(k));
        }
#endif
    }

    /// <summary>Latido "pum-pum" sintetizado: dos golpes graves por ciclo de 0.9 s.</summary>
    private static AudioClip Latido()
    {
        const int SR = 22050;
        float largo = 0.9f;
        int n = Mathf.RoundToInt(SR * largo);
        float[] d = new float[n];
        float[] golpes = { 0f, 0.22f };
        float[] fuerza = { 1f, 0.7f };
        for (int g = 0; g < golpes.Length; g++)
        {
            int i0 = Mathf.RoundToInt(golpes[g] * SR);
            for (int i = i0; i < n; i++)
            {
                float t = (i - i0) / (float)SR;
                if (t > 0.25f) break;
                float f = 62f - t * 60f;                         // baja de tono como un bombo
                float env = Mathf.Exp(-t * 18f) * Mathf.Min(1f, t * 400f);
                d[i] += Mathf.Sin(2f * Mathf.PI * f * t) * env * fuerza[g];
            }
        }
        float max = 0.0001f;
        foreach (float v in d) max = Mathf.Max(max, Mathf.Abs(v));
        for (int i = 0; i < n; i++) d[i] = d[i] / max * 0.9f;
        AudioClip c = AudioClip.Create("latido", n, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }
}
