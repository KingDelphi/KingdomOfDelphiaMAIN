using UnityEngine;

/// <summary>
/// Para NPCs que NO tienen QuestNpc (por ejemplo Tio Juancho): al hacer clic abre la conversacion privada.
/// npcName: nombre exacto, ej. "Tio Juancho". Necesita Collider, como el resto de NPCs.
/// </summary>
public class NpcTalkTrigger : MonoBehaviour
{
    public string npcName = "Tio Juancho";

    private void OnMouseDown()
    {
        NpcTalk.Begin(npcName, transform);
    }
}
