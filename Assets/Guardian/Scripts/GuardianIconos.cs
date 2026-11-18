using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - ICONOS DEL HUD.
///
/// Feedback del profesor: "menos texto y más imágenes". Este script carga los
/// iconos de Assets/Guardian/Resources/GuardianIconos/ (PNG 128x128 con fondo
/// transparente) y los dibuja en el OnGUI. Así el HUD, el menú, la pausa y los
/// avisos se leen con dibujos: corazón = vidas, reloj = tiempo, mochila = carga,
/// botella/lata/caja/manzana = tipo de residuo, tacho pintado = contenedor NTP.
///
/// El icono "contenedor" es blanco a propósito: se pinta con GUI.color usando
/// el color exacto de la NTP 900.058-2019 (Residuo.Tinte).
/// </summary>
public static class GuardianIconos
{
    private static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    private static readonly string[] RESIDUO =
        { "r_plastico", "r_vidrio", "r_papel", "r_metal", "r_organico" };

    public static Texture2D Get(string nombre)
    {
        Texture2D t;
        if (!cache.TryGetValue(nombre, out t))
        {
            t = Resources.Load<Texture2D>("GuardianIconos/" + nombre);
            cache[nombre] = t;
        }
        return t;
    }

    public static string NombreResiduo(TipoResiduo t)
    {
        return RESIDUO[Mathf.Clamp((int)t, 0, RESIDUO.Length - 1)];
    }

    /// <summary>Dibuja un icono dentro del rectángulo (sin deformarlo).</summary>
    public static void Dibujar(Rect r, string nombre)
    {
        Texture2D t = Get(nombre);
        if (t != null) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true);
    }

    /// <summary>Dibuja un icono teñido (o con transparencia).</summary>
    public static void Dibujar(Rect r, string nombre, Color tinte)
    {
        Color antes = GUI.color;
        GUI.color = new Color(antes.r * tinte.r, antes.g * tinte.g, antes.b * tinte.b, antes.a * tinte.a);
        Dibujar(r, nombre);
        GUI.color = antes;
    }

    /// <summary>Botella, lata, caja o manzana según el tipo de residuo.</summary>
    public static void Residuo(Rect r, TipoResiduo t)
    {
        Dibujar(r, NombreResiduo(t));
    }

    /// <summary>Tacho pintado con el color de la NTP 900.058-2019.</summary>
    public static void Contenedor(Rect r, TipoResiduo t)
    {
        Dibujar(r, "contenedor", global::Residuo.Tinte(t));
    }

    /// <summary>Tacho del color con el residuo encima (lo que va dentro).</summary>
    public static void ContenedorCon(Rect r, TipoResiduo t)
    {
        Contenedor(r, t);
        float s = r.height * 0.55f;
        Residuo(new Rect(r.x + r.width * 0.5f - s * 0.5f, r.y + r.height * 0.36f, s, s), t);
    }

    /// <summary>Escala de "latido" para llamar la atención sin texto.</summary>
    public static float Latido(float vel = 4f, float amp = 0.08f)
    {
        return 1f + Mathf.Sin(Time.unscaledTime * vel) * amp;
    }

    public static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        t = Mathf.Clamp01(t) - 1f;
        return 1f + c3 * t * t * t + c1 * t * t;
    }

    public static Rect Escalar(Rect r, float k)
    {
        float w = r.width * k, h = r.height * k;
        return new Rect(r.center.x - w / 2f, r.center.y - h / 2f, w, h);
    }
}
