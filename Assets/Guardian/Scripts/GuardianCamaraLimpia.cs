using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Guardián de Huancayo - Cámara limpia y letreros legibles.
///  · Si la cámara queda dentro de un objeto (triciclo, puesto, carro), ese objeto
///    se vuelve invisible mientras la cámara está adentro: se atraviesa sin ver
///    su interior. Su sombra se mantiene.
///  · Los letreros de texto (TextMesh) se leen bien desde los dos lados: si la
///    cámara pasa por detrás, el texto se voltea para no verse al revés.
/// </summary>
public class GuardianCamaraLimpia : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (FindAnyObjectByType<GuardianCamaraLimpia>() != null) return;
        new GameObject("GuardianCamaraLimpia").AddComponent<GuardianCamaraLimpia>();
    }

    private readonly Dictionary<Renderer, ShadowCastingMode> ocultos = new Dictionary<Renderer, ShadowCastingMode>();
    private readonly HashSet<Renderer> ahora = new HashSet<Renderer>();
    private readonly Collider[] buffer = new Collider[24];
    private TextMesh[] textos = new TextMesh[0];
    private readonly Dictionary<TextMesh, float> escalaX = new Dictionary<TextMesh, float>();
    private float relojTextos;

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 c = cam.transform.position;

        // ---- Objetos que la cámara atraviesa ----
        ahora.Clear();
        int n = Physics.OverlapSphereNonAlloc(c, 0.35f, buffer, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            Collider col = buffer[i];
            if (col == null || col.GetComponentInParent<PlayerController>() != null) continue;
            Bounds b = col.bounds;
            if (b.size.x > 25f || b.size.z > 25f) continue;        // piso, vías: no se esconden
            Transform raiz = col.attachedRigidbody != null ? col.attachedRigidbody.transform : col.transform;
            if (raiz.parent != null && raiz.parent.GetComponent<Renderer>() == null && raiz.parent.childCount < 30) raiz = raiz.parent;
            foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>())
                if (!(r is ParticleSystemRenderer)) ahora.Add(r);
        }
        foreach (Renderer r in ahora)
        {
            if (r == null || ocultos.ContainsKey(r)) continue;
            ocultos[r] = r.shadowCastingMode;
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }
        if (ocultos.Count > 0)
        {
            List<Renderer> volver = null;
            foreach (var kv in ocultos)
                if (kv.Key == null || !ahora.Contains(kv.Key)) (volver ??= new List<Renderer>()).Add(kv.Key);
            if (volver != null)
                foreach (Renderer r in volver)
                {
                    if (r != null) r.shadowCastingMode = ocultos[r];
                    ocultos.Remove(r);
                }
        }

        // ---- Letreros legibles desde atrás ----
        if (Time.unscaledTime > relojTextos)
        {
            relojTextos = Time.unscaledTime + 3f;
            textos = FindObjectsByType<TextMesh>();
        }
        foreach (TextMesh t in textos)
        {
            if (t == null) continue;
            Transform tr = t.transform;
            if (!escalaX.TryGetValue(t, out float sx)) { sx = Mathf.Abs(tr.localScale.x); escalaX[t] = sx; }
            Vector3 d = tr.position - c;
            if (d.sqrMagnitude > 60f * 60f) continue;
            // Un TextMesh se lee bien mirándolo en la misma dirección de su eje Z.
            bool detras = Vector3.Dot(tr.forward, d) < 0f;
            float objetivo = detras ? -sx : sx;
            if (!Mathf.Approximately(tr.localScale.x, objetivo))
                tr.localScale = new Vector3(objetivo, tr.localScale.y, tr.localScale.z);
        }
    }
}
