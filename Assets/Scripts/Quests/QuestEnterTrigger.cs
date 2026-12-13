using UnityEngine;

/// <summary>
/// Poner en el portal/teletransportador (mismo objeto con el trigger). questKey: "forestportal".
/// Cuenta cuando el jugador LOCAL entra.
/// </summary>
public class QuestEnterTrigger : MonoBehaviour
{
    public string questKey = "forestportal";

    private void Hit(GameObject other)
    {
        Player p = other.GetComponentInParent<Player>();
        if (p == null || GameManager.Instance == null || p != GameManager.Instance.player) return;
        NpcQuests.OnEnter(questKey);
    }
    private void OnTriggerEnter(Collider c) { Hit(c.gameObject); }
    private void OnTriggerEnter2D(Collider2D c) { Hit(c.gameObject); }
}
