using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Guardián de Huancayo - Paisaje andino (4): modelos 3D reales, nada de figuras geométricas.
///  · Piedras escaneadas de Poly Haven (CC0) en las orillas del Shullcas y al pie de las lomas.
///  · Césped 3D: matas de pasto escaneadas (grass_medium_02) sobre los parques y jardines
///    de la ciudad, la ribera y las chacras de pasto. Se dibujan con GPU instancing solo
///    cerca de la cámara, por celdas, para que el juego no se trabe.
/// </summary>
public partial class PaisajeAndino
{
    private Mesh mallaPasto;
    private Matrix4x4 basePasto = Matrix4x4.identity;
    private Material matPasto;
    private readonly Dictionary<Vector2Int, Matrix4x4[]> celdasPasto = new Dictionary<Vector2Int, Matrix4x4[]>();
    private readonly List<Rect> zonasPasto = new List<Rect>();      // parques y jardines (x,z)
    private readonly List<float> alturaZona = new List<float>();
    private const float CELDA_PASTO = 16f;
    private float distanciaPasto = 45f;

    private void Reales3D()
    {
        PiedrasReales();
        PrepararPasto();
    }

    // ------------------------------------------------------------------ piedras escaneadas
    private struct Modelo { public GameObject go; public Material m; }

    private static List<Modelo> CargarRocas()
    {
        List<Modelo> l = new List<Modelo>();
        foreach (string id in new[] { "boulder_01", "namaqualand_boulder_02", "stone_01", "rock_09" })
        {
            GameObject g = Resources.Load<GameObject>("Paisaje/PH_Modelos/" + id + "/" + id + "_1k");
            Material m = Resources.Load<Material>("Paisaje/PH_Materiales/PH_" + id);
            if (g != null) l.Add(new Modelo { go = g, m = m });
        }
        return l;
    }

