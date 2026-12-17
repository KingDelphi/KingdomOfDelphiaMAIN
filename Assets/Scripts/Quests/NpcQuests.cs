using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Misiones por datos para los NPCs nuevos (Alianza Delphi, Coleccionista, Rey, Delphium, Jurgentzu).
/// Para agregar una mision: añade un Quest(...) en BuildQuests(). Sin mas codigo.
/// Progreso guardado por servidor + cuenta + heroe con CloudPrefs (local + Supabase, igual que QuestSystem).
/// </summary>
public static class NpcQuests
{
    public enum Kind { Kill, Own, Talk, Click, Enter }

    public class Obj
    {
        public Kind kind; public string key; public int amount; public string label;
        public Obj(Kind k, string key, int amount, string label) { kind = k; this.key = key; this.amount = amount; this.label = label; }
    }

    public class Quest
    {
        public string id, npc, title, offer, progress, done;
        public int xp, gold;
        public List<Obj> objs = new List<Obj>();
    }

    [Serializable] private class Entry { public string id; public int status; public List<int> counts = new List<int>(); }
    [Serializable] private class Save { public List<Entry> entries = new List<Entry>(); }

    // ================== DATOS (editar aqui) ==================
    static readonly string[] Gods = {
        "Delphi Arceo", "Delphi, el Coleccionista de Memorias", "Delphi, el Fascinante", "Delphi, el Magnanimo",
        "Delphi, el Magnifico", "Delphi, el Rey de los Dioses", "Delphi, la Bestia Dorada", "La Quimera Delphi" };
    // En la Fuente (mapa 12) el Coleccionista usa talkId "Collector@Fountain" para no confundirse con el del mapa 7.
    const string CollectorFountainId = "Collector@Fountain";

    static List<Quest> all;
    public static List<Quest> All { get { if (all == null) all = BuildQuests(); return all; } }

    static Quest Q(string id, string npc, string title, int xp, int gold, string offer, string progress, string done, params Obj[] objs)
    {
        var q = new Quest { id = id, npc = npc, title = title, xp = xp, gold = gold, offer = offer, progress = progress, done = done };
        q.objs.AddRange(objs);
        return q;
    }

