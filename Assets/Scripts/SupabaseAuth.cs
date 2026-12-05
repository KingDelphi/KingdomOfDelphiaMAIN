using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Registro e inicio de sesion con correo en Supabase.
/// Las funciones IEnumerator se usan con StartCoroutine(...) desde un MonoBehaviour.
/// Nunca se guarda ni se escribe en consola la contrasena ni los tokens.
/// </summary>
public static class SupabaseAuth
{
    // ===== Sesion actual (solo en memoria) =====
    public static string UserId { get; private set; }
    public static string Email { get; private set; }
    public static string Username { get; private set; }
    public static string AccessToken { get; private set; }
    public static string RefreshToken { get; private set; }
    private static float tokenExpiresAt;   // momento (Time.realtimeSinceStartup) en que conviene renovar el token
    private static bool refreshing;
    public static bool IsLoggedIn { get { return !string.IsNullOrEmpty(AccessToken) && !string.IsNullOrEmpty(UserId); } }

    public static void SignOut()
    {
        UserId = null; Email = null; Username = null; AccessToken = null; RefreshToken = null;
        tokenExpiresAt = 0f;
    }

    public class AuthResult
    {
        public bool ok;
        public bool needsEmailConfirmation;
        public string error; // mensaje en ingles para mostrar al jugador
    }

    // ===== Clases para leer y escribir JSON =====
    [Serializable] private class UserInfo { public string id; public string email; }
    [Serializable] private class AuthResponse
    {
        public string access_token; public string refresh_token; public int expires_in; public UserInfo user;
        public string id; public string email;                 // el registro sin sesion devuelve el usuario aqui
        public string msg; public string message; public string error_code;
        public string error; public string error_description;
    }
    [Serializable] private class RefreshBody { public string refresh_token; }
    [Serializable] private class SignInBody { public string email; public string password; }
    [Serializable] private class SignUpData { public string username; }
    [Serializable] private class SignUpBody { public string email; public string password; public SignUpData data; }
    [Serializable] private class NameBody { public string p_name; }
    [Serializable] private class ProfileRow { public string username; }
    [Serializable] private class ProfileList { public ProfileRow[] items; }

