using TMPro;
using UnityEngine;

/// <summary>
/// Globo de texto sobre la cabeza de un héroe. Se crea solo, por código, la primera vez que ese héroe habla.
/// </summary>
public class ChatBubble : MonoBehaviour
{
    // Ajustes (valores en unidades del mundo). Si el globo sale muy alto, muy bajo, grande o chico, se cambian aquí.
    public static float Height = 3.4f;     // distancia sobre el héroe
    public static float FontSize = 3.5f;   // tamaño de letra
    public static float MaxWidth = 8f;     // ancho máximo antes de saltar de línea
    public static float Seconds = 6f;      // cuánto dura en pantalla
    public static int SortingOrder = 500;  // por encima de todo lo del mapa

    private GameObject root;
    private TextMeshPro text;
    private SpriteRenderer background;
    private float hideAt;

    public static void Show(Player player, string message)
    {
        if (player == null || string.IsNullOrEmpty(message)) return;

        ChatBubble bubble = player.GetComponent<ChatBubble>();
        if (bubble == null) bubble = player.gameObject.AddComponent<ChatBubble>();
        bubble.Set(message);
    }

    private void Build()
    {
        root = new GameObject("ChatBubble");
        root.transform.SetParent(transform, false);

        // El globo no hereda la escala del héroe: así el texto no sale deformado
        Vector3 s = transform.lossyScale;
        float sx = Mathf.Abs(s.x) > 0.0001f ? 1f / Mathf.Abs(s.x) : 1f;
        float sy = Mathf.Abs(s.y) > 0.0001f ? 1f / Mathf.Abs(s.y) : 1f;
        root.transform.localScale = new Vector3(sx, sy, 1f);
        root.transform.localPosition = new Vector3(0f, Height * sy, 0f);

        GameObject bgObject = new GameObject("Background");
        bgObject.transform.SetParent(root.transform, false);
        background = bgObject.AddComponent<SpriteRenderer>();
        background.sprite = MakeSquare();
        background.color = new Color(0f, 0f, 0f, 0.65f);
        background.sortingOrder = SortingOrder;

        GameObject textObject = new GameObject("Text");
        textObject.transform.SetParent(root.transform, false);
        text = textObject.AddComponent<TextMeshPro>();
        text.fontSize = FontSize;
        text.alignment = TextAlignmentOptions.Bottom;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.richText = false;
        text.color = Color.white;
        text.sortingOrder = SortingOrder + 1;
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        text.rectTransform.sizeDelta = new Vector2(MaxWidth, 2f);
    }

    private static Sprite MakeSquare()
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    private void Set(string message)
    {
        if (root == null) Build();

        text.text = message;
        text.ForceMeshUpdate();

        Bounds b = text.textBounds;
        background.transform.localPosition = new Vector3(b.center.x, b.center.y, 0f);
        background.transform.localScale = new Vector3(b.size.x + 0.6f, b.size.y + 0.4f, 1f);

        root.SetActive(true);
        hideAt = Time.time + Seconds;
    }

    private void Update()
    {
        if (root != null && root.activeSelf && Time.time >= hideAt) root.SetActive(false);
    }
}
