using System;
using System.Collections;
using UnityEngine;

/// <summary>Abre el pago de Stripe para un producto de la tienda. No es un componente.</summary>
public static class PaymentApi
{
    [Serializable] class Body { public string product; }
    [Serializable] class Reply { public string url; public string error; }

    /// <summary>done(ok, mensaje). Si ok, ya se abrio el navegador con la pagina de pago.</summary>
    public static IEnumerator Buy(string product, Action<bool, string> done)
    {
        long status = 0; string text = null; bool net = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/functions/v1/create-checkout", JsonUtility.ToJson(new Body { product = product }), null,
            (s, t, n) => { status = s; text = t; net = n; });

        Reply r = null;
        try { r = JsonUtility.FromJson<Reply>(text); } catch (Exception) { }

        if (!net && status >= 200 && status < 300 && r != null && !string.IsNullOrEmpty(r.url))
        {
            Application.OpenURL(r.url);
            done(true, "Payment page opened in your browser.");
            yield break;
        }

        string msg = "Could not start the payment. Please try again.";
        if (net) msg = "No connection. Please try again.";
        else if (r != null)
        {
            if (r.error == "limit") msg = "You reached the monthly limit of 20 Life Scrolls.";
            else if (r.error == "owned") msg = "You already own this backpack.";
            else if (r.error == "rate_limited") msg = "Too many attempts. Please wait a few minutes and try again.";
            else if (r.error == "store_closed") msg = "This game is in beta and sales are not available yet.";
            else if (r.error == "not_configured") msg = "Purchases are not available yet.";
        }
        Debug.LogWarning("PaymentApi: " + status + " " + text);
        done(false, msg);
    }
}
