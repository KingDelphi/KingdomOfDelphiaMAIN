using System.Collections.Generic;
using UnityEngine;
using TMPro;

// La tienda ya NO se abre con la tecla H (abria una pantalla gris rota y chocaba con el chat).
// Queda desactivada hasta que se rehaga: Open() y Close() estan listos para llamarlos desde un NPC.
public class ShopSystem : MonoBehaviour
{
    public Dictionary<GearItem, int> currentShop;
    public GameObject shopSlot, shopCanvas;

    void Start()
    {
        // Por si quedo abierta en la escena
        if (shopCanvas != null) shopCanvas.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && shopCanvas != null && shopCanvas.activeInHierarchy)
            shopCanvas.SetActive(false);
    }

    public void Close()
    {
        if (shopCanvas != null) shopCanvas.SetActive(false);
    }

    public void Open()
    {
        if (shopCanvas == null || shopSlot == null) return;
        TioJuancho juancho = FindObjectOfType<TioJuancho>();
        if (juancho == null || juancho.itemPrices == null) return;

        currentShop = juancho.itemPrices;
        shopCanvas.SetActive(true);
        UpdateShop();
    }

    public void UpdateShop()
    {
        if (shopCanvas == null || shopSlot == null || currentShop == null) return;

        for (int i = shopCanvas.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = shopCanvas.transform.GetChild(i);
            if (child.gameObject.name != "Background") Destroy(child.gameObject);
        }

        foreach (KeyValuePair<GearItem, int> item in currentShop)
        {
            GameObject obj = Instantiate(shopSlot, shopCanvas.transform);
            Transform nameT = obj.transform.Find("ItemName");
            if (nameT != null)
            {
                TMP_Text itemName = nameT.GetComponent<TMP_Text>();
                if (itemName != null) itemName.text = item.Key.itemName + " x" + item.Key.quantity + " (Price:" + item.Value + ")";
            }
            ShopButton button = obj.GetComponent<ShopButton>();
            if (button != null)
            {
                button.itemToPurchase = item.Key;
                button.price = item.Value;
            }
        }
    }
}
