using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Guardián de Huancayo - FAROLAS Y ATARDECER (iluminación URP).
///
/// Lo que se aplicó de Unity Learn ("Creating URP Lights", "Unity Lighting
/// Fundamentals", "3.3 Lighting"):
///  · Spot Light como hijo de cada farola, apuntando al piso (Light > Spot).
///  · Material emisivo en el foco: con el Bloom del Volume que ya tiene el juego
///    (GuardianIluminacion) el foco brilla aunque no tenga luz real.
///  · En URP la luz cae con el cuadrado de la distancia, por eso la intensidad
///    se ajustó a la altura del poste.
///  · Rendimiento: URP limita las luces adicionales por objeto, y la ciudad tiene
///    más de 100 postes. Por eso hay solo 8 luces reales que se reparten entre
///    las farolas más cercanas a la cámara; las demás quedan con el foco
///    encendido (emisión), que no cuesta nada. Sin sombras en las farolas.
///  · No se usó lightmapping ni Light Probes: la ciudad se arma por código y la
///    hora cambia en la partida, y eso necesita luz en tiempo real.
///
/// Atardecer: mientras avanza la jornada el cielo se va oscureciendo (Volume con
/// Color Adjustments) y en la última parte se prenden las farolas. También se
/// prenden si el smog oscurece la ciudad.
/// </summary>
public class GuardianFarolas : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (FindAnyObjectByType<GuardianFarolas>() != null) return;
        new GameObject("GuardianFarolas").AddComponent<GuardianFarolas>();
    }

    private const int LUCES = 8;
    private static readonly Color CALIDO = new Color(1f, 0.78f, 0.48f);

    private readonly List<Vector3> focos = new List<Vector3>();
    private readonly List<Renderer> bombillas = new List<Renderer>();
    private Light[] luces;
    private Material matFoco;
    private float encendido;            // 0 apagado, 1 prendido
    private float relojAsignar;

    private Volume volumen;
    private ColorAdjustments ajuste;
    private float tiempoTotal = -1f;
    private float atardecer;
    private bool nocheForzada;

    private static bool TeclaNoche()
    {
#if ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f4Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F4);
#endif
    }

    void Start()
    {
        BuscarFarolas();
        CrearLuces();
        CrearAtardecer();
    }

    // ---------------------------------------------------------------------
    private void BuscarFarolas()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");
        matFoco = new Material(s) { name = "Foco_Farola" };

        Mesh esfera = null;
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera = tmp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(tmp);

        Transform padre = new GameObject("Focos_Farolas").transform;
        padre.SetParent(transform, false);

        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (!t.name.StartsWith("Props_Street Light")) continue;
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) continue;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) b.Encapsulate(r.bounds);

            // El foco está en el extremo del brazo: el punto más alejado del poste.
            Vector3 dir = b.center - t.position; dir.y = 0f;
            Vector3 cabeza;
            if (dir.sqrMagnitude < 0.01f) cabeza = new Vector3(b.center.x, b.max.y, b.center.z);
            else
            {
                dir.Normalize();
                float alcance = Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;
                cabeza = b.center + dir * alcance * 0.85f;
                cabeza.y = b.max.y - 0.35f;
            }
            focos.Add(cabeza);

            GameObject f = new GameObject("Foco");
            f.transform.SetParent(padre, false);
            f.transform.position = cabeza;
            f.transform.localScale = Vector3.one * 0.38f;
            f.AddComponent<MeshFilter>().sharedMesh = esfera;
            MeshRenderer mr = f.AddComponent<MeshRenderer>();
            mr.sharedMaterial = matFoco;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            bombillas.Add(mr);
        }
        Debug.Log("[GuardianFarolas] farolas encontradas: " + focos.Count);
    }

    private void CrearLuces()
    {
        luces = new Light[LUCES];
        for (int i = 0; i < LUCES; i++)
        {
            Light l = new GameObject("LuzFarola_" + i).AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.type = LightType.Spot;
            l.spotAngle = 110f;
            l.innerSpotAngle = 60f;
            l.range = 16f;
            l.color = CALIDO;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // mira al piso
            l.enabled = false;
            luces[i] = l;
        }
    }

    private void CrearAtardecer()
    {
        GameObject go = new GameObject("Volumen_Atardecer");
        go.transform.SetParent(transform, false);
        volumen = go.AddComponent<Volume>();
        volumen.isGlobal = true;
        volumen.priority = 60f;
        VolumeProfile perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        ajuste = perfil.Add<ColorAdjustments>(true);
        ajuste.postExposure.Override(0f);
        ajuste.colorFilter.Override(Color.white);
        volumen.sharedProfile = perfil;
        volumen.weight = 0f;
    }

    // ---------------------------------------------------------------------
    void Update()
    {
        GameManager gm = GameManager.Instance;
        bool jugando = gm != null && gm.estado == GameManager.Estado.Jugando;

        // Avance de la jornada (0 al empezar, 1 cuando se acaba el tiempo).
        float avance = 0f;
        if (jugando && !gm.modoRecorrido)
        {
            if (tiempoTotal < gm.tiempoRestante) tiempoTotal = gm.tiempoRestante;   // nivel nuevo o +tiempo
            avance = 1f - gm.tiempoRestante / Mathf.Max(1f, tiempoTotal);
        }
        else tiempoTotal = -1f;

        // F4: noche forzada (para mostrar las farolas en una presentación).
        if (TeclaNoche()) nocheForzada = !nocheForzada;

        float objetivoAtardecer = nocheForzada ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, avance));
        atardecer = Mathf.MoveTowards(atardecer, objetivoAtardecer, Time.unscaledDeltaTime * (nocheForzada ? 0.8f : 0.25f));
        volumen.weight = atardecer;
        ajuste.postExposure.value = -0.45f;
        ajuste.colorFilter.value = new Color(0.86f, 0.8f, 1f);   // tono de anochecer andino

        // Se prenden con el atardecer o si el smog oscurece la ciudad.
        float smog = (gm != null && gm.maxContaminacion > 0f) ? gm.contaminacion / gm.maxContaminacion : 0f;
        float oscuro = Mathf.Max(atardecer, Mathf.InverseLerp(0.55f, 0.9f, smog));
        float objetivo = oscuro > 0.3f ? 1f : 0f;
        encendido = Mathf.MoveTowards(encendido, objetivo, Time.unscaledDeltaTime * 0.8f);

        // Foco: apagado gris, prendido HDR cálido (para que lo tome el Bloom).
        Color c = Color.Lerp(new Color(0.55f, 0.55f, 0.5f), CALIDO * 4f, encendido);
        matFoco.SetColor("_BaseColor", c);
        matFoco.color = c;

        AsignarLuces();
    }

    // El sol y el ambiente bajan al anochecer. ClimaContaminacion escribe sus
    // propios valores solo cuando cambia la contaminación: si el valor actual no
    // es el que puse yo, es una base nueva y se toma como referencia.
    private float solBase = -1f, solPuesto = -2f, ambBase = -1f, ambPuesto = -2f;
    void LateUpdate()
    {
        Light sol = RenderSettings.sun;
        float k = Mathf.Lerp(1f, 0.22f, atardecer);
        if (sol != null)
        {
            if (!Mathf.Approximately(sol.intensity, solPuesto)) solBase = sol.intensity;
            solPuesto = solBase * k;
            sol.intensity = solPuesto;
        }
        if (!Mathf.Approximately(RenderSettings.ambientIntensity, ambPuesto)) ambBase = RenderSettings.ambientIntensity;
        ambPuesto = ambBase * Mathf.Lerp(1f, 0.45f, atardecer);
        RenderSettings.ambientIntensity = ambPuesto;
    }

    private void AsignarLuces()
    {
        Camera cam = Camera.main;
        if (cam == null || focos.Count == 0) return;

        if (Time.unscaledTime > relojAsignar)
        {
            relojAsignar = Time.unscaledTime + 0.3f;
            Vector3 p = cam.transform.position, fw = cam.transform.forward;

            // Las 8 farolas más cercanas que están delante de la cámara (o muy cerca).
            List<int> mejores = new List<int>(LUCES);
            List<float> dist = new List<float>(LUCES);
            for (int i = 0; i < focos.Count; i++)
            {
                Vector3 d = focos[i] - p;
                float m = d.sqrMagnitude;
                if (m > 70f * 70f) continue;
                if (m > 15f * 15f && Vector3.Dot(fw, d) < 0f) continue;
                int k = 0;
                while (k < dist.Count && dist[k] < m) k++;
                if (k >= LUCES) continue;
                mejores.Insert(k, i); dist.Insert(k, m);
                if (mejores.Count > LUCES) { mejores.RemoveAt(LUCES); dist.RemoveAt(LUCES); }
            }
            for (int j = 0; j < LUCES; j++)
            {
                if (j < mejores.Count)
                {
                    luces[j].transform.position = focos[mejores[j]] - Vector3.up * 0.25f;
                    luces[j].enabled = encendido > 0.01f;
                }
                else luces[j].enabled = false;
            }
        }

        float inten = 60f * encendido;
        for (int j = 0; j < LUCES; j++) luces[j].intensity = inten;
    }
}
