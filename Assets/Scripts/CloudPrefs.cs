using Fusion;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Reemplazo de PlayerPrefs.SetString / SetInt para datos del jugador que deben vivir en la nube.
/// - Siempre guarda tambien en esta computadora (respaldo).
/// - Si hay sesion de Supabase, sube el cambio unos segundos despues (varios cambios = una sola subida).
/// - Si la subida falla, se recuerda que falta subir y se reintenta (tambien en el proximo inicio de sesion).
/// - Al iniciar sesion, SyncOnLogin baja todo lo de la nube a esta computadora.
/// Nunca se guarda ni sube la contrasena ni los tokens.
/// </summary>
public static class CloudPrefs
{
    private class Entry { public string kind; public string value; }

    [Serializable] private class Row { public string key; public string kind; public string value; }
    [Serializable] private class RowList { public Row[] items; }
    [Serializable] private class Rejected { public string key; public string reason; }
    [Serializable] private class SaveResult { public int saved; public Rejected[] rejected; public Rejected[] warnings; }

    private const int BatchSize = 50;
    private const float RetryDelay = 10f;

    // Cambios que faltan por subir
    private static readonly Dictionary<string, Entry> dirty = new Dictionary<string, Entry>();
    // Ultimo valor que sabemos que esta en la nube (para no subir lo mismo otra vez)
    private static readonly Dictionary<string, string> lastSynced = new Dictionary<string, string>();

    private static bool uploading;
    private static float retryAt;
    private static CloudPrefsRunner runner;

    public static bool HasWork { get { return dirty.Count > 0 && !uploading && Time.realtimeSinceStartup >= retryAt; } }

    // ------------------------------------------------------------------
    // Guardar (usar en lugar de PlayerPrefs.SetString / SetInt)
    // ------------------------------------------------------------------

    public static void SetString(string key, string value)
    {
        PlayerPrefs.SetString(key, value);
        Mark(key, "s", value ?? "");
    }

    public static void SetInt(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        Mark(key, "i", value.ToString());
    }

    /// <summary>Borra un dato SOLO en esta computadora y olvida su estado de subida (el servidor ya lo borro por su cuenta).</summary>
    public static void DeleteLocal(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        PlayerPrefs.DeleteKey(key);
        dirty.Remove(key);
        lastSynced.Remove(key);
        SavePendingList();
    }

    private static void Mark(string key, string kind, string value)
    {
        if (!SupabaseAuth.IsLoggedIn || string.IsNullOrEmpty(key)) return;

        string signature = kind + ":" + value;
        string previous;
        if (lastSynced.TryGetValue(key, out previous) && previous == signature && !dirty.ContainsKey(key)) return;

        dirty[key] = new Entry { kind = kind, value = value };
        SavePendingList();
        EnsureRunner();
    }

    // ------------------------------------------------------------------
    // Al iniciar sesion: subir lo pendiente y bajar lo de la nube
    // ------------------------------------------------------------------