    private void PiedrasReales()
    {
        List<Modelo> mods = CargarRocas();
        if (mods.Count == 0) return;
        Transform raiz = new GameObject("Piedras_PolyHaven").transform;
        raiz.SetParent(transform, false);
        System.Random rnd = new System.Random(2026);
        float R() => (float)rnd.NextDouble();

        void Poner(Vector3 p, float s)
        {
            Modelo md = mods[rnd.Next(mods.Count)];
            GameObject r = Instantiate(md.go, raiz);
            r.transform.position = p;
            r.transform.rotation = Quaternion.Euler(R() * 8f, R() * 360f, R() * 8f);
            r.transform.localScale *= s;
            foreach (MeshRenderer mr in r.GetComponentsInChildren<MeshRenderer>())
            {
                if (md.m != null) mr.sharedMaterial = md.m;
                mr.shadowCastingMode = s > 1.2f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        if (hayRio)
        {
            float largo = LargoFuera();
            float x0 = rioX - rioLargo * 0.5f - largo * 0.85f, x1 = rioX + rioLargo * 0.5f + largo * 0.85f;
            for (float x = x0; x < x1; x += 4f + R() * 7f)
                for (int lado = -1; lado <= 1; lado += 2)
                {
                    if (R() < 0.35f) continue;
                    float s = Mathf.Lerp(0.5f, 1.8f, R() * R());
                    float z = ZRio(x) + lado * (rioAncho * 0.5f + Mathf.Lerp(-2.4f, 2.2f, R()));
                    Poner(new Vector3(x + R() * 2f, aguaY - 0.15f * s, z), s);
                }
        }
        // Algunas rocas grandes al pie de las lomas.
        for (int i = 0, puestas = 0; i < 400 && puestas < 45; i++)
        {
            float th = R() * Mathf.PI * 2f;
            float r = Mathf.Lerp(R0 + 5f, R0 + 160f, R());
            float x = centro.x + Mathf.Cos(th) * r, z = centro.z + Mathf.Sin(th) * r;
            float h = AlturaTerreno(x, z);
            if (h < 0f || h > 60f) continue;
            puestas++;
            float s = 1.2f + R() * 2.2f;
            Poner(new Vector3(x, baseY + h - 0.25f * s, z), s);
        }
    }

    // ------------------------------------------------------------------ césped 3D
    private void PrepararPasto()
    {
        GameObject g = Resources.Load<GameObject>("Paisaje/PH_Modelos/grass_medium_02/grass_medium_02_1k");
        matPasto = Resources.Load<Material>("Paisaje/PH_Materiales/PH_cesped_3d");
        if (g == null || matPasto == null) return;
        MeshFilter mf = g.GetComponentInChildren<MeshFilter>();
        if (mf == null) return;
        mallaPasto = mf.sharedMesh;
        basePasto = g.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;   // escala/giro del FBX
        // Cada mata mide ~55 cm, venga el FBX en metros o en centímetros.
        float altoReal = mallaPasto.bounds.size.y * Mathf.Abs(basePasto.lossyScale.y);
        if (altoReal > 1e-6f) basePasto = basePasto * Matrix4x4.Scale(Vector3.one * (0.55f / altoReal));
        Debug.Log("[Paisaje] alto original de la mata: " + altoReal.ToString("0.0000") + " m");
        matPasto = new Material(matPasto) { name = "Cesped3D (instancia)" };
        matPasto.enableInstancing = true;
        if (matPasto.HasProperty("_BaseColor")) matPasto.SetColor("_BaseColor", new Color(1.15f, 1.25f, 0.95f));
        if (Application.platform == RuntimePlatform.WebGLPlayer || Application.isMobilePlatform) distanciaPasto = 32f;

        // Parques, jardines y bermas verdes de la ciudad: superficies planas de color verde.
        foreach (MeshRenderer mr in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (mr == null || mr.sharedMaterial == null) continue;
            Bounds b = mr.bounds;
            if (b.size.y > 1.6f || b.size.x * b.size.z < 12f || b.size.x * b.size.z > 60000f) continue;
            if (mr.transform.IsChildOf(transform)) continue;
            // El pack usa un atlas de colores: se reconoce el césped por el nombre del prefab.
            string n = mr.sharedMaterial.name;
            Transform t = mr.transform;
            for (int up = 0; up < 3 && t != null; up++, t = t.parent) n += " " + t.name;
            n = n.ToLowerInvariant();
            bool verde = n.Contains("grass tile") || n.Contains("grass_tile") || n.Contains("lawn") || n.Contains("ribera_pasto") || n.Contains("ribera_shullcas");
            if (!verde || n.Contains("fence") || n.Contains("agua") || n.Contains("water")) continue;
            zonasPasto.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));
            alturaZona.Add(b.max.y);
        }
        Debug.Log("[Paisaje] Césped 3D: " + zonasPasto.Count + " zonas, malla de " + (mallaPasto.GetIndexCount(0) / 3) + " triángulos, escala FBX "
                  + basePasto.lossyScale + ", tamaño malla " + mallaPasto.bounds.size + (zonasPasto.Count > 0 ? ", zona 0 " + zonasPasto[0] + " y=" + alturaZona[0] : ""));
    }

