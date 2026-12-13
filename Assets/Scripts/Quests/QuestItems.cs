using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Entrega de items para misiones. Solo cuenta y quita items que NO estan equipados.
/// Un item equipado cuenta como 1 unidad de su pila, por eso se descuenta.
/// </summary>
public static class QuestItems
{
    static PlayerInventory Inv()
    {
        return GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
    }

    static int Available(PlayerInventory inv, GearItem g)
    {
        int q = Mathf.Max(1, g.quantity);
        return q - (inv.IsEquipped(g) ? 1 : 0);
    }

    /// <summary>Cuantas unidades de este item tiene el jugador, sin contar las equipadas.</summary>
    public static int Count(string itemName)
    {
        PlayerInventory inv = Inv();
        if (inv == null || inv.inventory == null) return 0;
        int total = 0;
        foreach (GearItem g in inv.inventory)
            if (g != null && g.itemName == itemName) total += Mathf.Max(0, Available(inv, g));
        return total;
    }

    /// <summary>Devuelve "" si tiene todo; si no, un texto como "5 Bacon, 1 Pork Ham".</summary>
    public static string Missing(string[] names, int[] amounts)
    {
        var parts = new List<string>();
        for (int i = 0; i < names.Length; i++)
        {
            int lack = amounts[i] - Count(names[i]);
            if (lack > 0) parts.Add(lack + " " + names[i]);
        }
        return string.Join(", ", parts.ToArray());
    }

    public static bool HasAll(string[] names, int[] amounts) { return Missing(names, amounts) == ""; }

    /// <summary>Quita los items. Revisa antes que alcance; si no alcanza no quita nada y devuelve false.</summary>
    public static bool Take(string[] names, int[] amounts)
    {
        PlayerInventory inv = Inv();
        if (inv == null || inv.inventory == null || !HasAll(names, amounts)) return false;

        for (int i = 0; i < names.Length; i++)
        {
            int left = amounts[i];
            for (int j = inv.inventory.Count - 1; j >= 0 && left > 0; j--)
            {
                GearItem g = inv.inventory[j];
                if (g == null || g.itemName != names[i]) continue;
                int take = Mathf.Min(left, Available(inv, g));
                if (take <= 0) continue;
                g.quantity = Mathf.Max(1, g.quantity) - take;
                left -= take;
                if (g.quantity <= 0) inv.inventory.RemoveAt(j);
            }
        }
        if (inv.InventoryUpdated != null) inv.InventoryUpdated.Invoke();
        return true;
    }
}
