using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu de Tio Juancho (Talk / Shop) y su tienda. Se crea sola por codigo (no usa la escena).
/// Compra: pociones de vida y de mana. Venta: las piezas del set Brass.
/// Limite de venta: el servidor solo acepta que el oro suba hasta ~8000 de golpe (y 1700 por minuto),
/// asi que aqui se pagan como maximo 4000 oro cada 3 minutos en ventas, para no chocar nunca con ese limite.
/// </summary>
public class TioJuanchoShopPanel : MonoBehaviour
{
    static TioJuanchoShopPanel instance;

    // ---------------- PRECIOS ----------------
    static readonly string[] BuyNames = { "Small Health Potion", "Small Mana Potion" };
    static readonly string[] BuyInfo = { "restores 20 HP", "restores 20 Mana" };
    static readonly int[] BuyPrices = { 15, 20 };

    static readonly string[] SellNames = { "Brass Shield", "Brass Armor", "Brass Legs", "Brass Helmet", "Brass Ring", "Brass Amulet" };
    static readonly int[] SellPrices = { 30, 48, 80, 70, 140, 140 }; // ~40% de lo que cuestan nuevas

    const int SellBudget = 4000;     // oro maximo que paga por ventas...
    const float SellWindow = 180f;   // ...en esta ventana de segundos
    static readonly List<KeyValuePair<float, int>> sales = new List<KeyValuePair<float, int>>();

    // ---------------- UI ----------------
    static readonly Color Bg = new Color(0.08f, 0.09f, 0.13f, 0.97f);
    static readonly Color Card = new Color(0.16f, 0.18f, 0.25f, 1f);
    static readonly Color GoldColor = new Color(1f, 0.82f, 0.3f, 1f);

    GameObject menuRoot, shopRoot;
    RectTransform content;
    TextMeshProUGUI goldText;
    Action talkAction;
    bool changed;

    // ---------------- API ----------------
    /// <summary>Muestra el menu Talk / Shop. 'talk' es lo que se hace al elegir Talk.</summary>
    public static void ShowMenu(Action talk)
    {
        Ensure();
        instance.talkAction = talk;
        instance.shopRoot.SetActive(false);
        instance.menuRoot.SetActive(true);
    }

    public static void Open()
    {
        Ensure();
        instance.menuRoot.SetActive(false);
        instance.shopRoot.SetActive(true);
        instance.Rebuild();
    }

