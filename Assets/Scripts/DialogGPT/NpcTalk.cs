using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Conversacion privada con un NPC, como un susurro: lo que escribes y lo que contesta el NPC
/// lo ves SOLO tu (no sale por la red). Se abre al hacer clic en el NPC y se cierra con /bye,
/// al alejarte o al cambiar de mapa. Mientras esta abierta, lo que escribes en el chat (sin "/") va al NPC.
/// Se crea sola; no hay que agregarla a ningun objeto.
/// </summary>
public class NpcTalk : MonoBehaviour
{
    private const float MaxDistance = 12f;
    private const float SecondsBetweenMessages = 2f;
    private const int MaxTurns = 6;

    private static NpcTalk instance;
    private static string npc = "";
    private static Transform npcTransform;
    private static readonly List<NpcTalkApi.Turn> history = new List<NpcTalkApi.Turn>();
    private static bool busy;
    private static float lastSend = -10f;
    private static float nextCheck;

    private static readonly Regex Personal = new Regex(
        @"([a-z0-9._%+-]+@[a-z0-9.-]+\.[a-z]{2,})|(https?://|www\.)|(\+?\d[\d\s().-]{8,}\d)", RegexOptions.IgnoreCase);

    public static bool Active { get { return !string.IsNullOrEmpty(npc); } }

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
        GameObject go = new GameObject("NpcTalk");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<NpcTalk>();
    }

    /// <summary>La llaman QuestNpc y NpcTalkTrigger al hacer clic en un NPC.</summary>
    public static void Begin(string npcName, Transform where)
    {
        Ensure();
        if (string.IsNullOrEmpty(npcName)) return;
        if (npc == npcName) { npcTransform = where; return; }
        if (Active) End(false);

        npc = npcName;
        npcTransform = where;
        history.Clear();
        ChatSystem.Info("You are chatting privately with " + npc + ". Type to talk, /bye to leave.");
    }

    public static void End(bool announce)
    {
        if (!Active) { if (announce) ChatSystem.Info("You are not talking to an NPC."); return; }
        string name = npc;
        npc = ""; npcTransform = null; history.Clear();
        if (announce) ChatSystem.Info("You stopped talking to " + name + ".");
    }

    /// <summary>Lo llama ChatSystem con lo que escribe el jugador mientras hay conversacion abierta.</summary>
    public static void Send(string message)
    {
        if (!Active || instance == null) return;
        if (busy) { ChatSystem.Info(npc + " is still thinking..."); return; }
        if (Time.unscaledTime - lastSend < SecondsBetweenMessages) { ChatSystem.Info("Slow down a little."); return; }
        if (Personal.IsMatch(message))
        {
            ChatSystem.Info("Do not share personal data (email, phone, links) with NPCs.");
            return;
        }
        if (message.Length > 200) message = message.Substring(0, 200);

        lastSend = Time.unscaledTime;
        busy = true;
        string who = npc;
        ChatSystem.ToNpc(who, message);
        ChatSystem.NpcThinking(who);

        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        int hp = 100;
        if (p != null && p.hp > 0) hp = Mathf.Clamp(Mathf.RoundToInt(100f * p.currentHealth / p.hp), 0, 100);
        int others = Mathf.Max(0, Object.FindObjectsOfType<Player>().Length - 1);

        var sent = new List<NpcTalkApi.Turn>(history);
        instance.StartCoroutine(NpcTalkApi.Ask(who, message, sent, hp, others, (ok, reply) =>
        {
            busy = false;
            if (!Active || npc != who) return; // ya se cerro la conversacion
            if (ok)
            {
                ChatSystem.NpcWhisper(who, reply);
                history.Add(new NpcTalkApi.Turn { r = "u", t = message });
                history.Add(new NpcTalkApi.Turn { r = "n", t = reply });
                while (history.Count > MaxTurns * 2) history.RemoveAt(0);
            }
            else ChatSystem.Info(who + " does not answer right now. Try again in a moment.");
        }));
    }

    private void Update()
    {
        if (!Active || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;

        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        if (p == null || npcTransform == null) { End(true); return; }
        if (Vector3.Distance(p.transform.position, npcTransform.position) > MaxDistance) End(true);
    }
}
