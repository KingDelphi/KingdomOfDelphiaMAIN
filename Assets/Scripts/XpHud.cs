using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>Lo implementan los scripts de cada héroe para poder mostrar su barra de experiencia.</summary>
public interface IHeroXp
{
    int XpInLevel { get; }
    int XpForNextLevel { get; }   // 0 = nivel máximo
}

/// <summary>
/// Barra de experiencia (XP del nivel actual / XP para el siguiente) y contador de XP por hora
/// con un botón "Reset" para empezar una hunt nueva. Se crea sola, no hay que poner nada en la
/// escena. Solo se ve cuando hay un héroe propio activo. Todo es local: no toca el servidor.
/// </summary>
public class XpHud : MonoBehaviour
{
    // Ajusta aquí la posición si choca con otra parte de tu interfaz
    const float BarWidth = 640f;
    const float BarHeight = 20f;
    const float BarTopMargin = 8f;      // distancia al borde de arriba
    const float MinSecondsForRate = 20f;   // antes de esto el XP/h sería engañoso

    static XpHud instance;

    GameObject root;
    RectTransform fill;
    TextMeshProUGUI barText;
    TextMeshProUGUI rateText;

    Player current;
    IHeroXp currentXp;
    float nextFind;
    float nextRefresh;

    int gained;          // XP ganada en esta hunt
    float huntStart = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        // Si algo destruye el HUD (por ejemplo al volver al login), se vuelve a crear al cargar la escena
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Ensure();
    }

    static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("XpHud");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<XpHud>();
        instance.Build();
    }

    void Update()
    {
        if (root == null) return;

        if (Time.unscaledTime >= nextFind)
        {
            nextFind = Time.unscaledTime + 0.5f;
            FindLocalPlayer();
        }

        bool show = current != null && currentXp != null;
        if (root.activeSelf != show) root.SetActive(show);
        if (!show) return;

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            Refresh();
        }
    }

    void FindLocalPlayer()
    {
        if (current != null && current.gameObject.activeInHierarchy && currentXp != null) return;

        Player found = null;
        foreach (Player p in FindObjectsOfType<Player>())
        {
            if (p.Object == null || !p.Object.Id.IsValid || !p.HasStateAuthority) continue;
            if (!p.gameObject.activeInHierarchy) continue;
            found = p;
            break;
        }

        if (found == current) return;

        if (current != null) current.OnAddExperience -= OnGain;
        current = found;
        currentXp = found != null ? found.GetComponent<IHeroXp>() : null;
        ResetHunt(); // otro héroe: no se mezclan los datos
        if (current != null) current.OnAddExperience += OnGain;
    }

    void OnDestroy()
    {
        if (current != null) current.OnAddExperience -= OnGain;
    }

    void OnGain(int amount)
    {
        if (amount <= 0) return;
        if (huntStart < 0f) huntStart = Time.unscaledTime;
        gained += amount;
    }

    public void ResetHunt()
    {
        gained = 0;
        huntStart = -1f;
        nextRefresh = 0f;
    }

    void Refresh()
    {
        // Barra
        int need = currentXp.XpForNextLevel;
        int have = currentXp.XpInLevel;
        int level = current.level;

        if (need <= 0)
        {
            fill.anchorMax = new Vector2(1f, 1f);
            barText.text = "LVL " + level + "  -  MAX";
        }
        else
        {
            float ratio = Mathf.Clamp01((float)have / need);
            fill.anchorMax = new Vector2(ratio, 1f);
            barText.text = "LVL " + level + "  -  " + have.ToString("N0") + " / " + need.ToString("N0") +
                           " XP (" + Mathf.FloorToInt(ratio * 100f) + "%)";
        }

        // XP por hora
        float elapsed = huntStart < 0f ? 0f : Time.unscaledTime - huntStart;
        string rate = elapsed < MinSecondsForRate ? "--" : Mathf.RoundToInt(gained / (elapsed / 3600f)).ToString("N0");
        int total = Mathf.FloorToInt(elapsed);
        string clock = total >= 3600
            ? (total / 3600) + ":" + ((total % 3600) / 60).ToString("00") + ":" + (total % 60).ToString("00")
            : (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        rateText.text = rate + " XP/h  -  " + clock;
    }

    void Build()
    {
        var canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        root = canvasGo;

        // Barra
        var bar = NewRect("XpBar", canvasGo.transform);
        bar.anchorMin = bar.anchorMax = new Vector2(0.5f, 1f);
        bar.pivot = new Vector2(0.5f, 1f);
        bar.anchoredPosition = new Vector2(0, -BarTopMargin);
        bar.sizeDelta = new Vector2(BarWidth, BarHeight);
        var bg = bar.gameObject.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.55f);
        bg.raycastTarget = false;

        fill = NewRect("Fill", bar);
        fill.anchorMin = new Vector2(0f, 0f);
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.color = new Color(0.25f, 0.65f, 1f, 0.85f);
        fillImg.raycastTarget = false;

        var barTextRt = NewRect("Text", bar);
        barTextRt.anchorMin = Vector2.zero; barTextRt.anchorMax = Vector2.one;
        barTextRt.offsetMin = barTextRt.offsetMax = Vector2.zero;
        barText = barTextRt.gameObject.AddComponent<TextMeshProUGUI>();
        barText.fontSize = 14;
        barText.alignment = TextAlignmentOptions.Center;
        barText.color = Color.white;
        barText.raycastTarget = false;
        barText.textWrappingMode = TextWrappingModes.NoWrap;

        // Fila XP/h + Reset (sutil)
        var row = NewRect("RateRow", canvasGo.transform);
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
        row.pivot = new Vector2(0.5f, 1f);
        row.anchoredPosition = new Vector2(0, -(BarTopMargin + BarHeight + 4f));
        row.sizeDelta = new Vector2(BarWidth, 22f);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 12;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = true;

        var rateRt = NewRect("Rate", row);
        rateText = rateRt.gameObject.AddComponent<TextMeshProUGUI>();
        rateText.fontSize = 14;
        rateText.alignment = TextAlignmentOptions.Right;
        rateText.color = new Color(1f, 1f, 1f, 0.6f);
        rateText.raycastTarget = false;
        rateText.textWrappingMode = TextWrappingModes.NoWrap;
        rateRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 220;

        var btnRt = NewRect("Reset", row);
        var btnText = btnRt.gameObject.AddComponent<TextMeshProUGUI>();
        btnText.text = "<u>Reset</u>";
        btnText.fontSize = 14;
        btnText.alignment = TextAlignmentOptions.Left;
        btnText.color = new Color(1f, 1f, 1f, 0.6f);
        btnText.textWrappingMode = TextWrappingModes.NoWrap;
        btnRt.gameObject.AddComponent<LayoutElement>().preferredWidth = 50;
        var btn = btnRt.gameObject.AddComponent<Button>();
        btn.targetGraphic = btnText;
        var colors = btn.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.5f, 1f);
        colors.pressedColor = new Color(1f, 0.8f, 0.3f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(ResetHunt);

        root.SetActive(false);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