    static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("TioJuanchoShopPanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TioJuanchoShopPanel>();
        instance.Build();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && (menuRoot.activeSelf || shopRoot.activeSelf)) CloseAll();
    }

    void CloseAll()
    {
        menuRoot.SetActive(false);
        shopRoot.SetActive(false);
        if (changed)
        {
            changed = false;
            Transform hero = LocalHero.Get();
            Player p = hero != null ? hero.GetComponent<Player>() : null;
            if (p != null && p.Object != null && p.Object.Id.IsValid && p.HasStateAuthority) p.SaveNow();
        }
    }

    // ---------------- Inventario ----------------
    static PlayerInventory Inv()
    {
        Transform hero = LocalHero.Get();
        Player p = hero != null ? hero.GetComponent<Player>() : null;
        PlayerInventory inv = p != null ? p.GetComponent<PlayerInventory>() : null;
        if (inv == null && GameManager.Instance != null) inv = GameManager.Instance.GetPlayerInventory();
        return inv;
    }

    static int Available(PlayerInventory inv, string itemName)
    {
        if (inv == null || inv.inventory == null) return 0;
        int total = 0;
        foreach (GearItem g in inv.inventory)
            if (g != null && g.itemName == itemName) total += Mathf.Max(0, Mathf.Max(1, g.quantity) - (inv.IsEquipped(g) ? 1 : 0));
        return total;
    }

    static GearItem MakePotion(int index)
    {
        // Mismos valores que item_catalog en Supabase (si no coinciden, el servidor descarta el item)
        if (index == 0)
            return new GearItem("Small Health Potion", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 0, 0, 0, 0.1f, 20, 0, .01f, GearItem.ItemType.Consumable);
        return new GearItem("Small Mana Potion", GearItem.Rarity.Common, 0, 0, 0f, 0f, 0f, 0, 0, 0, 0, 0, 0, 0.1f, 0, 20, .01f, GearItem.ItemType.Consumable);
    }

    static int SellRoom()
    {
        float now = Time.unscaledTime;
        sales.RemoveAll(s => now - s.Key > SellWindow);
        int used = 0;
        foreach (KeyValuePair<float, int> s in sales) used += s.Value;
        return Mathf.Max(0, SellBudget - used);
    }

    // ---------------- Acciones ----------------
    void Buy(int index, int qty)
    {
        PlayerInventory inv = Inv();
        if (inv == null) return;
        int total = BuyPrices[index] * qty;
        if (inv.gold < total) { GameNotice.Show("Not enough gold.", NoticeType.Warning); return; }
        if (inv.IsCarryFull) { GameNotice.Show("Capacity full! You can't carry more.", NoticeType.Error); return; }

        inv.RemoveGold(total);
        for (int i = 0; i < qty; i++) inv.AddItemToInventory(MakePotion(index));
        changed = true;
        GameNotice.Show("Bought " + qty + " " + BuyNames[index] + (qty > 1 ? "s" : "") + " for " + total + " gold.", NoticeType.Success);
        Rebuild();
    }

    void Sell(int index, int qty)
    {
        PlayerInventory inv = Inv();
        if (inv == null) return;

        int room = SellRoom() / SellPrices[index];
        if (room <= 0)
        {
            GameNotice.Show("My pockets are empty right now. Come back in a few minutes.", NoticeType.Warning);
            return;
        }

        int want = Mathf.Min(qty, room);
        GearItem g = inv.GetGearItemByName(SellNames[index]);
        int sold = g != null ? inv.DropItem(g, want) : 0;
        if (sold <= 0) { GameNotice.Show("Equipped pieces can't be sold.", NoticeType.Warning); Rebuild(); return; }

        int gold = sold * SellPrices[index];
        inv.AddGold(gold);
        sales.Add(new KeyValuePair<float, int>(Time.unscaledTime, gold));
        changed = true;
        GameNotice.Show("Sold " + sold + " " + SellNames[index] + " for " + gold + " gold.", NoticeType.Success);
        if (sold < qty && want < qty) GameNotice.Show("I can't pay for everything right now. Come back in a few minutes.", NoticeType.Info);
        Rebuild();
    }

    // ---------------- Construccion de la UI ----------------
    void Build()
    {
        GameObject root = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // ----- Menu -----
        menuRoot = Panel(root.transform, "Menu", new Vector2(460, 380));
        MakeText(menuRoot.transform, "Title", "TIO JUANCHO", 36, GoldColor, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -50), new Vector2(0, 60), true);
        MakeText(menuRoot.transform, "Hi", "What can I do for you?", 24, Color.white, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -105), new Vector2(0, 40), true);
        MakeButton(menuRoot.transform, "Talk", "Talk", new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(300, 60), () => { Action t = talkAction; CloseAll(); if (t != null) t(); });
        MakeButton(menuRoot.transform, "Shop", "Shop", new Vector2(0.5f, 0.5f), new Vector2(0, -55), new Vector2(300, 60), () => Open());
        MakeButton(menuRoot.transform, "Leave", "Leave", new Vector2(0.5f, 0.5f), new Vector2(0, -130), new Vector2(300, 60), () => CloseAll());
        menuRoot.SetActive(false);

        // ----- Tienda -----
        shopRoot = Panel(root.transform, "Shop", new Vector2(780, 800));
        MakeText(shopRoot.transform, "Title", "TIO JUANCHO'S SHOP", 36, GoldColor, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -45), new Vector2(0, 60), true);
        goldText = MakeText(shopRoot.transform, "Gold", "", 24, Color.white, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -92), new Vector2(0, 40), true);
        MakeButton(shopRoot.transform, "Close", "X", new Vector2(1, 1), new Vector2(-40, -40), new Vector2(60, 60), () => CloseAll());

        GameObject scroll = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(RectMask2D));
        scroll.transform.SetParent(shopRoot.transform, false);
        RectTransform srt = (RectTransform)scroll.transform;
        srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
        srt.offsetMin = new Vector2(20, 20); srt.offsetMax = new Vector2(-20, -125);
        scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.15f);

        GameObject c = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        c.transform.SetParent(scroll.transform, false);
        content = (RectTransform)c.transform;
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        VerticalLayoutGroup vl = c.GetComponent<VerticalLayoutGroup>();
        vl.spacing = 10; vl.padding = new RectOffset(10, 10, 10, 10);
        vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        c.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect sr = scroll.GetComponent<ScrollRect>();
        sr.content = content; sr.horizontal = false; sr.scrollSensitivity = 30f;

        shopRoot.SetActive(false);
    }

    static GameObject Panel(Transform parent, string name, Vector2 size)
    {
        GameObject p = new GameObject(name, typeof(RectTransform), typeof(Image));
        p.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)p.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        p.GetComponent<Image>().color = Bg;
        p.AddComponent<Outline>().effectColor = GoldColor;
        return p;
    }

    void Rebuild()
    {
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

        PlayerInventory inv = Inv();
        goldText.text = "Your gold: " + (inv != null ? inv.gold : 0);

        Header("BUY");
        for (int i = 0; i < BuyNames.Length; i++)
        {
            int idx = i;
            Row(BuyNames[i] + "  (" + BuyInfo[i] + ")", BuyPrices[i] + " gold", "Buy", () => Buy(idx, 1), "Buy 5", () => Buy(idx, 5));
        }

        Header("SELL (Brass set)");
        bool any = false;
        for (int i = 0; i < SellNames.Length; i++)
        {
            int idx = i;
            int have = Available(inv, SellNames[i]);
            if (have <= 0) continue;
            any = true;
            Row(SellNames[i] + "  x" + have, SellPrices[i] + " gold each", "Sell", () => Sell(idx, 1), have > 1 ? "Sell all" : null, () => Sell(idx, have));
        }
        if (!any) Row("You have no Brass set pieces to sell. Equipped pieces can't be sold.", "", null, null, null, null);
    }

    void Header(string text)
    {
        TextMeshProUGUI t = MakeText(content, "H", text, 28, GoldColor, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
    }

    void Row(string label, string right, string b1, UnityEngine.Events.UnityAction a1, string b2, UnityEngine.Events.UnityAction a2)
    {
        GameObject row = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(content, false);
        row.GetComponent<Image>().color = Card;
        row.GetComponent<LayoutElement>().minHeight = 60;
        HorizontalLayoutGroup h = row.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(14, 14, 6, 6); h.spacing = 10; h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;

        TextMeshProUGUI l = MakeText(row.transform, "L", label, 22, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
        l.textWrappingMode = TextWrappingModes.Normal;
        l.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        if (!string.IsNullOrEmpty(right))
        {
            TextMeshProUGUI r = MakeText(row.transform, "R", right, 22, new Color(1f, 0.85f, 0.4f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            r.gameObject.AddComponent<LayoutElement>().preferredWidth = 130;
        }
        AddRowButton(row.transform, b1, a1);
        AddRowButton(row.transform, b2, a2);
    }

    static void AddRowButton(Transform row, string text, UnityEngine.Events.UnityAction action)
    {
        if (text == null) return;
        Button b = MakeButton(row, "B", text, Vector2.zero, Vector2.zero, new Vector2(110, 44), action);
        LayoutElement le = b.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = 110; le.preferredHeight = 44;
    }

    static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, Color color, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sd, bool center)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = sd;
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = color; t.raycastTarget = false;
        t.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        return t;
    }

    static Button MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(0.25f, 0.45f, 0.85f, 1f);
        go.GetComponent<Button>().onClick.AddListener(onClick);
        MakeText(go.transform, "T", text, 22, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
        return go.GetComponent<Button>();
    }
}
