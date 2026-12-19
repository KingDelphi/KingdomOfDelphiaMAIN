using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum NoticeType { Info, Success, Warning, Error }

/// <summary>
/// Avisos del juego: tarjetas arriba al centro, apiladas, que se desvanecen solas.
/// Se crea sola por codigo. TODO el estilo (colores, tamanos, tiempos) esta en la seccion ESTILO de este archivo.
///   GameNotice.Show("Texto", NoticeType.Success);
/// Tambien tiene la linea fija de Capacity (abajo a la izquierda).
/// </summary>
public class GameNotice : MonoBehaviour
{
    // ---------------------------- ESTILO ----------------------------
    private static readonly Color Background = new Color(0.07f, 0.07f, 0.09f, 0.93f);
    private static readonly Color TextColor = Color.white;
    private static readonly Color InfoAccent = new Color(0.45f, 0.75f, 1f, 1f);
    private static readonly Color SuccessAccent = new Color(0.4f, 0.85f, 0.45f, 1f);
    private static readonly Color WarningAccent = new Color(1f, 0.78f, 0.25f, 1f); // dorado
    private static readonly Color ErrorAccent = new Color(1f, 0.38f, 0.38f, 1f);
    private const float ToastWidth = 680f;
    private const float ToastHeight = 58f;
    private const float FontSize = 26f;
    private const float TopMargin = 70f;
    private const float Spacing = 8f;
    private const int MaxToasts = 4;
    private const float HoldSeconds = 3.5f;       // tiempo visible (los errores duran HoldSeconds + 1.5)
    private const float FadeInSeconds = 0.15f;
    private const float FadeOutSeconds = 0.5f;
    private const float RepeatBlockSeconds = 3f;  // el mismo mensaje no se repite antes de esto
    // ----------------------------------------------------------------

    private static GameNotice instance;
    private RectTransform stack;
    private TextMeshProUGUI capacityText;
    private TextMeshProUGUI goldText;
    private readonly List<GameObject> toasts = new List<GameObject>();
    private readonly Dictionary<string, float> lastShown = new Dictionary<string, float>();

