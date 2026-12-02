using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Piloto automático (modo demo para grabar el video).
/// Tecla Inicio (Home): el Guardián juega solo. Recoge el residuo más cercano,
/// lo lleva al contenedor de su color (la primera vez se equivoca a propósito para
/// que se vea la explicación), y al limpiar la zona va al punto de acopio.
/// Esquiva paredes probando direcciones alrededor del objetivo.
/// Se apaga con la misma tecla o al tocar W A S D.
/// </summary>
public class GuardianPiloto : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        if (FindFirstObjectByType<GuardianPiloto>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianPiloto").AddComponent<GuardianPiloto>();
    }

    public static bool Activo { get; private set; }

    private Transform pj;
    private Transform objetivo;
    private float desdeObjetivo;
    private readonly HashSet<Transform> imposibles = new HashSet<Transform>();
    private bool errorMostrado;
    private Vector3 posAntes; private float revisar; private float escapeHasta; private Vector3 dirEscape;
    private float ladoPreferido = 1f;
    private float siguienteBusqueda, proxTiro;

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool tecla = kb != null && kb.homeKey.wasPressedThisFrame;
        bool manual = kb != null && (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed);
#else
        bool tecla = Input.GetKeyDown(KeyCode.Home);
        bool manual = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D);
#endif
        if (tecla) Activar(!Activo);
        if (manual && Activo) Activar(false);
        if (!Activo) return;

        GameManager gm = GameManager.Instance;
        if (pj == null) { GameObject g = GameObject.FindGameObjectWithTag("Player"); if (g != null) pj = g.transform; }
        if (gm == null || pj == null || gm.estado != GameManager.Estado.Jugando || gm.pausado)
        { PlayerController.PilotoDir = Vector3.zero; return; }

        if (objetivo == null || !objetivo.gameObject.activeInHierarchy || Time.time > siguienteBusqueda)
        {
            Transform nuevo = Elegir(gm);
            if (nuevo != objetivo) { objetivo = nuevo; desdeObjetivo = Time.time; }
            siguienteBusqueda = Time.time + 0.5f;
        }
        if (objetivo == null) { PlayerController.PilotoDir = Vector3.zero; return; }

        // Si no llega en 25 s, ese objetivo se descarta (por ejemplo, basura dentro del río).
        if (Time.time - desdeObjetivo > 25f) { imposibles.Add(objetivo); objetivo = null; return; }

        Vector3 a = objetivo.position - pj.position; a.y = 0f;
        float dist = a.magnitude;

        // Si va a un tacho correcto y ya está a tiro, lo lanza (mecánica nueva).
        if (errorMostrado && objetivo.GetComponent<RecycleBin>() != null && dist < 8.5f && dist > 3f && GuardianLanzar.PuedeLanzar && Time.time > proxTiro)
        {
            proxTiro = Time.time + 1.5f;
            PlayerController.PilotoDir = Vector3.zero;
            GuardianLanzar.LanzarAhora();
            return;
        }
        Vector3 dir = Esquivar(a.normalized);

        // Atascado: si casi no avanzó, sale un momento hacia un lado y salta.
        if (Time.time > revisar)
        {
            if ((pj.position - posAntes).magnitude < 0.6f && dist > 1.5f)
            {
                escapeHasta = Time.time + 0.9f;
                dirEscape = Quaternion.Euler(0f, Random.Range(70f, 140f) * (Random.value < 0.5f ? -1f : 1f), 0f) * a.normalized;
                PlayerController.PilotoSalto = true;
            }
            posAntes = pj.position; revisar = Time.time + 1.2f;
        }
        if (Time.time < escapeHasta) dir = dirEscape;

        PlayerController.PilotoDir = dir;
        PlayerController.PilotoCorrer = dist > 7f;
    }

    private void Activar(bool si)
    {
        Activo = si;
        PlayerController.PilotoActivo = si;
        PlayerController.PilotoDir = Vector3.zero;
        GuardianCameraHUD.SeguirJugador = si;
        if (si) { GuardianCameraHUD.Modo = 2; objetivo = null; posAntes = pj != null ? pj.position : Vector3.zero; }
    }

    private Transform Elegir(GameManager gm)
    {
        int zona = gm.zonaActual;
        Vector3 p = pj.position;

        if (gm.esperandoAcopio)
            return Cercano(FindObjectsByType<PuntoAcopioZona>(FindObjectsInactive.Exclude), x => x.zona == zona, p);

        IList<TipoResiduo> carga = gm.Carga;
        Transform basura = Cercano(FindObjectsByType<TrashItem>(FindObjectsInactive.Exclude),
            x => x.zona == zona && x.GetComponent<Collider>() != null && x.GetComponent<Collider>().enabled, p);

        bool llevar = carga.Count > 0 && (carga.Count >= 3 || basura == null || carga.Count >= gm.capacidadCarga);
        if (llevar)
        {
            RecycleBin[] tachos = FindObjectsByType<RecycleBin>(FindObjectsInactive.Exclude);
            // Una sola vez: se equivoca de tacho para mostrar la explicación del juego.
            if (!errorMostrado)
            {
                Transform malo = Cercano(tachos, x => x.zona == zona && !carga.Contains(x.acepta), p);
                if (malo != null && objetivo == malo && ((malo.position - p).magnitude < 3.2f || Time.time - desdeObjetivo > 12f)) errorMostrado = true;
                if (malo != null && !errorMostrado) return malo;
            }
            Transform bueno = Cercano(tachos, x => x.zona == zona && carga.Contains(x.acepta), p);
            if (bueno != null) return bueno;
        }
        return basura;
    }

    private Transform Cercano<T>(T[] lista, System.Func<T, bool> sirve, Vector3 p) where T : Component
    {
        Transform mejor = null; float dm = float.MaxValue;
        foreach (T c in lista)
        {
            if (c == null || !c.gameObject.activeInHierarchy || !sirve(c) || imposibles.Contains(c.transform)) continue;
            float d = (c.transform.position - p).sqrMagnitude;
            if (d < dm) { dm = d; mejor = c.transform; }
        }
        return mejor;
    }

    // Prueba la dirección al objetivo y, si hay pared, ángulos cada vez más abiertos.
    private Vector3 Esquivar(Vector3 haciaObj)
    {
        Vector3 o = pj.position + Vector3.up * 0.9f;
        float[] angs = { 0f, 25f, 50f, 75f, 100f, 130f, 160f };
        foreach (float g in angs)
            for (int s = 0; s < (g == 0f ? 1 : 2); s++)
            {
                float lado = s == 0 ? ladoPreferido : -ladoPreferido;
                Vector3 d = Quaternion.Euler(0f, g * lado, 0f) * haciaObj;
                if (!Physics.SphereCast(o, 0.45f, d, out RaycastHit h, 2.6f, ~0, QueryTriggerInteraction.Ignore)
                    || h.transform.IsChildOf(pj))
                {
                    if (g > 0f) ladoPreferido = lado;
                    return d;
                }
            }
        return haciaObj;
    }
}
