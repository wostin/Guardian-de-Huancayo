using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - REACCIONES DE LA GENTE.
///
/// La ciudad "mira" al Guardián: cuando segregas bien, los vecinos y policías
/// cercanos muestran un globito con un corazón o una estrella; si te equivocas
/// de tacho, un globito con ✖; si apagas una quema o vences al jefe, todos
/// celebran. Refuerza el mensaje educativo sin texto: lo correcto se aplaude.
/// </summary>
public class GuardianReacciones : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (FindObjectOfType<GuardianReacciones>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianReacciones").AddComponent<GuardianReacciones>();
    }

    private struct Globo { public Transform quien; public string icono; public float desde, retraso; }
    private readonly List<Globo> globos = new List<Globo>();
    private Transform jugador;
    private Texture2D blanco;
    private static GuardianReacciones inst;

    void Awake() { inst = this; }

    void Start()
    {
        GameObject pj = GameObject.FindGameObjectWithTag("Player");
        if (pj != null) jugador = pj.transform;
        blanco = new Texture2D(1, 1); blanco.SetPixel(0, 0, Color.white); blanco.Apply();
        GuardianEventos.Deposito += AlAcertar;
        GuardianEventos.Error += AlFallar;
    }

    void OnDestroy()
    {
        GuardianEventos.Deposito -= AlAcertar;
        GuardianEventos.Error -= AlFallar;
    }

    private void AlAcertar(Vector3 p, TipoResiduo t, int n, int pts) { Reaccionar(p, Random.value < 0.5f ? "corazon" : "estrella", 3, 16f); }
    private void AlFallar(Vector3 p, TipoResiduo t) { Reaccionar(p, "error", 2, 12f); }

    /// <summary>Para otros scripts (quema apagada, jefe vencido...).</summary>
    public static void Celebrar(Vector3 p) { if (inst != null) inst.Reaccionar(p, "estrella", 6, 25f); }

    private void Reaccionar(Vector3 p, string icono, int max, float radio)
    {
        List<Transform> cerca = new List<Transform>();
        foreach (Animator a in FindObjectsByType<Animator>(FindObjectsSortMode.None))
        {
            if (a == null || !a.isHuman || !a.gameObject.activeInHierarchy) continue;
            if (jugador != null && a.transform.IsChildOf(jugador)) continue;
            if (Vector3.Distance(a.transform.position, p) < radio) cerca.Add(a.transform);
        }
        cerca.Sort((x, y) => Vector3.Distance(x.position, p).CompareTo(Vector3.Distance(y.position, p)));
        for (int i = 0; i < Mathf.Min(max, cerca.Count); i++)
            globos.Add(new Globo { quien = cerca[i], icono = icono, desde = Time.time, retraso = i * 0.15f });
    }

    void OnGUI()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.estado != GameManager.Estado.Jugando || gm.pausado || globos.Count == 0) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        float esc = Mathf.Clamp(Screen.height / 800f, 0.7f, 2f);

        for (int i = globos.Count - 1; i >= 0; i--)
        {
            Globo g = globos[i];
            float e = Time.time - g.desde - g.retraso;
            if (g.quien == null || e > 1.8f) { globos.RemoveAt(i); continue; }
            if (e < 0f) continue;
            Vector3 sp = cam.WorldToScreenPoint(g.quien.position + Vector3.up * (2.3f + e * 0.25f));
            if (sp.z < 0f || sp.z > 45f) continue;
            float k = GuardianIconos.EaseOutBack(Mathf.Clamp01(e / 0.3f)) * Mathf.Clamp01((1.8f - e) / 0.3f);
            float s = 34f * esc * k;
            float x = sp.x, y = Screen.height - sp.y;
            // Globito blanco con colita y el icono dentro.
            Color a0 = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.92f * k);
            GuardianIconos.Dibujar(new Rect(x - s * 0.75f, y - s * 0.75f, s * 1.5f, s * 1.5f), "globo");
            GUI.color = a0;
            GuardianIconos.Dibujar(new Rect(x - s / 2f, y - s / 2f - s * 0.08f, s, s), g.icono);
        }
    }
}
