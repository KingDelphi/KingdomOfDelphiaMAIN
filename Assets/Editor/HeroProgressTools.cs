// Herramientas de prueba. SOLO para el Editor: va en Assets/Editor/ y no entra en el build.
using UnityEditor;
using UnityEngine;

public static class HeroProgressTools
{
    [MenuItem("Tools/Delphia/Prueba/Dar 100 XP al heroe activo")]
    private static void Dar100()
    {
        Player player = HeroeActivo();
        if (player != null) player.ReceiveExp(100); // mismo camino que al matar un monstruo
    }

    [MenuItem("Tools/Delphia/Prueba/Ver progreso guardado")]
    private static void Ver()
    {
        string key = Llave(HeroeActivo());
        if (key == null) return;
        Debug.Log(key + " => " + PlayerPrefs.GetString(key, "(sin guardado)"));
    }

    [MenuItem("Tools/Delphia/Prueba/Borrar progreso del heroe activo")]
    private static void Borrar()
    {
        string key = Llave(HeroeActivo());
        if (key == null) return;
        PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
        Debug.LogWarning("Progreso borrado: " + key + ". Sal de Play AHORA, sin ganar XP ni morir.");
    }

    private static Player HeroeActivo()
    {
        if (!Application.isPlaying || GameManager.Instance == null || GameManager.Instance.player == null)
        {
            Debug.LogWarning("Entra en Play y espera a que aparezca tu heroe.");
            return null;
        }
        return GameManager.Instance.player;
    }

    private static string Llave(Player player)
    {
        if (player == null) return null;
        return HeroProgress.BuildKey(
            GameManager.Instance.GetPlayerName(),
            SaveLoadSystem.CleanServerName(GameManager.Instance.serverName),
            SaveLoadSystem.GetHeroNameFromObject(player.gameObject));
    }
}
