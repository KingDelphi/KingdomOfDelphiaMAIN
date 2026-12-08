using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Habla con el servidor (Supabase) para el Life Scroll: cuantos pergaminos hay y gastar uno para revivir.
/// El servidor decide todo (si el heroe esta muerto, si hay pergaminos, cuando caducan). Esto solo pregunta y avisa.
/// No es un componente: no hay que agregarlo a ningun objeto.
/// </summary>
public static class LifeScrollApi
{
    [Serializable] private class InfoDto { public int balance; public string next_expiry; }
    [Serializable] private class UseDto { public bool ok; public int scrolls_left; public int new_level; }
    [Serializable] private class UseBody { public string p_server; public string p_hero; }
    [Serializable] private class CostBody { public string p_hero; }
    [Serializable] private class ErrorDto { public string message; }

    /// <summary>done(ok, cantidad, fecha de vencimiento del proximo "AAAA-MM-DD" o vacio)</summary>
    public static IEnumerator GetInfo(Action<bool, int, string> done)
    {
        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/life_scroll_info", "{}", null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (!netError && status >= 200 && status < 300)
        {
            try
            {
                InfoDto info = JsonUtility.FromJson<InfoDto>(text);
                string expiry = info != null && !string.IsNullOrEmpty(info.next_expiry) && info.next_expiry.Length >= 10
                    ? info.next_expiry.Substring(0, 10) : "";
                done(true, info != null ? info.balance : 0, expiry);
                yield break;
            }
            catch (Exception) { }
        }

        Debug.LogWarning("LifeScrollApi: no se pudo leer el saldo (estado " + status + ").");
        done(false, 0, "");
    }

    /// <summary>done(ok, costo en pergaminos de revivir a ese heroe)</summary>
    public static IEnumerator GetCost(string hero, Action<bool, int> done)
    {
        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/revive_cost", JsonUtility.ToJson(new CostBody { p_hero = hero }), null,
            (s, t, n) => { status = s; text = t; netError = n; });
        int cost;
        if (!netError && status >= 200 && status < 300 && int.TryParse((text ?? "").Trim(), out cost) && cost > 0) { done(true, cost); yield break; }
        Debug.LogWarning("LifeScrollApi: no se pudo leer el costo (estado " + status + ").");
        done(false, 1);
    }

    /// <summary>done(ok, codigo de error, pergaminos que quedan). Codigos: no_scrolls, not_dead, error.</summary>
    public static IEnumerator UseScroll(string server, string hero, Action<bool, string, int> done)
    {
        string body = JsonUtility.ToJson(new UseBody { p_server = server, p_hero = hero });

        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/use_life_scroll", body, null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (!netError && status >= 200 && status < 300)
        {
            try
            {
                UseDto result = JsonUtility.FromJson<UseDto>(text);
                if (result != null && result.ok) { done(true, "", result.scrolls_left); yield break; }
            }
            catch (Exception) { }
        }

        string code = "error";
        if (!netError && !string.IsNullOrEmpty(text))
        {
            try
            {
                ErrorDto err = JsonUtility.FromJson<ErrorDto>(text);
                if (err != null && err.message != null)
                {
                    if (err.message.Contains("no life scrolls") || err.message.Contains("not enough life scrolls")) code = "no_scrolls";
                    else if (err.message.Contains("hero is not dead")) code = "not_dead";
                }
            }
            catch (Exception) { }
        }

        Debug.LogWarning("LifeScrollApi: no se pudo revivir (estado " + status + ", " + code + "): " + text);
        done(false, code, 0);
    }
}
