using System.Collections;
using UnityEngine;
using System.Collections.Generic;

public class TioJuancho : MonoBehaviour
{
    // Tarea
    
    private bool zeroTaskCompleted;
    private bool firstTaskCompleted;
    private bool secondTaskCompleted;

    // Tienda
    private bool shopOpen;

    // Regalos
    private bool firstClick;
    private bool taskAssigned;

    // Productos de la tienda
    public Dictionary<GearItem, int> itemPrices;

    PlayerInventory playerInventory;

    private bool isClickable = true;

    // El QuestSystem del héroe de ESTE jugador (no el primer objeto "Player" de la escena)
    private QuestSystem LocalQuests()
    {
        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        QuestSystem q = p != null ? p.GetComponent<QuestSystem>() : null;
        return q != null ? q : GameObject.FindGameObjectWithTag("Player").GetComponent<QuestSystem>();
    }

    private void Start()
    {
        // Inicializar variables de tarea
        zeroTaskCompleted = false;
        firstTaskCompleted = false;
        secondTaskCompleted = false;

        // Inicializar variable de tienda
        shopOpen = false;

        // Inicializar variable de regalos
        firstClick = true;
        taskAssigned = false;
        itemPrices = new Dictionary<GearItem, int>()
            {
                { new GearItem("Small Health Potion", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 0, 0, 0, 0.1f, 20, 0, .01f, GearItem.ItemType.Consumable), 15 },
                { new GearItem("Small Mana Potion", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 0, 0, 0, 0.1f, 0, 20, .01f, GearItem.ItemType.Consumable), 20 },
                { new GearItem("Small Dagger", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 2, 0, 0, 0, 0, 0, 6f, 0, 0, 0f, GearItem.ItemType.Weapon), 50 },
                { new GearItem("Brass Shield", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 2, 0, 0, 32f, 0, 0, 0f, GearItem.ItemType.Shield), 75 },
                { new GearItem("Brass Armor", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 2, 0, 0, 99f, 0, 0, 0f, GearItem.ItemType.Armor), 120 },
                { new GearItem("Brass Legs", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 2, 0, 0, 45f, 0, 0, 0f, GearItem.ItemType.Legs), 200 },
                { new GearItem("Brass Helmet", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 2, 0, 0, 16f, 0, 0, 0f, GearItem.ItemType.Helmet), 175 },
                { new GearItem("Brass Ring", GearItem.Rarity.Common, 0, 0, 0f, .05f, .05f, 0, 0, 0, 0, 0, 0, 0.1f, 0, 0, 0f, GearItem.ItemType.Ring), 350 },
                { new GearItem("Brass Amulet", GearItem.Rarity.Common, 10, 20, 0f, 0f, 0f, 0, 0, 0, 0, 0, 0, 5f, 0, 0, 0f, GearItem.ItemType.Amulet), 350 }
            };
    }

    private void OnMouseDown()
{
    if (gameObject.name == "Tio Juancho (NPC)")
    {
        Debug.Log("NPC clicked!");

        // Verificar si se ha asignado la tarea y si el jugador ha completado el primer diálogo
        if (!taskAssigned && !firstClick)
        {
            // Obtener el componente "QuestSystem" del GameObject del jugador
            QuestSystem questSystem = LocalQuests();
            if (questSystem != null)
            {
                AssignFirstTask(); // Agregar la primera misión al QuestSystem
            }
            else
            {
                Debug.LogError("QuestSystem component not found.");
            }

            taskAssigned = true;
        }
        else
        {
            StartDialog();
        }
    }
}

    // Comida que Tio Juancho pide en la primera mision (se la queda)
    private static readonly string[] FoodNames = { "Chicken Leg", "Pork Ham", "Bacon", "Honey-Infused Bacon" };
    private static readonly int[] FoodAmounts = { 20, 12, 6, 2 };

    private bool claiming;

    // Pide el cobro al servidor; solo si responde bien se aplica el resultado
    private IEnumerator ClaimThen(string questId, System.Action<QuestClaimApi.Result> onOk)
    {
        if (claiming) yield break;
        claiming = true;
        QuestClaimApi.Result res = null; string code = "error";
        yield return QuestClaimApi.Claim(questId, (ok, c, r) => { code = c; if (ok) res = r; });
        claiming = false;

        if (res == null) { ChatSystem.Npc("Tio Juancho", QuestClaimApi.Message(code)); yield break; }
        onOk(res);
    }