    /// <summary>Matas de una celda (se calculan una vez y se guardan).</summary>
    private Matrix4x4[] Celda(Vector2Int k)
    {
        if (celdasPasto.TryGetValue(k, out Matrix4x4[] m)) return m;
        List<Matrix4x4> l = new List<Matrix4x4>();
        System.Random rnd = new System.Random(k.x * 92821 ^ k.y * 68917);
        float R() => (float)rnd.NextDouble();
        float x0 = k.x * CELDA_PASTO, z0 = k.y * CELDA_PASTO;
        const float PASO = 1.7f;
        for (float a = 0f; a < CELDA_PASTO; a += PASO)
            for (float b = 0f; b < CELDA_PASTO; b += PASO)
            {
                float x = x0 + a + R() * PASO, z = z0 + b + R() * PASO;
                float y = float.NaN;
                if (Libre(x, z, 0f)) { if (Chacra(x, z) == 0) y = baseY + 0.12f; else continue; }      // chacra de pasto
                else if (Physics.Raycast(new Vector3(x, baseY + 80f, z), Vector3.down, out RaycastHit h, 160f, ~0, QueryTriggerInteraction.Ignore)
                         && h.normal.y > 0.85f && EsCesped(h)) y = h.point.y;                          // jardines y parques verdes
                if (float.IsNaN(y))
                    for (int i = 0; i < zonasPasto.Count; i++)
                        if (zonasPasto[i].Contains(new Vector2(x, z))) { y = alturaZona[i]; break; }
                if (float.IsNaN(y))
                {
                    // ribera de pasto junto al Shullcas (fuera del agua y de la arena)
                    if (hayRio && Mathf.Abs(z - ZRio(x)) > rioAncho * 0.5f + 9f && Mathf.Abs(z - ZRio(x)) < rioAncho * 0.5f + 30f
                        && Mathf.Abs(x - rioX) < rioLargo * 0.5f) y = baseY + 0.03f;
                    else continue;
                }
                float s = 0.7f + R() * 0.7f;
                l.Add(Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s) * basePasto);
            }
        m = l.ToArray();
        celdasPasto[k] = m;
        return m;
    }

    private int dibujadas; private bool avisado;
    private void DibujarPasto()
    {
        if (!avisado && Time.time > 20f && cam != null) { avisado = true; Debug.Log("[Paisaje] matas dibujadas este cuadro: " + dibujadas + " cam " + cam.transform.position); }
        dibujadas = 0;
        if (mallaPasto == null || matPasto == null || cam == null) return;
        Vector3 c = cam.transform.position;
        // Con la cámara muy alta (vista aérea) no se dibuja: no se notaría y cuesta.
        if (c.y - baseY > 60f) return;
        int r = Mathf.CeilToInt(distanciaPasto / CELDA_PASTO);
        int cx = Mathf.FloorToInt(c.x / CELDA_PASTO), cz = Mathf.FloorToInt(c.z / CELDA_PASTO);
        RenderParams rp = new RenderParams(matPasto)
        {
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = true,
            layer = 0
        };
        Vector3 fw = cam.transform.forward; fw.y = 0f; fw.Normalize();
        for (int i = -r; i <= r; i++)
            for (int j = -r; j <= r; j++)
            {
                Vector2Int k = new Vector2Int(cx + i, cz + j);
                Vector3 cc = new Vector3((k.x + 0.5f) * CELDA_PASTO, c.y, (k.y + 0.5f) * CELDA_PASTO);
                Vector3 d = cc - c; d.y = 0f;
                if (d.magnitude > distanciaPasto + CELDA_PASTO) continue;
                if (d.magnitude > CELDA_PASTO * 1.5f && Vector3.Dot(d.normalized, fw) < -0.2f) continue;   // detrás de la cámara
                Matrix4x4[] m = Celda(k);
                if (m.Length == 0) continue;
                rp.worldBounds = new Bounds(new Vector3(cc.x, baseY + 1f, cc.z), new Vector3(CELDA_PASTO + 2f, 40f, CELDA_PASTO + 2f));
                dibujadas += m.Length;
                for (int o = 0; o < m.Length; o += 1023)
                    Graphics.RenderMeshInstanced(rp, mallaPasto, 0, m, Mathf.Min(1023, m.Length - o), o);
            }
    }

    // El pack de la ciudad pinta todo con un atlas de colores: el césped se reconoce
    // leyendo el color del atlas en el punto donde cae el rayo.
    private readonly Dictionary<Texture, Texture2D> atlasLegibles = new Dictionary<Texture, Texture2D>();

    private bool EsCesped(RaycastHit h)
    {
        Renderer r = h.collider.GetComponent<Renderer>();
        if (r == null) r = h.collider.GetComponentInParent<Renderer>();
        if (r == null || r.sharedMaterial == null || r.transform.IsChildOf(transform)) return false;
        string n = (r.name + " " + r.sharedMaterial.name).ToLowerInvariant();
        if (n.Contains("grass tile") || n.Contains("lawn")) return true;
        if (n.Contains("agua") || n.Contains("water") || n.Contains("road") || n.Contains("rio_")) return false;
        Material m = r.sharedMaterial;
        Color tinte = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
        Texture t = m.mainTexture;
        Color c = tinte;
        if (t != null && h.collider is MeshCollider)
        {
            Texture2D leg = Legible(t);
            if (leg == null) return false;
            c = leg.GetPixelBilinear(h.textureCoord.x, h.textureCoord.y) * tinte;
        }
        return c.g > 0.30f && c.g > c.r * 1.18f && c.g > c.b * 1.25f;
    }

    private Texture2D Legible(Texture t)
    {
        if (atlasLegibles.TryGetValue(t, out Texture2D l)) return l;
        int w = Mathf.Min(t.width, 512), hh = Mathf.Min(t.height, 512);
        RenderTexture rt = RenderTexture.GetTemporary(w, hh, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(t, rt);
        RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
        l = new Texture2D(w, hh, TextureFormat.RGBA32, false);
        l.ReadPixels(new Rect(0, 0, w, hh), 0, 0); l.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        atlasLegibles[t] = l;
        return l;
    }
}