    private static GameNotice Get()
    {
        if (instance != null) return instance;

        var root = new GameObject("GameNotice", typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(root);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        instance = root.AddComponent<GameNotice>();

        var stackObject = new GameObject("Stack", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        stackObject.transform.SetParent(root.transform, false);
        instance.stack = stackObject.GetComponent<RectTransform>();
        instance.stack.anchorMin = instance.stack.anchorMax = new Vector2(0.5f, 1f);
        instance.stack.pivot = new Vector2(0.5f, 1f);
        instance.stack.anchoredPosition = new Vector2(0f, -TopMargin);
        instance.stack.sizeDelta = new Vector2(ToastWidth, 10f);
        VerticalLayoutGroup layout = stackObject.GetComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.spacing = Spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        stackObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; // sin esto las tarjetas se encogen a una linea

        var capObject = new GameObject("Capacity", typeof(RectTransform));
        capObject.transform.SetParent(root.transform, false);
        RectTransform capRect = capObject.GetComponent<RectTransform>();
        capRect.anchorMin = capRect.anchorMax = new Vector2(0.01f, 0.03f);
        capRect.pivot = new Vector2(0f, 0.5f);
        capRect.sizeDelta = new Vector2(520f, 40f);
        instance.capacityText = capObject.AddComponent<TextMeshProUGUI>();
        instance.capacityText.fontSize = 22;
        instance.capacityText.alignment = TextAlignmentOptions.Left;
        instance.capacityText.color = Color.white;
        instance.capacityText.raycastTarget = false;
        instance.capacityText.text = "";

        // Oro del heroe: justo arriba de la linea de Capacity
        var goldObject = new GameObject("Gold", typeof(RectTransform));
        goldObject.transform.SetParent(root.transform, false);
        RectTransform goldRect = goldObject.GetComponent<RectTransform>();
        goldRect.anchorMin = goldRect.anchorMax = new Vector2(0.01f, 0.03f);
        goldRect.pivot = new Vector2(0f, 0.5f);
        goldRect.anchoredPosition = new Vector2(0f, 36f);
        goldRect.sizeDelta = new Vector2(520f, 40f);
        instance.goldText = goldObject.AddComponent<TextMeshProUGUI>();
        instance.goldText.fontSize = 22;
        instance.goldText.alignment = TextAlignmentOptions.Left;
        instance.goldText.color = new Color(1f, 0.85f, 0.35f, 1f);
        instance.goldText.raycastTarget = false;
        instance.goldText.text = "";
        return instance;
    }

    /// <summary>Muestra un aviso.</summary>
    public static void Show(string message, NoticeType type = NoticeType.Info)
    {
        if (string.IsNullOrEmpty(message)) return;
        Get().AddToast(message, type);
    }

    /// <summary>Compatibilidad con llamadas anteriores que pasaban un color (rojo = error, otro = advertencia).</summary>
    public static void Show(string message, Color color)
    {
        bool red = color.r > 0.8f && color.g < 0.55f && color.b < 0.55f;
        Show(message, red ? NoticeType.Error : NoticeType.Warning);
    }

    /// <summary>Linea fija abajo a la izquierda (por ejemplo: Capacity: 120 / 900).</summary>
    public static void SetCapacityLine(string line)
    {
        GameNotice g = Get();
        if (g.capacityText.text != line) g.capacityText.text = line;
    }

    /// <summary>Linea fija del oro, arriba de la de Capacity.</summary>
    public static void SetGoldLine(string line)
    {
        GameNotice g = Get();
        if (g.goldText.text != line) g.goldText.text = line;
    }

    private static Color AccentFor(NoticeType type)
    {
        switch (type)
        {
            case NoticeType.Success: return SuccessAccent;
            case NoticeType.Warning: return WarningAccent;
            case NoticeType.Error: return ErrorAccent;
            default: return InfoAccent;
        }
    }

    private void AddToast(string message, NoticeType type)
    {
        float now = Time.unscaledTime;
        float last;
        if (lastShown.TryGetValue(message, out last) && now - last < RepeatBlockSeconds) return;
        lastShown[message] = now;

        toasts.RemoveAll(t => t == null);
        while (toasts.Count >= MaxToasts)
        {
            Destroy(toasts[0]);
            toasts.RemoveAt(0);
        }

        Color accent = AccentFor(type);

        var toast = new GameObject("Toast", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(CanvasGroup), typeof(LayoutElement));
        toast.transform.SetParent(stack, false);
        toast.GetComponent<Image>().color = Background;
        Outline outline = toast.GetComponent<Outline>();
        outline.effectColor = new Color(accent.r, accent.g, accent.b, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);
        LayoutElement le = toast.GetComponent<LayoutElement>();
        le.preferredWidth = ToastWidth;
        le.preferredHeight = ToastHeight;
        toast.GetComponent<CanvasGroup>().alpha = 0f;
        toast.GetComponent<CanvasGroup>().blocksRaycasts = false;

        var bar = new GameObject("Accent", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(toast.transform, false);
        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(0f, 1f);
        barRect.pivot = new Vector2(0f, 0.5f);
        barRect.sizeDelta = new Vector2(10f, 0f);
        barRect.anchoredPosition = Vector2.zero;
        bar.GetComponent<Image>().color = accent;
        bar.GetComponent<Image>().raycastTarget = false;

        var textObject = new GameObject("Text", typeof(RectTransform));
        textObject.transform.SetParent(toast.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(24f, 4f);
        textRect.offsetMax = new Vector2(-14f, -4f);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = message;
        text.fontSize = FontSize;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.color = TextColor;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;

        toasts.Add(toast);
        StartCoroutine(Life(toast, type == NoticeType.Error ? HoldSeconds + 1.5f : HoldSeconds));
    }

    private IEnumerator Life(GameObject toast, float hold)
    {
        CanvasGroup group = toast.GetComponent<CanvasGroup>();

        for (float t = 0f; t < FadeInSeconds && toast != null; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / FadeInSeconds;
            yield return null;
        }
        if (toast == null) yield break;
        group.alpha = 1f;

        yield return new WaitForSecondsRealtime(hold);

        for (float t = 0f; t < FadeOutSeconds && toast != null; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / FadeOutSeconds;
            yield return null;
        }

        if (toast != null)
        {
            toasts.Remove(toast);
            Destroy(toast);
        }
    }
}
