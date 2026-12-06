using UnityEngine;

/// <summary>
/// Tabernas del juego y la última que visitó cada héroe (servidor + cuenta + héroe).
/// No es un componente: no hay que agregarlo a ningún prefab.
/// Para agregar una taberna nueva: añade su número de escena y su punto seguro en TryGetSafePoint.
/// </summary>
public static class HeroTavern
{
    public const int DefaultScene = 1;

    public static bool TryGetSafePoint(int sceneIndex, out Vector3 point)
    {
        switch (sceneIndex)
        {
            case 1:  point = new Vector3(0f, 0f, 0f);   return true; // 1. La Taberna del Tio Juancho
            case 17: point = new Vector3(-11f, 7f, 0f); return true; // 17. Aldea Samma
            default: point = Vector3.zero;              return false;
        }
    }

    public static Vector3 GetSafePoint(int sceneIndex)
    {
        Vector3 point;
        TryGetSafePoint(sceneIndex, out point);
        return point;
    }

    /// <summary>Guarda la taberna donde está el héroe local. Si el mapa no es taberna, no hace nada.</summary>
    public static void Remember(Player hero, int sceneIndex)
    {
        Vector3 unused;
        if (!TryGetSafePoint(sceneIndex, out unused)) return;

        string key = Key(hero);
        if (key == null || PlayerPrefs.GetInt(key, -1) == sceneIndex) return;

        CloudPrefs.SetInt(key, sceneIndex);
        PlayerPrefs.Save();
        Debug.Log($"TABERNA guardada: {key} = mapa {sceneIndex}");
    }

    public static int GetLast(Player hero)
    {
        string key = Key(hero);
        int sceneIndex = key != null ? PlayerPrefs.GetInt(key, DefaultScene) : DefaultScene;

        Vector3 unused;
        return TryGetSafePoint(sceneIndex, out unused) ? sceneIndex : DefaultScene;
    }

    /// <summary>Ultima taberna de un heroe por nombre (para heroes que no estan en escena).</summary>
    public static int GetLast(string heroName)
    {
        string key = KeyByName(heroName);
        int sceneIndex = key != null ? PlayerPrefs.GetInt(key, DefaultScene) : DefaultScene;

        Vector3 unused;
        return TryGetSafePoint(sceneIndex, out unused) ? sceneIndex : DefaultScene;
    }

    private static string KeyByName(string heroName)
    {
        if (string.IsNullOrEmpty(heroName) || GameManager.Instance == null) return null;

        string server = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
        string account = GameManager.Instance.GetPlayerName();
        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(account)) return null;

        return "HeroTavern_" + server + "_" + account + "_" + heroName;
    }

    private static string Key(Player hero)
    {
        if (hero == null || GameManager.Instance == null) return null;

        string server = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
        string account = GameManager.Instance.GetPlayerName();
        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(account)) return null;

        return "HeroTavern_" + server + "_" + account + "_" + SaveLoadSystem.GetHeroNameFromObject(hero.gameObject);
    }
}
