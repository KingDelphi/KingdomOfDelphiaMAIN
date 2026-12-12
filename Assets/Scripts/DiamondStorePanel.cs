using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tienda de diamantes (panel creado por codigo, sin escena): Life Scroll + 3 mochilas de paga.
/// Comprar dice "Coming soon" hasta que exista el procesador de pagos.
/// Las mochilas compradas se equipan aqui (Equip) en el heroe activo.
/// </summary>
public class DiamondStorePanel : MonoBehaviour
{
    static DiamondStorePanel instance;

    GameObject panel;
    RectTransform content;
    TextMeshProUGUI status;
    int scrollBalance; string scrollExpiry = ""; bool scrollOk;
    List<string> owned = new List<string>(); bool ownedOk;
    bool storeClosed; // true = la tienda se muestra completa pero no se puede pagar (beta)

    static readonly Color Bg = new Color(0.08f, 0.09f, 0.13f, 0.97f);
    static readonly Color Card = new Color(0.16f, 0.18f, 0.25f, 1f);
    static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);

    public static void Toggle()
    {
        if (instance == null)
        {
            var go = new GameObject("DiamondStorePanel");
            instance = go.AddComponent<DiamondStorePanel>();
            DontDestroyOnLoad(go);
            instance.Build();
        }
        bool show = !instance.panel.activeSelf;
        instance.panel.SetActive(show);
        if (show) instance.StartCoroutine(instance.Refresh());
    }

    void Build()
    {
        var root = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root.transform, false);
        var prt = (RectTransform)panel.transform;
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(760, 820);
        panel.GetComponent<Image>().color = Bg;
        panel.AddComponent<Outline>().effectColor = Gold;

        MakeText(panel.transform, "Title", "DIAMOND STORE", 38, Gold, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -50), new Vector2(0, 70), true);
        status = MakeText(panel.transform, "Status", "", 22, Color.white, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -100), new Vector2(0, 40), true);
        MakeButton(panel.transform, "Close", "X", new Vector2(1, 1), new Vector2(-40, -40), new Vector2(60, 60), () => panel.SetActive(false));

        var scroll = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(Image), typeof(RectMask2D));
        scroll.transform.SetParent(panel.transform, false);
        var srt = (RectTransform)scroll.transform;
        srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
        srt.offsetMin = new Vector2(20, 20); srt.offsetMax = new Vector2(-20, -130);
        scroll.GetComponent<Image>().color = new Color(0, 0, 0, 0.15f);

        var c = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        c.transform.SetParent(scroll.transform, false);
        content = (RectTransform)c.transform;
        content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var vl = c.GetComponent<VerticalLayoutGroup>();
        vl.spacing = 12; vl.padding = new RectOffset(10, 10, 10, 10);
        vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
        c.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var sr = scroll.GetComponent<ScrollRect>();
        sr.content = content; sr.horizontal = false; sr.scrollSensitivity = 30f;

        panel.SetActive(false);
    }

    IEnumerator Refresh()
    {
        status.text = "Loading...";
        bool a = false, b = false, c2 = false;
        StartCoroutine(LifeScrollApi.GetInfo((ok, bal, exp) => { scrollOk = ok; scrollBalance = bal; scrollExpiry = exp; a = true; }));
        StartCoroutine(BackpackApi.GetOwned((ok, list) => { ownedOk = ok; owned = list; b = true; AccountBackpack.SetOwned(list); }));
        StartCoroutine(StoreStatusApi.IsOpen(open => { storeClosed = !open; c2 = true; }));
        while (!(a && b && c2)) yield return null;
        status.text = (scrollOk && ownedOk) ? "" : "Could not reach the server. Showing what is available.";
        status.color = new Color(1f, 0.6f, 0.4f);
        Rebuild();
    }

    void Rebuild()
    {
        for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

        if (storeClosed)
        {
            Row("This game is in beta and sales are not available yet. Everything shown here is the final store; purchases will open soon.", "", null, null);
        }

        Header("LIFE SCROLL");
        string have = scrollOk ? "You have " + scrollBalance + (scrollBalance == 1 ? " scroll" : " scrolls") : "Scrolls: unavailable";
        if (scrollOk && scrollBalance > 0 && scrollExpiry.Length > 0) have += "  (next expires " + scrollExpiry + ")";
        Row("Revives a fallen hero with no extra penalty. Cost: 1 scroll (weakest heroes) up to 10 (strongest).", have, null, null);
        Row("1 Life Scroll", "", "$0.99", () => Buy("scroll_1"));
        Row("3 Life Scrolls", "", "$2.49", () => Buy("scroll_3"));
        Row("5 Life Scrolls", "", "$3.99", () => Buy("scroll_5"));
        Row("10 Life Scrolls", "", "$6.99", () => Buy("scroll_10"));
        Row("20 Life Scrolls", "", "$12.99", () => Buy("scroll_20"));
        Row("Limit 20 per month. Scrolls expire 30 days after delivery. Stronger heroes cost more scrolls to revive (1 to 10).", "", null, null);

        Header("BACKPACKS (account-wide)");
        Row("Every hero starts with the basic backpack. Equip a paid one here.", "", null, null);
        Player pl = ActivePlayer();
        foreach (var d in BackpackApi.Catalog)
        {
            BackpackApi.Def def = d;
            string name = def.name + "  (+" + def.bonus + " Capacity)";
            if (owned.Contains(def.name))
            {
                bool equipped = pl != null && pl.gear != null && pl.gear.holder != null && pl.gear.holder.itemName == def.name;
                if (equipped) Row(name, "Equipped", null, null);
                else Row(name, "", "Equip", () => Equip(def));
            }
            else Row(name, "", def.price, () => Buy(def.key));
        }

        Header("ACCOUNT");
        Row("Permanently delete your account and all its data.", "", "Delete...", () => OpenDelete());
    }

    // ---------------- Borrar cuenta ----------------
    GameObject deleteBox; TMP_InputField delWord, delPass; TextMeshProUGUI delMsg; bool deleting;

    void OpenDelete()
    {
        if (deleteBox == null)
        {
            deleteBox = new GameObject("DeleteBox", typeof(RectTransform), typeof(Image));
            deleteBox.transform.SetParent(panel.transform, false);
            var rt = (RectTransform)deleteBox.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            deleteBox.GetComponent<Image>().color = new Color(0.12f, 0.05f, 0.05f, 0.99f);
            MakeText(deleteBox.transform, "T", "DELETE ACCOUNT", 36, new Color(1f, 0.4f, 0.4f), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -90), new Vector2(0, 60), true);
            MakeText(deleteBox.transform, "W", "This permanently deletes your account, heroes, gold, items and Life Scrolls. It cannot be undone and purchases are not refunded.\nType DELETE and your password to confirm.", 22, Color.white, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -200), new Vector2(-60, 160), true);
            delWord = MakeInput(deleteBox.transform, "Type DELETE", new Vector2(0, 60), false);
            delPass = MakeInput(deleteBox.transform, "Password", new Vector2(0, -20), true);
            delMsg = MakeText(deleteBox.transform, "M", "", 22, new Color(1f, 0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(600, 50), true);
            MakeButton(deleteBox.transform, "Cancel", "Cancel", new Vector2(0.5f, 0.5f), new Vector2(-130, -170), new Vector2(220, 56), () => deleteBox.SetActive(false));
            var del = MakeButton(deleteBox.transform, "Confirm", "Delete forever", new Vector2(0.5f, 0.5f), new Vector2(130, -170), new Vector2(220, 56), () => StartCoroutine(DoDelete()));
            del.GetComponent<Image>().color = new Color(0.75f, 0.15f, 0.15f);
        }
        delWord.text = ""; delPass.text = ""; delMsg.text = "";
        deleteBox.SetActive(true);
    }

    IEnumerator DoDelete()
    {
        if (deleting) yield break;
        if (delWord.text.Trim() != "DELETE") { delMsg.text = "Type DELETE exactly (capital letters)."; yield break; }
        deleting = true; delMsg.text = "Deleting...";
        bool ok = false; string err = "";
        yield return AccountApi.DeleteMyAccount(delPass.text, (o, e) => { ok = o; err = e; });
        deleting = false;
        if (!ok) { delMsg.text = err; yield break; }
        PlayerPrefs.DeleteAll(); PlayerPrefs.Save();
        panel.SetActive(false);
        ReturnToLogin.Go();
    }

    static TMP_InputField MakeInput(Transform parent, string placeholder, Vector2 pos, bool password)
    {
        var go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(520, 56);
        go.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.25f);
        var vp = new GameObject("Text", typeof(RectTransform)); vp.transform.SetParent(go.transform, false);
        var vrt = (RectTransform)vp.transform; vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = new Vector2(12, 4); vrt.offsetMax = new Vector2(-12, -4);
        var txt = MakeText(vp.transform, "T", "", 24, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
        var ph = MakeText(vp.transform, "P", placeholder, 24, new Color(1, 1, 1, 0.4f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
        var f = go.GetComponent<TMP_InputField>();
        f.textViewport = vrt; f.textComponent = txt; f.placeholder = ph;
        if (password) f.contentType = TMP_InputField.ContentType.Password;
        return f;
    }

    static Player ActivePlayer()
    {
        return GameManager.Instance != null ? GameManager.Instance.player : null;
    }

    void Equip(BackpackApi.Def def)
    {
        Player pl = ActivePlayer();
        PlayerInventory inv = pl != null ? pl.GetComponent<PlayerInventory>() : null;
        if (inv == null || inv.inventory == null)
        {
            GameNotice.Show("Enter the game with a hero to equip a backpack.", NoticeType.Warning);
            return;
        }
        AccountBackpack.Choose(def.name); // se pone en TODOS los heroes de la cuenta
        AccountBackpack.EquipNow(pl, inv, def.name);
        GameNotice.Show(def.name + " equipped on all your heroes.", NoticeType.Success);
        Rebuild();
    }

    bool buying;

    void Buy(string product)
    {
        if (buying) return;
        if (storeClosed)
        {
            status.color = new Color(1f, 0.6f, 0.4f);
            status.text = "This game is in beta and sales are not available yet.";
            return;
        }
        StartCoroutine(BuyRoutine(product));
    }

    IEnumerator BuyRoutine(string product)
    {
        buying = true;
        status.color = Color.white; status.text = "Opening payment page...";
        bool ok = false; string msg = "";
        yield return PaymentApi.Buy(product, (o, m) => { ok = o; msg = m; });
        if (!ok) { status.color = new Color(1f, 0.6f, 0.4f); status.text = msg; buying = false; yield break; }

        // El pago se hace en el navegador. Aqui se espera el aviso (hasta 3 minutos) y se actualiza solo.
        int startScrolls = scrollBalance, startOwned = owned.Count;
        status.text = "Waiting for your payment... (finish it in your browser)";
        float until = Time.realtimeSinceStartup + 180f;
        while (Time.realtimeSinceStartup < until && panel.activeSelf)
        {
            yield return new WaitForSecondsRealtime(4f);
            bool a = false, b = false;
            StartCoroutine(LifeScrollApi.GetInfo((o, bal, exp) => { if (o) { scrollOk = true; scrollBalance = bal; scrollExpiry = exp; } a = true; }));
            StartCoroutine(BackpackApi.GetOwned((o, list) => { if (o) { ownedOk = true; owned = list; AccountBackpack.SetOwned(list); } b = true; }));
            while (!(a && b)) yield return null;
            if (scrollBalance != startScrolls || owned.Count != startOwned)
            {
                status.color = new Color(0.5f, 1f, 0.6f); status.text = "Purchase received. Thank you!";
                GameNotice.Show("Purchase received. Thank you!", NoticeType.Success);
                Rebuild();
                buying = false;
                yield break;
            }
        }
        status.text = panel.activeSelf ? "Still waiting. If you paid, close and reopen the store in a minute." : "";
        buying = false;
    }

    // ---------------- UI helpers ----------------
    void Header(string text)
    {
        var t = MakeText(content, "H", text, 28, Gold, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
        t.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
    }

    void Row(string label, string right, string buttonText, UnityEngine.Events.UnityAction onClick)
    {
        var row = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(content, false);
        row.GetComponent<Image>().color = Card;
        row.GetComponent<LayoutElement>().minHeight = 56;
        var h = row.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(14, 14, 6, 6); h.spacing = 10; h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;

        var l = MakeText(row.transform, "L", label, 22, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
        l.textWrappingMode = TextWrappingModes.Normal;
        l.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        if (!string.IsNullOrEmpty(right))
        {
            var r = MakeText(row.transform, "R", right, 22, new Color(0.5f, 1f, 0.6f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            r.gameObject.AddComponent<LayoutElement>().preferredWidth = 150;
        }
        if (buttonText != null)
        {
            var b = MakeButton(row.transform, "B", buttonText, Vector2.zero, Vector2.zero, new Vector2(130, 44), onClick);
            var le = b.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = 130; le.preferredHeight = 44;
        }
    }

    static TextMeshProUGUI MakeText(Transform parent, string name, string text, float size, Color color, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sd, bool center)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = sd;
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = color; t.raycastTarget = false;
        t.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft;
        return t;
    }

    static Button MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
        go.GetComponent<Image>().color = new Color(0.25f, 0.45f, 0.85f, 1f);
        go.GetComponent<Button>().onClick.AddListener(onClick);
        var t = MakeText(go.transform, "T", text, 22, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
        return go.GetComponent<Button>();
    }
}
