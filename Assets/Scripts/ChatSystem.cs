using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Chat del juego. Se crea solo, por código; no hay que agregarlo a ningún objeto ni armar UI en Unity.
/// - Enter abre la caja de texto, Enter envía, Esc cancela.
/// - Lo que se escribe sale en un globo sobre el héroe y en la ventana de abajo.
/// - Un mensaje solo lo ve quien tiene al que habló dentro de su pantalla (cada cliente lo decide por su cuenta).
/// - Mensajes de NPC y avisos: ChatSystem.Npc(...) y ChatSystem.Info(...).
/// </summary>
public class ChatSystem : MonoBehaviour
{
    public static bool IsTyping { get; private set; }

    public const int MaxLength = 120;
    private const float MinSecondsBetweenMessages = 1f;
    private const int HistoryLimit = 100;
    private const int VisibleLines = 8;
    private const float IdleVisibleSeconds = 12f; // sin escribir, los mensajes se ocultan después de este rato
    private const float ImportantVisibleSeconds = 30f; // NPCs, misiones y avisos duran más
    private const int AlwaysVisibleLines = 5;          // con "siempre visible", cuantas lineas se quedan en pantalla

    /// <summary>true: las ultimas lineas siempre se ven (aunque el chat este cerrado). Se cambia en Settings.</summary>
    public static bool AlwaysShowLog
    {
        get { RefreshSettings(); return alwaysShow; }
        set { alwaysShow = value; SaveSettings(); if (instance != null) instance.dirty = true; }
    }
    private static bool alwaysShow = true;

    private static ChatSystem instance;

    private struct Line
    {
        public string text;
        public float time;
        public bool important;
    }

    private readonly List<Line> lines = new List<Line>();
    private bool dirty = true;
    private float nextRefresh;
    private float nextGameCheck;
    private bool inGame;
    private float lastSend = -10f;
    private int lastCloseFrame = -1;
    private int openedFrame = -1;