    static List<Quest> BuildQuests()
    {
        var l = new List<Quest>();
        string[] brass = { "Brass Helmet", "Brass Armor", "Brass Legs", "Brass Shield", "Brass Ring", "Brass Amulet" };
        var brassObjs = new List<Obj>();
        foreach (string b in brass) brassObjs.Add(new Obj(Kind.Own, b, 1, b));

        l.Add(Q("alianza1", "Alianza Delphi", "Weakened Destroyers", 400, 600,
            "Soldier! The Alliance of Delphi has a problem and you have a sword. Cull 20 Weakened Destroyers. Try not to become one of them.",
            "Still breathing? Good. The Weakened Destroyers are not gonna cull themselves. Twenty, remember.",
            "Twenty down! The Alliance salutes you. Here, your pay. Spend it before the quartermaster finds out we have it.",
            new Obj(Kind.Kill, "weakened destroyer", 20, "Weakened Destroyer")));
        l.Add(Q("alianza2", "Alianza Delphi", "Brass Armory", 900, 1500,
            "A soldier in rags is just a target with opinions. Gather the full Brass set: helmet, armor, legs, shield, ring and amulet, all in your pack. I keep them for the Alliance, and I will not take what you are wearing.",
            "Not all six yet! Helmet, armor, legs, shield, ring, amulet, in your pack and not on your body. Even the ring, yes.",
            "Now THAT looks like the Alliance! Shiny, sturdy and slightly ridiculous. Take your reward.",
            brassObjs.ToArray()));
        l.Add(Q("alianza3", "Alianza Delphi", "Down with the Quill", 1500, 2500,
            "One last order. Tolyn, la Pluma. He writes our defeats in ink and signs them with a flourish. End his career.",
            "Tolyn still holds the pen. Go and take it from him.",
            "The Quill is broken! History will be rewritten, and for once we get to hold the pen. Well fought, hero.",
            new Obj(Kind.Kill, "tolyn", 1, "Tolyn, la Pluma")));

        var godObjs = new List<Obj>();
        foreach (string g in Gods)
        {
            string id = g == "Delphi, el Coleccionista de Memorias" ? CollectorFountainId : g;
            godObjs.Add(new Obj(Kind.Talk, id, 1, "Talk to " + g));
        }
        l.Add(Q("coleccionista1", "Delphi, el Coleccionista de Memorias", "Memories of the Gods", 500, 800,
            "Ah, a new memory walks in! I collect them, you see. Go to the Fountain of the Castle and greet the eight Gods of Delphi. Their stories are missing from my shelf. Do keep your own memories dull, I have enough drama.",
            "Eight gods, adventurer, eight! I can still hear the gaps on my shelf.",
            "Wonderful, wonderful! I can almost smell the stories on you. Here is your reward, and a memory of my own: this moment.",
            godObjs.ToArray()));

        l.Add(Q("rey1", "Delphi, Rey de Delphia", "The Secret Book", 600, 1000,
            "Hear me, traveler! A book lies hidden in the north of the Secret Wedding. A king cannot go himself; the throne is too comfortable. Find it and open it.",
            "The book, subject. North of the Secret Wedding. It will not read itself.",
            "You found it! Splendid. The crown is pleased, and the crown is rarely pleased. Take this as thanks.",
            new Obj(Kind.Click, "book", 1, "Find the book in the Secret Wedding")));

        l.Add(Q("delphium1", "Delphium, el Creador del Tiempo", "Portal of the Forest", 600, 1000,
            "Time is kind to travelers who keep moving. In the Portal of the Forest of Delphia, a gate stands to the north. Step through it and see what the weave of time reveals.",
            "The gate is waiting in the north of the Portal of the Forest. It does not wait forever, but it waits long enough.",
            "You walked through time and returned. Well done, friend. The world is a little brighter for it. Accept this gift.",
            new Obj(Kind.Enter, "forestportal", 1, "Enter the portal in the Forest Portal")));

        l.Add(Q("jurgentzu1", "Jurgentzu, Rey Hades", "Wrath of the Delphitos", 2000, 3000,
            "Pathetic mortal. Two pests nibble at my domain: Delphito, el Bonito and Delphito, el Bebito. Remove them. I might even remember your name afterwards. Might.",
            "Still alive? Disappointing. The little Delphitos are still out there.",
            "Hmph. Efficient. Do not mistake my gratitude for kindness. Take your coin and leave my sight.",
            new Obj(Kind.Kill, "bonito", 1, "Delphito, el Bonito"),
            new Obj(Kind.Kill, "bebito", 1, "Delphito, el Bebito")));
        return l;
    }

    // Lineas de los NPCs sin mision pendiente (o cuando ya terminaron todo)
    static readonly Dictionary<string, string> Flavor = new Dictionary<string, string>
    {
        { "Delphi Arceo", "...Hm. You are here. That is all I have to say. For now." },
        { "Delphi, el Coleccionista de Memorias", "Another memory for the shelf! Do come back; I always have more shelf." },
        { "Delphi, el Fascinante", "Fascinating! Yes, I mean me. You may stare a little longer." },
        { "Delphi, el Magnanimo", "Welcome, welcome! I forgive you in advance for anything you do today!" },
        { "Delphi, el Magnifico", "Behold the magnificent me! Do not worry, applause is optional. Mostly." },
        { "Delphi, el Rey de los Dioses", "KNEEL. ...Or just nod. My knees hurt too, honestly." },
        { "Delphi, la Bestia Dorada", "Grrr... I mean, hello. I only growl at people I like." },
        { "La Quimera Delphi", "We are three. We have three opinions. We still welcome you." },
        { "Alianza Delphi", "The Alliance has no more orders for you, hero. Enjoy the peace while it lasts." },
        { "Delphi, Rey de Delphia", "The throne is warm and the kingdom is calm. Do not ruin it, traveler." },
        { "Delphium, el Creador del Tiempo", "The threads of time hum when you pass. It is a good song." },
        { "Jurgentzu, Rey Hades", "Leave. My patience is not a renewable resource." },
    };

