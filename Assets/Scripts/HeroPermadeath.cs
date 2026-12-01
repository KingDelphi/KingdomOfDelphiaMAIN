using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Héroes muertos para siempre (servidores Honor y Resolve).
/// Llave: servidor + cuenta + héroe. No es un componente: no hay que agregarlo a ningún prefab.
/// OJO: PlayerPrefs es local y se puede editar. En la versión con servidor, esto debe guardarlo el servidor.
/// </summary>
public static class HeroPermadeath
{
    // Respaldo si todavía no se registran los prefabs de héroes
    private static readonly string[] StarterHeroes =
        { "Tres Deseos", "Esqueletico", "Lobin", "La Momia Verdulera", "Cerebrito" };

    public static bool IsDead(string heroName)
    {
        string key = Key(heroName);
        return key != null && PlayerPrefs.GetInt(key, 0) == 1;
    }

    public static void MarkDead(string heroName)
    {
        string key = Key(heroName);
        if (key == null) return;

        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save(); // ya, sin esperar a cerrar el juego: cerrar el juego no salva al héroe
        Debug.Log($"PERMADEATH guardada: {key}");
    }

    /// <summary>Héroes que el jugador puede usar (los desbloqueados se sumarán en el commit 6).</summary>
    public static IEnumerable<string> PlayableHeroes()
    {
        Client client = GameManager.Instance != null ? GameManager.Instance.client : null;
        if (client != null && client.characterPrefabs != null && client.characterPrefabs.Count > 0)
            return client.characterPrefabs.Keys;

        return StarterHeroes;
    }

    /// <summary>true si ya no queda ningún héroe vivo.</summary>
    public static bool AllDead()
    {
        int count = 0;
        foreach (string hero in PlayableHeroes())
        {
            count++;
            if (!IsDead(hero)) return false;
        }
        return count > 0;
    }

    private static string Key(string heroName)
    {
        if (string.IsNullOrEmpty(heroName) || GameManager.Instance == null) return null;

        string server = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
        string account = GameManager.Instance.AccountName;
        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(account)) return null;

        return "HeroDead_" + server + "_" + account + "_" + heroName;
    }
}
