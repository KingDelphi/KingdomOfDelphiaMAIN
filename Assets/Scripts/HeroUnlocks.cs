using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Héroes desbloqueables. Guarda cuáles héroes ya están desbloqueados.
/// Llave: servidor + cuenta (igual que el progreso de los héroes).
///
/// Un desbloqueo es un logro permanente: cuenta el nivel MÁS ALTO que alcanzó el héroe que lo da.
/// Morir (también para siempre) no quita un desbloqueo.
///
/// Para agregar una regla nueva (por ejemplo Rimbombante) se agrega una línea en "Rules".
/// No es un componente: no hay que agregarlo a ningún prefab.
/// OJO: PlayerPrefs es local y se puede editar. En la versión con servidor, esto debe guardarlo el servidor.
/// </summary>
public static class HeroUnlocks
{
    // Siempre disponibles
    public static readonly string[] StarterHeroes =
        { "Tres Deseos", "Esqueletico", "Lobin", "La Momia Verdulera", "Cerebrito" };

    private struct Rule
    {
        public string unlocker; // héroe que hay que subir
        public string unlocked; // héroe que se desbloquea
        public int level;       // nivel necesario

        public Rule(string unlocker, string unlocked, int level)
        {
            this.unlocker = unlocker;
            this.unlocked = unlocked;
            this.level = level;
        }
    }

    // ================== REGLAS DE DESBLOQUEO ==================
    private static readonly Rule[] Rules =
    {
        new Rule("Cerebrito",          "El Clerigo de la Cruz",    HeroProgression.UnlockLevel("Cerebrito", 10)),
        new Rule("Esqueletico",        "El Soldado Bigotes",       HeroProgression.UnlockLevel("Esqueletico", 10)),
        new Rule("Lobin",              "El Guardia de Acero",      HeroProgression.UnlockLevel("Lobin", 10)),
        new Rule("La Momia Verdulera", "El Ninja de la Oscuridad", HeroProgression.UnlockLevel("La Momia Verdulera", 10)),
        // Rimbombante (Tres Deseos nivel 99 + misión) se agrega cuando exista.
    };
    // ==========================================================

    private const char Separator = '|';

    public static bool IsStarter(string heroName)
    {
        foreach (string starter in StarterHeroes)
            if (starter == heroName) return true;
        return false;
    }

    /// <summary>Héroes que se pueden desbloquear (los que aparecen en las reglas).</summary>
    public static IEnumerable<string> UnlockableHeroes()
    {
        foreach (Rule rule in Rules) yield return rule.unlocked;
    }

    /// <summary>true si el héroe es un iniciador o ya fue desbloqueado en esta cuenta y servidor.</summary>
    public static bool IsUnlocked(string heroName)
    {
        if (string.IsNullOrEmpty(heroName)) return false;
        if (IsStarter(heroName)) return true;

        string key = Key();
        if (key == null) return false;

        foreach (string name in ReadList(key))
            if (name == heroName) return true;
        return false;
    }

    /// <summary>
    /// true solo si SABEMOS que el héroe está bloqueado en esta cuenta y servidor.
    /// Si todavía no hay cuenta o servidor devuelve false (no se puede saber), para no bloquear por error.
    /// </summary>
    public static bool IsKnownLocked(string heroName)
    {
        if (string.IsNullOrEmpty(heroName) || IsStarter(heroName)) return false;
        if (Key() == null) return false;
        return !IsUnlocked(heroName);
    }

    /// <summary>
    /// Lo llama HeroProgress cada vez que un héroe sube o carga su nivel más alto.
    /// Desbloquea lo que corresponda. Solo avisa al jugador cuando es un desbloqueo NUEVO.
    /// </summary>
    public static void NotifyLevel(string unlockerHero, int highestLevel)
    {
        foreach (Rule rule in Rules)
        {
            if (rule.unlocker != unlockerHero || highestLevel < rule.level) continue;

            if (Unlock(rule.unlocked))
            {
                Debug.Log($"DESBLOQUEO: '{rule.unlocked}' (por llegar '{unlockerHero}' al nivel {rule.level})");
                UnlockToast.Show("¡Desbloqueaste a " + rule.unlocked + "!\nElígelo en la selección de personajes.");
            }
        }
    }

