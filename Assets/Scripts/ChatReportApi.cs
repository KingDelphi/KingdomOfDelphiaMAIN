using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Envia un reporte de chat a Supabase (funcion report_chat). No es un componente.</summary>
public static class ChatReportApi
{
    [Serializable] public class Ev { public string who; public string text; public bool whisper; public int ago; }
    [Serializable] private class Body
    {
        public string p_server, p_reporter_name, p_reported_name, p_reason;
        public List<Ev> p_evidence;
    }
    [Serializable] private class ErrorDto { public string message; }

    /// <summary>done(ok, codigo). Codigos: "", too_many, invalid, login, error.</summary>
    public static IEnumerator Send(string server, string reporter, string reported, string reason,
                                   List<Ev> evidence, Action<bool, string> done)
    {
        string json = JsonUtility.ToJson(new Body
        {
            p_server = server ?? "", p_reporter_name = reporter, p_reported_name = reported,
            p_reason = reason, p_evidence = evidence
        });

        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/report_chat", json, null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (!netError && status >= 200 && status < 300) { done(true, ""); yield break; }

        string code = status == 401 ? "login" : "error";
        try
        {
            ErrorDto err = JsonUtility.FromJson<ErrorDto>(text);
            if (err != null && err.message != null)
            {
                if (err.message.Contains("too many")) code = "too_many";
                else if (err.message.Contains("invalid")) code = "invalid";
            }
        }
        catch (Exception) { }
        Debug.LogWarning("ChatReportApi: status " + status + " " + text);
        done(false, code);
    }
}
