using UnityEngine;

/// <summary>
/// Objeto del mapa que se toca (ej. el libro de la Boda Secreta). Necesita Collider.
/// questKey: "book". Da oro una sola vez por heroe/sesion y cuenta para la mision activa.
/// </summary>
public class QuestClickObject : MonoBehaviour
{
    public string questKey = "book";
    public int lootGold = 50;
    public string message = "You open the old book. Pages of forgotten wedding vows fall out, with some coins.";
    private bool used;

    private void OnMouseDown()
    {
        if (used) return;
        used = true;
        ChatSystem.Info(message);
        var inv = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
        if (inv != null && lootGold > 0) { inv.AddGold(lootGold); ChatSystem.Info("You received " + lootGold + " gold."); }
        NpcQuests.OnClick(questKey);
    }
}
