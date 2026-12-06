using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Avisos simples en pantalla (texto arriba que se desvanece) y una linea fija de Capacity.
/// Se crea sola por codigo. Es la version basica: las notificaciones estilizadas llegan en un commit futuro
/// y solo habra que cambiar este archivo.
/// </summary>
public class GameNotice : MonoBehaviour
{
    private static GameNotice instance;
    private TextMeshProUGUI noticeText;
    private TextMeshProUGUI capacityText;
    private Coroutine fading;
    private float lastShown = -10f;
    private string lastMessage;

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
        instance.noticeText = MakeText(root.transform, "Notice", new Vector2(0.5f, 0.85f), new Vector2(1200f, 80f), 34, TextAlignmentOptions.Center);
        instance.capacityText = MakeText(root.transform, "Capacity", new Vector2(0.01f, 0.03f), new Vector2(520f, 40f), 22, TextAlignmentOptions.Left);
        instance.noticeText.text = "";
        instance.capacityText.text = "";
        return instance;
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, Vector2 anchor, Vector2 size, float fontSize, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(align == TextAlignmentOptions.Left ? 0f : 0.5f, 0.5f);
        rect.sizeDelta = size;
        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = align;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>Muestra un aviso unos segundos. El mismo mensaje no se repite antes de 3 segundos.</summary>
    public static void Show(string message, Color? color = null)
    {
        GameNotice g = Get();
        if (message == g.lastMessage && Time.unscaledTime - g.lastShown < 3f) return;
        g.lastMessage = message;
        g.lastShown = Time.unscaledTime;

        g.noticeText.text = message;
        g.noticeText.color = color ?? new Color(1f, 0.85f, 0.3f, 1f);
        if (g.fading != null) g.StopCoroutine(g.fading);
        g.fading = g.StartCoroutine(g.Fade());
    }

    /// <summary>Linea fija abajo a la izquierda (por ejemplo: Capacity 120 / 450).</summary>
    public static void SetCapacityLine(string line)
    {
        GameNotice g = Get();
        if (g.capacityText.text != line) g.capacityText.text = line;
    }

    private IEnumerator Fade()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        float t = 0f;
        Color start = noticeText.color;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime;
            noticeText.color = new Color(start.r, start.g, start.b, 1f - t);
            yield return null;
        }
        noticeText.text = "";
    }
}
