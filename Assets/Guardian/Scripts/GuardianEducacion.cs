using UnityEngine;

/// <summary>
/// Guardián de Huancayo - CONTENIDO EDUCATIVO.
///
///  · ¿SABÍAS QUE...? Datos reales y cortos sobre la basura en Huancayo y el
///    Perú (con su fuente). Salen en la pausa y en la pantalla de resultados.
///  · PREGUNTA BONUS: al terminar cada nivel, "¿A qué tacho va...?" con un
///    objeto de la vida diaria y 3 tachos para elegir. Si aciertas: ✔ y suma
///    al logro "Sabio del reciclaje"; si fallas, te dice cuál era y POR QUÉ.
///
/// Fuentes de los datos (consultadas en nov. 2026):
///  - Diario Correo (17/05/2025): Huancayo genera ~120 t/día y recicla ~1 t/día;
///    los mercados recogen ~10 t/día de orgánicos.
///  - El Peruano (16/05/2021): Perú genera ~21 000 t/día de residuos municipales,
///    se recupera ~1 %, 0,8 kg por persona al día, más de la mitad es orgánica.
///  - Canal N: se retiraron 12 toneladas de residuos del nevado Huaytapallana.
///  - NTP 900.058-2019: código de colores para la segregación.
/// </summary>
public static class GuardianEducacion
{
    public struct Dato
    {
        public string texto, fuente, icono;
        public Dato(string t, string f, string i) { texto = t; fuente = f; icono = i; }
    }

    public static readonly Dato[] DATOS = {
        new Dato("Huancayo genera unas 120 toneladas de basura al día, pero solo se recicla cerca de 1 tonelada.",
                 "Diario Correo, 2025", "camion"),
        new Dato("En el Perú se generan unas 21 mil toneladas de residuos al día y solo se recupera alrededor del 1 %.",
                 "El Peruano, 2021", "reciclaje"),
        new Dato("Cada peruano genera en promedio 0,8 kg de basura al día. ¡En una semana son más de 5 kg!",
                 "El Peruano, 2021", "mochila"),
        new Dato("Más de la mitad de nuestra basura es orgánica: con ella se puede hacer compost para las chacras del valle.",
                 "El Peruano, 2021", "r_organico"),
        new Dato("Los mercados de Huancayo juntan unas 10 toneladas de residuos orgánicos cada día.",
                 "Diario Correo, 2025", "r_organico"),
        new Dato("Del nevado Huaytapallana se retiraron 12 toneladas de residuos dejados por visitantes.",
                 "Canal N", "rio"),
        new Dato("Segregar en la fuente es separar la basura en casa, antes de que llegue al camión.",
                 "NTP 900.058-2019", "contenedor"),
        new Dato("Un residuo mezclado o sucio ya no se puede reciclar y termina en el botadero o en el río.",
                 "NTP 900.058-2019", "error"),
        new Dato("Quemar basura no la elimina: la convierte en humo tóxico que respiramos todos.",
                 "Guardián de Huancayo", "fuego"),
    };

    public static Dato DatoAzar(int semilla) => DATOS[Mathf.Abs(semilla) % DATOS.Length];

    // ------------------------------------------------------------ pregunta bonus

    public struct Objeto
    {
        public string nombre; public TipoResiduo tipo;
        public Objeto(string n, TipoResiduo t) { nombre = n; tipo = t; }
    }

    public static readonly Objeto[] OBJETOS = {
        new Objeto("un periódico viejo", TipoResiduo.Papel),
        new Objeto("una caja de cartón", TipoResiduo.Papel),
        new Objeto("un cuaderno usado", TipoResiduo.Papel),
        new Objeto("una lata de atún", TipoResiduo.Metal),
        new Objeto("una lata de gaseosa", TipoResiduo.Metal),
        new Objeto("una botella de gaseosa de plástico", TipoResiduo.Plastico),
        new Objeto("un bidón de agua de plástico", TipoResiduo.Plastico),
        new Objeto("un frasco de mermelada de vidrio", TipoResiduo.Vidrio),
        new Objeto("una botella de vidrio", TipoResiduo.Vidrio),
        new Objeto("una cáscara de plátano", TipoResiduo.Organico),
        new Objeto("restos de papa y verduras", TipoResiduo.Organico),
        new Objeto("cáscaras de huevo", TipoResiduo.Organico),
    };

    // Estado de la pregunta actual (se arma una por pantalla de resultados).
    public static Objeto Pregunta { get; private set; }
    public static TipoResiduo[] Opciones { get; private set; } = new TipoResiduo[3];
    public static int Respondida { get; private set; } = -1;     // -1 = sin responder; si no, índice elegido
    public static bool Acerto => Respondida >= 0 && Opciones[Respondida] == Pregunta.tipo;
    public static float RespondidaEn { get; private set; }

    public static void NuevaPregunta()
    {
        Pregunta = OBJETOS[Random.Range(0, OBJETOS.Length)];
        TipoResiduo a = Pregunta.tipo;
        TipoResiduo b, c;
        do { b = Residuo.Desde(Random.Range(0, Residuo.TIPOS)); } while (b == a);
        do { c = Residuo.Desde(Random.Range(0, Residuo.TIPOS)); } while (c == a || c == b);
        TipoResiduo[] o = { a, b, c };
        for (int i = 2; i > 0; i--) { int j = Random.Range(0, i + 1); TipoResiduo t = o[i]; o[i] = o[j]; o[j] = t; }
        Opciones = o;
        Respondida = -1;
    }

    public static void Responder(int i)
    {
        if (Respondida >= 0) return;
        Respondida = i;
        RespondidaEn = Time.unscaledTime;
        if (Acerto)
        {
            GuardianAudio.EnPantalla(GuardianAudio.Acierto, 0.6f, 1.1f, 1.15f);
            GuardianLogros.Sumar("quiz");
        }
        else GuardianAudio.EnPantalla(GuardianAudio.Error, 0.5f, 0.95f, 1f);
    }
}
