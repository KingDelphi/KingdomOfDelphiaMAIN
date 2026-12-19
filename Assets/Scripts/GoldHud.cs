using UnityEngine;

/// <summary>Se crea sola. Muestra el oro del heroe activo arriba de la linea de Capacity (abajo a la izquierda).</summary>
public class GoldHud : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GoldHud");
        DontDestroyOnLoad(go);
        go.AddComponent<GoldHud>();
    }

    private float next;
    private int lastGold = int.MinValue;

    private void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.25f;

        Player p = LocalHero.Get();
        PlayerInventory inv = p != null ? p.GetComponent<PlayerInventory>() : null;
        if (inv == null)
        {
            if (lastGold != int.MinValue) { lastGold = int.MinValue; GameNotice.SetGoldLine(""); }
            return;
        }
        if (inv.gold == lastGold) return;
        lastGold = inv.gold;
        GameNotice.SetGoldLine("Gold: " + inv.gold.ToString("N0"));
    }
}
