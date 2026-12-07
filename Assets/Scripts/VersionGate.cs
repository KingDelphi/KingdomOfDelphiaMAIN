using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Bloquea clientes viejos: al abrir la pantalla de login pregunta al servidor la version minima.
/// Si esta version (Player Settings > Version) es menor, tapa la pantalla con "Update required".
/// Si no hay internet o falla la consulta, NO bloquea (el login mostrara su propio error).
/// Se crea sola; no hay que agregarla a ningun objeto. En el Editor de Unity no bloquea.
/// </summary>
public class VersionGate : MonoBehaviour
{
    [Serializable] class Dto { public string min_version; public string download_url; public string message; }

    static bool checking;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
#if !UNITY_EDITOR
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
#endif
    }

    static void OnScene(Scene s, LoadSceneMode m)
    {
        if (s.buildIndex != 0 || checking) return;
        var go = new GameObject("VersionGate");
        go.AddComponent<VersionGate>().StartCoroutine(go.GetComponent<VersionGate>().Check());
    }

    IEnumerator Check()
    {
        checking = true;
        long status = 0; string text = null; bool netError = false;
        using (var req = new UnityEngine.Networking.UnityWebRequest(SupabaseConfig.ProjectUrl + "/rest/v1/rpc/min_client_version", "POST"))
        {
            req.uploadHandler = new UnityEngine.Networking.UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes("{}"));
            req.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", SupabaseConfig.PublishableKey);
            req.timeout = 10;
            yield return req.SendWebRequest();
            status = req.responseCode; text = req.downloadHandler.text;
            netError = req.result == UnityEngine.Networking.UnityWebRequest.Result.ConnectionError;
        }
        checking = false;

        if (!netError && status >= 200 && status < 300)
        {
            Dto d = null;
            try { d = JsonUtility.FromJson<Dto>(text); } catch (Exception) { }
            if (d != null && IsOlder(Application.version, d.min_version)) { Show(d); yield break; }
        }
        Destroy(gameObject);
    }

    /// <summary>true si a &lt; b (compara "1.2.3" numero por numero)</summary>
    static bool IsOlder(string a, string b)
    {
        int[] x = Parse(a), y = Parse(b);
        for (int i = 0; i < 3; i++) { if (x[i] != y[i]) return x[i] < y[i]; }
        return false;
    }

    static int[] Parse(string v)
    {
        var r = new int[3];
        if (string.IsNullOrEmpty(v)) return r;
        string[] p = v.Split('.');
        for (int i = 0; i < 3 && i < p.Length; i++)
        {
            string digits = "";
            foreach (char c in p[i]) { if (char.IsDigit(c)) digits += c; else break; }
            int n; if (int.TryParse(digits, out n)) r[i] = n;
        }
        return r;
    }

    void Show(Dto d)
    {
        DontDestroyOnLoad(gameObject);
        var root = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 900;
        var sc = root.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;

        var bg = new GameObject("Bg", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        var brt = (RectTransform)bg.transform; brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.1f, 1f); // opaco: bloquea clics

        Txt(bg.transform, "UPDATE REQUIRED", 56, new Color(1f, 0.82f, 0.3f), new Vector2(0, 150), new Vector2(1400, 90));
        string msg = string.IsNullOrEmpty(d.message) ? "A new version is available. Please update to keep playing." : d.message;
        Txt(bg.transform, msg + "\n\nYour version: " + Application.version + "   Required: " + d.min_version, 30, Color.white, new Vector2(0, 20), new Vector2(1300, 220));

        if (!string.IsNullOrEmpty(d.download_url))
        {
            var b = new GameObject("Download", typeof(RectTransform), typeof(Image), typeof(Button));
            b.transform.SetParent(bg.transform, false);
            var rt = (RectTransform)b.transform; rt.anchoredPosition = new Vector2(0, -150); rt.sizeDelta = new Vector2(420, 80);
            b.GetComponent<Image>().color = new Color(0.25f, 0.45f, 0.85f);
            string url = d.download_url;
            b.GetComponent<Button>().onClick.AddListener(() => Application.OpenURL(url));
            Txt(b.transform, "Download update", 32, Color.white, Vector2.zero, new Vector2(420, 80));
        }
    }

    static void Txt(Transform parent, string text, float size, Color color, Vector2 pos, Vector2 sd)
    {
        var go = new GameObject("T", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform; rt.anchoredPosition = pos; rt.sizeDelta = sd;
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = color; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
    }
}
