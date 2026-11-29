using System;
using UnityEngine;

/// <summary>
/// Guarda y carga el NIVEL y la EXPERIENCIA de cada héroe.
/// Llave: servidor + cuenta + héroe.
/// No usa ISaveable a propósito: SaveLoadSystem.SaveGame guarda todos los objetos activos
/// de la escena bajo la cuenta local. Aquí solo guarda el héroe del jugador local.
/// No es un componente: no hay que agregarlo a ningún prefab.
/// OJO: PlayerPrefs es un guardado local y se puede editar. En la versión con servidor,
/// el progreso debe guardarlo el servidor.
/// </summary>
public class HeroProgress
{
    [Serializable]
    private class Data
    {
        public int version;
        public int level;
        public int levelExperience; // XP dentro del nivel (negativa = deuda por muerte)
        public int totalExperience; // Player.experience
    }

    private const int Version = 1;

    private readonly string key;
    private readonly Player player;

    private HeroProgress(string key, Player player)
    {
        this.key = key;
        this.player = player;
    }

    public static string BuildKey(string accountName, string cleanServerName, string heroName)
    {
        return "HeroProgress_" + cleanServerName + "_" + accountName + "_" + heroName;
    }

    /// <summary>
    /// Devuelve false si todavía no se puede cargar (hay que reintentar).
    /// Devuelve true con progress == null si este héroe NO debe guardar
    /// (es de otro jugador, o su guardado no se pudo leer y no queremos sobrescribirlo).
    /// </summary>
    public static bool TryLoad(Player player, ref int level, ref int levelExperience, out HeroProgress progress)
    {
        progress = null;

        if (player == null || player.Object == null || !player.Object.Id.IsValid) return false;
        if (!player.HasStateAuthority) return true; // héroe de otro jugador

        if (GameManager.Instance == null) return false;

        string cleanServerName = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
        if (string.IsNullOrEmpty(cleanServerName)) return false;

        string accountName = GameManager.Instance.GetPlayerName();
        if (string.IsNullOrEmpty(accountName)) return false;

        string heroName = SaveLoadSystem.GetHeroNameFromObject(player.gameObject);
        string key = BuildKey(accountName, cleanServerName, heroName);

        if (!PlayerPrefs.HasKey(key))
        {
            progress = new HeroProgress(key, player);
            Debug.Log($"HeroProgress: '{heroName}' sin progreso guardado. Empieza en nivel {level}.");
            return true;
        }

        Data data = Read(key);
        if (data == null)
        {
            Debug.LogError($"HeroProgress: no se pudo leer el guardado '{key}'. " +
                           "En esta sesión NO se guardará, para no sobrescribirlo.");
            return true;
        }

        // Se asigna directo: NO se repiten subidas de nivel, partículas ni tiradas de stats.
        // Se suma lo que ya hubiera en memoria (normalmente 0).
        level = Mathf.Max(level, data.level);
        levelExperience += data.levelExperience;
        player.experience += data.totalExperience;

        progress = new HeroProgress(key, player);
        Debug.Log($"HeroProgress CARGADO: {key} | nivel {level} | XP del nivel {levelExperience} | XP total {player.experience}");
        return true;
    }

    public void Save(int level, int levelExperience)
    {
        if (player == null) return;

        // Seguro: en el juego nunca se baja de nivel, así que no se pisa un nivel mayor
        Data previous = Read(key);
        if (previous != null && previous.level > level)
        {
            Debug.LogWarning($"HeroProgress: se ignoró un guardado con nivel {level}; ya existe nivel {previous.level} en {key}");
            return;
        }

        var data = new Data
        {
            version = Version,
            level = level,
            levelExperience = levelExperience,
            totalExperience = player.experience
        };

        PlayerPrefs.SetString(key, JsonUtility.ToJson(data));
        PlayerPrefs.Save(); // Escribe a disco ya, sin esperar a salir del juego

        Debug.Log($"HeroProgress GUARDADO: {key} | nivel {level} | XP del nivel {levelExperience} | XP total {data.totalExperience}");
    }

    /// <summary>Solo lectura, para la vista previa de personajes. Sin guardado = nivel 1.</summary>
    public static int GetSavedLevel(string accountName, string cleanServerName, string heroName)
    {
        Data data = Read(BuildKey(accountName, cleanServerName, heroName));
        return data != null ? data.level : 1;
    }

    private static Data Read(string key)
    {
        if (!PlayerPrefs.HasKey(key)) return null;

        try
        {
            Data data = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(key));
            return data != null && data.version == Version && data.level >= 1 ? data : null;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("HeroProgress: guardado ilegible en " + key + ": " + ex.Message);
            return null;
        }
    }
}
