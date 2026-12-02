using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Sonido del valle (mismos ambientes que "Guardianes del Huaytapallana").
///  · Brisa, aves y pajonal del valle de fondo en toda la ciudad.
///  · El Shullcas se escucha correr: la fuente de sonido sigue al Guardián a lo largo
///    del río (sonido 3D), así suena más fuerte al acercarse a la ribera.
///  · Un cóndor lejano de vez en cuando.
/// Todo pasa por el bus "Ambiente" del mezclador del juego (pausa / volumen).
/// </summary>
public class GuardianSonidoValle : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        if (FindFirstObjectByType<GuardianSonidoValle>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianSonidoValle").AddComponent<GuardianSonidoValle>();
    }

    private AudioSource valle, rio, ave;
    private AudioClip condor;
    private Transform rioT;
    private float proxCondor;

    void Start()
    {
        valle = Fuente("Valle", Resources.Load<AudioClip>("AudioReal/amb_puna"), true, 0f);
        rio = Fuente("Rio_Shullcas", Resources.Load<AudioClip>("AudioReal/amb_laderas"), true, 1f);
        rio.minDistance = 10f; rio.maxDistance = 70f; rio.rolloffMode = AudioRolloffMode.Linear;
        ave = Fuente("Condor", null, false, 0f);
        condor = Resources.Load<AudioClip>("AudioReal/condor");
        GameObject g = GameObject.Find("Rio_Shullcas");
        if (g != null) rioT = g.transform;
        proxCondor = Time.time + Random.Range(25f, 45f);
    }

    private AudioSource Fuente(string n, AudioClip c, bool loop, float espacial)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        AudioSource a = g.AddComponent<AudioSource>();
        a.clip = c; a.loop = loop; a.spatialBlend = espacial; a.playOnAwake = false;
        if (c != null && loop) a.Play();
        return a;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        bool pausa = gm != null && gm.pausado;
        float bus = GuardianMezcla.Ganancia(GuardianMezcla.Bus.Ambiente);
        Camera cam = Camera.main;
        Vector3 oyente = cam != null ? cam.transform.position : Vector3.zero;

        // Con lluvia o mucha contaminación las aves se callan un poco.
        float sucio = gm != null && gm.maxContaminacion > 0f ? Mathf.Clamp01(gm.contaminacion / gm.maxContaminacion) : 0f;
        if (valle != null) valle.volume = (pausa ? 0.05f : 0.28f) * (1f - 0.6f * sucio) * bus;

        if (rio != null && rioT != null)
        {
            float largo = Mathf.Abs(rioT.lossyScale.x) * 10f;
            float x = Mathf.Clamp(oyente.x, rioT.position.x - largo * 0.5f, rioT.position.x + largo * 0.5f);
            float z = PaisajeAndino.Instancia != null ? PaisajeAndino.Instancia.ZDelRio(x) : rioT.position.z;
            rio.transform.position = new Vector3(x, rioT.position.y + 0.5f, z);
            rio.volume = (pausa ? 0.1f : 0.85f) * bus;
        }

        if (!pausa && condor != null && Time.time > proxCondor)
        {
            proxCondor = Time.time + Random.Range(40f, 80f);
            ave.pitch = Random.Range(0.92f, 1.06f);
            ave.PlayOneShot(condor, 0.35f * bus);
        }
    }
}
