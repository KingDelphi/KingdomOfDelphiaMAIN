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
        public int levelExperience; // XP dentro del nivel
        public int totalExperience; // Player.experience
        public int highestLevel;    // nivel más alto alcanzado (para desbloqueos permanentes)
    }

    private const int Version = 1;

    private readonly string key;
    private readonly Player player;

    /// <summary>Nivel más alto que ha tenido este héroe. No baja al morir.</summary>
    public int HighestLevel { get; private set; }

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
        // Los guardados anteriores podían tener XP negativa (deuda por muerte): se perdona
        levelExperience += Mathf.Max(0, data.levelExperience);
        player.experience += data.totalExperience;

        progress = new HeroProgress(key, player);
        progress.HighestLevel = Mathf.Max(data.highestLevel, data.level);
        progress.NotifyUnlocks();
        Debug.Log($"HeroProgress CARGADO: {key} | nivel {level} | XP del nivel {levelExperience} | XP total {player.experience}");
        return true;
    }

    public void Save(int level, int levelExperience, bool allowLevelDown = false)
    {
        if (player == null) return;

        // Seguro: solo la muerte puede bajar de nivel. Cualquier otro guardado no pisa un nivel mayor
        Data previous = Read(key);
        if (!allowLevelDown && previous != null && previous.level > level)
        {
            Debug.LogWarning($"HeroProgress: se ignoró un guardado con nivel {level}; ya existe nivel {previous.level} en {key}");
            return;
        }

        HighestLevel = Mathf.Max(HighestLevel, level);
        if (previous != null) HighestLevel = Mathf.Max(HighestLevel, previous.level, previous.highestLevel);

        var data = new Data
        {
            version = Version,
            level = level,
            levelExperience = levelExperience,
            totalExperience = player.experience,
            highestLevel = HighestLevel
        };

        PlayerPrefs.SetString(key, JsonUtility.ToJson(data));
        PlayerPrefs.Save(); // Escribe a disco ya, sin esperar a salir del juego

        NotifyUnlocks();

        Debug.Log($"HeroProgress GUARDADO: {key} | nivel {level} | XP del nivel {levelExperience} | XP total {data.totalExperience}");
    }

    /// <summary>Avisa a HeroUnlocks del nivel más alto de este héroe (puede desbloquear a otro).</summary>
    private void NotifyUnlocks()
    {
        if (player == null) return;
        HeroUnlocks.NotifyLevel(SaveLoadSystem.GetHeroNameFromObject(player.gameObject), HighestLevel);
    }

    /// <summary>Solo lectura: nivel más alto alcanzado por ese héroe (1 si nunca se ha jugado).</summary>
    public static int GetSavedHighestLevel(string accountName, string cleanServerName, string heroName)
    {
        Data data = Read(BuildKey(accountName, cleanServerName, heroName));
        return data != null ? Mathf.Max(data.level, data.highestLevel) : 1;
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
