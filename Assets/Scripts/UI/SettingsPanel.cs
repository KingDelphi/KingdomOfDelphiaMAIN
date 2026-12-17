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
        prt.sizeDelta = new Vector2(620f, 440f);
        panel.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.08f, 0.94f);

        Label(panel.transform, "<b>Settings</b>", 32, new Vector2(0f, 130f), new Vector2(500f, 50f), TextAlignmentOptions.Center);
        Label(panel.transform, "NPC conversation language", 24, new Vector2(0f, 60f), new Vector2(560f, 40f), TextAlignmentOptions.Center);

        esButton = Button(panel.transform, "Español", new Vector2(-130f, -10f), new Vector2(220f, 70f), Color.gray, () => { GameLanguage.Set("es"); Paint(); });
        enButton = Button(panel.transform, "English", new Vector2(130f, -10f), new Vector2(220f, 70f), Color.gray, () => { GameLanguage.Set("en"); Paint(); });
        Label(panel.transform, "NPCs will answer in this language.", 20, new Vector2(0f, -85f), new Vector2(560f, 36f), TextAlignmentOptions.Center);

        chatButton = Button(panel.transform, "Show recent messages", new Vector2(0f, -155f), new Vector2(460f, 60f), Color.gray, () => { ChatSystem.AlwaysShowLog = !ChatSystem.AlwaysShowLog; Paint(); });
        chatButtonText = chatButton.GetComponentInChildren<TextMeshProUGUI>();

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
