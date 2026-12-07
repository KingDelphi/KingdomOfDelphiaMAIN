using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Recuperar contrasena (codigo por correo) y borrar cuenta. No es un componente.</summary>
public static class AccountApi
{
    [Serializable] class EmailBody { public string email; }
    [Serializable] class VerifyBody { public string type; public string email; public string token; }
    [Serializable] class PassBody { public string password; }
    [Serializable] class PwLogin { public string email; public string password; }
    [Serializable] class TokenDto { public string access_token; }

    static IEnumerator Send(string method, string path, string json, string bearer, Action<long, string, bool> done)
    {
        using (var req = new UnityWebRequest(SupabaseConfig.ProjectUrl + path, method))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json ?? "{}"));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", SupabaseConfig.PublishableKey);
            if (!string.IsNullOrEmpty(bearer)) req.SetRequestHeader("Authorization", "Bearer " + bearer);
            req.timeout = 15;
            yield return req.SendWebRequest();
            done(req.responseCode, req.downloadHandler.text, req.result == UnityWebRequest.Result.ConnectionError);
        }
    }

    /// <summary>Envia el codigo al correo. Siempre responde ok si hay conexion (no revela si el correo existe).</summary>
    public static IEnumerator SendResetCode(string email, Action<bool, string> done)
    {
        long st = 0; bool net = false; string txt = null;
        yield return Send("POST", "/auth/v1/recover", JsonUtility.ToJson(new EmailBody { email = (email ?? "").Trim() }), null, (s, t, n) => { st = s; txt = t; net = n; });
        if (net) { done(false, "No connection. Please try again."); yield break; }
        if (st == 429) { done(false, "Too many requests. Please wait a few minutes and try again."); yield break; }
        if (st >= 200 && st < 300) { done(true, ""); yield break; }
        done(false, "Could not send the code. Please try again.");
    }

    /// <summary>Verifica el codigo y pone la contrasena nueva.</summary>
    public static IEnumerator ResetPassword(string email, string code, string newPassword, Action<bool, string> done)
    {
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 8) { done(false, "Password must be at least 8 characters."); yield break; }
        long st = 0; bool net = false; string txt = null;
        yield return Send("POST", "/auth/v1/verify", JsonUtility.ToJson(new VerifyBody { type = "recovery", email = (email ?? "").Trim(), token = (code ?? "").Trim() }), null, (s, t, n) => { st = s; txt = t; net = n; });
        if (net) { done(false, "No connection. Please try again."); yield break; }
        TokenDto tok = null;
        try { tok = JsonUtility.FromJson<TokenDto>(txt); } catch (Exception) { }
        if (st < 200 || st >= 300 || tok == null || string.IsNullOrEmpty(tok.access_token)) { done(false, "Invalid or expired code."); yield break; }

        yield return Send("PUT", "/auth/v1/user", JsonUtility.ToJson(new PassBody { password = newPassword }), tok.access_token, (s, t, n) => { st = s; txt = t; net = n; });
        if (!net && st >= 200 && st < 300) { done(true, ""); yield break; }
        done(false, (txt != null && txt.Contains("different")) ? "The new password must be different from the old one." : "Could not change the password. Please try again.");
    }

    /// <summary>Comprueba la contrasena actual y borra la cuenta en el servidor.</summary>
    public static IEnumerator DeleteMyAccount(string password, Action<bool, string> done)
    {
        long st = 0; bool net = false; string txt = null;
        yield return Send("POST", "/auth/v1/token?grant_type=password", JsonUtility.ToJson(new PwLogin { email = SupabaseAuth.Email, password = password ?? "" }), null, (s, t, n) => { st = s; txt = t; net = n; });
        if (net) { done(false, "No connection. Please try again."); yield break; }
        if (st < 200 || st >= 300) { done(false, "Wrong password."); yield break; }

        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/delete_my_account", "{}", null, (s, t, n) => { st = s; txt = t; net = n; });
        if (!net && st >= 200 && st < 300) { done(true, ""); yield break; }
        done(false, "Could not delete the account. Please try again.");
    }
}
