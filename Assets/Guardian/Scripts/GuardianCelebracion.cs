using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Guardián de Huancayo - CELEBRACIÓN DE VICTORIA.
///
/// Al limpiar una zona, antes de la pantalla de resultados hay ~3.5 s de
/// celebración: la cámara gira alrededor del Guardián, él BAILA (clip
/// "dance_hype" del pack CityPeople, el mismo de los NPC), los policías y
/// vecinos cercanos bailan también, y estallan fuegos artificiales con los
/// 5 colores de la NTP. Después aparece la tarjeta de resultados.
///
/// El baile se reproduce con la Playables API (AnimationPlayableUtilities):
/// toma el control del Animator un rato sin tocar su Animator Controller, y
/// al destruir el grafo vuelve todo a la normalidad.
/// Los clips están en Assets/Guardian/Resources/GuardianAnim/.
/// </summary>
public class GuardianCelebracion : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianCelebracion>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianCelebracion").AddComponent<GuardianCelebracion>();
    }

    public const float DURACION = 3.6f;
    private static float desde = -100f;

    /// <summary>¿Se está celebrando ahora? (el HUD espera para mostrar resultados).</summary>
    public static bool EnCelebracion => Time.unscaledTime - desde < DURACION;
    public static float Progreso => Mathf.Clamp01((Time.unscaledTime - desde) / DURACION);
    public static Vector3 Centro { get; private set; }

    private GameManager.Estado estadoAntes = GameManager.Estado.Menu;
    private AnimationClip bailePrincipal, baileVecinos;
    private readonly List<PlayableGraph> grafos = new List<PlayableGraph>();
    private Transform jugador;
    private float proxCohete;
    private int cohetes;

    void Start()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) jugador = pj.transform;
        bailePrincipal = Cargar("GuardianAnim/Baile_dance_hype_100f");
        baileVecinos   = Cargar("GuardianAnim/Baile_dance_afro_56f");
    }

    private static AnimationClip Cargar(string ruta)
    {
        foreach (AnimationClip c in Resources.LoadAll<AnimationClip>(ruta))
            if (c != null && !c.name.StartsWith("__preview__")) return c;
        return null;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

#if UNITY_EDITOR
        // Solo en el editor (para probar y grabar el video): F11 = ganar la zona ya.
        if (gm.estado == GameManager.Estado.Jugando && TeclaF11())
            typeof(GameManager).GetMethod("Terminar", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(gm, new object[] { true, false });
        if (TeclaF11() || Tecla(2) || Tecla(3)) GuardianLogros.Bloqueado = true;   // trampas de prueba: sin logros
        // F2 = ir junto al jefe · F3 = dañar al jefe (para revisar sus animaciones).
        JefeBasuron jefe = GuardianEnemigos.Instancia != null ? GuardianEnemigos.Instancia.Jefe : null;
        if (gm.estado == GameManager.Estado.Jugando && jefe != null && jugador != null)
        {
            if (Tecla(2))
            {
                CharacterController cc = jugador.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                jugador.position = GuardianEnemigos.Suelo(jefe.transform.position + jefe.transform.forward * 12f) + Vector3.up * 0.2f;
                if (cc != null) cc.enabled = true;
            }
            if (Tecla(3)) jefe.Danar(1);
        }
#endif
        if (gm.estado != estadoAntes)
        {
            if (gm.estado == GameManager.Estado.Ganado && estadoAntes == GameManager.Estado.Jugando) Empezar();
            else if (gm.estado != GameManager.Estado.Ganado) Terminar();
            estadoAntes = gm.estado;
        }

        if (EnCelebracion && jugador != null)
        {
            // Cohetes de colores escalonados alrededor del Guardián.
            if (cohetes < 7 && Time.unscaledTime > proxCohete)
            {
                proxCohete = Time.unscaledTime + 0.38f;
                Vector3 p = jugador.position + Quaternion.Euler(0f, cohetes * 137f, 0f) * Vector3.forward * Random.Range(4f, 7f)
                          + Vector3.up * Random.Range(5f, 8f);
                GuardianParticulas.FuegoArtificial(p, Residuo.Tinte(Residuo.Desde(cohetes % Residuo.TIPOS)));
                GuardianAudio.EnPunto(GuardianAudio.Pitido(600f + cohetes * 90f), p, 0.25f, 0.9f, 1.1f, 40f);
                cohetes++;
            }
        }
        else if (grafos.Count > 0) Terminar();
    }

    private void Empezar()
    {
        if (jugador == null) return;
        desde = Time.unscaledTime;
        Centro = jugador.position;
        cohetes = 0;
        proxCohete = Time.unscaledTime + 0.25f;
        Terminar();

        // El Guardián mira hacia la cámara para bailar "al público".
        Camera c = Camera.main;
        if (c != null)
        {
            Vector3 d = c.transform.position - jugador.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) jugador.rotation = Quaternion.LookRotation(d);
        }
        Bailar(jugador.GetComponentInChildren<Animator>(), bailePrincipal);
        GuardianParticulas.Confeti(jugador.position + Vector3.up * 2.5f, new Color(0.4f, 1f, 0.6f), 60);
        GuardianParticulas.Anillo(jugador.position, new Color(0.6f, 1f, 0.75f), 12f, 0.8f);
        GuardianCameraHUD.Sacudir(0.15f);

        // Vecinos y policías cerca también celebran.
        int n = 0;
        foreach (Animator a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
        {
            if (n >= 6 || a == null || a.transform.IsChildOf(jugador)) continue;
            float da = Vector3.Distance(a.transform.position, jugador.position);
            if (!a.isHuman || da > 22f || da < 2.5f) continue;            // muy pegado se superpone con el Guardián
            Bailar(a, baileVecinos != null ? baileVecinos : bailePrincipal);
            n++;
        }
    }

    private void Bailar(Animator a, AnimationClip clip)
    {
        if (a == null || clip == null) return;
        PlayableGraph g;
        AnimationClipPlayable p = AnimationPlayableUtilities.PlayClip(a, clip, out g);
        p.SetApplyFootIK(true);
        g.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
        grafos.Add(g);
    }

    private void Terminar()
    {
        foreach (PlayableGraph g in grafos) if (g.IsValid()) g.Destroy();
        grafos.Clear();
    }

    void OnDestroy() { Terminar(); }

#if UNITY_EDITOR
    private static bool Tecla(int f)
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        if (k == null) return false;
        return f == 2 ? k.f2Key.wasPressedThisFrame : k.f3Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(f == 2 ? KeyCode.F2 : KeyCode.F3);
#endif
    }

    private static bool TeclaF11()
    {
#if ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f11Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.F11);
#endif
    }
#endif
}
