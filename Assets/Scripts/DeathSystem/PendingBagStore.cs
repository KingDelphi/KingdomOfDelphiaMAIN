using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guarda en esta computadora las bolsas de muerte que el jugador todavía no ha recogido.
/// Si cierra el juego, al volver a entrar la bolsa reaparece en el mismo lugar (mientras no pasen 15 minutos).
/// Se borra el registro cuando alguien recoge la bolsa o cuando se acaba su tiempo.
/// OJO: PlayerPrefs es local y editable. Para el juego final, esto debe guardarlo el servidor.
/// No es un componente: no hay que agregarlo a ningún objeto.
/// </summary>
public static class PendingBagStore
{
    [Serializable]
    public class Record
    {
        public string id;
        public long createdUtc;   // segundos (hora UTC) en que murió
        public int sceneIndex;
        public float x, y, z;
        public int gold;
        public string backpack;
        public string payload;    // contenido de la bolsa, en base64
    }

    [Serializable]
    private class RecordList
    {
        public List<Record> records = new List<Record>();
    }

    public static long NowUtc()
    {
        return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }

    public static void Add(Record record)
    {
        string key = Key();
        if (key == null || record == null) return;

        RecordList list = Load(key);
        list.records.Add(record);
        Save(key, list);
        Debug.Log($"BOLSA guardada para después: {record.id} | mapa {record.sceneIndex} | oro {record.gold}");
    }

    public static void Remove(string id)
    {
        string key = Key();
        if (key == null || string.IsNullOrEmpty(id)) return;

        RecordList list = Load(key);
        if (list.records.RemoveAll(r => r.id == id) > 0)
        {
            Save(key, list);
            Debug.Log($"BOLSA borrada de lo guardado: {id}");
        }
    }

    /// <summary>Devuelve las bolsas que todavía no caducan y borra las que ya caducaron.</summary>
    public static List<Record> TakeValid()
    {
        var valid = new List<Record>();
        string key = Key();
        if (key == null) return valid;

        RecordList list = Load(key);
        int before = list.records.Count;

        foreach (Record r in list.records)
        {
            if (RemainingSeconds(r) > 0f) valid.Add(r);
        }

        if (valid.Count != before)
        {
            list.records = new List<Record>(valid);
            Save(key, list);
        }
        return valid;
    }

    public static float RemainingSeconds(Record r)
    {
        return LootBag.DefaultDespawnTime - (NowUtc() - r.createdUtc);
    }

    /// <summary>Texto para la herramienta de pruebas del Editor.</summary>
    public static string Describe()
    {
        string key = Key();
        if (key == null) return "Sin cuenta o servidor todavía.";

        RecordList list = Load(key);
        string text = $"{key}: {list.records.Count} bolsa(s) guardada(s)";
        foreach (Record r in list.records)
            text += $"\n  - {r.id} | mapa {r.sceneIndex} | oro {r.gold} | quedan {RemainingSeconds(r):0} s";
        return text;
    }

    // Una llave por servidor y cuenta (las bolsas son de la cuenta, no de un héroe)
    private static string Key()
    {
        if (GameManager.Instance == null) return null;

        string server = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
        string account = GameManager.Instance.AccountName;
        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(account)) return null;

        return "PendingBags_" + server + "_" + account;
    }

    private static RecordList Load(string key)
    {
        try
        {
            string json = PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(json))
            {
                RecordList list = JsonUtility.FromJson<RecordList>(json);
                if (list != null && list.records != null) return list;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("PendingBagStore: no se pudo leer lo guardado: " + ex.Message);
        }
        return new RecordList();
    }

    private static void Save(string key, RecordList list)
    {
        PlayerPrefs.SetString(key, JsonUtility.ToJson(list));
        PlayerPrefs.Save();
    }
}
