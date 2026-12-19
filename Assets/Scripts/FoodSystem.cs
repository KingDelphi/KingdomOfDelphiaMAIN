using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class FoodSystem : MonoBehaviour
{
    private bool isEating = false;
    private int eatingCount = 0; // comidas activas a la vez
    private static Color foodNormalColor;
    private static bool foodNormalSaved;
    private PlayerInventory inventory;
    private Player player;

    // Start is called before the first frame update
    void Start()
    {
        inventory = GetComponent<PlayerInventory>();
        player = GetComponent<Player>();
    }

    // Update is called once per frame
    void Update()
    {
        // Consumir comida al presionar la tecla "F"
        if (TypingGate.KeyDown(KeyCode.F))
        {
            ConsumeFood();
        }
    }

    public void ConsumeFood()
    {
        GearItem chickenLeg = inventory.GetGearItemByName("Chicken Leg");
        GearItem porkHam = inventory.GetGearItemByName("Pork Ham");
        GearItem bacon = inventory.GetGearItemByName("Bacon");
        GearItem honeyInfusedBacon = inventory.GetGearItemByName("Honey-Infused Bacon");

        if (chickenLeg != null && inventory.HasItem(chickenLeg))
        {
            StartCoroutine(ConsumeFoodCoroutine(chickenLeg, 12, 1, 1));
        }
        else if (porkHam != null && inventory.HasItem(porkHam))
        {
            StartCoroutine(ConsumeFoodCoroutine(porkHam, 36, 1, 1));
        }
        else if (bacon != null && inventory.HasItem(bacon))
        {
            StartCoroutine(ConsumeFoodCoroutine(bacon, 12, 2, 2));
        }
        else if (honeyInfusedBacon != null && inventory.HasItem(honeyInfusedBacon))
        {
            StartCoroutine(ConsumeFoodCoroutine(honeyInfusedBacon, 36, 2, 2));
        }
        else
        {
            Debug.Log("You don't have any Food");
        }
    }

    private IEnumerator ConsumeFoodCoroutine(GearItem foodItem, int durationSeconds, int healAmount, int healManaAmount)
    {
        isEating = true;
        eatingCount++;
        PaintFoodButton();

        inventory.UseItem(foodItem);
        Debug.Log("You have consumed " + foodItem.itemName + ". You will heal " + healAmount + " HP and " + healManaAmount + " Mana every second for " + durationSeconds + ".");

        for (int i = 0; i < durationSeconds; i++)
        {
            player.Heal(healAmount);
            player.HealMana(healManaAmount);
            yield return new WaitForSeconds(1f);
        }

        eatingCount = Mathf.Max(0, eatingCount - 1);
        isEating = eatingCount > 0;
        PaintFoodButton();
        Debug.Log(foodItem.itemName + " has finished. You are hungry!");
    }

    // Si el heroe se desactiva (cambio de heroe o de mapa) la comida se corta: el boton vuelve a su color
    void OnDisable()
    {
        if (eatingCount > 0)
        {
            eatingCount = 0;
            isEating = false;
            PaintFoodButton();
        }
    }

    // Boton de comida: verde mientras el heroe local come, y vuelve a su color normal al terminar
    void PaintFoodButton()
    {
        if (player == null || LocalHero.Get() != player.transform) return;

        FoodButton fb = FindFirstObjectByType<FoodButton>(FindObjectsInactive.Include);
        if (fb == null) return;
        Image img = fb.GetComponent<Image>();
        if (img == null) img = fb.GetComponentInChildren<Image>(true);
        if (img == null) return;

        if (!foodNormalSaved && !isEating) { foodNormalColor = img.color; foodNormalSaved = true; }
        if (isEating)
        {
            if (!foodNormalSaved) { foodNormalColor = img.color; foodNormalSaved = true; }
            img.color = new Color(0.35f, 0.85f, 0.4f, img.color.a);
        }
        else if (foodNormalSaved) img.color = foodNormalColor;
    }
}