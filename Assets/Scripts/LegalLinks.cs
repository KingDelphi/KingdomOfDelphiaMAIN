using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Small footer with "Terms of Service | Privacy Policy | Support" links.
/// Creates itself (no scene setup needed) and is visible only on the first
/// scene (login / character selection). Other scripts can call
/// LegalLinks.OpenTerms() / OpenPrivacy() / OpenSupport().
/// </summary>
public class LegalLinks : MonoBehaviour
{
    // >>> Replace USERNAME with your GitHub username in the first two lines <<<
    public const string TermsUrl   = "https://kingdelphi.github.io/delphia-legal/terms.html";
    public const string PrivacyUrl = "https://kingdelphi.github.io/delphia-legal/privacy.html";
    public const string SupportUrl = "mailto:delphielinfinito@gmail.com";

    static LegalLinks instance;

    public static void OpenTerms()   { Open(TermsUrl); }
    public static void OpenPrivacy() { Open(PrivacyUrl); }
    public static void OpenSupport() { Open(SupportUrl); }

    static void Open(string url)
    {
        if (string.IsNullOrEmpty(url) || url.Contains("USERNAME"))
        {
            GameNotice.Show("This link is not available yet.", NoticeType.Info);
            return;
        }
        Application.OpenURL(url);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Ensure();
    }

    // Si algo destruyó los enlaces (por ejemplo al volver al login), se vuelven a crear
    static void Ensure()
    {
        if (instance != null)
        {
            instance.Refresh();
            return;
        }

        var go = new GameObject("LegalLinks");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<LegalLinks>();
        instance.Build();
        instance.Refresh();
    }

    GameObject root;
    float nextCheck;

    // Solo se ven en el login / selección de personaje: nunca con un héroe ya en juego
    void Refresh()
    {
        if (root == null) return;
        bool inGame = GameManager.Instance != null && GameManager.Instance.player != null;
        bool show = SceneManager.GetActiveScene().buildIndex == 0 && !inGame;
        if (root.activeSelf != show) root.SetActive(show);
    }

    void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;
        Refresh();
    }

    void Build()
    {
        var canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        root = canvasGo;

        var bar = new GameObject("Bar", typeof(RectTransform));
        bar.transform.SetParent(canvasGo.transform, false);
        var rt = (RectTransform)bar.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0, 14);
        rt.sizeDelta = new Vector2(700, 36);
        var h = bar.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 28;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = true;

        MakeLink(bar.transform, "Terms of Service", OpenTerms);
        MakeLink(bar.transform, "Privacy Policy", OpenPrivacy);
        MakeLink(bar.transform, "Support", OpenSupport);
    }

    void MakeLink(Transform parent, string label, UnityEngine.Events.UnityAction action)
    {
        var go = new GameObject(label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var txt = go.AddComponent<TextMeshProUGUI>();
        txt.text = "<u>" + label + "</u>";
        txt.fontSize = 22;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = txt.GetPreferredValues(label).x + 8;
        var b = go.AddComponent<Button>();
        b.targetGraphic = txt;
        var colors = b.colors;
        colors.highlightedColor = new Color(1f, 0.9f, 0.5f, 1f);
        colors.pressedColor = new Color(1f, 0.8f, 0.3f, 1f);
        b.colors = colors;
        b.onClick.AddListener(action);
    }
}
