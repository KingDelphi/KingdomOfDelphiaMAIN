using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Fusion;

/// <summary>
/// Bolsa que queda en el suelo cuando un héroe muere. Su contenido viaja por la red:
/// cualquier jugador que esté en ese mapa puede recogerla con la tecla L.
/// </summary>
public class LootBag : NetworkBehaviour
{
    public const float DefaultDespawnTime = 900f; // 15 minutos
    private float despawnSeconds = DefaultDespawnTime; // solo lo usa el dueño de la bolsa
    private string recordId;                           // solo lo usa el dueño de la bolsa

    public SpriteRenderer spriteRenderer;
    public Sprite defaultBackpackSprite;
    public Sprite backpackSprite;
    public Sprite greatBackpackSprite;

    // Contenido (lo escribe quien crea la bolsa; todos lo ven)
    [Networked, Capacity(1024)] public NetworkArray<byte> Payload => default;
    [Networked] public int PayloadLength { get; set; }
    [Networked] public int Gold { get; set; }
    [Networked] public int SceneIndex { get; set; }
    [Networked] public Vector3 WorldPosition { get; set; } // sin esto, los demás la ven en (0,0,0)
    [Networked] public NetworkString<_32> BackpackName { get; set; }
    [Networked] public NetworkBool Claimed { get; set; }

    private Player nearbyHero;
    private int shownState = -1; // -1 desconocido, 0 oculta, 1 visible
    private float lastRequestTime = -10f;

    public override void Spawned()
    {
        transform.position = WorldPosition; // en todos los jugadores
        ApplyBackpackSprite();
        if (HasStateAuthority) StartCoroutine(DespawnAfter(despawnSeconds));
        RefreshVisibility();
    }

    // ------------------------------------------------------------------
    // Crear bolsas
    // ------------------------------------------------------------------

