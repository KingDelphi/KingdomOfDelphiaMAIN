using System;
using System.Collections;
using UnityEngine;

/// <summary>Pregunta a Supabase si esta cuenta esta silenciada en el chat (my_chat_status). No es un componente.</summary>
public static class ChatStatusApi
{
    [Serializable] private class Dto { public bool muted; public string until; public string reason; }

    /// <summary>done(ok, silenciado, hasta en UTC (DateTime.MaxValue = para siempre), motivo)</summary>
    public static IEnumerator Check(Action<bool, bool, DateTime, string> done)
    {
        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/my_chat_status", "{}", null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (!netError && status >= 200 && status < 300)
        {
            try
            {
                Dto d = JsonUtility.FromJson<Dto>(text);
                if (d != null)
                {
                    DateTime until = DateTime.MaxValue;
                    if (!string.IsNullOrEmpty(d.until))
                    {
                        DateTime parsed;
                        if (DateTime.TryParse(d.until, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out parsed)) until = parsed;
                    }
                    done(true, d.muted, until, d.reason ?? "");
                    yield break;
                }
            }
            catch (Exception) { }
        }
        done(false, false, DateTime.MinValue, "");
    }
}
