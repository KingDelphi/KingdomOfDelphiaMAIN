/// <summary>
/// Datos publicos de conexion al proyecto de Supabase.
/// La clave "publishable" es publica por diseno (la proteccion esta en las reglas del servidor).
/// NUNCA pongas aqui la clave "secret" / "service_role".
/// </summary>
public static class SupabaseConfig
{
    public const string ProjectUrl = "https://iekjmswgleampizdompt.supabase.co";
    public const string PublishableKey = "sb_publishable_ZfORoADaturqxTxdvaEw-w_Vemf5PsP";
}
