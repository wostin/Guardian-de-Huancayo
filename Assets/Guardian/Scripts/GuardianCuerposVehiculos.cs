using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Cuerpo sólido para todos los vehículos.
/// Varios carros del pack (estacionados, camión recolector, mototaxis) no tenían
/// colisionador sólido y el Guardián los atravesaba. Al dar Play se les agrega una
/// caja ajustada a su malla (en su propio espacio, así respeta el giro).
/// </summary>
public static class GuardianCuerposVehiculos
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Armar()
    {
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        int n = 0, quitadas = 0;
        // Mototaxis y combis armados con cubos y cilindros: se retiran (se veían geométricos).
        foreach (Contaminante c in Object.FindObjectsByType<Contaminante>(FindObjectsInactive.Include))
        {
            int prim = 0;
            foreach (MeshFilter mf in c.GetComponentsInChildren<MeshFilter>(true))
            {
                string mn = mf.sharedMesh != null ? mf.sharedMesh.name : "";
                if (mn == "Cube" || mn == "Cylinder" || mn == "Sphere" || mn == "Capsule" || mn.StartsWith("Cube Instance") || mn.StartsWith("Cylinder Instance")) prim++;
            }
            if (prim >= 4) { c.gameObject.SetActive(false); quitadas++; }
        }
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t == null || !EsVehiculo(t.name)) continue;
            if (t.parent != null && TieneVehiculoArriba(t.parent)) continue;   // solo la raíz del vehículo
            if (t.GetComponentInChildren<MeshFilter>(true) == null) continue;
            // Mototaxis armados con cilindros y cubos: se retiran (se veían geométricos).
            bool solido = false;
            foreach (Collider c in t.GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger && c.enabled && !(c is MeshCollider mc && !mc.convex && mc.sharedMesh == null)) { solido = true; break; }
            if (solido) continue;

            Bounds b = new Bounds(); bool hay = false;
            Matrix4x4 aLocal = t.worldToLocalMatrix;
            foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.GetComponent<ParticleSystem>() != null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = aLocal * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    p = m.MultiplyPoint3x4(p);
                    if (!hay) { b = new Bounds(p, Vector3.zero); hay = true; } else b.Encapsulate(p);
                }
            }
            if (!hay || b.size.x < 0.5f || b.size.z < 0.5f || b.size.magnitude > 60f) continue;
            // Se llama "Cuerpo": Contaminante lo apaga cuando el carro no está en su zona.
            GameObject g = new GameObject("Cuerpo");
            g.transform.SetParent(t, false);
            BoxCollider bc = g.AddComponent<BoxCollider>();
            bc.center = b.center; bc.size = b.size * 0.92f;
            n++;
        }
        // Edificios sin colisionador: el Guardián y la cámara se metían dentro de la pared.
        int edif = 0;
        foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            Transform raiz = mr.transform;
            while (raiz.parent != null && !raiz.name.StartsWith("Building")) raiz = raiz.parent;
            if (!raiz.name.StartsWith("Building")) continue;
            if (mr.GetComponent<Collider>() != null) continue;
            bool tiene = false;
            foreach (Collider c in raiz.GetComponentsInChildren<Collider>())
                if (!c.isTrigger && c.enabled) { tiene = true; break; }
            if (tiene) continue;
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            MeshCollider mc = mr.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            edif++;
        }
        Debug.Log("[Guardián] Cuerpos sólidos agregados a " + n + " vehículos; mototaxis retirados: " + quitadas + "; edificios sin colisión arreglados: " + edif);
    }

    private static bool TieneVehiculoArriba(Transform t)
    {
        for (; t != null; t = t.parent) if (EsVehiculo(t.name)) return true;
        return false;
    }

    private static bool EsVehiculo(string nombre)
    {
        string n = nombre.ToLowerInvariant();
        if (n.StartsWith("=") || n.Contains("vehiculos") || n.Contains("vehicles")) return false;   // grupos, no carros
        return n.StartsWith("vehicle_") || n.Contains("vehicle") || n.Contains("car_") || n.StartsWith("car ") || n.Contains("taxi") || n.Contains("truck")
            || n.Contains("bus_") || n.Contains("police") || n.Contains("camion") || n.Contains("mototaxi") || n.Contains("contaminante");
    }
}
