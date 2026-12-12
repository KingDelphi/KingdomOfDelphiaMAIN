using System;
using System.Collections;

/// <summary>Pregunta al servidor si la tienda esta abierta para este jugador. No es un componente.</summary>
public static class StoreStatusApi
{
    /// <summary>done(abierta). Si no se pudo preguntar, devuelve true (el servidor igual bloquea el pago).</summary>
    public static IEnumerator IsOpen(Action<bool> done)
    {
        long status = 0; string text = null; bool net = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/store_open_for_me", "{}", null,
            (s, t, n) => { status = s; text = t; net = n; });

        bool known = !net && status >= 200 && status < 300 && text != null;
        done(!(known && text.Trim() == "false"));
    }
}
