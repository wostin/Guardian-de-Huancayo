#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Text;
using UnityEngine;

/// <summary>
/// Guardián de Huancayo - Prueba automática de dos mecánicas (F1 en el menú).
///
///  1. RÍO CON MEMORIA: juega la Plaza y el Mercado terminándolos con basura en
///     el suelo (sin recoger nada) y entra a la Ribera. Revisa que aparezcan en
///     la Ribera tantos residuos como quedaron arriba (máx. 8).
///  2. LIMPIO Y SECO: en la Ribera busca un residuo sucio, pone al Guardián al
///     lado y espera. Revisa que se enjuague, que se pueda recoger y que entre
///     a la mochila.
///
/// El fin de cada zona se simula con el mismo aviso que manda el GameManager al
/// terminar (GuardianEventos.AvisarFin). El resultado sale en pantalla y en
/// Logs/pruebas.txt. Solo existe en el editor y en builds de desarrollo.
/// </summary>
public class GuardianPruebas : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (FindAnyObjectByType<GuardianPruebas>() != null) return;
        new GameObject("GuardianPruebas").AddComponent<GuardianPruebas>();
    }

    private string texto = "";
    private bool corriendo;

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || corriendo || gm.estado != GameManager.Estado.Menu) return;
#if ENABLE_INPUT_SYSTEM
        bool f1 = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame;
#else
        bool f1 = Input.GetKeyDown(KeyCode.F1);