    // ================== PROGRESO ==================
    static string loadedKey; static Save save;

    static string Key()
    {
        var gm = GameManager.Instance;
        if (gm == null || gm.player == null) return null;
        string server = SaveLoadSystem.CleanServerName(gm.serverName);
        string account = gm.GetPlayerName();
        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(account)) return null;
        return "NpcQuests_" + server + "_" + account + "_" + SaveLoadSystem.GetHeroNameFromObject(gm.player.gameObject);
    }

    static Save Data()
    {
        string k = Key();
        if (k == null) return null;
        if (k != loadedKey)
        {
            loadedKey = k; save = null;
            try { if (PlayerPrefs.HasKey(k)) save = JsonUtility.FromJson<Save>(PlayerPrefs.GetString(k)); } catch { }
            if (save == null) save = new Save();
        }
        return save;
    }

    static void Persist()
    {
        if (loadedKey == null || save == null) return;
        CloudPrefs.SetString(loadedKey, JsonUtility.ToJson(save)); // local + Supabase
        PlayerPrefs.Save();
    }

    static Entry GetEntry(Quest q, bool create)
    {
        Save d = Data(); if (d == null) return null;
        foreach (Entry e in d.entries) if (e.id == q.id) { while (e.counts.Count < q.objs.Count) e.counts.Add(0); return e; }
        if (!create) return null;
        var n = new Entry { id = q.id, status = 0 };
        for (int i = 0; i < q.objs.Count; i++) n.counts.Add(0);
        d.entries.Add(n);
        return n;
    }

    static string Norm(string s) { return string.IsNullOrEmpty(s) ? "" : s.Replace("(Clone)", "").Trim().ToLowerInvariant(); }

    static int Current(Quest q, Entry e, int i)
    {
        Obj o = q.objs[i];
        if (o.kind == Kind.Own) return Owns(o.key) ? 1 : 0;
        return Mathf.Min(o.amount, e.counts[i]);
    }

    // Cuenta items en la mochila, SIN contar los equipados
    static bool Owns(string itemName) { return QuestItems.Count(itemName) >= 1; }

    static bool Complete(Quest q, Entry e)
    {
        for (int i = 0; i < q.objs.Count; i++) if (Current(q, e, i) < q.objs[i].amount) return false;
        return true;
    }

    /// <summary>Mision activa de este NPC, o la siguiente por empezar, o null si ya termino todas.</summary>
    static Quest CurrentFor(string npc, out Entry entry)
    {
        entry = null;
        foreach (Quest q in All)
        {
            if (q.npc != npc) continue;
            Entry e = GetEntry(q, false);
            if (e != null && e.status == 2) continue;
            entry = e; return q;
        }
        return null;
    }

    // ================== EVENTOS ==================
    static void Bump(Kind kind, string key, bool contains)
    {
        Save d = Data(); if (d == null) return;
        string nk = Norm(key);
        bool changed = false;
        foreach (Quest q in All)
        {
            Entry e = GetEntry(q, false);
            if (e == null || e.status != 1) continue;
            for (int i = 0; i < q.objs.Count; i++)
            {
                Obj o = q.objs[i];
                if (o.kind != kind || e.counts[i] >= o.amount) continue;
                string ok = Norm(o.key);
                if (contains ? nk.Contains(ok) : nk == ok)
                {
                    e.counts[i]++; changed = true;
                    if (o.amount > 1) ChatSystem.Info(o.label + ": " + e.counts[i] + "/" + o.amount);
                    if (Complete(q, e)) ChatSystem.Info("Objectives complete: " + q.title + ". Return to " + q.npc + ".");
                }
            }
        }
        if (changed) Persist();
    }

    public static void OnKill(string monsterName) { Bump(Kind.Kill, monsterName, true); }
    public static void OnTalk(string talkId) { Bump(Kind.Talk, talkId, false); }
    public static void OnClick(string key) { Bump(Kind.Click, key, false); }
    public static void OnEnter(string key) { Bump(Kind.Enter, key, false); }

    // ================== DIALOGO ==================
    static bool busy;

    public static void Interact(MonoBehaviour host, string npc, string talkId)
    {
        if (Data() == null) { ChatSystem.Npc(npc, "..."); return; }
        OnTalk(string.IsNullOrEmpty(talkId) ? npc : talkId);

        Entry e;
        Quest q = CurrentFor(npc, out e);
        if (q == null)
        {
            string line;
            ChatSystem.Npc(npc, Flavor.TryGetValue(npc, out line) ? line : "Hello, adventurer.");
            return;
        }
        if (e == null || e.status == 0)
        {
            e = GetEntry(q, true); e.status = 1; Persist();
            ChatSystem.Npc(npc, q.offer);
            ChatSystem.Info("New quest: " + q.title);
            return;
        }
        if (Complete(q, e))
        {
            if (busy) return;
            host.StartCoroutine(TurnIn(npc, q, e));
            return;
        }
        ChatSystem.Npc(npc, q.progress);
    }

    // Quita los items que la mision pide (Kind.Own). Nunca quita los equipados.
    static bool TakeOwned(Quest q)
    {
        var names = new List<string>();
        foreach (Obj o in q.objs) if (o.kind == Kind.Own) names.Add(o.key);
        if (names.Count == 0) return true;
        int[] amounts = new int[names.Count];
        for (int i = 0; i < amounts.Length; i++) amounts[i] = 1;
        if (!QuestItems.Take(names.ToArray(), amounts)) return false;
        ChatSystem.Info("You handed over: " + string.Join(", ", names.ToArray()));
        return true;
    }

    // La recompensa la decide y la recuerda el servidor (claim_quest). Las cifras de xp/gold de arriba
    // son solo informativas: mantenerlas iguales a Supabase/supabase_quest_claims.sql.
    static IEnumerator TurnIn(string npc, Quest q, Entry e)
    {
        busy = true;
        QuestClaimApi.Result res = null; string code = "error";
        yield return QuestClaimApi.Claim(q.id, (ok, c, r) => { code = c; if (ok) res = r; });
        busy = false;

        if (res == null) { ChatSystem.Npc(npc, QuestClaimApi.Message(code)); yield break; }

        if (!res.already && !TakeOwned(q)) Debug.LogWarning("NpcQuests: no se pudieron quitar los items de " + q.id);
        e.status = 2;
        ChatSystem.Npc(npc, q.done);
        QuestClaimApi.Apply(res);
        ChatSystem.Info("Quest completed: " + q.title);
        Persist();

        // Si este NPC tiene otra mision, la ofrece de una vez (sin tener que hablarle otra vez)
        Entry nextEntry;
        Quest next = CurrentFor(npc, out nextEntry);
        if (next != null && (nextEntry == null || nextEntry.status == 0))
        {
            yield return new WaitForSeconds(1.2f); // para que se lea primero la recompensa
            nextEntry = GetEntry(next, true);
            if (nextEntry != null && nextEntry.status == 0)
            {
                nextEntry.status = 1; Persist();
                ChatSystem.Npc(npc, next.offer);
                ChatSystem.Info("New quest: " + next.title);
            }
        }
    }

    public static void FillCompleted(List<string> titles)
    {
        if (Data() == null) return;
        foreach (Quest q in All)
        {
            Entry e = GetEntry(q, false);
            if (e != null && e.status == 2) titles.Add(q.title);
        }
    }

    // ================== TRACKER (tecla J) ==================
    public static void FillTracker(List<string> lines)
    {
        if (Data() == null) return;
        foreach (Quest q in All)
        {
            Entry e = GetEntry(q, false);
            if (e == null || e.status != 1) continue;
            lines.Add("<b><color=#FFD54F>" + q.title + "</color></b>");
            if (Complete(q, e)) { lines.Add("<color=#8BE28B>- Return to " + q.npc + "</color>"); continue; }
            for (int i = 0; i < q.objs.Count; i++)
            {
                int cur = Current(q, e, i);
                bool ok = cur >= q.objs[i].amount;
                string txt = q.objs[i].label + (q.objs[i].amount > 1 ? " " + cur + "/" + q.objs[i].amount : "");
                lines.Add((ok ? "<color=#8BE28B>- " : "- ") + txt + (ok ? "</color>" : ""));
            }
        }
    }
}