    /// <summary>
    /// Crea una o más bolsas con los objetos y el oro. Devuelve false si NO se pudo crear
    /// la primera: en ese caso el jugador debe conservar todo.
    /// </summary>
    public static bool SpawnBags(NetworkRunner runner, NetworkPrefabRef prefabRef, Vector3 position, int sceneIndex,
                                 List<GearItem> items, int gold, string backpackName)
    {
        if (runner == null)
        {
            Debug.LogError("LootBag: no hay NetworkRunner.");
            return false;
        }

        GameObject fallbackPrefab = null;
        if (!prefabRef.IsValid)
        {
            fallbackPrefab = Resources.Load<GameObject>("Prefabs/LootBag");
            if (fallbackPrefab == null)
            {
                Debug.LogError("LootBag: no hay prefab de bolsa (ni en DeathSystem ni en Resources/Prefabs/LootBag).");
                return false;
            }
        }

        List<byte[]> payloads = LootBagCodec.Pack(items);

        for (int i = 0; i < payloads.Count; i++)
        {
            int bagGold = i == 0 ? gold : 0; // el oro va en la primera bolsa
            Vector3 bagPosition = position + Vector3.right * (0.4f * i);

            bool ok = SpawnOne(runner, prefabRef, payloads[i], bagGold, sceneIndex, backpackName,
                               bagPosition, DefaultDespawnTime, System.Guid.NewGuid().ToString("N"), true);

            if (!ok)
            {
                Debug.LogError($"LootBag: no se pudo crear la bolsa {i + 1} de {payloads.Count}.");
                if (i == 0) return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Crea UNA bolsa. Se usa al morir (saveRecord = true) y al restaurar bolsas guardadas (false:
    /// su registro ya existe).
    /// </summary>
    public static bool SpawnOne(NetworkRunner runner, NetworkPrefabRef prefabRef, byte[] payload, int gold,
                                int sceneIndex, string backpackName, Vector3 position,
                                float despawnSeconds, string recordId, bool saveRecord)
    {
        GameObject fallbackPrefab = null;
        if (!prefabRef.IsValid)
        {
            fallbackPrefab = Resources.Load<GameObject>("Prefabs/LootBag");
            if (fallbackPrefab == null) return false;
        }

        NetworkRunner.OnBeforeSpawned fill = (r, obj) =>
        {
            LootBag bag = obj.GetComponent<LootBag>();
            if (bag != null) bag.Fill(payload, gold, sceneIndex, backpackName, position, despawnSeconds, recordId);
        };

        NetworkObject spawned = prefabRef.IsValid
            ? runner.Spawn(prefabRef, position, Quaternion.identity, runner.LocalPlayer, fill)
            : runner.Spawn(fallbackPrefab, position, Quaternion.identity, runner.LocalPlayer, fill);

        if (spawned == null) return false;

        if (saveRecord)
        {
            PendingBagStore.Add(new PendingBagStore.Record
            {
                id = recordId,
                createdUtc = PendingBagStore.NowUtc(),
                sceneIndex = sceneIndex,
                x = position.x, y = position.y, z = position.z,
                gold = gold,
                backpack = backpackName,
                payload = System.Convert.ToBase64String(payload)
            });
        }

        Debug.Log($"BOLSA creada | mapa {sceneIndex} | posición {position} | oro {gold} | " +
                  $"bytes {payload.Length} | mochila {backpackName} | dura {despawnSeconds:0} s");
        return true;
    }

    private void Fill(byte[] payload, int gold, int sceneIndex, string backpackName, Vector3 position,
                      float despawnSeconds, string recordId)
    {
        this.despawnSeconds = despawnSeconds;
        this.recordId = recordId;

        PayloadLength = payload.Length;
        for (int i = 0; i < payload.Length; i++) Payload.Set(i, payload[i]);

        Gold = gold;
        SceneIndex = sceneIndex;
        WorldPosition = position;
        BackpackName = backpackName ?? "";
    }

    // ------------------------------------------------------------------
    // Imagen y visibilidad
    // ------------------------------------------------------------------

    private void ApplyBackpackSprite()
    {
        if (spriteRenderer == null) return;

        string name = BackpackName.ToString();
        Sprite chosen = defaultBackpackSprite;
        if (name == "Backpack" && backpackSprite != null) chosen = backpackSprite;
        else if (name == "Great Backpack" && greatBackpackSprite != null) chosen = greatBackpackSprite;

        if (chosen != null) spriteRenderer.sprite = chosen;
    }

    // La bolsa solo se ve (y se puede recoger) en el mapa donde se soltó
    private void RefreshVisibility()
    {
        bool visible = !Claimed && SceneManager.GetActiveScene().buildIndex == SceneIndex;
        int state = visible ? 1 : 0;
        if (state == shownState) return;
        shownState = state;

        if (spriteRenderer != null) spriteRenderer.enabled = visible;
        foreach (Collider2D col in GetComponents<Collider2D>()) col.enabled = visible;

        if (!visible) nearbyHero = null;
    }

    // ------------------------------------------------------------------
    // Recoger
    // ------------------------------------------------------------------

    private void Update()
    {
        if (Object == null || !Object.IsValid) return;

        RefreshVisibility();

        if (Claimed || nearbyHero == null) return;

        if (Input.GetKeyDown(KeyCode.L) && Time.unscaledTime - lastRequestTime > 2f)
        {
            lastRequestTime = Time.unscaledTime;
            Debug.Log("Looting the backpack...");
            RPC_RequestLoot(Runner.LocalPlayer);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;

        // Solo el héroe de ESTE jugador, y vivo (en pantalla también hay héroes de otros)
        Player hero = collision.GetComponent<Player>();
        if (hero == null || hero.Object == null || !hero.Object.Id.IsValid) return;
        if (!hero.HasStateAuthority || hero.isDead) return;

        nearbyHero = hero;
        Debug.Log("Player is near the LootBag. Press 'L' to loot.");
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;

        if (nearbyHero != null && collision.GetComponent<Player>() == nearbyHero) nearbyHero = null;
    }

    // Lo atiende el dueño de la bolsa: el primero que pide se la lleva, nadie más
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RequestLoot(PlayerRef requester)
    {
        if (Claimed) return;

        Claimed = true;
        PendingBagStore.Remove(recordId); // ya no hay nada que restaurar si el dueño cierra el juego
        RPC_LootGranted(requester);
        StartCoroutine(DespawnAfter(2f)); // un respiro para que llegue el aviso
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_LootGranted(PlayerRef requester)
    {
        if (Runner.LocalPlayer != requester) return;

        Player hero = GameManager.Instance != null ? GameManager.Instance.player : null;
        PlayerInventory inventory = hero != null ? hero.GetComponent<PlayerInventory>() : null;
        if (inventory == null)
        {
            Debug.LogError("LootBag: no hay inventario para recibir la bolsa.");
            return;
        }

        GiveTo(inventory);
    }

    private void GiveTo(PlayerInventory inventory)
    {
        byte[] data = new byte[PayloadLength];
        for (int i = 0; i < data.Length; i++) data[i] = Payload.Get(i);

        var items = new List<GearItem>();
        LootBagCodec.TryUnpack(data, items);

        foreach (GearItem item in items)
        {
            int quantity = Mathf.Max(item.quantity, 1);
            inventory.AddItemToInventory(item);

            // AddItemToInventory suma de uno en uno: se completa el resto del montón
            if (quantity > 1)
            {
                GearItem stored = inventory.inventory.Find(i => i != null && i.itemName == item.itemName && i.rarity == item.rarity);
                if (stored != null) stored.quantity += quantity - 1;
            }
        }

        if (Gold > 0) inventory.AddGold(Gold);
        inventory.InventoryUpdated?.Invoke();

        Debug.Log($"Player looted {items.Count} items and {Gold} gold.");
    }

    private IEnumerator DespawnAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        PendingBagStore.Remove(recordId); // se acabó su tiempo o ya la recogieron
        if (Object != null && Object.IsValid && Object.HasStateAuthority)
        {
            Runner.Despawn(Object);
        }
    }
}
