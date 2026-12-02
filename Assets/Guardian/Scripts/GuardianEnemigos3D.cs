using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Enemigos con modelos 3D reales (mismos recursos que
/// "Guardianes del Huaytapallana") y habilidades nuevas.
///
///  · Rata Basurera  → VIZCACHA (modelo 3D de Sketchfab): roedor andino del Huaytapallana.
///                     Mantiene su IA (merodear, embestir, robar, huir) y ahora salta al correr.
///  · Rey Basurón    → gigante humanoide Mixamo con animaciones reales (caminar / quieto),
///                     cubierto de mugre y con bolsas, latas y botellas 3D pegadas al cuerpo.
///     Habilidades nuevas:
///       - LLAMADO DE LA BASURA: al enfurecerse (mitad de vida) invoca 2 vizcachas.
///       - OJOS DE FURIA: luz roja en la cabeza mientras está furioso.
///  · Humo Tóxico    → se mantiene (es partículas), con su habilidad de frenar.
/// El modelo viejo de esferas y cubos se oculta; la lógica del juego no cambia.
/// </summary>
public class GuardianEnemigos3D : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Crear()
    {
        if (FindFirstObjectByType<GuardianEnemigos3D>() != null) return;
        if (GameObject.FindGameObjectWithTag("Player") == null) return;
        new GameObject("GuardianEnemigos3D").AddComponent<GuardianEnemigos3D>();
    }

    private GameObject vizcacha, campesino;
    private readonly System.Collections.Generic.Dictionary<JefeBasuron, float> vistaJefe = new System.Collections.Generic.Dictionary<JefeBasuron, float>();
    private readonly System.Collections.Generic.Dictionary<EnemigoRata, float> vistaRata = new System.Collections.Generic.Dictionary<EnemigoRata, float>();
    private RuntimeAnimatorController ctrl;
    private GameObject[] residuos;
    private float proxRevision;
    private EnemigoRata[] ratas = new EnemigoRata[0];
    private readonly Dictionary<JefeBasuron, Jefe3D> jefes = new Dictionary<JefeBasuron, Jefe3D>();

    private class Jefe3D { public Animator an; public Light ojos; public Vector3 posAntes; public bool invoco; }

    void Start()
    {
        vizcacha  = Resources.Load<GameObject>("Enemigos3D/Fauna/vizcacha");
        campesino = Resources.Load<GameObject>("Enemigos3D/Mixamo/Personajes/Peasant_Man");
        ctrl      = Resources.Load<RuntimeAnimatorController>("Enemigos3D/Mixamo/Mixamo_Personaje");
        List<GameObject> r = new List<GameObject>();
        foreach (string n in new[] { "res_bolsa", "res_lata", "res_pet" })
        {
            GameObject g = Resources.Load<GameObject>("Enemigos3D/Residuos/" + n);
            if (g != null) r.Add(g);
        }
        residuos = r.ToArray();
        Debug.Log("[Enemigos3D] vizcacha " + (vizcacha != null) + " · jefe " + (campesino != null) + " · animador " + (ctrl != null) + " · residuos " + residuos.Length);
    }

    void Update()
    {
        if (Time.time > proxRevision)
        {
            proxRevision = Time.time + 0.5f;
            ratas = FindObjectsByType<EnemigoRata>(FindObjectsInactive.Exclude);
            if (vizcacha != null)
                foreach (EnemigoRata r in ratas)
                {
                    Transform mod = r.transform.Find("Cuerpo/Modelo3D");
                    // Se espera a que termine la animación de aparición (el cuerpo crece desde 0):
                    // si se coloca antes, la compensación de escala sale enorme.
                    if (!vistaRata.ContainsKey(r)) vistaRata[r] = Time.time;
                    if (mod == null) { if (Time.time - vistaRata[r] > 1.2f) Rata(r); }
                    else Corregir(mod.gameObject, 1.35f, true);
                }
            if (campesino != null)
                foreach (JefeBasuron j in FindObjectsByType<JefeBasuron>(FindObjectsInactive.Exclude))
                {
                    if (!vistaJefe.ContainsKey(j)) vistaJefe[j] = Time.time;
                    if (!jefes.ContainsKey(j) && Time.time - vistaJefe[j] > 1.5f) Jefe(j);
                }
        }
        Animar();
    }

    // ------------------------------------------------------------------ utilidades
    // Mide con los vértices de la malla (sharedMesh.bounds) y no con Renderer.bounds:
    // en WebGL los SkinnedMeshRenderer recién creados devuelven bounds sin actualizar y
    // la escala salía enorme (vizcacha gigante en Unity Play).
    private static Bounds Medir(GameObject g)
    {
        Bounds b = new Bounds(g.transform.position, Vector3.zero); bool hay = false;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer sk) mesh = sk.sharedMesh;
            else { MeshFilter mf = r.GetComponent<MeshFilter>(); if (mf != null) mesh = mf.sharedMesh; }
            if (mesh == null) continue;
            Bounds lb = mesh.bounds; Matrix4x4 m = r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 w = m.MultiplyPoint3x4(c);
                if (!hay) { b = new Bounds(w, Vector3.zero); hay = true; } else b.Encapsulate(w);
            }
        }
        return b;
    }

    // Red de seguridad: si un modelo ya colocado mide en el mundo más de 'maximo', se reajusta.
    private static void Corregir(GameObject raiz, float tam, bool porLargo)
    {
        if (raiz == null || raiz.transform.childCount == 0) return;
        Transform hijo = raiz.transform.GetChild(0);
        Bounds b = Medir(hijo.gameObject);
        float med = porLargo ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
        if (med < 1e-4f || (med < tam * 1.6f && med > tam * 0.6f)) return;
        hijo.localScale *= tam / med;
        Bounds b2 = Medir(hijo.gameObject);
        hijo.position += new Vector3(0f, raiz.transform.position.y - b2.min.y, 0f);
        Debug.LogWarning("[Enemigos3D] " + raiz.name + " medía " + med.ToString("0.0") + " m; reajustado a " + tam);
    }

    /// <summary>Pone un modelo bajo 'padre', escalado a 'alto' (o 'largo') en unidades locales y apoyado en y=0.</summary>
    private static GameObject Colocar(GameObject prefab, Transform padre, float tam, bool porLargo, string nombre)
    {
        GameObject g = Instantiate(prefab);
        g.name = nombre;
        g.transform.position = Vector3.zero; g.transform.rotation = Quaternion.identity; g.transform.localScale = Vector3.one;
        Bounds b = Medir(g);
        float med = porLargo ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
        float s = med > 1e-4f ? tam / med : 1f;
        g.transform.localScale = Vector3.one * s;
        b = Medir(g);
        g.transform.position = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        GameObject raiz = new GameObject(nombre);
        g.transform.SetParent(raiz.transform, true);
        raiz.transform.SetParent(padre, false);
        raiz.transform.localPosition = Vector3.zero; raiz.transform.localRotation = Quaternion.identity;
        Vector3 ls = padre.lossyScale;
        raiz.transform.localScale = new Vector3(1f / Mathf.Max(ls.x, 1e-4f), 1f / Mathf.Max(ls.y, 1e-4f), 1f / Mathf.Max(ls.z, 1e-4f));
        foreach (Collider c in raiz.GetComponentsInChildren<Collider>()) Destroy(c);
        return raiz;
    }

    private static void OcultarViejo(Transform cuerpo, params string[] conservar)
    {
        foreach (Renderer r in cuerpo.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            bool queda = false;
            for (Transform t = r.transform; t != null && t != cuerpo; t = t.parent)
                foreach (string c in conservar) if (t.name.StartsWith(c)) queda = true;
            if (!queda) r.enabled = false;
        }
    }

    private static void RecalcularDestello(EnemigoBase e)
    {
        MethodInfo m = typeof(EnemigoBase).GetMethod("PrepararFlash", BindingFlags.Instance | BindingFlags.NonPublic);
        if (m != null) m.Invoke(e, null);
    }

    // ------------------------------------------------------------------ vizcacha
    private void Rata(EnemigoRata r)
    {
        Transform cuerpo = r.transform.Find("Cuerpo");
        if (cuerpo == null) return;
        OcultarViejo(cuerpo, "Botin", "Mareo", "Estrella");
        // La rata medía ~1.4 m de largo con su escala: la vizcacha queda igual de visible.
        GameObject m = Colocar(vizcacha, cuerpo, 1.35f, true, "Modelo3D");
        foreach (Renderer rr in m.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        RecalcularDestello(r);
    }

    // ------------------------------------------------------------------ Rey Basurón
    private void Jefe(JefeBasuron j)
    {
        Transform cuerpo = j.transform.Find("Raiz/Cuerpo");
        if (cuerpo == null) return;
        OcultarViejo(cuerpo, "Vapor");
        GameObject m = Colocar(campesino, cuerpo, 4.4f, false, "Modelo3D");

        // Mugre del basural: la ropa se oscurece y toma un tono verde podrido.
        Texture2D dif = Resources.Load<Texture2D>("Enemigos3D/Mixamo/Texturas/Peasant_Man/Peasant_Man_diffuse");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (SkinnedMeshRenderer sr in m.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Material[] ms = sr.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                Material n = new Material(lit);
                if (dif != null) n.SetTexture("_BaseMap", dif);
                n.SetColor("_BaseColor", new Color(0.42f, 0.47f, 0.36f));
                n.SetFloat("_Smoothness", 0.35f);
                ms[i] = n;
            }
            sr.sharedMaterials = ms;
            sr.updateWhenOffscreen = true;
        }

        Jefe3D d = new Jefe3D { posAntes = j.transform.position };
        Animator an = m.GetComponentInChildren<Animator>();
        if (an == null) an = m.transform.GetChild(0).gameObject.AddComponent<Animator>();
        if (an.avatar == null)
        {
            Animator orig = campesino.GetComponentInChildren<Animator>();
            if (orig != null) an.avatar = orig.avatar;
        }
        an.runtimeAnimatorController = ctrl;
        an.applyRootMotion = false;
        d.an = an;

        // Basura 3D pegada al cuerpo: corona de latas, bolsas en hombros y espalda, botellas.
        Transform cab = an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
        Transform pecho = an.isHuman ? an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest) : null;
        Transform hi = an.isHuman ? an.GetBoneTransform(HumanBodyBones.LeftShoulder) : null;
        Transform hd = an.isHuman ? an.GetBoneTransform(HumanBodyBones.RightShoulder) : null;
        if (residuos.Length > 0)
        {
            if (cab != null && residuos.Length > 1)
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 72f;
                    Pegar(residuos[1], cab, Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.33f) + Vector3.up * 0.55f, 0.32f, Quaternion.Euler(0f, a, 12f));
                }
            if (pecho != null)
            {
                Pegar(residuos[0], pecho, new Vector3(0f, 0.1f, -0.6f), 1.5f, Quaternion.identity);                 // bolsa en la espalda
                if (residuos.Length > 2) Pegar(residuos[2], pecho, new Vector3(0.35f, 0.1f, 0.4f), 0.6f, Quaternion.Euler(20f, 0f, 60f));
            }
            if (hi != null) Pegar(residuos[0], hi, new Vector3(0f, 0.25f, 0f), 0.9f, Quaternion.identity);
            if (hd != null) Pegar(residuos[0], hd, new Vector3(0f, 0.25f, 0f), 0.9f, Quaternion.Euler(0f, 90f, 0f));
        }

        // Ojos de furia.
        if (cab != null)
        {
            GameObject gl = new GameObject("OjosFuria");
            gl.transform.SetParent(cab, false);
            gl.transform.localPosition = new Vector3(0f, 0.08f, 0.12f) / Mathf.Max(Mathf.Abs(cab.lossyScale.x), 1e-4f) * 2.4f;
            Light l = gl.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.2f, 0.1f); l.range = 4f; l.intensity = 0f;
            d.ojos = l;
        }
        jefes[j] = d;
        RecalcularDestello(j);
    }

    /// <summary>Pega un residuo 3D a un hueso. 'pos' y 'tam' en metros del mundo.</summary>
    private static void Pegar(GameObject prefab, Transform hueso, Vector3 pos, float tam, Quaternion rot)
    {
        GameObject g = Instantiate(prefab);
        g.transform.position = Vector3.zero; g.transform.rotation = Quaternion.identity; g.transform.localScale = Vector3.one;
        Bounds b = Medir(g);
        float med = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        float ls = Mathf.Max(Mathf.Abs(hueso.lossyScale.x), 1e-4f);
        g.transform.SetParent(hueso, false);
        g.transform.localScale = Vector3.one * ((med > 1e-4f ? tam / med : 1f) / ls);
        g.transform.localPosition = pos / ls;
        g.transform.localRotation = rot;
        foreach (Collider c in g.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    // ------------------------------------------------------------------ animación y habilidades
    private void Animar()
    {
        List<JefeBasuron> muertos = null;
        foreach (KeyValuePair<JefeBasuron, Jefe3D> kv in jefes)
        {
            JefeBasuron j = kv.Key; Jefe3D d = kv.Value;
            if (j == null) { (muertos ??= new List<JefeBasuron>()).Add(j); continue; }
            Vector3 v = (j.transform.position - d.posAntes) / Mathf.Max(Time.deltaTime, 1e-4f); v.y = 0f;
            d.posAntes = j.transform.position;
            if (d.an != null && d.an.runtimeAnimatorController != null)
            {
                d.an.SetFloat("Velocidad", Mathf.Clamp01(v.magnitude / 4f), 0.15f, Time.deltaTime);
                d.an.speed = j.Furioso ? 1.35f : 1f;
            }
            if (d.ojos != null) d.ojos.intensity = j.Furioso && !j.Muerto ? 6f + Mathf.Sin(Time.time * 9f) * 2f : 0f;

            // LLAMADO DE LA BASURA: al enfurecerse llama a dos vizcachas.
            if (j.Furioso && !d.invoco && !j.Muerto)
            {
                d.invoco = true;
                GuardianEnemigos ge = FindFirstObjectByType<GuardianEnemigos>();
                FieldInfo f = typeof(GuardianEnemigos).GetField("vivos", BindingFlags.Instance | BindingFlags.NonPublic);
                List<GameObject> vivos = ge != null && f != null ? f.GetValue(ge) as List<GameObject> : null;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 p = j.transform.position + Quaternion.Euler(0f, i * 180f + 90f, 0f) * j.transform.forward * 5f;
                    if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out RaycastHit h, 60f, ~0, QueryTriggerInteraction.Ignore)) p = h.point;
                    GameObject r = EnemigoRata.Crear(p);
                    if (vivos != null) vivos.Add(r);
                }
                GuardianFX.Efecto(j.transform.position + Vector3.up * 3f, new Color(0.6f, 0.45f, 0.2f), 300f);
            }
        }
        if (muertos != null) foreach (JefeBasuron j in muertos) jefes.Remove(j);

        // Vizcachas: saltitos al correr (las vizcachas se desplazan a brincos).
        foreach (EnemigoRata r in ratas)
        {
            if (r == null) continue;
            Transform m = r.transform.Find("Cuerpo/Modelo3D");
            if (m == null) continue;
            float fase = Time.time * 9f + (r.GetHashCode() % 100);
            float brinco = Mathf.Abs(Mathf.Sin(fase)) * 0.12f;
            m.localPosition = new Vector3(0f, brinco, 0f);
        }
    }
}
