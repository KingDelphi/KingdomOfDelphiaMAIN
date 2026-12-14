using UnityEngine;

/// <summary>
/// Poner en cada NPC (necesita Collider, como Tio Juancho).
/// npcName: nombre exacto del NPC en NpcQuests (ej. "Alianza Delphi").
/// talkId: opcional. Dejar vacio, salvo el Coleccionista de la Fuente (mapa 12): "Collector@Fountain".
/// </summary>
public class QuestNpc : MonoBehaviour
{
    public string npcName;
    public string talkId;

    private void OnMouseDown()
    {
        if (string.IsNullOrEmpty(npcName)) { Debug.LogWarning("QuestNpc sin npcName en " + name); return; }
        NpcQuests.Interact(this, npcName, talkId);
        NpcTalk.Begin(npcName, transform); // abre la conversacion privada con la IA
    }
}