    // ===== Validaciones (tambien las repite el servidor) =====
    public static bool IsValidEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        email = email.Trim();
        int at = email.IndexOf('@');
        return at > 0 && email.IndexOf('.', at) > at + 1 && !email.EndsWith(".") && !email.Contains(" ");
    }

    public static bool IsValidUsername(string username, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(username) || username.Length < 3 || username.Length > 16)
        {
            error = "Username must be 3 to 16 characters.";
            return false;
        }
        foreach (char c in username)
        {
            bool letter = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
            bool digit = c >= '0' && c <= '9';
            if (!letter && !digit)
            {
                error = "Username can only use letters and numbers.";
                return false;
            }
        }
        return true;
    }

    // ===== Peticion generica =====
    private static IEnumerator Send(string method, string path, string jsonBody, bool withUserToken,
                                    Action<long, string, bool> done, string prefer = null)
    {
        using (var request = new UnityWebRequest(SupabaseConfig.ProjectUrl + path, method))
        {
            if (jsonBody != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("apikey", SupabaseConfig.PublishableKey);
            if (withUserToken && !string.IsNullOrEmpty(AccessToken))
                request.SetRequestHeader("Authorization", "Bearer " + AccessToken);
            if (!string.IsNullOrEmpty(prefer)) request.SetRequestHeader("Prefer", prefer);
            request.timeout = 15;

            yield return request.SendWebRequest();

            bool networkError = request.result == UnityWebRequest.Result.ConnectionError;
            done(request.responseCode, request.downloadHandler.text, networkError);
        }
    }

    private static string FriendlyError(long status, string body)
    {
        AuthResponse r = null;
        try { r = JsonUtility.FromJson<AuthResponse>(body); } catch (Exception) { }

        string code = r != null ? r.error_code : null;
        string text = r != null ? (r.msg ?? r.message ?? r.error_description ?? r.error) : null;

        switch (code)
        {
            case "invalid_credentials": return "Wrong email or password.";
            case "email_not_confirmed": return "Please confirm your email first.";
            case "user_already_exists":
            case "email_exists": return "That email is already registered.";
            case "weak_password": return "That password is too weak. Use at least 8 characters.";
            case "over_request_rate_limit":
            case "over_email_send_rate_limit": return "Too many attempts. Wait a moment and try again.";
            case "validation_failed": return "Please check your email and password.";
            case "signup_disabled": return "Registration is closed right now.";
        }

        if (!string.IsNullOrEmpty(text) && text.Contains("Database error saving new user"))
            return "That username is not available.";

        return "Something went wrong (" + status + "). Please try again.";
    }

    // ===== Nombre libre? =====
    public static IEnumerator IsUsernameAvailable(string username, Action<bool, string> done)
    {
        string body = JsonUtility.ToJson(new NameBody { p_name = username });
        long status = 0; string text = null; bool netError = false;

        yield return Send("POST", "/rest/v1/rpc/username_available", body, false,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (netError) { done(false, "Cannot reach the server. Check your connection."); yield break; }
        if (status != 200) { done(false, "Could not check the username. Please try again."); yield break; }

        done(text != null && text.Trim() == "true", null);
    }

    // ===== Registro =====
    public static IEnumerator SignUp(string email, string password, string username, Action<AuthResult> done)
    {
        email = (email ?? "").Trim();
        username = (username ?? "").Trim();

        if (!IsValidEmail(email)) { done(Fail("Please enter a valid email.")); yield break; }
        string nameError;
        if (!IsValidUsername(username, out nameError)) { done(Fail(nameError)); yield break; }
        if (string.IsNullOrEmpty(password) || password.Length < 8) { done(Fail("Password must be at least 8 characters.")); yield break; }

        bool available = false; string availError = null;
        yield return IsUsernameAvailable(username, (a, e) => { available = a; availError = e; });
        if (availError != null) { done(Fail(availError)); yield break; }
        if (!available) { done(Fail("That username is already taken.")); yield break; }

        string body = JsonUtility.ToJson(new SignUpBody { email = email, password = password, data = new SignUpData { username = username } });
        long status = 0; string text = null; bool netError = false;
        yield return Send("POST", "/auth/v1/signup", body, false, (s, t, n) => { status = s; text = t; netError = n; });

        if (netError) { done(Fail("Cannot reach the server. Check your connection.")); yield break; }
        if (status != 200) { done(Fail(FriendlyError(status, text))); yield break; }

        AuthResponse response = JsonUtility.FromJson<AuthResponse>(text);
        if (response != null && !string.IsNullOrEmpty(response.access_token))
        {
            AuthResult loaded = null;
            yield return StartSession(response, email, r => loaded = r);
            done(loaded);
            yield break;
        }

        // La cuenta se creo pero falta confirmar el correo
        done(new AuthResult { ok = true, needsEmailConfirmation = true });
    }

    // ===== Inicio de sesion =====
    public static IEnumerator SignIn(string email, string password, Action<AuthResult> done)
    {
        email = (email ?? "").Trim();
        if (!IsValidEmail(email)) { done(Fail("Please enter a valid email.")); yield break; }
        if (string.IsNullOrEmpty(password)) { done(Fail("Please enter your password.")); yield break; }

        string body = JsonUtility.ToJson(new SignInBody { email = email, password = password });
        long status = 0; string text = null; bool netError = false;
        yield return Send("POST", "/auth/v1/token?grant_type=password", body, false, (s, t, n) => { status = s; text = t; netError = n; });

        if (netError) { done(Fail("Cannot reach the server. Check your connection.")); yield break; }
        if (status != 200) { done(Fail(FriendlyError(status, text))); yield break; }

        AuthResponse response = JsonUtility.FromJson<AuthResponse>(text);
        if (response == null || string.IsNullOrEmpty(response.access_token) || response.user == null)
        {
            done(Fail("Something went wrong. Please try again."));
            yield break;
        }

        AuthResult result = null;
        yield return StartSession(response, email, r => result = r);
        done(result);
    }

    // Guarda la sesion y lee el nombre oficial desde la tabla de perfiles (no desde datos editables)
    private static IEnumerator StartSession(AuthResponse response, string email, Action<AuthResult> done)
    {
        UserId = response.user != null ? response.user.id : null;
        Email = email;
        AccessToken = response.access_token;
        RefreshToken = response.refresh_token;
        SetExpiry(response.expires_in);

        if (string.IsNullOrEmpty(UserId))
        {
            SignOut();
            done(Fail("Something went wrong. Please try again."));
            yield break;
        }

        long status = 0; string text = null; bool netError = false;
        yield return Send("GET", "/rest/v1/profiles?select=username&user_id=eq." + UnityWebRequest.EscapeURL(UserId), null, true,
            (s, t, n) => { status = s; text = t; netError = n; });

        string username = null;
        if (!netError && status == 200)
        {
            ProfileList list = null;
            try { list = JsonUtility.FromJson<ProfileList>("{\"items\":" + text + "}"); } catch (Exception) { }
            if (list != null && list.items != null && list.items.Length > 0) username = list.items[0].username;
        }

        if (string.IsNullOrEmpty(username))
        {
            SignOut();
            done(Fail(netError ? "Cannot reach the server. Check your connection." : "Your account has no username. Please contact support."));
            yield break;
        }

        Username = username;
        done(new AuthResult { ok = true });
    }

    private static void SetExpiry(int expiresInSeconds)
    {
        // Se renueva 60 s antes de que venza (si el servidor no dice, se asume 1 hora)
        int seconds = expiresInSeconds > 120 ? expiresInSeconds : 3600;
        tokenExpiresAt = Time.realtimeSinceStartup + seconds - 60f;
    }

    /// <summary>Renueva el token de acceso con el refresh token. done(true) si hay sesion valida.</summary>
    public static IEnumerator RefreshSession(Action<bool> done)
    {
        if (refreshing)
        {
            while (refreshing) yield return null;
            done(IsLoggedIn);
            yield break;
        }

        if (string.IsNullOrEmpty(RefreshToken)) { done(false); yield break; }

        refreshing = true;
        string body = JsonUtility.ToJson(new RefreshBody { refresh_token = RefreshToken });
        long status = 0; string text = null; bool netError = false;
        yield return Send("POST", "/auth/v1/token?grant_type=refresh_token", body, false,
            (s, t, n) => { status = s; text = t; netError = n; });

        bool ok = false;
        if (!netError && status == 200)
        {
            AuthResponse response = null;
            try { response = JsonUtility.FromJson<AuthResponse>(text); } catch (Exception) { }
            if (response != null && !string.IsNullOrEmpty(response.access_token))
            {
                AccessToken = response.access_token;
                if (!string.IsNullOrEmpty(response.refresh_token)) RefreshToken = response.refresh_token;
                SetExpiry(response.expires_in);
                ok = true;
            }
        }

        refreshing = false;
        done(ok);
    }

    /// <summary>
    /// Peticion con la sesion del jugador. Renueva el token solo si hace falta y reintenta una vez.
    /// done(status, texto, errorDeRed)
    /// </summary>
    public static IEnumerator AuthedRequest(string method, string path, string jsonBody, string prefer,
                                            Action<long, string, bool> done)
    {
        if (!IsLoggedIn) { done(401, "", false); yield break; }

        if (Time.realtimeSinceStartup >= tokenExpiresAt)
            yield return RefreshSession(ok => { });

        long status = 0; string text = null; bool netError = false;
        yield return Send(method, path, jsonBody, true, (s, t, n) => { status = s; text = t; netError = n; }, prefer);

        if (!netError && status == 401)
        {
            bool refreshed = false;
            yield return RefreshSession(ok => refreshed = ok);
            if (refreshed)
                yield return Send(method, path, jsonBody, true, (s, t, n) => { status = s; text = t; netError = n; }, prefer);
        }

        done(status, text, netError);
    }

    private static AuthResult Fail(string message)
    {
        return new AuthResult { ok = false, error = message };
    }
}
