using System.Collections.Generic;
using UnityEngine;
using Fusion;
using UnityEngine.SceneManagement;

public class DeathSystem : NetworkBehaviour
{
    public bool isDead = false;
    public float experienceLossPercentage = 0.1f;
    public bool dropBackpack = true;
    public NetworkPrefabRef lootBagPrefab;
    public System.Action OnDeathUI;

    public enum ResurrectionType { Scroll, SoulStone, PhoenixEmblem, GuardianFeather, DemonContract }
    public Dictionary<ResurrectionType, System.Action> resurrectionMethods;

    void Start()
    {
        resurrectionMethods = new Dictionary<ResurrectionType, System.Action>
        {
            { ResurrectionType.Scroll, ReviveWithScroll },
            { ResurrectionType.SoulStone, ReviveAtLastNPC },
            { ResurrectionType.PhoenixEmblem, ReviveWithBuff },
            { ResurrectionType.GuardianFeather, ReduceDeathPenalty },
            { ResurrectionType.DemonContract, ReviveWithDebt }
        };
    }
    

    public void Die(PlayerInventory playerInventory)
{
    if (isDead) return;
    isDead = true;

    ApplyDeathPenalties(playerInventory);
    Debug.Log("Player has died. Waiting for resurrection...");

    // 🔥 Buscar la animación de muerte en los hijos
    DeathAnimationController animController = GetComponentInChildren<DeathAnimationController>();

    if (animController != null)
    {
        animController.PlayDeathAnimation();
    }
    else
    {
        Debug.LogError("❌ DeathAnimationController no encontrado en los hijos del personaje.");
    }


    // 🔥 Notificar a la red
    NotifyNearbyPlayers();
    SendDeathLog();
}


    void ApplyDeathPenalties(PlayerInventory playerInventory)
    {
        DropItems(playerInventory);
    }

    // Reglas de caída al morir:
    // - Todo el oro y todo el inventario sin equipar (con sus cantidades).
    // - La mochila equipada NO se pierde: se queda puesta y da la imagen de la bolsa.
    // - Las demás piezas equipadas: 3 tiradas independientes (10%, 5% y 2.5%). Cada acierto suelta
    //   una pieza equipada al azar (máximo 3).
    // Todo va en una bolsa sincronizada en el lugar de la muerte.
    private static readonly float[] EquippedLossChances = { 0.10f, 0.05f, 0.025f };

    void DropItems(PlayerInventory playerInventory)
    {
        Player player = GetComponent<Player>();
        if (playerInventory == null || player == null || playerInventory.inventory == null)
        {
            Debug.LogError("DeathSystem: no hay inventario que soltar.");
            return;
        }

        PlayerGear gear = player.gear;
        GearItem holder = gear != null ? gear.holder : null; // la mochila: se queda puesta

        // Piezas equipadas que pueden perderse (todas menos la mochila)
        var equipped = new List<GearItem>();
        if (gear != null)
        {
            AddIfNotNull(equipped, gear.helmet);
            AddIfNotNull(equipped, gear.armor);
            AddIfNotNull(equipped, gear.legs);
            AddIfNotNull(equipped, gear.boots);
            AddIfNotNull(equipped, gear.weapon);
            AddIfNotNull(equipped, gear.shield);
            AddIfNotNull(equipped, gear.ring);
            AddIfNotNull(equipped, gear.amulet);
        }

        // Tres tiradas independientes
        var lost = new List<GearItem>();
        var candidates = new List<GearItem>(equipped);
        foreach (float chance in EquippedLossChances)
        {
            if (candidates.Count == 0) break;
            if (Random.value < chance)
            {
                int index = Random.Range(0, candidates.Count);
                lost.Add(candidates[index]);
                candidates.RemoveAt(index);
            }
        }

        // Lo que se queda puesto: 1 unidad de cada pieza equipada que no se perdió, y la mochila.
        // Todo lo demás se va a la bolsa.
        var stay = new List<GearItem>(candidates);
        if (holder != null) stay.Add(holder);

        var toBag = new List<GearItem>();
        foreach (GearItem item in playerInventory.inventory)
        {
            if (item == null) continue;

            int keep = ContainsReference(stay, item) ? 1 : 0;
            int drop = Mathf.Max(item.quantity, 1) - keep;
            if (drop > 0)
            {
                GearItem copy = item.Clone();
                copy.quantity = drop;
                toBag.Add(copy);
            }
        }

        // Piezas que se cayen pero no estaban en la lista del inventario: no se pierden
        var gone = new List<GearItem>(lost);
        foreach (GearItem piece in gone)
        {
            if (!ContainsReference(playerInventory.inventory, piece))
            {
                GearItem copy = piece.Clone();
                copy.quantity = 1;
                toBag.Add(copy);
            }
        }

        int gold = playerInventory.gold;
        if (toBag.Count == 0 && gold <= 0)
        {
            Debug.Log("DeathSystem: no había nada que soltar.");
            return;
        }

        string backpackName = holder != null ? holder.itemName : "DefaultBackpack";

        // Primero se crea la bolsa. Si falla, el jugador no pierde nada.
        bool created = LootBag.SpawnBags(Runner, lootBagPrefab, transform.position,
                                         SceneManager.GetActiveScene().buildIndex, toBag, gold, backpackName);
        if (!created)
        {
            Debug.LogError("DeathSystem: no se pudo crear la bolsa. El jugador conserva sus objetos.");
            return;
        }

        // Ahora sí se le quita al jugador (sin esto, el oro y los objetos se duplicarían)
        for (int i = playerInventory.inventory.Count - 1; i >= 0; i--)
        {
            GearItem item = playerInventory.inventory[i];
            if (item == null) { playerInventory.inventory.RemoveAt(i); continue; }

            if (ContainsReference(stay, item)) item.quantity = 1; // se queda lo equipado
            else playerInventory.inventory.RemoveAt(i);
        }
        playerInventory.gold = 0;

        // Quitar del cuerpo las piezas que se cayeron
        if (gear != null)
        {
            foreach (GearItem piece in gone) Unequip(gear, piece);
            gear.EquipmentChanged(); // recalcula las estadísticas
        }

        playerInventory.InventoryUpdated?.Invoke();
        RefreshGearMenu(playerInventory);

        Debug.Log($"MUERTE: soltó {toBag.Count} tipos de objeto y {gold} de oro | perdió {lost.Count} pieza(s) equipada(s) | mochila: {backpackName}");
    }

