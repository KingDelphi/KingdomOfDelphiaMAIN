using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Diario de misiones: ventana central con misiones activas y completadas.
/// Se crea sola por codigo. Se abre con el boton del diario (QuestLogButton) y se cierra con la X.
/// Solo lee datos de QuestSystem y NpcQuests.
/// </summary>
public class QuestLogPanel : MonoBehaviour
{
    private static QuestLogPanel instance;

    private GameObject canvasObject;
    private TextMeshProUGUI text;
    private float nextRefresh;
    private readonly List<string> active = new List<string>();
    private readonly List<string> done = new List<string>();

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
        GameObject go = new GameObject("QuestLogPanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<QuestLogPanel>();
        instance.Build();
    }

    public static void Toggle()
    {
        Ensure();
        if (instance.canvasObject == null) return;
        bool show = !instance.canvasObject.activeSelf;
        instance.canvasObject.SetActive(show);
        instance.nextRefresh = 0f;
        if (show) instance.Refresh();
    }

    private void Update()
    {
        if (canvasObject == null || !canvasObject.activeSelf) return;
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.25f;
        Refresh();
    }

    private void Refresh()
    {
        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        QuestSystem quests = p != null ? p.GetComponentInParent<QuestSystem>() : null;

        active.Clear(); done.Clear();
        if (quests != null) { quests.FillTracker(active); quests.FillCompleted(done); }
        else { NpcQuests.FillTracker(active); }
        NpcQuests.FillCompleted(done);

        string t = "<b><color=#FFD54F>Active quests</color></b>\n";
        t += active.Count > 0 ? string.Join("\n", active.ToArray()) : "<color=#AAAAAA>No active quests. Talk to the NPCs of Delphia.</color>";
        t += "\n\n<b><color=#8BE28B>Completed quests</color></b>\n";
        if (done.Count > 0) foreach (string d in done) t += "- " + d + "\n";
        else t += "<color=#AAAAAA>None yet.</color>";
        text.text = t;
    }

    private void Build()
    {
        canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 260;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasObject.transform, false);
        RectTransform prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(720f, 560f);
        panel.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.08f, 0.92f);

        GameObject title = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
        title.transform.SetParent(panel.transform, false);
        RectTransform trt = title.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0.5f, 1f);
        trt.anchoredPosition = new Vector2(0f, -10f); trt.sizeDelta = new Vector2(0f, 44f);
        TextMeshProUGUI tt = title.GetComponent<TextMeshProUGUI>();
        tt.text = "<b>Quest Log</b>"; tt.fontSize = 30; tt.alignment = TextAlignmentOptions.Center; tt.raycastTarget = false;

        GameObject close = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
        close.transform.SetParent(panel.transform, false);
        RectTransform crt = close.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 1f);
        crt.anchoredPosition = new Vector2(-10f, -10f); crt.sizeDelta = new Vector2(40f, 40f);
        close.GetComponent<Image>().color = new Color(0.6f, 0.15f, 0.15f, 1f);
        close.GetComponent<Button>().onClick.AddListener(() => canvasObject.SetActive(false));
        GameObject x = new GameObject("X", typeof(RectTransform), typeof(TextMeshProUGUI));
        x.transform.SetParent(close.transform, false);
        RectTransform xrt = x.GetComponent<RectTransform>();
        xrt.anchorMin = Vector2.zero; xrt.anchorMax = Vector2.one; xrt.offsetMin = xrt.offsetMax = Vector2.zero;
        TextMeshProUGUI xt = x.GetComponent<TextMeshProUGUI>();
        xt.text = "X"; xt.fontSize = 24; xt.alignment = TextAlignmentOptions.Center; xt.raycastTarget = false;

        GameObject view = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        view.transform.SetParent(panel.transform, false);
        RectTransform vrt = view.GetComponent<RectTransform>();
        vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one;
        vrt.offsetMin = new Vector2(20f, 20f); vrt.offsetMax = new Vector2(-20f, -64f);
        view.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.15f);

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(ContentSizeFitter));
        content.transform.SetParent(view.transform, false);
        RectTransform rt = content.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(10f, 0f); rt.offsetMax = new Vector2(-10f, 0f);
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        text = content.GetComponent<TextMeshProUGUI>();
        text.fontSize = 22; text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal; text.richText = true; text.raycastTarget = false;

        ScrollRect sr = view.AddComponent<ScrollRect>();
        sr.viewport = vrt; sr.content = rt; sr.horizontal = false; sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;

        canvasObject.SetActive(false);
    }
}
