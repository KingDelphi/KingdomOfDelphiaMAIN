using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Ventana de ajustes. Por ahora: idioma de las conversaciones con los NPCs. Se crea sola por codigo.</summary>
public class SettingsPanel : MonoBehaviour
{
    private static SettingsPanel instance;

    private GameObject canvasObject;
    private Image esButton, enButton, chatButton;
    private TextMeshProUGUI chatButtonText;
    private Image soundButton;
    private TextMeshProUGUI soundButtonText;
    private GameObject deleteBox;
    private TMP_InputField delWord, delPass;
    private TextMeshProUGUI delMsg;
    private bool deleting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) { Ensure(); }

    private static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("SettingsPanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SettingsPanel>();
        instance.Build();
    }

    public static void Toggle()
    {
        Ensure();
        if (instance.canvasObject == null) return;
        bool show = !instance.canvasObject.activeSelf;
        instance.canvasObject.SetActive(show);
        if (show) instance.Paint();
    }

    private void Paint()
    {
        bool es = GameLanguage.Code == "es";
        Color on = new Color(0.25f, 0.5f, 0.9f, 1f), off = new Color(0.25f, 0.25f, 0.3f, 1f);
        esButton.color = es ? on : off;
        enButton.color = es ? off : on;
        if (chatButton != null)
        {
            bool always = ChatSystem.AlwaysShowLog;
            chatButton.color = always ? on : off;
            if (chatButtonText != null) chatButtonText.text = "Show recent messages: " + (always ? "ON" : "OFF");
        }
        if (soundButton != null)
        {
            bool snd = GameSound.On;
            soundButton.color = snd ? on : off;
            if (soundButtonText != null) soundButtonText.text = "Sound: " + (snd ? "ON" : "OFF");
        }
    }

    private static TextMeshProUGUI Label(Transform parent, string text, float size, Vector2 pos, Vector2 sd, TextAlignmentOptions a)
    {
        GameObject go = new GameObject("T", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos; rt.sizeDelta = sd;
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.alignment = a; t.raycastTarget = false; t.color = Color.white;
        return t;
    }

    private Image Button(Transform parent, string text, Vector2 pos, Vector2 size, Color color, UnityEngine.Events.UnityAction click)
    {
        GameObject b = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.Button));
        b.transform.SetParent(parent, false);
        RectTransform rt = b.GetComponent<RectTransform>();
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        Image img = b.GetComponent<Image>(); img.color = color;
        b.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(click);
        Label(b.transform, text, 26, Vector2.zero, size, TextAlignmentOptions.Center);
        return img;
    }

    // ---------------- Borrar cuenta (antes estaba en la tienda de diamantes) ----------------
    private void OpenDelete()
    {
        if (deleteBox == null)
        {
            Transform panel = canvasObject.transform.GetChild(0);
            deleteBox = new GameObject("DeleteBox", typeof(RectTransform), typeof(Image));
            deleteBox.transform.SetParent(panel, false);
            RectTransform rt = deleteBox.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            deleteBox.GetComponent<Image>().color = new Color(0.12f, 0.05f, 0.05f, 0.99f);

            TextMeshProUGUI t = Label(deleteBox.transform, "<b>DELETE ACCOUNT</b>", 34, new Vector2(0f, 255f), new Vector2(560f, 50f), TextAlignmentOptions.Center);
            t.color = new Color(1f, 0.4f, 0.4f);
            TextMeshProUGUI w = Label(deleteBox.transform, "This permanently deletes your account, heroes, gold, items and Life Scrolls. It cannot be undone and purchases are not refunded.\nType DELETE and your password to confirm.", 22, new Vector2(0f, 150f), new Vector2(540f, 170f), TextAlignmentOptions.Center);
            w.textWrappingMode = TextWrappingModes.Normal;
            delWord = MakeInput(deleteBox.transform, "Type DELETE", new Vector2(0f, 30f), false);
            delPass = MakeInput(deleteBox.transform, "Password", new Vector2(0f, -50f), true);
            delMsg = Label(deleteBox.transform, "", 22, new Vector2(0f, -120f), new Vector2(560f, 50f), TextAlignmentOptions.Center);
            delMsg.color = new Color(1f, 0.5f, 0.5f);
            Button(deleteBox.transform, "Cancel", new Vector2(-130f, -200f), new Vector2(220f, 56f), new Color(0.25f, 0.25f, 0.3f, 1f), () => deleteBox.SetActive(false));
            Button(deleteBox.transform, "Delete forever", new Vector2(130f, -200f), new Vector2(220f, 56f), new Color(0.75f, 0.15f, 0.15f, 1f), () => StartCoroutine(DoDelete()));
        }
        delWord.text = ""; delPass.text = ""; delMsg.text = "";
        deleteBox.SetActive(true);
    }

    private System.Collections.IEnumerator DoDelete()
    {
        if (deleting) yield break;
        if (delWord.text.Trim() != "DELETE") { delMsg.text = "Type DELETE exactly (capital letters)."; yield break; }
        deleting = true; delMsg.text = "Deleting...";
        bool ok = false; string err = "";
        yield return AccountApi.DeleteMyAccount(delPass.text, (o, e) => { ok = o; err = e; });
        deleting = false;
        if (!ok) { delMsg.text = err; yield break; }
        PlayerPrefs.DeleteAll(); PlayerPrefs.Save();
        canvasObject.SetActive(false);
        ReturnToLogin.Go();
    }

    private static TMP_InputField MakeInput(Transform parent, string placeholder, Vector2 pos, bool password)
    {
        GameObject go = new GameObject("Input", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(480f, 56f);
        go.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.25f, 1f);
        GameObject vp = new GameObject("Text", typeof(RectTransform));
        vp.transform.SetParent(go.transform, false);
        RectTransform vrt = vp.GetComponent<RectTransform>();
        vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = new Vector2(12f, 4f); vrt.offsetMax = new Vector2(-12f, -4f);
        TextMeshProUGUI txt = Label(vp.transform, "", 24, Vector2.zero, Vector2.zero, TextAlignmentOptions.MidlineLeft);
        TextMeshProUGUI ph = Label(vp.transform, placeholder, 24, Vector2.zero, Vector2.zero, TextAlignmentOptions.MidlineLeft);
        ph.color = new Color(1f, 1f, 1f, 0.4f);
        foreach (TextMeshProUGUI x in new[] { txt, ph })
        {
            RectTransform xr = x.GetComponent<RectTransform>();
            xr.anchorMin = Vector2.zero; xr.anchorMax = Vector2.one; xr.offsetMin = xr.offsetMax = Vector2.zero;
        }
        TMP_InputField f = go.GetComponent<TMP_InputField>();
        f.textViewport = vrt; f.textComponent = txt; f.placeholder = ph;
        if (password) f.contentType = TMP_InputField.ContentType.Password;
        return f;
    }

    private void Build()
    {
        canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 270;
        CanvasScaler sc = canvasObject.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasObject.transform, false);
        RectTransform prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(620f, 640f);
        panel.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.08f, 0.94f);

        Label(panel.transform, "<b>Settings</b>", 32, new Vector2(0f, 270f), new Vector2(500f, 50f), TextAlignmentOptions.Center);
        Label(panel.transform, "NPC conversation language", 24, new Vector2(0f, 205f), new Vector2(560f, 40f), TextAlignmentOptions.Center);

        esButton = Button(panel.transform, "Español", new Vector2(-130f, 135f), new Vector2(220f, 70f), Color.gray, () => { GameLanguage.Set("es"); Paint(); });
        enButton = Button(panel.transform, "English", new Vector2(130f, 135f), new Vector2(220f, 70f), Color.gray, () => { GameLanguage.Set("en"); Paint(); });
        Label(panel.transform, "NPCs will answer in this language.", 20, new Vector2(0f, 65f), new Vector2(560f, 36f), TextAlignmentOptions.Center);

        chatButton = Button(panel.transform, "Show recent messages", new Vector2(0f, -5f), new Vector2(460f, 60f), Color.gray, () => { ChatSystem.AlwaysShowLog = !ChatSystem.AlwaysShowLog; Paint(); });
        chatButtonText = chatButton.GetComponentInChildren<TextMeshProUGUI>();

        soundButton = Button(panel.transform, "Sound", new Vector2(0f, -85f), new Vector2(460f, 60f), Color.gray, () => { GameSound.On = !GameSound.On; Paint(); });
        soundButtonText = soundButton.GetComponentInChildren<TextMeshProUGUI>();

        Label(panel.transform, "Account", 24, new Vector2(0f, -170f), new Vector2(560f, 36f), TextAlignmentOptions.Center);
        Button(panel.transform, "Delete account...", new Vector2(0f, -235f), new Vector2(460f, 60f), new Color(0.6f, 0.15f, 0.15f, 1f), () => OpenDelete());

        GameObject close = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.Button));
        close.transform.SetParent(panel.transform, false);
        RectTransform crt = close.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-10f, -10f); crt.sizeDelta = new Vector2(40f, 40f);
        close.GetComponent<Image>().color = new Color(0.6f, 0.15f, 0.15f, 1f);
        close.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => canvasObject.SetActive(false));
        Label(close.transform, "X", 24, Vector2.zero, new Vector2(40f, 40f), TextAlignmentOptions.Center);

        canvasObject.SetActive(false);
    }
}