    private static void AddIfNotNull(List<GearItem> list, GearItem item)
    {
        if (item != null) list.Add(item);
    }

    private static bool ContainsReference(List<GearItem> list, GearItem item)
    {
        foreach (GearItem other in list)
        {
            if (ReferenceEquals(other, item)) return true;
        }
        return false;
    }

    private static void Unequip(PlayerGear g, GearItem item)
    {
        if (ReferenceEquals(g.helmet, item)) g.helmet = null;
        if (ReferenceEquals(g.armor, item)) g.armor = null;
        if (ReferenceEquals(g.legs, item)) g.legs = null;
        if (ReferenceEquals(g.boots, item)) g.boots = null;
        if (ReferenceEquals(g.weapon, item)) g.weapon = null;
        if (ReferenceEquals(g.shield, item)) g.shield = null;
        if (ReferenceEquals(g.ring, item)) g.ring = null;
        if (ReferenceEquals(g.amulet, item)) g.amulet = null;
        if (ReferenceEquals(g.holder, item)) g.holder = null;
    }

    // Actualiza el panel de equipo en pantalla (si falla, no importa: ya se guardó bien)
    private static void RefreshGearMenu(PlayerInventory playerInventory)
    {
        try
        {
            if (playerInventory.gearMenu != null) playerInventory.gearMenu.UpdateGearMenu();
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("DeathSystem: no se pudo actualizar el panel de equipo: " + ex.Message);
        }
    }

    void NotifyNearbyPlayers()
    {
        Debug.Log("Notifying nearby players about the death...");
        // Implementar lógica para enviar notificación solo a jugadores relevantes
    }

    void SendDeathLog()
    {
        Debug.Log("Logging death details...");
        // Guardar datos sobre la muerte (daño recibido, atacante, oro perdido, etc.)
    }

    public void Revive(ResurrectionType type)
    {
        if (resurrectionMethods.ContainsKey(type))
        {
            resurrectionMethods[type].Invoke();
            isDead = false;
            Debug.Log("Player revived using: " + type);
        }
    }

    public void OnResurrectSelected(DeathSystem.ResurrectionType type)
    {
        Debug.Log($"El jugador ha elegido revivir con: {type}");
        
        // Aquí puedes agregar lógica específica para cada opción de resurrección
        switch (type)
        {
            case DeathSystem.ResurrectionType.Scroll:
                Debug.Log("Usando Pergamino del Renacimiento...");
                break;

            case DeathSystem.ResurrectionType.SoulStone:
                Debug.Log("Usando Piedra del Alma...");
                break;

            case DeathSystem.ResurrectionType.PhoenixEmblem:
                Debug.Log("Usando Emblema del Fénix...");
                break;
        }

        // Ocultar la UI de muerte después de revivir
        DeathUIManager.Instance.HideDeathScreen();
    }

    void DropBackpack() { Debug.Log("Dropping backpack..."); }
    void ReviveWithScroll() { transform.position = GetLastDeathPosition(); }
    void ReviveAtLastNPC() { transform.position = GetLastNPCPosition(); }
    void ReviveWithBuff() { transform.position = GetLastDeathPosition(); ApplyBuff(); }
    void ReduceDeathPenalty() { ModifyDeathPenalties(); transform.position = GetLastDeathPosition(); }
    void ReviveWithDebt() { transform.position = GetLastDeathPosition(); ApplyDemonDebt(); }

    Vector3 GetLastDeathPosition() { return Vector3.zero; }
    Vector3 GetLastNPCPosition() { return new Vector3(5, 0, 5); }
    void ApplyBuff() { Debug.Log("Applying Phoenix Buff!"); }
    void ModifyDeathPenalties() { Debug.Log("Reducing death penalties..."); }
    void ApplyDemonDebt() { Debug.Log("Applying Demon Contract penalties..."); }
}
