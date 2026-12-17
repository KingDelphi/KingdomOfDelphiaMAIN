using UnityEngine;

/// <summary>
/// Devuelve SIEMPRE el heroe del jugador local (el que controlas tu), aunque cambies de personaje,
/// de mapa o haya heroes de otros jugadores en la escena. Los monstruos lo usan para saber a quien seguir y atacar.
/// </summary>
public static class LocalHero
{
    public static Transform Get()
    {
        // 1) El heroe que el GameManager tiene como activo
        try
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.player != null && gm.player.gameObject.activeInHierarchy)
                return gm.player.transform;
        }
        catch (System.Exception) { }

        // 2) Respaldo: entre los objetos con tag Player, el que es nuestro
        GameObject[] all = GameObject.FindGameObjectsWithTag("Player");
        Transform any = null;
        for (int i = 0; i < all.Length; i++)
        {
            if (!all[i].activeInHierarchy) continue;
            Player p = all[i].GetComponent<Player>();
            if (p != null && p.Object != null && p.Object.Id.IsValid && p.HasStateAuthority) return all[i].transform;
            if (any == null) any = all[i].transform;
        }
        return any;
    }
}
