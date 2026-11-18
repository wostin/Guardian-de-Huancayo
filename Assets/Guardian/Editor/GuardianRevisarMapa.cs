#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Revisión del mapa.
/// Busca objetos que flotan (no tocan el piso) y objetos que atraviesan edificios.
///  · "Revisar mapa" solo escribe un informe en Logs/revision_mapa.txt.
///  · "Corregir mapa" baja al piso lo que flota y apaga la decoración que
///    atraviesa edificios. Todo con Undo (Ctrl+Z) y guarda la escena.
/// </summary>
public static class GuardianRevisarMapa
{
    private const float FLOTA_MIN = 0.22f;     // menos que esto es tolerancia del modelo
    private const float FLOTA_MAX = 6f;        // más alto suele ser algo puesto a propósito (techos, letreros)

    [MenuItem("Tools/Guardián de Huancayo/🔍 Revisar mapa (flotantes y cruces)")]
    public static void Revisar() { Ejecutar(false); }


    private static bool soloFlotantes;

    [MenuItem("Tools/Guardián de Huancayo/🔍 Revisar solo lo que flota")]
    public static void RevisarFlotantes() { soloFlotantes = true; try { Ejecutar(false); } finally { soloFlotantes = false; } }

    private class Unidad { public GameObject go; public Bounds b; public string tipo; }

    private static void Ejecutar(bool corregir)
    {
        List<Unidad> unidades = Unidades();
        List<Unidad> edificios = new List<Unidad>();
        foreach (Unidad u in unidades) if (u.tipo == "edificio") edificios.Add(u);

        StringBuilder inf = new StringBuilder();
        int nFlota = 0, nCruza = 0, nCorr = 0;

        foreach (Unidad u in unidades)
        {
            if (u.tipo == "via" || u.tipo == "ignorar") continue;

            // ---- ¿Flota? ----
            float piso;
            bool hayPiso = Piso(u, out piso);
            if (!hayPiso && u.b.min.y > 0.5f && u.b.min.y < 30f)
            {
                nFlota++;
                inf.AppendLine("SIN PISO  base a " + u.b.min.y.ToString("0.00") + " m  " + Ruta(u.go.transform) + "  @" + u.b.center.ToString("0"));
            }
            if (hayPiso)
            {
                float alto = u.b.min.y - piso;
                if (alto > FLOTA_MIN && alto < FLOTA_MAX)
                {
                    nFlota++;
                    inf.AppendLine("FLOTA  " + alto.ToString("0.00") + " m  " + Ruta(u.go.transform) + "  @" + u.b.center.ToString("0"));
                    if (corregir)
                    {
                        Undo.RecordObject(u.go.transform, "Apoyar en el piso");
                        u.go.transform.position -= Vector3.up * alto;
                        nCorr++;
                    }
                }
            }

            // ---- ¿Atraviesa un edificio? (solo decoración y gente) ----
            if (u.tipo != "deco" || soloFlotantes) continue;
            foreach (Unidad e in edificios)
            {
                Bounds a = u.b; a.Expand(-0.3f);
                if (!a.Intersects(e.b)) continue;
                Vector3 c = u.b.center;
                bool dentro = c.x > e.b.min.x + 0.4f && c.x < e.b.max.x - 0.4f && c.z > e.b.min.z + 0.4f && c.z < e.b.max.z - 0.4f;
                if (!dentro) continue;
                nCruza++;
                inf.AppendLine("CRUZA  " + Ruta(u.go.transform) + "  dentro de  " + e.go.name + "  @" + c.ToString("0"));
                if (corregir)
                {
                    Undo.RecordObject(u.go, "Apagar objeto que atraviesa");
                    u.go.SetActive(false);
                    nCorr++;
                }
                break;
            }
        }

        string resumen = "Revisión del mapa: " + nFlota + " flotan, " + nCruza + " atraviesan edificios" +
                         (corregir ? ", " + nCorr + " corregidos" : "");
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/revision_mapa.txt", resumen + "\n" + inf);
        Debug.Log("[RevisarMapa] " + resumen + "  (detalle en Logs/revision_mapa.txt)");

        if (corregir)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
    }

