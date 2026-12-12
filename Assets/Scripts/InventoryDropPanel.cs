using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Ventana para tirar items (hacerlos desaparecer y liberar peso). Se abre/cierra con la tecla B.
/// Se crea sola por codigo: no hay que agregarla a ninguna escena ni objeto.
/// Lo que esta equipado no se puede tirar (primero hay que quitarlo en el menu de equipo).
/// "Drop all" pide confirmar con un segundo clic.
/// </summary>
public class InventoryDropPanel : MonoBehaviour
{
    public const KeyCode ToggleKey = KeyCode.B;

    private GameObject panel;
    private RectTransform content;
    private TextMeshProUGUI header;
    private PlayerInventory inventory;
    private bool open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindObjectOfType<InventoryDropPanel>() != null) return;
        var go = new GameObject("InventoryDropPanel");
        DontDestroyOnLoad(go);
        go.AddComponent<InventoryDropPanel>();
    }

    private void Update()
    {
        if (!TypingGate.KeyDown(ToggleKey)) return;

        // No abrir mientras se escribe en un campo de texto
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
            EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null) return;

        if (open) Close(); else Open();
    }

    private PlayerInventory FindInventory()
    {
        PlayerInventory inv = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
        return inv != null ? inv : FindObjectOfType<PlayerInventory>();
    }

    private void Open()
    {
        inventory = FindInventory();
        if (inventory == null) return;

        Build();
        open = true;
        panel.SetActive(true);
        inventory.InventoryUpdated += Refresh;
        Refresh();
    }

    private void Close()
    {
        open = false;
        if (inventory != null) inventory.InventoryUpdated -= Refresh;
        if (panel != null) panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.InventoryUpdated -= Refresh;
    }

    private void Refresh()
    {
        if (!open || inventory == null || content == null)
        {
            if (open && inventory == null) Close();
            return;
        }

        CarryInfo carry = inventory.Carry;
        header.text = "Backpack - Capacity " + Mathf.CeilToInt(carry.load) + " / " + Mathf.CeilToInt(carry.capacity) + "   (B to close)";

        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

        foreach (GearItem item in new List<GearItem>(inventory.inventory))
        {
            if (item == null) continue;
            int qty = Mathf.Max(1, item.quantity);
            int droppable = qty - (inventory.IsEquipped(item) ? 1 : 0);
            AddRow(item, qty, droppable);
        }
    }

    private void AddRow(GearItem item, int qty, int droppable)
    {
        var row = new GameObject("Row", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
        row.transform.SetParent(content, false);
        row.GetComponent<LayoutElement>().preferredHeight = 52f;
        row.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.06f);

        string weightText = item.weight > 0f ? "  (" + (item.weight * qty).ToString("0.#") + " kg)" : "";
        string equipped = droppable < qty ? "  [equipped]" : "";
        MakeText(row.transform, item.itemName + " x" + qty + weightText + equipped,
                 new Vector2(0f, 0f), new Vector2(0.62f, 1f), 22, TextAlignmentOptions.Left, new Vector2(12f, 0f));

        if (droppable <= 0) return;

        GearItem captured = item;
        MakeButton(row.transform, "Drop 1", new Vector2(0.64f, 0.1f), new Vector2(0.80f, 0.9f),
                   new Color(0.35f, 0.35f, 0.4f, 1f), null, () => inventory.DropItem(captured, 1));
        MakeButton(row.transform, "Drop all", new Vector2(0.82f, 0.1f), new Vector2(0.99f, 0.9f),
                   new Color(0.6f, 0.2f, 0.2f, 1f), "Sure?", () => inventory.DropItem(captured, int.MaxValue));
    }

    private void Build()
    {
        if (panel != null) return;

        var canvasObject = new GameObject("InventoryDropCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasObject.transform, false);
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(760f, 760f);
        panel.GetComponent<Image>().color = new Color(0.07f, 0.07f, 0.09f, 0.97f);

        header = MakeText(panel.transform, "Backpack", new Vector2(0f, 0.92f), new Vector2(1f, 1f), 26, TextAlignmentOptions.Center, Vector2.zero);

        var scroll = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(RectMask2D));
        scroll.transform.SetParent(panel.transform, false);
        RectTransform scrollRect = scroll.GetComponent<RectTransform>();
        scrollRect.anchorMin = new Vector2(0.02f, 0.03f);
        scrollRect.anchorMax = new Vector2(0.98f, 0.91f);
        scrollRect.offsetMin = scrollRect.offsetMax = Vector2.zero;
        scroll.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);

        var contentObject = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentObject.transform.SetParent(scroll.transform, false);
        content = contentObject.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect sr = scroll.GetComponent<ScrollRect>();
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 30f;

        panel.SetActive(false);
    }

    private static TextMeshProUGUI MakeText(Transform parent, string text, Vector2 anchorMin, Vector2 anchorMax,
                                            float size, TextAlignmentOptions align, Vector2 padding)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = new Vector2(padding.x, 0f);
        rect.offsetMax = Vector2.zero;
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    // confirmText != null: el primer clic pide confirmar ("Sure?"), el segundo ejecuta
    private static void MakeButton(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax,
                                   Color color, string confirmText, UnityEngine.Events.UnityAction action)
    {
        var go = new GameObject(label + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = color;

        TextMeshProUGUI text = MakeText(go.transform, label, Vector2.zero, Vector2.one, 20, TextAlignmentOptions.Center, Vector2.zero);

        bool armed = false;
        go.GetComponent<Button>().onClick.AddListener(() =>
        {
            if (confirmText != null && !armed)
            {
                armed = true;
                text.text = confirmText;
                return;
            }
            action();
        });
    }
}
