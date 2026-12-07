using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Mochila de paga por CUENTA: la que elijas se pone sola en el heroe activo (cualquiera), no solo en uno.
/// - La eleccion se guarda en la nube (llave "AccountBackpack").
/// - Solo se aplica si la cuenta realmente la compro (lista del servidor).
/// - Se crea sola; no hay que agregarla a ningun objeto.
/// </summary>
public class AccountBackpack : MonoBehaviour
{
    const string Key = "AccountBackpack";
    static AccountBackpack instance;
    static List<string> owned;          // null = aun no se lee
    static bool loading;
    float nextCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
    }

    static void OnScene(Scene s, LoadSceneMode m)
    {
        if (instance != null) return;
        var go = new GameObject("AccountBackpack");
        instance = go.AddComponent<AccountBackpack>();
        DontDestroyOnLoad(go);
    }

    void OnDestroy() { if (instance == this) { instance = null; owned = null; loading = false; } }

    public static void Choose(string name) { CloudPrefs.SetString(Key, name); }
    public static void SetOwned(List<string> list) { owned = list != null ? new List<string>(list) : new List<string>(); }

    void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + 2f;

        if (!SupabaseAuth.IsLoggedIn) return;
        if (owned == null) { if (!loading) StartCoroutine(Load()); return; }

        string chosen = PlayerPrefs.GetString(Key, "");
        if (string.IsNullOrEmpty(chosen) || !owned.Contains(chosen)) return;

        Player pl = GameManager.Instance != null ? GameManager.Instance.player : null;
        if (pl == null || pl.isDead || pl.Object == null || !pl.Object.Id.IsValid || !pl.HasStateAuthority) return;
        if (SaveLoadSystem.Instance == null || !SaveLoadSystem.Instance.InitialLoadComplete) return;
        if (pl.gear != null && pl.gear.holder != null && pl.gear.holder.itemName == chosen) return;

        PlayerInventory inv = pl.GetComponent<PlayerInventory>();
        if (inv != null) EquipNow(pl, inv, chosen);
    }

    IEnumerator Load()
    {
        loading = true;
        yield return BackpackApi.GetOwned((ok, list) => { if (ok) SetOwned(list); });
        loading = false; // si fallo, owned sigue null y se reintenta
    }

    /// <summary>Busca (o crea) la mochila en el inventario del heroe y la equipa.</summary>
    public static void EquipNow(Player pl, PlayerInventory inv, string name)
    {
        if (pl == null || inv == null || inv.inventory == null) return;
        GearItem pack = inv.inventory.Find(i => i != null && i.itemName == name);
        if (pack == null)
        {
            BackpackApi.Def def = null;
            foreach (var d in BackpackApi.Catalog) if (d.name == name) def = d;
            if (def == null) return;
            pack = BackpackApi.NewItem(def);
            inv.inventory.Add(pack);
        }
        pl.UpdateGear(pack);
        if (pl.gear != null) pl.gear.EquipmentChanged();
        inv.InventoryUpdated?.Invoke();
    }
}
