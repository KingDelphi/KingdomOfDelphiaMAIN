using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Pide la respuesta de un NPC a la Edge Function npc-chat de Supabase. No es un componente.</summary>
public static class NpcTalkApi
{
    [Serializable] public class Turn { public string r; public string t; }   // r: "u" jugador, "n" NPC
    [Serializable] private class Ctx { public int hp; public int others; }
    [Serializable] private class Body { public string npc; public string lang; public string message; public List<Turn> history; public Ctx ctx; }
    [Serializable] private class Reply { public string reply; public string source; }

    /// <summary>done(ok, texto)</summary>
    public static IEnumerator Ask(string npc, string message, List<Turn> history, int hpPercent, int others, Action<bool, string> done)
    {
        string json = JsonUtility.ToJson(new Body
        {
            npc = npc, lang = GameLanguage.Code, message = message, history = history,
            ctx = new Ctx { hp = hpPercent, others = others }
        });

        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/functions/v1/npc-chat", json, null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (!netError && status >= 200 && status < 300)
        {
            try
            {
                Reply r = JsonUtility.FromJson<Reply>(text);
                if (r != null && !string.IsNullOrEmpty(r.reply)) { done(true, r.reply); yield break; }
            }
            catch (Exception) { }
        }
        Debug.LogWarning("NpcTalkApi: status " + status + " " + text);
        done(false, "");
    }
}
