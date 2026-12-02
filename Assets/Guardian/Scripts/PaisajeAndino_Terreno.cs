using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Guardián de Huancayo - Paisaje andino (3): montañas en Terrain de Unity.
/// Igual que en "Guardianes del Huaytapallana": relieve suave (sin caras planas) y
/// capas de textura reales de Poly Haven (CC0) mezcladas por altura y pendiente:
/// pasto verde de lluvias, ichu de puna, roca gris y nieve.
/// En el relieve van, sumados: las lomas del valle, la cordillera lejana y el nevado
/// Huaytapallana con su modelo de elevación real.
/// </summary>
public partial class PaisajeAndino
{
    // --- modelo de elevación del Huaytapallana (se lee una vez)
    private float[] dem; private int demN, demM, demSi, demSj;
    private Vector3 demCumbre; private float demCa, demSa;
    private const float DEM_M_CELDA = 3f * 18.7f;   // metros por celda (3 px del modelo z13)
    private const float DEM_M_U_H   = 9.5f;         // metros reales por unidad del juego (horizontal)

    private void LeerRelieveReal()
    {
        TextAsset ta = Resources.Load<TextAsset>("Paisaje/huaytapallana_relieve");
        if (ta == null) return;
        byte[] by = ta.bytes;
        int n = System.BitConverter.ToInt32(by, 0), m = System.BitConverter.ToInt32(by, 4);
        if (n < 8 || m < 8 || by.Length < 8 + n * m * 2) return;
        dem = new float[n * m]; demN = n; demM = m;
        float hmax = 0f;
        for (int i = 0; i < n * m; i++)
        {
            dem[i] = System.BitConverter.ToUInt16(by, 8 + i * 2);
            if (dem[i] > hmax) { hmax = dem[i]; demSi = i % n; demSj = i / n; }
        }
        demCumbre = centro + dirNevado * (R1 + 380f);
        float ang = Mathf.Atan2(dirNevado.z, dirNevado.x) - Mathf.Atan2(1f, 1f);
        demCa = Mathf.Cos(ang); demSa = Mathf.Sin(ang);
    }

