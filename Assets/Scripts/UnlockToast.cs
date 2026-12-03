using UnityEngine;

/// <summary>
/// Aviso en pantalla de unos segundos (por ejemplo "¡Desbloqueaste a ...!").
/// Se crea solo al llamar Show(): no hay que agregarlo a ninguna escena ni prefab.
/// Usa OnGUI para no depender de ningún Canvas.
/// </summary>
public class UnlockToast : MonoBehaviour
{
    private const float Seconds = 6f;

    private static UnlockToast instance;

    private string message;
    private float hideAt;
    private GUIStyle style;
    private GUIStyle shadowStyle;

    public static void Show(string text)
    {
        if (!Application.isPlaying || string.IsNullOrEmpty(text)) return;

        if (instance == null)
        {
            GameObject go = new GameObject("UnlockToast");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<UnlockToast>();
        }

        instance.message = text;
        instance.hideAt = Time.unscaledTime + Seconds;
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(message)) return;
        if (Time.unscaledTime > hideAt) { message = null; return; }

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            style.normal.textColor = new Color(1f, 0.9f, 0.3f);

            shadowStyle = new GUIStyle(style);
            shadowStyle.normal.textColor = Color.black;
        }

        float width = Mathf.Min(Screen.width * 0.8f, 800f);
        Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.18f, width, 110f);

        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), message, shadowStyle);
        GUI.Label(rect, message, style);
    }
}
