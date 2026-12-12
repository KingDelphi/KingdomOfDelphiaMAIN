using UnityEngine;

/// <summary>
/// Teclas del juego que se apagan mientras el jugador escribe en el chat.
/// Usar TypingGate.KeyDown(...) en lugar de Input.GetKeyDown(...) en las teclas del juego.
/// </summary>
public static class TypingGate
{
    public static bool Typing { get { return ChatSystem.IsTyping; } }

    public static bool KeyDown(KeyCode key)
    {
        return !ChatSystem.IsTyping && Input.GetKeyDown(key);
    }

    public static bool Key(KeyCode key)
    {
        return !ChatSystem.IsTyping && Input.GetKey(key);
    }

    public static float AxisRaw(string axis)
    {
        return ChatSystem.IsTyping ? 0f : Input.GetAxisRaw(axis);
    }
}