    // Una "unidad" es la raíz de un prefab puesto en la escena, o un objeto suelto con malla.
    private static List<Unidad> Unidades()
    {
        Dictionary<GameObject, Unidad> mapa = new Dictionary<GameObject, Unidad>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.GetComponentInParent<Camera>() != null) continue;
            GameObject raiz = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (raiz == null)
            {
                // Objetos armados por código: se toma el padre si es un "conjunto" pequeño.
                Transform t = r.transform;
                raiz = (t.parent != null && t.parent.childCount <= 40 && t.parent.GetComponent<Renderer>() == null
                        && !t.parent.name.StartsWith("===") && t.parent.parent != null) ? t.parent.gameObject : t.gameObject;
            }
            Unidad u;
            if (!mapa.TryGetValue(raiz, out u))
            {
                u = new Unidad { go = raiz, b = r.bounds, tipo = Tipo(raiz) };
                mapa[raiz] = u;
            }
            else u.b.Encapsulate(r.bounds);
        }
        return new List<Unidad>(mapa.Values);
    }

    private static string Tipo(GameObject g)
    {
        string n = g.name.ToLowerInvariant();
        string ruta = Ruta(g.transform).ToLowerInvariant();
        if (g.GetComponentInParent<AguaRio>() != null || n.Contains("rio_") || n.Contains("agua") || n.Contains("suelo") ||
            n.Contains("piso") || n.Contains("cielo") || n.Contains("cerro") || n.Contains("foco") || n.Contains("humo") ||
            g.GetComponentInParent<BasuraEnElRio>() != null || g.CompareTag("Player"))
            return "ignorar";
        if (n.Contains("road") || n.Contains("street") && !n.Contains("light") || n.Contains("crossroad") || n.Contains("sidewalk") || n.Contains("bridge") || n.Contains("puente"))
            return "via";
        if (n.Contains("building") || n.Contains("house") || n.Contains("shop") || n.Contains("store") || n.Contains("church") ||
            n.Contains("edificio") || n.Contains("casa") || n.Contains("iglesia") || n.Contains("apartment") || n.Contains("stadium"))
            return "edificio";
        if (g.GetComponentInChildren<RecycleBin>() != null || g.GetComponentInChildren<TrashItem>() != null ||
            g.GetComponentInChildren<Animator>() != null || n.Contains("tree") || n.Contains("arbol") || n.Contains("bush") ||
            n.Contains("rock") || n.Contains("roca") || n.Contains("bench") || n.Contains("banca") || n.Contains("food") ||
            n.Contains("props") || n.Contains("car") || n.Contains("vehic") || n.Contains("perro") || n.Contains("dog") ||
            ruta.Contains("props") || ruta.Contains("naturaleza") || ruta.Contains("peatones"))
            return "deco";
        return "otro";
    }

    // Piso bajo el objeto: el punto más alto que se encuentra bajo su caja (sin contarse a sí mismo).
    private static bool Piso(Unidad u, out float y)
    {
        y = float.MinValue;
        bool hay = false;
        Vector3 c = u.b.center;
        Vector3[] pts = {
            c,
            new Vector3(u.b.min.x + 0.1f, c.y, u.b.min.z + 0.1f), new Vector3(u.b.max.x - 0.1f, c.y, u.b.max.z - 0.1f),
            new Vector3(u.b.min.x + 0.1f, c.y, u.b.max.z - 0.1f), new Vector3(u.b.max.x - 0.1f, c.y, u.b.min.z + 0.1f) };
        foreach (Vector3 p in pts)
        {
            Vector3 o = new Vector3(p.x, u.b.min.y + 0.05f, p.z);
            RaycastHit[] hs = Physics.RaycastAll(o, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
            float mejor = float.MinValue;
            foreach (RaycastHit h in hs)
            {
                if (h.collider.transform.IsChildOf(u.go.transform)) continue;
                if (h.point.y > mejor) mejor = h.point.y;
            }
            if (mejor > float.MinValue) { hay = true; if (mejor > y) y = mejor; }
        }
        return hay;
    }

    private static string Ruta(Transform t)
    {
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }
}
#endif