    /// <summary>Altura del nevado (u sobre el valle) en un punto del mundo; muy negativa si cae fuera.</summary>
    private float AlturaNevado(float x, float z)
    {
        if (dem == null) return -999f;
        float dx = x - demCumbre.x, dz = z - demCumbre.z;
        float este = dx * demCa + dz * demSa;          // rotación inversa
        float norte = -dx * demSa + dz * demCa;
        float fi = demSi + este * DEM_M_U_H / DEM_M_CELDA;
        float fj = demSj - norte * DEM_M_U_H / DEM_M_CELDA;
        if (fi < 0f || fj < 0f || fi > demN - 1.001f || fj > demM - 1.001f) return -999f;
        int i = (int)fi, j = (int)fj; float tx = fi - i, ty = fj - j;
        float h00 = dem[j * demN + i], h10 = dem[j * demN + i + 1], h01 = dem[(j + 1) * demN + i], h11 = dem[(j + 1) * demN + i + 1];
        float h = Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), ty);
        h = (h - VALLE_MSNM) / METROS_POR_U * 1.12f;
        float borde = Mathf.Min(Mathf.Min(fi, demN - 1 - fi), Mathf.Min(fj, demM - 1 - fj)) / Mathf.Min(demN, demM);
        float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(borde / 0.16f));
        return Mathf.Lerp(-30f, h, e);
    }

    /// <summary>Anillo de montañas con relieve suave y erosión (crestas con varias octavas).</summary>
    private float AlturaAnillo(float x, float z, float rIn, float rOut, float hBase, float hVar,
                               float semilla, float escala, bool quebrada, bool abrirAlNevado)
    {
        Vector2 d = new Vector2(x - centro.x, z - centro.z);
        float r = d.magnitude;
        float cs = d.x / Mathf.Max(r, 0.001f), sn = d.y / Mathf.Max(r, 0.001f);
        float t = Mathf.Clamp01((r - rIn) / (rOut - rIn));
        float hTh = hBase + hVar * Ruido(cs * 1.4f + semilla, sn * 1.4f + 7f + semilla, 3);
        if (abrirAlNevado)
        {
            float al = cs * dirNevado.x + sn * dirNevado.z;
            hTh *= Mathf.Lerp(1f, 0.32f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f, 0.97f, al)));
        }
        float subida = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.32f));
        float cr = Cresta(x * escala + semilla, z * escala - semilla, 5);          // crestas y quebradas
        float det = Ruido(x * escala * 6f, z * escala * 6f, 4) - 0.5f;              // detalle de ladera
        float h = subida * hTh * (0.25f + 0.95f * cr * cr) + subida * hTh * 0.07f * det;
        if (quebrada && hayRio)
        {
            float dz = Mathf.Abs(z - rioZ);
            float g = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rioAncho * 0.5f + 12f, rioAncho * 0.5f + 170f, dz));
            g = Mathf.Lerp(g, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, t)));
            h = Mathf.Lerp(-0.9f, h, g);
        }
        return Mathf.Lerp(-2.5f, h, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.06f)));
    }

    private float AlturaTerreno(float x, float z)
    {
        float a = AlturaAnillo(x, z, R0, R1, 55f, 95f, 3f, 0.0036f, true, false);                 // lomas del valle
        float b = AlturaAnillo(x, z, R1 - 150f, R1 + 950f, 120f, 230f, 41f, 0.0019f, false, true); // cordillera
        float c = AlturaNevado(x, z);                                                            // Huaytapallana real
        float v = Libre(x, z, 0f) ? 0.12f : -99f;                                                // chacras del valle (encima del suelo plano)
        return Mathf.Max(Mathf.Max(a, v), Mathf.Max(b, c));
    }

    private void Terreno()
    {
        LeerRelieveReal();
        const float H_MIN = -3f, H_RANGO = 430f;
        float lado = 2f * (R1 + 1000f);
        int res = Application.platform == RuntimePlatform.WebGLPlayer ? 513 : 1025;

        TerrainData td = new TerrainData();
        td.heightmapResolution = res;
        td.size = new Vector3(lado, H_RANGO, lado);
        Vector3 origen = new Vector3(centro.x - lado * 0.5f, baseY + H_MIN, centro.z - lado * 0.5f);

        float[,] hs = new float[res, res];
        for (int j = 0; j < res; j++)
            for (int i = 0; i < res; i++)
            {
                float x = origen.x + i / (res - 1f) * lado;
                float z = origen.z + j / (res - 1f) * lado;
                float h = AlturaTerreno(x, z);
                hs[j, i] = Mathf.Clamp01((h - H_MIN) / H_RANGO);
            }
        td.SetHeights(0, 0, hs);

        // ---- capas de textura reales (Poly Haven)
        TerrainLayer Capa(string tex, float tile, Color tinte)
        {
            TerrainLayer l = new TerrainLayer();
            l.diffuseTexture = Resources.Load<Texture2D>("Paisaje/Texturas/ph_" + tex + "_diff_2k");
            l.normalMapTexture = Resources.Load<Texture2D>("Paisaje/Texturas/ph_" + tex + "_nor_gl_2k");
            l.normalScale = 1f;
            l.tileSize = new Vector2(tile, tile);
            l.diffuseRemapMax = new Vector4(tinte.r, tinte.g, tinte.b, 1f);
            l.smoothness = 0.04f; l.metallic = 0f;
            return l;
        }
        td.terrainLayers = new[] {
            Capa("sparse_grass",   9f, new Color(0.68f, 1.15f, 0.52f)),   // 0 pasto verde (época de lluvias)
            Capa("withered_grass", 9f, new Color(1.00f, 0.96f, 0.86f)),   // 1 ichu de puna
            Capa("gray_rocks",    26f, new Color(0.95f, 0.93f, 0.90f)),   // 2 roca andina
            Capa("snow_02",        9f, new Color(1.00f, 1.00f, 1.03f)),   // 3 nieve del nevado
            Capa("rocky_terrain_02", 7f, new Color(0.95f, 0.85f, 0.75f)) }; // 4 tierra arada de las chacras

        int ar = Application.platform == RuntimePlatform.WebGLPlayer ? 512 : 1024;
        td.alphamapResolution = ar;
        float[,,] al = new float[ar, ar, 5];
        float lineaNieve = (NIEVE_MSNM - VALLE_MSNM) / METROS_POR_U;
        for (int j = 0; j < ar; j++)
            for (int i = 0; i < ar; i++)
            {
                float u = i / (ar - 1f), v = j / (ar - 1f);
                float h = td.GetInterpolatedHeight(u, v) + H_MIN;
                float st = td.GetSteepness(u, v);
                float x = origen.x + u * lado, z = origen.z + v * lado;
                float ruido = Mathf.PerlinNoise(x * 0.012f, z * 0.012f) - 0.5f;
                float ruido2 = Mathf.PerlinNoise(x * 0.05f + 5f, z * 0.05f) - 0.5f;

                float nieve = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lineaNieve - 50f + ruido * 30f, lineaNieve - 25f + ruido * 30f, h))
                            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(64f, 78f, st)));
                float roca = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f + ruido2 * 12f, 56f + ruido2 * 12f, st));
                roca = Mathf.Max(roca, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(200f, 260f, h + ruido * 40f)) * 0.7f);
                float ichu = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(85f + ruido * 50f, 165f + ruido * 50f, h));
                float pasto = 1f - ichu;
                // la nieve manda arriba, la roca manda en lo empinado
                pasto *= (1f - roca) * (1f - nieve);
                ichu *= (1f - roca) * (1f - nieve);
                roca *= (1f - nieve);
                float s = pasto + ichu + roca + nieve + 1e-5f;
                al[j, i, 0] = pasto / s; al[j, i, 1] = ichu / s; al[j, i, 2] = roca / s; al[j, i, 3] = nieve / s; al[j, i, 4] = 0f;

                // Chacras del valle: parcelas con textura real (pasto, cebada madura, tierra arada).
                if (h < 2f && h > -0.5f && Libre(x, z, 0f))
                {
                    int cultivo = Chacra(x, z);
                    for (int k = 0; k < 5; k++) al[j, i, k] = 0f;
                    if (cultivo == 0) al[j, i, 0] = 1f;
                    else if (cultivo == 1) { al[j, i, 1] = 0.85f; al[j, i, 0] = 0.15f; }
                    else if (cultivo == 2) al[j, i, 4] = 1f;
                    else { al[j, i, 0] = 0.6f; al[j, i, 1] = 0.4f; }
                }
            }
        td.SetAlphamaps(0, 0, al);

        GameObject go = Terrain.CreateTerrainGameObject(td);
        go.name = "Cordillera_del_Mantaro (Terrain)";
        go.transform.SetParent(transform, true);
        go.transform.position = origen;
        Terrain te = go.GetComponent<Terrain>();
        Material mat = Resources.Load<Material>("Paisaje/Terreno_Valle_Mat");
        if (mat == null && GraphicsSettings.currentRenderPipeline != null)
            mat = GraphicsSettings.currentRenderPipeline.defaultTerrainMaterial;
        if (mat != null) te.materialTemplate = mat;
        te.drawInstanced = false;
        te.heightmapPixelError = 7f;
        te.basemapDistance = 900f;
        te.shadowCastingMode = ShadowCastingMode.Off;
        te.drawTreesAndFoliage = false;
        // sin colisionador: es fondo, el Guardián no camina por los cerros
        TerrainCollider tc = go.GetComponent<TerrainCollider>();
        if (tc != null) Destroy(tc);
        if (capa >= 0) go.layer = capa;
    }

    /// <summary>Tipo de parcela en un punto del valle: 0 pasto/alfalfa, 1 cebada, 2 tierra arada, 3 papa en flor.</summary>
    private int Chacra(float x, float z)
    {
        const float CELDA = 34f, ANG = 9f * Mathf.Deg2Rad;
        float dx = x - centro.x, dz = z - centro.z;
        float u = dx * Mathf.Cos(ANG) + dz * Mathf.Sin(ANG);
        float w = -dx * Mathf.Sin(ANG) + dz * Mathf.Cos(ANG);
        int cx = Mathf.FloorToInt(u / CELDA), cz = Mathf.FloorToInt(w / CELDA);
        int hsh = cx * 73856093 ^ cz * 19349663;
        int tiras = 1 + (int)((uint)hsh % 3u);
        float dentro = ((hsh & 1) == 0 ? u : w) / CELDA;
        int tira = Mathf.FloorToInt((dentro - Mathf.Floor(dentro)) * tiras);
        uint h2 = (uint)(hsh * 31 + tira * 17 + 7);
        return (int)((h2 >> 3) % 4u);
    }
}
