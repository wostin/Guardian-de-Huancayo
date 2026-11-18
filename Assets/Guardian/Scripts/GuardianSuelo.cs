using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Todo apoyado en el piso.
/// Durante el juego revisa peatones, perros, aliados, residuos y contenedores:
///  · Si alguien quedó parado ENCIMA de un objeto (carretilla, puesto, banca),
///    lo baja al piso y lo corre a un lado.
///  · Si algo flota sobre el piso o está enterrado, lo apoya.
/// "Piso" es un colisionador grande y plano (vía, vereda, plaza, suelo del valle);
/// una carretilla o un puesto no cuentan como piso.
/// Deja un informe en la consola con lo que corrigió.
/// </summary>
public class GuardianSuelo : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (FindAnyObjectByType<GuardianSuelo>() != null) return;
        new GameObject("GuardianSuelo").AddComponent<GuardianSuelo>();
    }

    private float reloj = 3f;
    private int partida = -1;
    private readonly Dictionary<Transform, float> alturaPies = new Dictionary<Transform, float>();

    void Update()
    {
        reloj -= Time.deltaTime;
        if (reloj > 0f) return;
        reloj = 1.5f;

        GameManager gm = GameManager.Instance;
        bool nuevo = gm != null && gm.partidaId != partida;
        if (nuevo) partida = gm.partidaId;

        StringBuilder inf = new StringBuilder();

        // Gente y animales que caminan: revisión continua.
        foreach (Peaton p in FindObjectsByType<Peaton>())
            RevisarCaminante(p.transform, inf);
        foreach (Aliado a in FindObjectsByType<Aliado>())
            RevisarCaminante(a.transform, inf);

        // Residuos y contenedores: al empezar cada nivel.
        if (nuevo)
        {
            foreach (TrashItem t in FindObjectsByType<TrashItem>())
            {
                if (t.transform.parent != null && t.transform.parent.GetComponentInParent<PlayerController>() != null) continue;
                Apoyar(t.transform, inf, 0.3f);
            }
            foreach (RecycleBin b in FindObjectsByType<RecycleBin>())
                Apoyar(b.transform, inf, 0.3f);
            foreach (Transform x in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
                if (x.name.StartsWith("PuestoMercado_") || x.name.StartsWith("Carretilla") || x.name.StartsWith("Banca"))
                    Apoyar(x, inf, 0.25f);
        }

        if (inf.Length > 0)
        {
            Debug.Log("[GuardianSuelo] corregido:\n" + inf);
#if UNITY_EDITOR
            try { System.IO.File.AppendAllText("Logs/suelo.txt", System.DateTime.Now.ToString("HH:mm:ss") + "\n" + inf); } catch { }
#endif
        }
    }

    // ---------------------------------------------------------------------
    private void RevisarCaminante(Transform t, StringBuilder inf)
    {
        float pies = Pies(t);
        float piso;
        Collider debajo;
        if (!PisoBajo(t.position, pies, out piso, out debajo)) return;

        float alto = pies - piso;
        bool sobreObjeto = debajo != null && !EsPiso(debajo) && alto > 0.35f;
        if (!sobreObjeto && alto < 0.6f) return;

        // Se baja al piso y, si estaba sobre un objeto, se corre fuera de él.
        Vector3 p = t.position;
        if (sobreObjeto)
        {
            Bounds b = debajo.bounds;
            Vector3 fuera = p - b.center; fuera.y = 0f;
            if (fuera.sqrMagnitude < 0.01f) fuera = -t.forward;
            fuera.Normalize();
            float r = Mathf.Max(b.extents.x, b.extents.z) + 0.8f;
            p = new Vector3(b.center.x, p.y, b.center.z) + fuera * r;
            if (PisoBajo(new Vector3(p.x, pies + 2f, p.z), pies + 2f, out float nuevoPiso, out _)) piso = nuevoPiso;
        }
        p.y += piso - pies;

        CharacterController cc = t.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        t.position = p;
        if (cc != null) cc.enabled = true;
        inf.AppendLine((sobreObjeto ? "  encima de " + debajo.name + ": " : "  flotaba " + alto.ToString("0.0") + " m: ") + t.name);
    }

    private void Apoyar(Transform t, StringBuilder inf, float tolerancia)
    {
        float pies = Pies(t);
        if (!PisoBajo(t.position, pies, out float piso, out Collider debajo)) return;
        float alto = pies - piso;
        if (Mathf.Abs(alto) < tolerancia) return;
        if (alto > 3f) return;                       // muy alto: puesto a propósito (techo, letrero)
        if (debajo != null && !EsPiso(debajo) && alto < 1.5f) return;   // está sobre una mesa o un puesto: va ahí
        t.position -= Vector3.up * alto;
        inf.AppendLine("  " + (alto > 0 ? "flotaba " : "enterrado ") + Mathf.Abs(alto).ToString("0.00") + " m: " + t.name);
    }

    // Altura de los pies: el punto más bajo de sus mallas.
    private float Pies(Transform t)
    {
        bool hay = false; float y = t.position.y;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || !r.enabled) continue;
            if (!hay || r.bounds.min.y < y) { y = r.bounds.min.y; hay = true; }
        }
        return y;
    }

    // Lo primero que hay debajo de los pies (sin contar el propio cuerpo).
    private bool PisoBajo(Vector3 pos, float pies, out float y, out Collider col)
    {
        y = 0f; col = null;
        Vector3 o = new Vector3(pos.x, pies + 0.25f, pos.z);
        RaycastHit[] hs = Physics.RaycastAll(o, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
        float mejor = float.MinValue;
        foreach (RaycastHit h in hs)
        {
            if (h.collider is CharacterController) continue;
            if (h.collider.GetComponentInParent<Peaton>() != null || h.collider.GetComponentInParent<Aliado>() != null) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.collider.GetComponentInParent<TrashItem>() != null) continue;
            if (h.point.y > mejor) { mejor = h.point.y; col = h.collider; }
        }
        if (mejor == float.MinValue) return false;
        y = mejor;
        return true;
    }

    // Piso = colisionador grande y plano, o con nombre de vía/vereda/suelo.
    private static bool EsPiso(Collider c)
    {
        Bounds b = c.bounds;
        if ((b.size.x > 6f || b.size.z > 6f) && b.size.y < 1.2f) return true;
        string n = (c.name + " " + (c.transform.parent != null ? c.transform.parent.name : "")).ToLowerInvariant();
        return n.Contains("road") || n.Contains("street") || n.Contains("cross") || n.Contains("suelo") ||
               n.Contains("piso") || n.Contains("floor") || n.Contains("ground") || n.Contains("terrain") ||
               n.Contains("vereda") || n.Contains("plaza") || n.Contains("sidewalk");
    }
}
