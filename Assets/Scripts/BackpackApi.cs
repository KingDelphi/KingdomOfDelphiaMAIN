using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Mochilas de paga (por cuenta). Pregunta al servidor cuales compro la cuenta.
/// No es un componente: no hay que agregarlo a ningun objeto.
/// </summary>
public static class BackpackApi
{
    public class Def
    {
        public string name; public int bonus; public string price; public GearItem.Rarity rarity; public string key;
        public Def(string n, int b, string p, GearItem.Rarity r, string k) { name = n; bonus = b; price = p; rarity = r; key = k; }
    }

    // Deben coincidir con CarryCapacity.BackpackBonus y con el SQL (supabase_diamond_store.sql)
    public static readonly Def[] Catalog =
    {
        new Def("Traveler's Backpack", 1600, "$1.99", GearItem.Rarity.Uncommon, "backpack_traveler"),
        new Def("Explorer's Backpack", 2600, "$3.99", GearItem.Rarity.SemiRare, "backpack_explorer"),
        new Def("Hoarder's Backpack",  4500, "$6.99", GearItem.Rarity.Rare, "backpack_hoarder"),
    };

    [Serializable] private class ListDto { public List<string> items; }

    /// <summary>done(ok, nombres de mochilas compradas)</summary>
    public static IEnumerator GetOwned(Action<bool, List<string>> done)
    {
        long status = 0; string text = null; bool netError = false;
        yield return SupabaseAuth.AuthedRequest("POST", "/rest/v1/rpc/my_backpacks", "{}", null,
            (s, t, n) => { status = s; text = t; netError = n; });

        if (!netError && status >= 200 && status < 300)
        {
            try
            {
                ListDto dto = JsonUtility.FromJson<ListDto>(text);
                done(true, dto != null && dto.items != null ? dto.items : new List<string>());
                yield break;
            }
            catch (Exception) { }
        }
        Debug.LogWarning("BackpackApi: no se pudo leer las mochilas (estado " + status + ").");
        done(false, new List<string>());
    }

    /// <summary>Crea el objeto mochila (peso negativo = identidad; la Capacity sale de CarryCapacity).</summary>
    public static GearItem NewItem(Def d)
    {
        return new GearItem(d.name, d.rarity, 0, 0, 0f, 0f, 0f, 0, 0, 0, 0, 0, 0, -d.bonus, 0, 0, 0f, GearItem.ItemType.Holder) { quantity = 1 };
    }
}