    private void StartSecondTask()
    {
        QuestSystem questSystem = LocalQuests();
        if (questSystem == null) { Debug.LogError("QuestSystem component not found."); return; }

        if (!QuestItems.HasAll(FoodNames, FoodAmounts))
        {
            ChatSystem.Npc("Tio Juancho", "My pantry is still not full! I still need: " + QuestItems.Missing(FoodNames, FoodAmounts) + ".");
            return;
        }

        StartCoroutine(ClaimThen("tio1", res =>
        {
            if (!res.already)
            {
                QuestItems.Take(FoodNames, FoodAmounts);
                ChatSystem.Info("You gave Tio Juancho: 20 Chicken Leg, 12 Pork Ham, 6 Bacon, 2 Honey-Infused Bacon.");
            }
            ChatSystem.Npc("Tio Juancho", "Well done! Now you have a new task. Defeat my brother 'Tio Juanete' to earn a reward.");
            QuestClaimApi.Apply(res);
            questSystem.AddSecondQuest();
            questSystem.SaveProgress();
        }));
    }

    public void BossDefeated()
    {
        QuestSystem questSystem = LocalQuests();
        // Verificar si se ha completado la segunda tarea
        if (!secondTaskCompleted && questSystem.secondQuestKillFinished && !questSystem.secondQuestTurnedIn)
        {
            StartCoroutine(ClaimThen("tio2", res =>
            {
                secondTaskCompleted = true;
                questSystem.secondQuestTurnedIn = true; // se guarda: la recompensa no se repite
                QuestClaimApi.Apply(res);               // la decide el servidor (750 XP + 1000 gold + Old Pendant)
                questSystem.SaveProgress();
                ChatSystem.Info("Congratulations! You have completed all tasks.");
            }));
        }
    }

    public void Update() {
        if(TypingGate.KeyDown(KeyCode.R)) {
         OpenShop();
        }
        
    }
    // Lógica de la tienda
    public void OpenShop()
    {
        
        // Abrir o cerrar la tienda según su estado actual
        shopOpen = !shopOpen;

        if (shopOpen)
        {   
            // Mostrar los productos disponibles en la tienda
            Debug.Log("Welcome to my shop! Here are my products:");

            if (itemPrices != null && itemPrices.Count > 0) // Verificar si el diccionario no es nulo y contiene elementos
            {
                foreach (KeyValuePair<GearItem, int> item in itemPrices)
                {
                    GearItem gearItem = item.Key;
                    int itemPrice = item.Value;

                    Debug.Log(gearItem.itemName + " (" + itemPrice + " Gold)");
                }
            }
            else
            {
                Debug.Log("No items available in the shop.");
            }
        }
        else
        {
            // Cerrar la tienda
            Debug.Log("Thanks for your visit! Come back soon.");
        }
    }

    public void BuyItem(GearItem gearItem)
    {
        // Verificar si la tienda está abierta
        if (!shopOpen)
        {
            Debug.Log("The shop is currently closed.");
            return;
        }

        // Verificar si el jugador tiene suficiente dinero para comprar el objeto
        if (CanAfford(gearItem))
        {
            // Reducir el dinero del jugador y agregar el objeto al inventario
            ReduceMoney(GetItemPrice(gearItem));
            playerInventory = FindObjectOfType<PlayerInventory>();
            playerInventory.inventory.Add(gearItem);
            Debug.Log("Purchase successful!");
        }
        else
        {
            Debug.Log("You can't buy that item.");
        }
    }

    public bool CanAfford(GearItem gearItem)
    {
        int itemPrice = GetItemPrice(gearItem);

        PlayerInventory playerInventory = FindObjectOfType<PlayerInventory>();

        if (playerInventory != null)
        {
            return playerInventory.GetGoldAmount() >= itemPrice;
        }
        else
        {
            Debug.LogError("PlayerInventory component not found.");
            return false;
        }
    }

