using UnityEngine;

/// <summary>Resultado de calcular la carga de un heroe.</summary>
public struct CarryInfo
{
    public float capacity;   // cuanto puede cargar
    public float load;       // cuanto carga ahora
    public int tier;         // 0 normal, 1 lento, 2 muy lento, 3 lleno

    public float Free { get { return capacity - load; } }
    public float FreePercent { get { return capacity <= 0f ? 0f : Mathf.Max(0f, Free) / capacity; } }
    public bool IsFull { get { return tier >= 3; } }
}

/// <summary>
/// Reglas de Capacity (peso). Todos los numeros se ajustan AQUI.
/// - Capacidad = BaseCapacity + maxHealth * CapacityPerHp + bonus de la mochila equipada.
/// - La mochila tiene peso NEGATIVO en su GearItem (el numero del GearItem ya no importa): el bonus sale de la tabla BackpackBonus.
/// - Carga = suma de (peso x cantidad) de los items de la mochila. Los items tipo Holder (mochilas) y el oro no pesan.
/// - Lentitud segun lo que QUEDA libre: <=30% -> x0.70 | <=10% -> x0.45 | 0 -> x0.15 y ya no se puede recoger loot.
/// No es un componente: no hay que agregarlo a ningun objeto.
/// </summary>
public static class CarryCapacity
{
    public const float BaseCapacity = 150f;
    public const float CapacityPerHp = 0.5f;

    public const float Tier1FreeBelow = 0.30f;
    public const float Tier2FreeBelow = 0.10f;
    public const float Tier1Speed = 0.70f;
    public const float Tier2Speed = 0.45f;
    public const float FullSpeed = 0.15f;

    // Bonus de Capacity de cada mochila, por NOMBRE. Asi se ajusta aqui sin tocar prefabs, Inspector ni el catalogo del servidor.
    // Si una mochila no esta en esta lista, se usa su peso negativo (como antes).
    public static float BackpackBonus(GearItem holder)
    {
        if (holder == null) return 0f;

        switch (holder.itemName)
        {
            case "Backpack":             return 700f;   // basica: la tiene todo heroe
            case "Great Backpack":       return 1200f;  // drop raro
            case "Traveler's Backpack":  return 1600f;  // tienda de paga, nivel 1
            case "Explorer's Backpack":  return 2600f;  // tienda de paga, nivel 2
            case "Hoarder's Backpack":   return 4500f;  // tienda de paga, nivel 3
        }
        return holder.weight < 0f ? -holder.weight : 0f;
    }

    public static CarryInfo Compute(Player player, PlayerInventory inventory)
    {
        var info = new CarryInfo();
        float maxHp = player != null ? Mathf.Max(0, player.maxHealth) : 0f;
        GearItem holder = player != null && player.gear != null ? player.gear.holder : null;

        info.capacity = BaseCapacity + maxHp * CapacityPerHp + BackpackBonus(holder);

        float load = 0f;
        if (inventory != null && inventory.inventory != null)
        {
            foreach (GearItem item in inventory.inventory)
            {
                if (item == null || item.itemType == GearItem.ItemType.Holder || ReferenceEquals(item, holder)) continue;
                if (item.weight <= 0f) continue;
                load += item.weight * Mathf.Max(1, item.quantity);
            }
        }
        info.load = load;

        float free = info.FreePercent;
        if (info.Free <= 0f) info.tier = 3;
        else if (free <= Tier2FreeBelow) info.tier = 2;
        else if (free <= Tier1FreeBelow) info.tier = 1;
        else info.tier = 0;
        return info;
    }

    public static float SpeedMultiplier(int tier)
    {
        switch (tier)
        {
            case 1: return Tier1Speed;
            case 2: return Tier2Speed;
            case 3: return FullSpeed;
            default: return 1f;
        }
    }
}