    private GameObject canvasObject;
    private GameObject panel;
    private Image panelBackground;
    private CanvasGroup panelGroup;
    private TMP_Text logText;
    private GameObject inputObject;
    private TMP_InputField field;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        // Si algo destruye el chat (por ejemplo al volver al login), se vuelve a crear al cargar la escena
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure();
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        Ensure();
    }

    private static void Ensure()
    {
        if (instance != null || FindObjectOfType<ChatSystem>() != null) return;
        GameObject go = new GameObject("ChatSystem");
        DontDestroyOnLoad(go);
        go.AddComponent<ChatSystem>();
    }

    // ------------------------------------------------------------------
    // API
    // ------------------------------------------------------------------

    /// <summary>Un NPC habla. Sale en amarillo con su nombre.</summary>
    public static void Npc(string npcName, string text)
    {
        AddLine("<color=#FFD54F><b>" + npcName + ":</b></color> " + text, true);
    }

    /// <summary>Aviso del juego (recompensas, misiones...). Sale en gris azulado.</summary>
    public static void Info(string text)
    {
        AddLine("<color=#9FC5E8>" + text + "</color>", true);
    }

    /// <summary>Respuesta privada de un NPC (solo la ve este jugador).</summary>
    public static void NpcWhisper(string npcName, string text)
    {
        AddLine("<color=#E1A6FF>From <b>" + npcName + "</b>:</color> " + text, true);
    }

    /// <summary>Lo que el jugador le dice a un NPC (solo lo ve este jugador).</summary>
    public static void ToNpc(string npcName, string text)
    {
        AddLine("<color=#B39DDB>To <b>" + npcName + "</b>:</color> " + text, true);
    }

    public static void NpcThinking(string npcName)
    {
        AddLine("<color=#9E9E9E><i>" + npcName + " is thinking...</i></color>", true);
    }

    /// <summary>La llama Player.RpcChatWhisper en TODOS los clientes; solo la ve el destinatario.</summary>
    public static void WhisperReceived(Player sender, string targetName, string raw)
    {
        if (sender == null) return;

        Player me = GameManager.Instance != null ? GameManager.Instance.player : null;
        if (me == null || sender == me) return;
        if (!SameName(Clean(me.ChatName()), Clean(targetName))) return; // no es para mí

        string message = Clean(raw);
        if (message.Length == 0) return;

        string name = Clean(sender.ChatName());
        if (IsMuted(name)) return;
        Remember(name, message, true);
        if (filterOn) message = ChatFilter.Mask(message);

        lastWhisperFrom = name;
        AddLine("<color=#E1A6FF>From <b>" + name + "</b>:</color> " + message, true);
    }

    /// <summary>La llama Player.RpcChatSay en TODOS los clientes cuando un héroe habla.</summary>
    public static void PlayerSaid(Player sender, string raw)
    {
        if (sender == null) return;

        string message = Clean(raw);
        if (message.Length == 0) return;

        bool mine = sender.HasStateAuthority;
        if (!mine && !CanSee(sender)) return; // no está en mi pantalla

        string name = Clean(sender.ChatName());
        if (!mine && IsMuted(name)) return;
        if (!mine) Remember(name, message, false);
        if (!mine && filterOn) message = ChatFilter.Mask(message);
        string color = mine ? "#A5D6A7" : "#FFFFFF";
        AddLine("<color=" + color + "><b>" + name + ":</b></color> " + message);
        ChatBubble.Show(sender, message);
    }

    private static void AddLine(string text, bool important = false)
    {
        if (instance == null) return;

        Line line;
        line.text = text;
        line.time = Time.unscaledTime;
        line.important = important;
        instance.lines.Add(line);
        if (instance.lines.Count > HistoryLimit) instance.lines.RemoveAt(0);
        instance.dirty = true;
    }

    // El que habló debe verse en MI pantalla (y estar activo: los de otros mapas están apagados)
    private static bool CanSee(Player sender)
    {
        if (!sender.gameObject.activeInHierarchy) return false;

        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 v = cam.WorldToViewportPoint(sender.transform.position);
        return v.z >= 0f && v.x >= -0.02f && v.x <= 1.02f && v.y >= -0.02f && v.y <= 1.05f;
    }

    // Texto limpio: sin etiquetas, sin caracteres de control, con tope de largo
    private static string Clean(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";

        StringBuilder sb = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (c == '<' || c == '>') continue;
            if (char.IsControl(c)) continue;
            sb.Append(c);
        }

        string s = sb.ToString().Trim();
        if (s.Length > MaxLength) s = s.Substring(0, MaxLength);
        return s;
    }

    // ------------------------------------------------------------------
    // Vida del componente
    // ------------------------------------------------------------------

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;

        LoadSettings();
        EnsureEventSystem();
        try { BuildUi(); }
        catch (System.Exception ex) { Debug.LogError("[Chat] Error al crear la UI: " + ex); }
        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            IsTyping = false;
        }
    }

    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextGameCheck)
        {
            nextGameCheck = Time.unscaledTime + 0.5f;
            bool now = GameManager.Instance != null && GameManager.Instance.player != null;
            if (now != inGame)
            {
                inGame = now;
                Debug.Log("[Chat] inGame = " + inGame + " | ventana creada: " + (field != null));
                if (!inGame) Close();
                SetVisible(inGame);
                nextStatusCheck = 0f; // revisar al instante si estoy silenciado
            }
        }

        if (!inGame) return;

        if (Time.unscaledTime >= nextStatusCheck)
        {
            nextStatusCheck = Time.unscaledTime + 300f;
            StartCoroutine(ChatStatusApi.Check((ok, isMuted, until, reason) =>
            {
                if (!ok) return; // sin red: no cambiamos nada
                serverMuted = isMuted; serverMutedUntil = until; serverMuteReason = reason;
            }));
        }

        if (!IsTyping)
        {
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (enter)
            {
                if (field == null) Debug.LogWarning("[Chat] Enter: la caja de texto no existe (fallo al crear la UI).");
                else if (Time.frameCount == lastCloseFrame) { }
                else if (OtherFieldFocused()) Debug.LogWarning("[Chat] Enter: hay otro campo de texto seleccionado: " + EventSystem.current.currentSelectedGameObject.name);
                else Open();
            }
        }
        else if (Time.frameCount > openedFrame + 3 && field != null && !field.isFocused)
        {
            Close(); // se perdió el foco por otro motivo
        }

        if (dirty || Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            Refresh();
        }
    }

    private static bool OtherFieldFocused()
    {
        if (EventSystem.current == null) return false;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected == null || !selected.activeInHierarchy) return false;
        TMP_InputField other = selected.GetComponent<TMP_InputField>();
        return other != null && other != instance.field && other.isFocused;
    }

    private void SetVisible(bool visible)
    {
        if (canvasObject != null) canvasObject.SetActive(visible);
    }

    // ------------------------------------------------------------------
    // Abrir / cerrar / enviar
    // ------------------------------------------------------------------

    private void Open()
    {
        if (IsTyping || field == null) return;

        IsTyping = true;
        openedFrame = Time.frameCount;
        inputObject.SetActive(true);
        field.text = "";

        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(field.gameObject);
        field.ActivateInputField();
        dirty = true;
    }

    private void Close()
    {
        if (!IsTyping) return;

        IsTyping = false;
        lastCloseFrame = Time.frameCount;
        if (field != null) field.text = "";
        if (inputObject != null) inputObject.SetActive(false);
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == (field != null ? field.gameObject : null))
            EventSystem.current.SetSelectedGameObject(null);
        dirty = true;
    }

    // Se llama al terminar de editar: con Enter se envía; con Esc o clic fuera, se cancela
    private void OnEndEdit(string text)
    {
        bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
        Close();
        if (enter) Submit(text);
    }

    private void Submit(string raw)
    {
        string message = Clean(raw);
        if (message.Length == 0) return;

        if (message.StartsWith("/"))
        {
            HandleCommand(message);
            return;
        }

        if (NpcTalk.Active) { NpcTalk.Send(message); return; } // conversacion privada con un NPC: nadie mas la ve

        if (ChatBlocked()) return;

        if (message == lastMessage && Time.unscaledTime - lastMessageTime < 10f)
        {
            Info("Please do not repeat the same message.");
            return;
        }

        if (!RateOk()) return;
        lastMessage = message; lastMessageTime = Time.unscaledTime;

        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        if (p == null) return;

        if (p.Object != null && p.Object.Id.IsValid && p.HasStateAuthority) p.RpcChatSay(message);
        else PlayerSaid(p, message); // sin red: solo se ve en esta pantalla
    }

    // ------------------------------------------------------------------
    // Comandos, susurros, silenciar y filtro
    // ------------------------------------------------------------------

    private static readonly HashSet<string> muted = new HashSet<string>();
    private static bool filterOn = true;
    private static string lastWhisperFrom = "";

    private static string settingsAccount = null;

    private static string AccountSuffix()
    {
        string acc = GameManager.Instance != null ? GameManager.Instance.GetPlayerName() : "";
        return string.IsNullOrEmpty(acc) ? "" : "_" + acc;
    }

    // Recarga mute y filtro cuando cambia la cuenta (se guardan por cuenta y viajan a la nube)
    private static void RefreshSettings()
    {
        string suffix = AccountSuffix();
        if (settingsAccount == suffix) return;
        LoadSettings();
    }

    private static void LoadSettings()
    {
        try
        {
            string suffix = AccountSuffix();
            settingsAccount = suffix;
            filterOn = PlayerPrefs.GetInt("ChatFilter" + suffix, PlayerPrefs.GetInt("ChatFilter", 1)) == 1;
            alwaysShow = PlayerPrefs.GetInt("ChatAlwaysShow" + suffix, 1) == 1;
            muted.Clear();
            foreach (string n in PlayerPrefs.GetString("ChatMuted" + suffix, PlayerPrefs.GetString("ChatMuted", "")).Split('|'))
                if (n.Length > 0) muted.Add(n);
        }
        catch (System.Exception) { }
    }

    private static void SaveSettings()
    {
        try
        {
            string suffix = AccountSuffix();
            CloudPrefs.SetInt("ChatFilter" + suffix, filterOn ? 1 : 0);
            CloudPrefs.SetInt("ChatAlwaysShow" + suffix, alwaysShow ? 1 : 0);
            CloudPrefs.SetString("ChatMuted" + suffix, string.Join("|", new List<string>(muted).ToArray()));
            PlayerPrefs.Save();
        }
        catch (System.Exception) { }
    }

    // ---------------- Reportes ----------------
    private struct Said { public string who, text; public bool whisper; public float time; }
    private static readonly List<Said> recent = new List<Said>();
    private float nextStatusCheck;
    private bool serverMuted; private System.DateTime serverMutedUntil; private string serverMuteReason = "";
    private float lastReport = -100f;

    /// <summary>true si el servidor tiene a esta cuenta silenciada (y avisa por que).</summary>
    private bool ChatBlocked()
    {
        if (!serverMuted) return false;
        if (serverMutedUntil != System.DateTime.MaxValue && serverMutedUntil <= System.DateTime.UtcNow) { serverMuted = false; return false; }
        string when = serverMutedUntil == System.DateTime.MaxValue ? "until further notice"
            : "until " + serverMutedUntil.ToString("yyyy-MM-dd HH:mm") + " UTC";
        Info("You are muted from chat " + when + (string.IsNullOrEmpty(serverMuteReason) ? "." : ". Reason: " + serverMuteReason));
        return true;
    }
    private string lastMessage = ""; private float lastMessageTime = -100f;

    private static void Remember(string who, string text, bool whisper)
    {
        recent.Add(new Said { who = who, text = text, whisper = whisper, time = Time.unscaledTime });
        if (recent.Count > 60) recent.RemoveAt(0);
    }

    private List<ChatReportApi.Ev> EvidenceFor(string name)
    {
        var list = new List<ChatReportApi.Ev>();
        for (int i = recent.Count - 1; i >= 0 && list.Count < 8; i--)
        {
            if (!SameName(recent[i].who, name)) continue;
            list.Insert(0, new ChatReportApi.Ev { who = recent[i].who, text = recent[i].text,
                whisper = recent[i].whisper, ago = Mathf.RoundToInt(Time.unscaledTime - recent[i].time) });
        }
        return list;
    }

    private void DoReport(Player me, string args)
    {
        if (Time.unscaledTime - lastReport < 30f) { Info("Please wait a little before sending another report."); return; }
        string rest;
        Player target = FindPlayerInArgs(args, me, out rest);
        string who; string reason;
        if (target != null) { who = Clean(target.ChatName()); reason = rest; }
        else
        {
            int sp = args.IndexOf(' ');
            who = sp < 0 ? args : args.Substring(0, sp);
            reason = sp < 0 ? "" : args.Substring(sp + 1).Trim();
        }
        if (who.Length == 0 || reason.Length < 3) { Info("Use: /report Name reason"); return; }
        if (me != null && SameName(who, Clean(me.ChatName()))) { Info("You cannot report yourself."); return; }

        var evidence = EvidenceFor(who);
        string server = GameManager.Instance != null ? SaveLoadSystem.CleanServerName(GameManager.Instance.serverName) : "";
        string mine = me != null ? Clean(me.ChatName()) : "";
        lastReport = Time.unscaledTime;
        Info("Sending report...");
        StartCoroutine(ChatReportApi.Send(server, mine, who, reason.Length > 200 ? reason.Substring(0, 200) : reason, evidence, (ok, code) =>
        {
            if (ok) Info("Report sent. Thank you. Use /mute " + who + " to stop seeing their messages.");
            else if (code == "too_many") Info("Too many reports. Try again later.");
            else if (code == "login") Info("Log in again to send reports.");
            else if (code == "invalid") Info("The report could not be sent. Check the name and reason.");
            else Info("The report could not be sent. Try again later.");
        }));
    }

    private static bool IsMuted(string name)
    {
        RefreshSettings();
        return muted.Contains(name.ToLowerInvariant());
    }

    private static bool SameName(string a, string b)
    {
        return string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);
    }

    // Un mensaje por segundo (público y susurros comparten el límite)
    private bool RateOk()
    {
        if (Time.unscaledTime - lastSend < MinSecondsBetweenMessages)
        {
            Info("You are typing too fast.");
            return false;
        }
        lastSend = Time.unscaledTime;
        return true;
    }

    // "/w Nombre mensaje": el nombre puede tener espacios, se busca entre los jugadores conectados
    private static Player FindPlayerInArgs(string args, Player exclude, out string rest)
    {
        Player best = null;
        int bestLength = 0;
        rest = "";

        foreach (Player p in FindObjectsOfType<Player>(true))
        {
            if (p == exclude) continue;
            string n = Clean(p.ChatName());
            if (n.Length == 0 || n.Length <= bestLength) continue;

            bool exactly = SameName(args, n);
            bool withText = args.Length > n.Length && args[n.Length] == ' ' &&
                            args.StartsWith(n, System.StringComparison.OrdinalIgnoreCase);
            if (!exactly && !withText) continue;

            best = p;
            bestLength = n.Length;
            rest = args.Substring(n.Length).Trim();
        }
        return best;
    }

    private static Player FindPlayerByName(string name, Player exclude)
    {
        foreach (Player p in FindObjectsOfType<Player>(true))
        {
            if (p == exclude) continue;
            if (SameName(Clean(p.ChatName()), name)) return p;
        }
        return null;
    }

    private void HandleCommand(string message)
    {
        int space = message.IndexOf(' ');
        string cmd = (space < 0 ? message : message.Substring(0, space)).ToLowerInvariant();
        string args = space < 0 ? "" : message.Substring(space + 1).Trim();
        Player me = GameManager.Instance != null ? GameManager.Instance.player : null;
        RefreshSettings();

        switch (cmd)
        {
            case "/w":
            case "/whisper":
            {
                string rest;
                Player target = FindPlayerInArgs(args, me, out rest);
                if (target == null) Info("Player not found. Use: /w Name message");
                else SendWhisper(me, target, rest);
                break;
            }
            case "/r":
            case "/reply":
            {
                if (lastWhisperFrom.Length == 0) { Info("Nobody has whispered to you yet."); break; }
                Player target = FindPlayerByName(lastWhisperFrom, me);
                if (target == null) Info(lastWhisperFrom + " is not online.");
                else SendWhisper(me, target, args);
                break;
            }
            case "/mute":
            {
                string name = args.Trim('"').Trim();
                if (name.Length == 0) { Info("Use: /mute Name"); break; }
                if (me != null && SameName(name, Clean(me.ChatName()))) { Info("You cannot mute yourself."); break; }
                muted.Add(name.ToLowerInvariant());
                SaveSettings();
                Info("Muted " + name + ". Use /unmute " + name + " to undo.");
                break;
            }
            case "/unmute":
            {
                string name = args.Trim('"').Trim();
                if (name.Length == 0) { Info("Use: /unmute Name"); break; }
                if (muted.Remove(name.ToLowerInvariant())) { SaveSettings(); Info("Unmuted " + name + "."); }
                else Info(name + " was not muted.");
                break;
            }
            case "/mutelist":
            {
                Info(muted.Count == 0 ? "You have not muted anyone." : "Muted: " + string.Join(", ", new List<string>(muted).ToArray()));
                break;
            }
            case "/report":
                DoReport(me, args);
                break;
            case "/bye":
            case "/leave":
                NpcTalk.End(true);
                break;
            case "/filter":
            {
                string a = args.ToLowerInvariant();
                if (a == "on") filterOn = true;
                else if (a == "off") filterOn = false;
                else { Info("Language filter is " + (filterOn ? "ON" : "OFF") + ". Use: /filter on  or  /filter off"); break; }
                SaveSettings();
                Info("Language filter " + (filterOn ? "ON" : "OFF") + ".");
                break;
            }
            case "/chatlog":
            {
                string a = args.ToLowerInvariant();
                if (a == "on") AlwaysShowLog = true;
                else if (a == "off") AlwaysShowLog = false;
                else { Info("Recent messages on screen are " + (AlwaysShowLog ? "ON" : "OFF") + ". Use: /chatlog on  or  /chatlog off"); break; }
                Info("Recent messages on screen " + (AlwaysShowLog ? "ON" : "OFF") + ".");
                break;
            }
            case "/help":
            {
                Info("/w Name message - private message");
                Info("/r message - reply to the last whisper");
                Info("/mute Name, /unmute Name, /mutelist");
                Info("/report Name reason - report a player");
                Info("/bye - stop talking to an NPC");
                Info("/filter on|off - hide bad words");
                Info("/chatlog on|off - show the last messages on screen without opening the chat");
                break;
            }
            default:
                Info("Unknown command. Type /help.");
                break;
        }
    }

    private void SendWhisper(Player me, Player target, string message)
    {
        if (me == null) return;
        if (target == me) { Info("You cannot whisper yourself."); return; }
        if (message.Length == 0) { Info("Use: /w Name message"); return; }
        if (ChatBlocked()) return;
        if (!RateOk()) return;

        string targetName = Clean(target.ChatName());
        AddLine("<color=#E1A6FF>To <b>" + targetName + "</b>:</color> " + message, true);

        if (me.Object != null && me.Object.Id.IsValid && me.HasStateAuthority) me.RpcChatWhisper(targetName, message);
    }

    // ------------------------------------------------------------------
    // Ventana de mensajes
    // ------------------------------------------------------------------

    private void Refresh()
    {
        dirty = false;
        if (logText == null) return;

        float now = Time.unscaledTime;
        List<string> visible = new List<string>();
        bool always = alwaysShow;
        int maxLines = (!IsTyping && always) ? AlwaysVisibleLines : VisibleLines;
        for (int i = lines.Count - 1; i >= 0 && visible.Count < maxLines; i--)
        {
            if (!IsTyping && !always)
            {
                // Sin "siempre visible": los mensajes normales se van pronto; NPCs, misiones y avisos duran mas
                float limit = lines[i].important ? ImportantVisibleSeconds : IdleVisibleSeconds;
                if (now - lines[i].time > limit) break;
            }
            visible.Add(lines[i].text);
        }
        visible.Reverse();

        logText.text = string.Join("\n", visible.ToArray());
        panelBackground.color = new Color(0f, 0f, 0f, IsTyping ? 0.55f : 0f);

        // Con el chat cerrado el texto se ve pero NO bloquea los clics del juego
        if (panelGroup != null) panelGroup.blocksRaycasts = IsTyping;
    }

    // ------------------------------------------------------------------
    // UI por código
    // ------------------------------------------------------------------

    private static RectTransform Stretch(GameObject go, float left, float right, float top, float bottom)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    private void BuildUi()
    {
        canvasObject = new GameObject("ChatCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Panel abajo al centro
        panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvasObject.transform, false);
        RectTransform prt = panel.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0.5f, 0f);
        prt.anchorMax = new Vector2(0.5f, 0f);
        prt.pivot = new Vector2(0.5f, 0f);
        prt.anchoredPosition = new Vector2(0f, 24f);
        prt.sizeDelta = new Vector2(760f, 260f);
        panelBackground = panel.GetComponent<Image>();
        panelBackground.color = new Color(0f, 0f, 0f, 0f);
        panelBackground.raycastTarget = false; // los clics pasan a través del chat
        panelGroup = panel.AddComponent<CanvasGroup>();
        panelGroup.blocksRaycasts = false;

        // Zona de mensajes (recorta lo que se sale por arriba)
        GameObject logArea = new GameObject("Log", typeof(RectTransform), typeof(RectMask2D));
        logArea.transform.SetParent(panel.transform, false);
        Stretch(logArea, 8f, 8f, 6f, 48f);

        GameObject logObject = new GameObject("LogText", typeof(RectTransform), typeof(TextMeshProUGUI));
        logObject.transform.SetParent(logArea.transform, false);
        Stretch(logObject, 0f, 0f, 0f, 0f);
        logText = logObject.GetComponent<TextMeshProUGUI>();
        logText.fontSize = 20;
        logText.alignment = TextAlignmentOptions.BottomLeft;
        logText.textWrappingMode = TextWrappingModes.Normal;
        logText.overflowMode = TextOverflowModes.Overflow;
        logText.richText = true;
        logText.raycastTarget = false;
        logText.outlineWidth = 0.2f;
        logText.outlineColor = new Color32(0, 0, 0, 255);
        logText.text = "";

        BuildInputField();
    }

    private void BuildInputField()
    {
        // Se crea apagado: TMP_InputField necesita sus textos asignados antes de encenderse
        inputObject = new GameObject("Input", typeof(RectTransform), typeof(Image));
        inputObject.SetActive(false);
        inputObject.transform.SetParent(panel.transform, false);

        RectTransform irt = inputObject.GetComponent<RectTransform>();
        irt.anchorMin = new Vector2(0f, 0f);
        irt.anchorMax = new Vector2(1f, 0f);
        irt.pivot = new Vector2(0.5f, 0f);
        irt.anchoredPosition = new Vector2(0f, 6f);
        irt.sizeDelta = new Vector2(-16f, 38f);
        inputObject.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 0.9f);

        GameObject viewport = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(inputObject.transform, false);
        RectTransform vrt = Stretch(viewport, 10f, 10f, 4f, 4f);

        GameObject placeholderObject = new GameObject("Placeholder", typeof(RectTransform), typeof(TextMeshProUGUI));
        placeholderObject.transform.SetParent(viewport.transform, false);
        Stretch(placeholderObject, 0f, 0f, 0f, 0f);
        TextMeshProUGUI placeholder = placeholderObject.GetComponent<TextMeshProUGUI>();
        placeholder.fontSize = 20;
        placeholder.fontStyle = FontStyles.Italic;
        placeholder.color = new Color(1f, 1f, 1f, 0.4f);
        placeholder.alignment = TextAlignmentOptions.Left;
        placeholder.textWrappingMode = TextWrappingModes.NoWrap;
        placeholder.text = "Type a message and press Enter...";
        placeholder.raycastTarget = false;

        GameObject textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(viewport.transform, false);
        Stretch(textObject, 0f, 0f, 0f, 0f);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = 20;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Left;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.richText = false;
        text.raycastTarget = false;

        field = inputObject.AddComponent<TMP_InputField>();
        field.textViewport = vrt;
        field.textComponent = text;
        field.placeholder = placeholder;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.characterLimit = MaxLength;
        field.richText = false;
        field.onEndEdit.AddListener(OnEndEdit);
    }
}
