#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Arreglar la escena guardada (no solo al jugar).
///  · Baja al piso a peatones, perros, aliados, residuos, contenedores, puestos y
///    carretillas que quedaron en el aire.
///  · Cambia a PLOMO los textos que todavía decían VERDE para el vidrio.
/// Todo con Undo (Ctrl+Z) y guarda la escena.
/// </summary>
public static class GuardianArreglarEscena
{
    [MenuItem("Tools/Guardián de Huancayo/🛠 Arreglar escena (piso y colores)")]
    public static void Arreglar()
    {
        Physics.SyncTransforms();
        StringBuilder inf = new StringBuilder();
        int n = 0;

        List<Transform> lista = new List<Transform>();
        foreach (Peaton p in Object.FindObjectsByType<Peaton>(FindObjectsInactive.Include)) lista.Add(p.transform);
        foreach (Aliado a in Object.FindObjectsByType<Aliado>(FindObjectsInactive.Include)) lista.Add(a.transform);
        foreach (TrashItem t in Object.FindObjectsByType<TrashItem>(FindObjectsInactive.Include)) lista.Add(t.transform);
        foreach (RecycleBin b in Object.FindObjectsByType<RecycleBin>(FindObjectsInactive.Include)) lista.Add(b.transform);
        foreach (Transform x in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (x.name.StartsWith("PuestoMercado_") || x.name.StartsWith("Carretilla") || x.name.StartsWith("PerroCallejero_"))
                if (!lista.Contains(x)) lista.Add(x);

        foreach (Transform t in lista)
        {
            if (t == null) continue;
            float pies;
            if (!Pies(t, out pies)) continue;
            float piso;
            bool camina = t.GetComponent<Peaton>() != null || t.GetComponent<Aliado>() != null ||
                          t.name.StartsWith("PerroCallejero_") || t.name.StartsWith("Carretilla");
            if (!PisoBajo(t, pies, camina, out piso)) continue;
            float alto = pies - piso;
            if (alto < 0.25f || alto > 4f) continue;
            Undo.RecordObject(t, "Apoyar en el piso");
            t.position -= Vector3.up * alto;
            inf.AppendLine("  " + alto.ToString("0.00") + " m  " + t.name);
            n++;
        }

        int textos = 0;
        foreach (TextMesh tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
        {
            if (!tm.text.Contains("VERDE")) continue;
            string nombre = tm.transform.parent != null ? tm.transform.parent.name : tm.name;
            bool esVidrio = tm.text.Contains("VIDRIO") || nombre.Contains("_1") || nombre.ToUpperInvariant().Contains("VIDRIO");
            if (!esVidrio) continue;
            Undo.RecordObject(tm, "Vidrio en plomo");
            tm.text = tm.text.Replace("VERDE", "PLOMO");
            textos++;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        string res = "Arreglar escena: " + n + " objetos apoyados en el piso, " + textos + " textos VERDE→PLOMO";
        System.IO.File.WriteAllText("Logs/arreglar_escena.txt", res + "\n" + inf);
        Debug.Log("[ArreglarEscena] " + res + "\n" + inf);
    }

    private static bool EsPiso(Collider c)
    {
        Bounds b = c.bounds;
        if ((b.size.x > 6f || b.size.z > 6f) && b.size.y < 1.2f) return true;
        string n = (c.name + " " + (c.transform.parent != null ? c.transform.parent.name : "")).ToLowerInvariant();
        return n.Contains("road") || n.Contains("street") || n.Contains("cross") || n.Contains("suelo") ||
               n.Contains("piso") || n.Contains("floor") || n.Contains("ground") || n.Contains("sidewalk") || n.Contains("vereda");
    }

    private static bool Pies(Transform t, out float y)
    {
        y = 0f; bool hay = false;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.GetComponent<TextMesh>() != null) continue;
            if (!hay || r.bounds.min.y < y) { y = r.bounds.min.y; hay = true; }
        }
        return hay;
    }

    private static bool PisoBajo(Transform t, float pies, bool soloPiso, out float y)
    {
        y = float.MinValue;
        Vector3 o = new Vector3(t.position.x, pies + 0.2f, t.position.z);
        foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(t)) continue;
            if (h.collider.GetComponentInParent<Peaton>() != null || h.collider.GetComponentInParent<TrashItem>() != null) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (soloPiso && !EsPiso(h.collider)) continue;      // nada de pararse sobre muros o carretillas
            if (h.point.y > y) y = h.point.y;
        }
        return y > float.MinValue;
    }
}
#endif