    /// <summary>done(true) si la nube se leyo bien. Si es false, NO hay que entrar al juego (se podria pisar el progreso).</summary>
    public static IEnumerator SyncOnLogin(Action<bool> done)
    {
        dirty.Clear();
        lastSynced.Clear();

        // 1) Cambios que no alcanzaron a subirse en la sesion anterior: mandan los de esta computadora
        foreach (string item in ReadPendingList())
        {
            int sep = item.IndexOf(':');
            if (sep != 1) continue;
            string kind = item.Substring(0, 1);
            string key = item.Substring(2);
            if (!PlayerPrefs.HasKey(key)) continue;

            string value = kind == "i" ? PlayerPrefs.GetInt(key).ToString() : PlayerPrefs.GetString(key);
            dirty[key] = new Entry { kind = kind, value = value };
        }
        if (dirty.Count > 0) yield return UploadNow();

        // 2) Bajar todo lo de la nube (lo que sigue pendiente de subir no se pisa)
        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("GET", "/rest/v1/player_data?select=key,kind,value&limit=1000", null, null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (netError || status != 200)
        {
            Debug.LogWarning("CloudPrefs: no se pudo leer la nube (estado " + status + ").");
            done(false);
            yield break;
        }

        RowList list = null;
        try { list = JsonUtility.FromJson<RowList>("{\"items\":" + text + "}"); }
        catch (Exception ex) { Debug.LogWarning("CloudPrefs: respuesta ilegible: " + ex.Message); }

        if (list == null || list.items == null)
        {
            done(false);
            yield break;
        }

        int loaded = 0;
        foreach (Row row in list.items)
        {
            if (row == null || string.IsNullOrEmpty(row.key)) continue;
            if (dirty.ContainsKey(row.key)) continue; // lo local es mas nuevo

            string value = row.value ?? "";
            if (row.kind == "i")
            {
                int number;
                if (!int.TryParse(value, out number)) continue;
                PlayerPrefs.SetInt(row.key, number);
            }
            else
            {
                PlayerPrefs.SetString(row.key, value);
            }
            lastSynced[row.key] = (row.kind == "i" ? "i" : "s") + ":" + value;
            loaded++;
        }
        PlayerPrefs.Save();

        Debug.Log("CloudPrefs: " + loaded + " dato(s) bajados de la nube.");
        EnsureRunner();
        done(true);
    }

    // ------------------------------------------------------------------
    // Subida
    // ------------------------------------------------------------------

    private static int uploadFailures;

    public static IEnumerator UploadNow()
    {
        if (uploading || dirty.Count == 0 || !SupabaseAuth.IsLoggedIn) yield break;
        uploading = true;

        var keys = new List<string>();
        var entries = new List<Entry>();
        foreach (KeyValuePair<string, Entry> pair in dirty)
        {
            keys.Add(pair.Key);
            entries.Add(pair.Value);
            if (keys.Count >= BatchSize) break;
        }

        // El servidor (funcion save_player_data) revisa cada dato antes de aceptarlo
        var body = new StringBuilder("{\"p_rows\":[");
        for (int i = 0; i < keys.Count; i++)
        {
            if (i > 0) body.Append(',');
            body.Append("{\"key\":").Append(Quote(keys[i]))
                .Append(",\"kind\":\"").Append(entries[i].kind)
                .Append("\",\"value\":").Append(Quote(entries[i].value)).Append('}');
        }
        body.Append("]}");

        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/save_player_data",
            body.ToString(), null,
            (s, t, n) => { status = s; text = t; netError = n; });

        SaveResult result = null;
        if (!netError && status >= 200 && status < 300)
        {
            try { result = JsonUtility.FromJson<SaveResult>(text); } catch (Exception) { }
        }

        if (result != null)
        {
            if (result.warnings != null)
                foreach (Rejected w in result.warnings)
                    if (w != null) Debug.LogWarning("CloudPrefs: aviso del servidor sobre '" + w.key + "': " + w.reason);

            var rejectedKeys = new Dictionary<string, string>();
            if (result.rejected != null)
                foreach (Rejected rej in result.rejected)
                    if (rej != null && !string.IsNullOrEmpty(rej.key)) rejectedKeys[rej.key] = rej.reason;

            for (int i = 0; i < keys.Count; i++)
            {
                string why;
                if (rejectedKeys.TryGetValue(keys[i], out why))
                    Debug.LogWarning("CloudPrefs: el servidor RECHAZO '" + keys[i] + "': " + why);

                Entry current;
                // Si cambio mientras se subia, se queda pendiente con el valor nuevo
                if (dirty.TryGetValue(keys[i], out current) && ReferenceEquals(current, entries[i]))
                {
                    dirty.Remove(keys[i]);
                    // Tambien si fue rechazado: asi no se reenvia el mismo valor una y otra vez
                    lastSynced[keys[i]] = entries[i].kind + ":" + entries[i].value;
                }
            }
            SavePendingList();
            Debug.Log("CloudPrefs: " + result.saved + " dato(s) subidos.");

            uploadFailures = 0;
            if (rejectedKeys.Count > 0) GameNotice.Show("Some changes were not accepted by the server.", NoticeType.Warning);
        }
        else
        {
            uploadFailures++;
            // Si el juego ya perdio la conexion, el aviso "Connection lost" ya lo dice: no se repite
            NetworkRunner liveRunner = UnityEngine.Object.FindObjectOfType<NetworkRunner>();
            if (uploadFailures == 2 && liveRunner != null && liveRunner.IsRunning) GameNotice.Show("Can't reach the server. Your progress will be saved when the connection returns.", NoticeType.Warning);
            retryAt = Time.realtimeSinceStartup + RetryDelay;
            Debug.LogWarning("CloudPrefs: no se pudo subir (estado " + status + "). Se reintenta en " + RetryDelay + " s.");
        }

        uploading = false;
    }

