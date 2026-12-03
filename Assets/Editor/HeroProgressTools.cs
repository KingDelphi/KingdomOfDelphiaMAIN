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

    [MenuItem("Tools/Delphia/Prueba/Aplicar penalizacion de muerte (sin morir)")]
    private static void Penalizar()
    {
        Player player = HeroeActivo();
        if (player != null) player.ApplyDeathPenalty(); // misma XP que al morir; no toca vida ni inventario
    }

    [MenuItem("Tools/Delphia/Prueba/Matar al heroe activo (muerte real)")]
    private static void Matar()
    {
        Player player = HeroeActivo();
        // Muerte completa: XP, inventario y pantalla, igual que con un monstruo
        if (player != null) player.TakeDamage(player.currentHealth + 1);
    }

    [MenuItem("Tools/Delphia/Prueba/Dar 500 de oro al heroe activo")]
    private static void DarOro()
    {
        Player player = HeroeActivo();
        PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
        if (inventory != null) inventory.AddGold(500);
    }

    [MenuItem("Tools/Delphia/Prueba/Dar 1000 XP al heroe activo")]
    private static void Dar1000()
    {
        Player player = HeroeActivo();
        if (player != null) player.ReceiveExp(1000);
    }

    [MenuItem("Tools/Delphia/Prueba/Ver desbloqueos de heroes")]
    private static void VerDesbloqueos()
    {
        Debug.Log(HeroUnlocks.Describe());
    }

    [MenuItem("Tools/Delphia/Prueba/Ver bolsas pendientes guardadas")]
    private static void VerBolsas()
    {
        Debug.Log(PendingBagStore.Describe());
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

    [MenuItem("Tools/Delphia/Prueba/Ver stats del heroe activo")]
    private static void VerStats()
    {
        Player p = HeroeActivo();
        if (p == null) return;
        Debug.Log($"STATS {SaveLoadSystem.GetHeroNameFromObject(p.gameObject)} nivel {p.level} | HP {p.hp} | Mana {p.mana} | " +
                  $"Atk Fis {p.physicalAttack} Demon {p.demonAttack} Holy {p.hollyAttack} | " +
                  $"Def Fis {p.physicalDefense} Demon {p.demonDefense} Holy {p.hollyDefense} | Capacidad {p.weight}");
    }

    [MenuItem("Tools/Delphia/Prueba/Ver ubicacion del heroe activo")]
    private static void VerUbicacion()
    {
        Player p = HeroeActivo();
        if (p == null) return;
        Debug.Log($"UBICACION {SaveLoadSystem.GetHeroNameFromObject(p.gameObject)} | " +
                  $"mapa {UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex} | posicion {p.transform.position}");
    }

    [MenuItem("Tools/Delphia/Prueba/Mandar heroe activo al inicio (rescate)")]
    private static void MandarAlInicio()
    {
        if (HeroeActivo() == null) return;
        GameManager.Instance.ChangeScene(1, new Vector3(0f, 1f, 0f)); // mapa y posición iniciales del juego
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