    private void ReduceMoney(int amount)
    {
        PlayerInventory playerInventory = FindObjectOfType<PlayerInventory>();

        if (playerInventory != null)
        {
            playerInventory.RemoveGold(amount);
        }
        else
        {
            Debug.LogError("PlayerInventory component not found.");
        }
    }

    private void AddItemToInventory(GearItem gearItem)
    {
        GameManager gameManager = FindObjectOfType<GameManager>();

        if (gameManager != null)
        {
            PlayerInventory playerInventory = gameManager.GetPlayerInventory();

            if (playerInventory != null)
            {
                playerInventory.AddItemToInventory(gearItem);
            }
            else
            {
                Debug.LogError("PlayerInventory component not found.");
            }
        }
        else
        {
            Debug.LogError("GameManager component not found.");
        }
    }

    private int GetItemPrice(GearItem gearItem)
    {
        if (itemPrices.ContainsKey(gearItem))
        {
            return itemPrices[gearItem];
        }

        return 0;
    }

    public void StartDialog()
    {
        QuestSystem questSystem = LocalQuests();
        if (firstClick && isClickable && !questSystem.zeroQuestFinished)
        {
            ChatSystem.Npc("Tio Juancho", "Hey there, adventurer! Welcome to my humble tavern. Looking for a drink or a quest, perhaps? Well, you're in luck! I have a special gift for you, just because you caught my attention. Take a look at what I've got:");

            GiveGift();
            firstClick = false;
            zeroTaskCompleted = true;
            questSystem.zeroQuestFinished = true;
        }
        else
        {
            ChatSystem.Npc("Tio Juancho", "Oh, it's you again!");
            if (!taskAssigned && !questSystem.firstQuestActive)
            {
                AssignFirstTask();
                taskAssigned = true;
            }
            else if (!secondTaskCompleted && !questSystem.secondQuestActive && questSystem.firstQuestKillFinished && QuestItems.HasAll(FoodNames, FoodAmounts))
            {
                StartSecondTask();
            }
            else if (questSystem.secondQuestKillFinished && !secondTaskCompleted && !questSystem.secondQuestTurnedIn)
            {
                BossDefeated();
            }
            else
            {
                ChatSystem.Npc("Tio Juancho", "Sorry, but I'm all out of tasks for now. Come back later!");
            }
        }
    }

    private void AssignFirstTask()
    {
        ChatSystem.Npc("Tio Juancho", "I have a task for you, adventurer. Help me defeat the monsters that have been causing trouble around here. I need you to defeat 12 Yitopos, 8 Yotepos, 10 Ranitomas, and 6 Ranotemas. Once you complete this task, come back to me for a reward.");
        
        QuestSystem questSystem = LocalQuests();
        if (questSystem != null)
        {
            questSystem.AddFirstQuest();
        }
        else
        {
            Debug.LogError("QuestSystem component not found.");
        }
    }

    private void GiveGift()
    {
        GetLoot();
        ChatSystem.Info("You received: Wooden Stick");
        ChatSystem.Info("You received: Wooden Shield");
        ChatSystem.Info("You received: Leather Boots");
        ChatSystem.Info("You received: Leather Armor");
        ChatSystem.Info("You received: Leather Legs");
        ChatSystem.Info("You received: Leather Helmet");
        ChatSystem.Info("You received: Wooden Ring");
        ChatSystem.Info("You received: 12 Small Health Potions");
        ChatSystem.Info("You received: 8 Small Mana Potions");
    }

    private void GiveOldPendant()
    {
        ChatSystem.Info("You received: Old Pendant");
        GearItem gearItem = GearItemManager.Instance.GetGearItemByName("Old Pendant");
        
        if (gearItem != null)
        {
            PlayerInventory inv = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            if (inv == null) inv = FindObjectOfType<PlayerInventory>();
            if (inv != null) inv.AddItemToInventory(gearItem);
        }
        else
        {
            Debug.LogError("El objeto GearItem 'Old Pendant' no se encontró en el GearItemManager.");
        }
    }

    private void GetLoot()
    {
        Debug.Log("Metodo GetLoot() llamado exitosamente.");
            LootSystem lootSystem = GetComponent<LootSystem>();
            if (lootSystem != null)
            {
                lootSystem.OnMonsterDeath();
                isClickable = false;
                return;
            }
        Debug.Log("Obtén loot del objeto");
    }
}