#endif
        if (f1) StartCoroutine(Probar(gm));
    }

    // Espera dejando correr el juego: si se abre un diálogo (pausa el juego), lo cierra.
    private IEnumerator Esperar(float seg)
    {
        float t = 0f;
        while (t < seg)
        {
            if (GuardianConversacion.Hablando)
                typeof(GuardianConversacion).GetMethod("Terminar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    ?.Invoke(GuardianConversacion.Instance, null);
            yield return new WaitForSecondsRealtime(0.1f);
            t += 0.1f;
        }
    }

    private IEnumerator Probar(GameManager gm)
    {
        corriendo = true;
        GuardianMejoras.ModoPrueba = true;
        StringBuilder r = new StringBuilder("PRUEBAS " + System.DateTime.Now.ToString("HH:mm:ss") + "\n");
        int pre = PlayerPrefs.GetInt("guardian_pretest", -1);
        PlayerPrefs.SetInt("guardian_pretest", Mathf.Max(pre, 0));   // que no salga la prueba inicial

        // ---------- 1. Río con memoria ----------
        for (int zona = 1; zona <= 2; zona++)
        {
            gm.EmpezarEn(zona);
            yield return new WaitForSecondsRealtime(1.5f);
            int enSuelo = 0;
            foreach (TrashItem t in FindObjectsByType<TrashItem>()) if (t.zona == zona - 1) enSuelo++;
            r.AppendLine("  Zona " + zona + " (" + gm.ZonaNombre + "): termina con " + gm.basuraEnSuelo + " residuos en el suelo");
            GuardianEventos.AvisarFin(true);
            gm.VolverAlMenu();
            yield return new WaitForSecondsRealtime(0.5f);
        }
        int esperado = Mathf.Min(GuardianMejoras.DeudaRio, 8);
        gm.EmpezarEn(3);
        yield return new WaitForSecondsRealtime(2f);
        GuardianMejoras m = GuardianMejoras.Instancia;
        int llegaron = m != null ? m.CuantosDelRio : -1;
        bool okRio = llegaron == esperado && llegaron > 0;
        r.AppendLine("  Ribera: deuda " + GuardianMejoras.DeudaRio + ", aparecieron " + llegaron + " residuos del río -> " + (okRio ? "OK" : "FALLA"));

        // ---------- 2. Limpio y seco ----------
        // Al entrar a la zona habla la Sub. Rosa y el juego se pausa: se cierra
        // el diálogo como si el jugador lo saltara.
        for (int i = 0; i < 5 && GuardianConversacion.Hablando; i++)
        {
            typeof(GuardianConversacion).GetMethod("Terminar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                ?.Invoke(GuardianConversacion.Instance, null);
            yield return new WaitForSecondsRealtime(0.3f);
        }
        r.AppendLine("  Velocidad del juego al probar: " + Time.timeScale);
        bool okLavar = false, okRecoger = false;
        TrashItem sucio = m != null ? m.PrimerSucio() : null;
        r.AppendLine("  Residuos sucios en la Ribera: " + (m != null ? m.CuantosSucios : 0));
        if (sucio != null)
        {
            GameObject pj = GameObject.FindGameObjectWithTag("Player");
            Collider col = sucio.GetComponent<Collider>();
            bool bloqueado = col != null && !col.enabled;
            int antes = gm.cargaActual;

            CharacterController cc = pj.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 lado = sucio.transform.position + Vector3.right * 1.2f;
            pj.transform.position = new Vector3(lado.x, sucio.transform.position.y + 0.1f, lado.z);
            if (cc != null) cc.enabled = true;

            gm.ActivarEscudo(30f);               // que un golpe del jefe no le tumbe la mochila
            yield return Esperar(0.5f);
            bool sigueBloqueado = col != null && !col.enabled;
            yield return Esperar(1.6f);
            okLavar = bloqueado && sigueBloqueado && col.enabled;

            // Caminar hasta el residuo, como lo haría el jugador.
            for (int paso = 0; paso < 40 && sucio.gameObject.activeInHierarchy; paso++)
            {
                Vector3 d = sucio.transform.position - pj.transform.position; d.y = 0f;
                if (cc != null && cc.enabled) cc.Move(d.normalized * Mathf.Min(0.12f, d.magnitude) + Vector3.down * 0.05f);
                else pj.transform.position += d.normalized * Mathf.Min(0.12f, d.magnitude);
                yield return new WaitForFixedUpdate();
            }
            yield return Esperar(0.5f);
            r.AppendLine("  (al recoger: estado " + gm.estado + ", sucio activo " + sucio.gameObject.activeInHierarchy + ", collider " + col.enabled + ")");
            okRecoger = gm.cargaActual > antes || !sucio.gameObject.activeInHierarchy;

            r.AppendLine("  " + sucio.name + " (" + Residuo.Nombre(sucio.tipo) + "): bloqueado al inicio " + bloqueado +
                         ", a los 0,5 s sigue sucio " + sigueBloqueado + ", a los 2,1 s enjuagado " + col.enabled +
                         " -> " + (okLavar ? "OK" : "FALLA"));
            r.AppendLine("  Recogido después de enjuagar: mochila " + antes + " -> " + gm.cargaActual + " -> " + (okRecoger ? "OK" : "FALLA"));
        }
        else r.AppendLine("  No apareció ningún residuo sucio -> FALLA");

        // ---------- 3. Jefe final ----------
        GuardianEnemigos en = FindAnyObjectByType<GuardianEnemigos>();
        JefeBasuron jefe = en != null ? en.Jefe : null;
        float espera = 0f;
        while (jefe != null && !jefe.Emergio && espera < 8f) { espera += 0.25f; yield return Esperar(0.25f); }
        r.AppendLine("  Jefe en la Ribera: " + (jefe != null) + ", emergió " + (jefe != null && jefe.Emergio));
        if (jefe != null)
        {
            GameObject pj2 = GameObject.FindGameObjectWithTag("Player");
            int antesBolsa = m.CuantosDelJefe;
            r.AppendLine("  (antes de la bolsa: estado " + gm.estado + ", contaminación " + gm.contaminacion.ToString("0") + ", mochila " + gm.cargaActual + ")");
            ProyectilBasura.Lanzar(jefe.transform.position + Vector3.up * 4f, pj2.transform.position + pj2.transform.forward * 6f);
            float tb = 0f;
            while (m.CuantosDelJefe <= antesBolsa && tb < 6f) { yield return Esperar(0.25f); tb += 0.25f; }
            bool okBolsa = m.CuantosDelJefe > antesBolsa;
            r.AppendLine("  (velocidad del juego " + Time.timeScale.ToString("0.00") + ", esperó " + tb.ToString("0.0") + " s)");
            r.AppendLine("  Bolsa del jefe: residuos para recoger " + antesBolsa + " -> " + m.CuantosDelJefe + " -> " + (okBolsa ? "OK" : "FALLA"));

            // Cada depósito correcto le quita una vida (mismo aviso que manda el contenedor).
            for (int i = 0; i < jefe.VidaMax + 2 && !jefe.Muerto; i++)
            {
                GuardianEventos.AvisarDeposito(jefe.transform.position, Residuo.Desde(i % Residuo.TIPOS), 1, 10);
                yield return Esperar(0.6f);
            }
            r.AppendLine("  Jefe derrotado: " + jefe.Muerto);
            espera = 0f;
            while (gm.estado == GameManager.Estado.Jugando && espera < 8f) { espera += 0.25f; yield return new WaitForSecondsRealtime(0.25f); }
            bool okVic = gm.estado == GameManager.Estado.Ganado && m.VictoriaMostrada;
            r.AppendLine("  Pantalla de victoria: estado " + gm.estado + ", puntaje " + gm.puntaje + " -> " + (okVic ? "OK" : "FALLA"));
            yield return new WaitForSecondsRealtime(3f);
        }

        gm.VolverAlMenu();
        if (pre < 0) PlayerPrefs.DeleteKey("guardian_pretest");

        texto = r.ToString();
        Debug.Log(texto);
        try { System.IO.File.AppendAllText("Logs/pruebas.txt", texto + "\n"); } catch { }
        corriendo = false;
        GuardianMejoras.ModoPrueba = false;
        yield return new WaitForSecondsRealtime(15f);
        texto = "";
    }

    void OnGUI()
    {
        if (string.IsNullOrEmpty(texto)) return;
        GUI.depth = -100;
        GUIStyle st = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(Screen.height / 50f), alignment = TextAnchor.UpperLeft, wordWrap = true };
        GUI.Box(new Rect(20, 20, Screen.width * 0.6f, Screen.height * 0.4f), texto, st);
    }
}
#endif