    // ------------------------------------------------------------------
    // Lista de pendientes (sobrevive si se cierra el juego antes de subir)
    // ------------------------------------------------------------------

    private static string PendingKey()
    {
        return "CloudPending_" + SupabaseAuth.UserId;
    }

    private static void SavePendingList()
    {
        if (string.IsNullOrEmpty(SupabaseAuth.UserId)) return;

        var items = new List<string>();
        foreach (KeyValuePair<string, Entry> pair in dirty) items.Add(pair.Value.kind + ":" + pair.Key);

        if (items.Count == 0) PlayerPrefs.DeleteKey(PendingKey());
        else PlayerPrefs.SetString(PendingKey(), string.Join("|", items.ToArray()));
        PlayerPrefs.Save();
    }

    private static List<string> ReadPendingList()
    {
        var items = new List<string>();
        if (string.IsNullOrEmpty(SupabaseAuth.UserId)) return items;

        string raw = PlayerPrefs.GetString(PendingKey(), "");
        if (string.IsNullOrEmpty(raw)) return items;

        foreach (string item in raw.Split('|'))
            if (!string.IsNullOrEmpty(item)) items.Add(item);
        return items;
    }

    // ------------------------------------------------------------------

    private static void EnsureRunner()
    {
        if (runner != null) return;
        var go = new GameObject("CloudPrefsRunner");
        UnityEngine.Object.DontDestroyOnLoad(go);
        runner = go.AddComponent<CloudPrefsRunner>();
    }

    private static string Quote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }
}

/// <summary>
/// Objeto invisible que sube los cambios cada pocos segundos y guarda la partida cada 30 s.
/// Lo crea CloudPrefs solo.
/// </summary>
public class CloudPrefsRunner : MonoBehaviour
{
    private const float AutoSaveSeconds = 30f;  // cada cuanto se guarda la partida
    private const float StableSeconds = 10f;    // el heroe debe llevar este tiempo en juego antes de guardarlo

    private Player trackedPlayer;
    private float trackedSince;

    private IEnumerator Start()
    {
        StartCoroutine(AutoSaveLoop());

        var wait = new WaitForSecondsRealtime(2f);
        while (true)
        {
            yield return wait;
            if (CloudPrefs.HasWork) yield return CloudPrefs.UploadNow();
        }
    }

    private IEnumerator AutoSaveLoop()
    {
        var wait = new WaitForSecondsRealtime(AutoSaveSeconds);
        while (true)
        {
            yield return wait;
            TryAutoSave();
        }
    }

    // Guarda posicion, mapa, vida, inventario, etc. Solo cuando es seguro:
    // si el heroe todavia no cargo su guardado, guardarlo lo pisaria con valores vacios.
    private void TryAutoSave()
    {
        if (!SupabaseAuth.IsLoggedIn) return;

        GameManager gm = GameManager.Instance;
        SaveLoadSystem saves = SaveLoadSystem.Instance;
        if (gm == null || saves == null || !saves.InitialLoadComplete) return;

        Player p = gm.player;
        if (p == null || p.Object == null || !p.Object.Id.IsValid || !p.HasStateAuthority)
        {
            trackedPlayer = null;
            return;
        }

        // Heroe nuevo (cambio de personaje, primera vez): se espera a que pase un rato
        if (p != trackedPlayer)
        {
            trackedPlayer = p;
            trackedSince = Time.realtimeSinceStartup;
            return;
        }
        if (Time.realtimeSinceStartup - trackedSince < StableSeconds) return;

        saves.SetCurrentPlayer(p);
        saves.SetServer(gm.serverName);
        saves.SaveGame();
    }
}