    /// <summary>
    /// Revisa el progreso guardado de todos los héroes y desbloquea en silencio lo que falte.
    /// Sirve para quien ya había alcanzado el nivel antes de que existieran los desbloqueos.
    /// </summary>
    public static void SyncFromProgress()
    {
        string server = Server();
        string account = Account();
        if (server == null || account == null) return;

        foreach (Rule rule in Rules)
        {
            if (IsUnlocked(rule.unlocked)) continue;

            int highest = HeroProgress.GetSavedHighestLevel(account, server, rule.unlocker);
            if (highest >= rule.level)
            {
                Unlock(rule.unlocked);
                Debug.Log($"DESBLOQUEO (recuperado del progreso): '{rule.unlocked}'");
            }
        }
    }

    /// <summary>Héroes que el jugador puede usar ahora: iniciadores + desbloqueados con prefab registrado.</summary>
    public static IEnumerable<string> PlayableHeroes()
    {
        foreach (string starter in StarterHeroes) yield return starter;

        Client client = GameManager.Instance != null ? GameManager.Instance.client : null;
        bool canCheckPrefabs = client != null && client.characterPrefabs != null && client.characterPrefabs.Count > 0;

        foreach (Rule rule in Rules)
        {
            if (!IsUnlocked(rule.unlocked)) continue;
            if (canCheckPrefabs && !client.characterPrefabs.ContainsKey(rule.unlocked)) continue; // sin prefab no se puede jugar
            yield return rule.unlocked;
        }
    }

    /// <summary>Solo para pruebas en el Editor: texto con el estado de cada desbloqueo.</summary>
    public static string Describe()
    {
        string key = Key();
        if (key == null) return "Desbloqueos: todavía no hay cuenta o servidor.";

        string text = "Desbloqueos (" + key + "):";
        foreach (Rule rule in Rules)
        {
            int highest = HeroProgress.GetSavedHighestLevel(Account(), Server(), rule.unlocker);
            text += $"\n- {rule.unlocked}: {(IsUnlocked(rule.unlocked) ? "DESBLOQUEADO" : "bloqueado")} " +
                    $"({rule.unlocker} nivel más alto {highest}/{rule.level})";
        }
        return text;
    }

    // ---------- guardado ----------

    /// <summary>Devuelve true solo si era un desbloqueo nuevo.</summary>
    private static bool Unlock(string heroName)
    {
        string key = Key();
        if (key == null || string.IsNullOrEmpty(heroName)) return false;

        List<string> list = ReadList(key);
        if (list.Contains(heroName)) return false;

        list.Add(heroName);
        PlayerPrefs.SetString(key, string.Join(Separator.ToString(), list));
        PlayerPrefs.Save(); // ya, sin esperar a cerrar el juego
        return true;
    }

    private static List<string> ReadList(string key)
    {
        var list = new List<string>();
        string raw = PlayerPrefs.GetString(key, "");
        if (string.IsNullOrEmpty(raw)) return list;

        foreach (string name in raw.Split(Separator))
            if (!string.IsNullOrEmpty(name)) list.Add(name);
        return list;
    }

    private static string Server()
    {
        if (GameManager.Instance == null) return null;
        string server = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
        return string.IsNullOrEmpty(server) ? null : server;
    }

    private static string Account()
    {
        if (GameManager.Instance == null) return null;
        string account = GameManager.Instance.AccountName;
        return string.IsNullOrEmpty(account) ? null : account;
    }

    private static string Key()
    {
        string server = Server();
        string account = Account();
        if (server == null || account == null) return null;
        return "HeroUnlocked_" + server + "_" + account;
    }
}
