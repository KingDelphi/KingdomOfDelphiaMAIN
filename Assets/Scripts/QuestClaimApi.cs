using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Cobra la recompensa de una mision en Supabase (funcion claim_quest).
/// El servidor decide cuanto se paga y si ya se cobro. El juego solo aplica lo que responde.
/// No es un componente.
/// </summary>
public static class QuestClaimApi
{
    [Serializable] public class Result { public bool ok; public bool already; public int xp; public int gold; public string item; }
    [Serializable] private class Body { public string p_server; public string p_hero; public string p_quest; }
    [Serializable] private class ErrorDto { public string message; }

    /// <summary>done(ok, codigo, resultado). Codigos: "", too_fast, prereq, unknown, login, error.</summary>
    public static IEnumerator Claim(string questId, Action<bool, string, Result> done)
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.player == null) { done(false, "error", null); yield break; }

        string json = JsonUtility.ToJson(new Body
        {
            p_server = SaveLoadSystem.CleanServerName(gm.serverName),
            p_hero = SaveLoadSystem.GetHeroNameFromObject(gm.player.gameObject),
            p_quest = questId
        });

        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/claim_quest", json, null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (!netError && status >= 200 && status < 300)
        {
            try
            {
                Result r = JsonUtility.FromJson<Result>(text);
                if (r != null && r.ok) { done(true, "", r); yield break; }
            }
            catch (Exception) { }
        }

        string code = status == 401 ? "login" : "error";
        try
        {
            ErrorDto err = JsonUtility.FromJson<ErrorDto>(text);
            if (err != null && err.message != null)
            {
                if (err.message.Contains("too fast")) code = "too_fast";
                else if (err.message.Contains("prerequisite")) code = "prereq";
                else if (err.message.Contains("unknown quest")) code = "unknown";
            }
        }
        catch (Exception) { }
        Debug.LogWarning("QuestClaimApi: status " + status + " " + text);
        done(false, code, null);
    }

    public static string Message(string code)
    {
        switch (code)
        {
            case "too_fast": return "Not so fast, adventurer! Come back in a few seconds.";
            case "prereq": return "You have not finished the earlier task for this reward.";
            case "login": return "Your session expired. Please log in again.";
            default: return "The royal messengers could not reach the server. Try again in a moment.";
        }
    }

    /// <summary>Aplica lo que el servidor pago: XP, oro e item. Despues guarda la partida.</summary>
    public static void Apply(Result r)
    {
        if (r == null) return;
        if (r.already) { ChatSystem.Info("You already received this reward."); return; }

        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        PlayerInventory inv = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;

        if (p != null && r.xp > 0) { p.ReceiveExp(r.xp); ChatSystem.Info("You received " + r.xp + " XP."); }
        if (inv != null && r.gold > 0) { inv.AddGold(r.gold); ChatSystem.Info("You received " + r.gold + " gold."); }
        if (!string.IsNullOrEmpty(r.item))
        {
            GearItem item = GearItemManager.Instance != null ? GearItemManager.Instance.GetGearItemByName(r.item) : null;
            if (item != null && inv != null) { inv.AddItemToInventory(item); ChatSystem.Info("You received: " + r.item); }
            else { Debug.LogError("Recompensa: item '" + r.item + "' no esta en el GearItemManager."); ChatSystem.Info("(The reward item " + r.item + " is not available yet.)"); }
        }
        if (p != null && p.Object != null && p.Object.Id.IsValid && p.HasStateAuthority) p.SaveNow();
    }
}
