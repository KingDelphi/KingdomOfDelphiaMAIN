using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Panel de misiones activas, arriba a la derecha. Se crea solo, por código.
/// Solo se ve cuando el héroe tiene alguna misión activa. La tecla J lo pliega o lo despliega.
/// Solo lee datos de QuestSystem: no cambia nada del juego.
/// </summary>
public class QuestTracker : MonoBehaviour
{
    // Ajusta aquí la posición si choca con otra parte de tu interfaz
    private const float Width = 340f;
    private const float TopMargin = 120f;
    private const float RightMargin = 16f;

    private static QuestTracker instance;

    private GameObject canvasObject;
    private TextMeshProUGUI text;
    private bool collapsed;
    private float nextRefresh;
    private readonly List<string> lines = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Ensure();
    }

    private static void Ensure()
    {
        if (instance != null) return;
        GameObject go = new GameObject("QuestTracker");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<QuestTracker>();
        instance.Build();
    }

    private void Update()
    {
        if (canvasObject == null) return;

        if (TypingGate.KeyDown(KeyCode.J)) { collapsed = !collapsed; nextRefresh = 0f; }

        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.25f;
        Refresh();
    }

    private void Refresh()
    {
        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        QuestSystem quests = p != null ? p.GetComponentInParent<QuestSystem>() : null;

        lines.Clear();
        if (quests != null) quests.FillTracker(lines);

        bool show = quests != null && lines.Count > 0;
        if (canvasObject.activeSelf != show) canvasObject.SetActive(show);
        if (!show) return;

        string header = "<b>Quests</b> <size=70%><color=#AAAAAA>(J)</color></size>";
        text.text = collapsed ? header : header + "\n" + string.Join("\n", lines.ToArray());
    }

    private void Build()
    {
        canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        panel.transform.SetParent(canvasObject.transform, false);

        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-RightMargin, -TopMargin);
        rt.sizeDelta = new Vector2(Width, 0f);

        Image bg = panel.GetComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.45f);
        bg.raycastTarget = false;

        VerticalLayoutGroup layout = panel.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 8, 8);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(panel.transform, false);
        text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = 18;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.richText = true;
        text.raycastTarget = false;
        text.color = Color.white;

        canvasObject.SetActive(false);
    }
}
