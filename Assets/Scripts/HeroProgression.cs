using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UN SOLO LUGAR para el ritmo de progresión de los 9 héroes:
/// multiplicador de costo de XP, nivel que desbloquea al siguiente héroe y nivel máximo.
///
/// Costo para pasar del nivel L al L+1:  1.5 x L x (L+1) x multiplicador
///   (x1: 3, 9, 18, 30, 45...   x2.5: 8, 22, 45, 75, 112...)
///
/// Los scripts de cada héroe llaman a Apply() al iniciar y SOBREESCRIBEN sus valores
/// de maxLevel, unlockNextCharacterLevel y experienceRequiredPerLevel.
/// Por eso lo que diga el Inspector de esos tres campos ya no importa.
///
/// No es un componente: no hay que agregarlo a ningún prefab.
/// </summary>
public static class HeroProgression
{
    private const double BaseFactor = 1.5;

    private struct Rule
    {
        public string hero;
        public double multiplier;
        public int unlockLevel; // nivel que activa el "siguiente" héroe
        public int maxLevel;

        public Rule(string hero, double multiplier, int unlockLevel, int maxLevel)
        {
            this.hero = hero;
            this.multiplier = multiplier;
            this.unlockLevel = unlockLevel;
            this.maxLevel = maxLevel;
        }
    }

    // ================== VALORES DE BALANCE ==================
    private static readonly Rule[] Rules =
    {
        // Héroes básicos: desbloquean a su pareja en el nivel 10, tope 30
        new Rule("Cerebrito",              1.0, 10, 30),
        new Rule("Esqueletico",            1.0, 10, 30),
        new Rule("Lobin",                  1.0, 10, 30),
        new Rule("La Momia Verdulera",     1.0, 10, 30),

        // Héroes desbloqueados: suben 2.5 veces más lento, tope 40
        // (el nivel 25 está reservado para un desbloqueo futuro)
        new Rule("El Clerigo de la Cruz",      2.5, 25, 40),
        new Rule("El Soldado Bigotes",         2.5, 25, 40),
        new Rule("El Guardia de Acero",        2.5, 25, 40),
        new Rule("El Ninja de la Oscuridad",   2.5, 25, 40),

        // Tres Deseos: Rimbombante se desbloquea en el 99 (+ misión, más adelante)
        new Rule("Tres Deseos",            1.0, 99, 99),
    };

    private static readonly Dictionary<string, int[]> tables = new Dictionary<string, int[]>();

    private static bool TryFind(string hero, out Rule found)
    {
        foreach (Rule rule in Rules)
        {
            if (rule.hero == hero) { found = rule; return true; }
        }
        found = default(Rule);
        return false;
    }

    /// <summary>Nivel que activa el desbloqueo de este héroe (si no existe, devuelve 'fallback').</summary>
    public static int UnlockLevel(string hero, int fallback)
    {
        return TryFind(hero, out Rule rule) ? rule.unlockLevel : fallback;
    }

    /// <summary>Costo de XP de cada nivel. [0] = del nivel 1 al 2. Tiene maxLevel-1 entradas.</summary>
    public static int[] BuildTable(double multiplier, int maxLevel)
    {
        int[] costs = new int[Mathf.Max(1, maxLevel - 1)];
        for (int level = 1; level <= costs.Length; level++)
        {
            double cost = BaseFactor * level * (level + 1) * multiplier;
            costs[level - 1] = Mathf.Max(1, (int)System.Math.Round(cost, System.MidpointRounding.AwayFromZero));
        }
        return costs;
    }

    /// <summary>
    /// Pone en el héroe su nivel máximo, su nivel de desbloqueo y su tabla de XP.
    /// Si el nombre no está en la lista, no toca nada y avisa en la consola.
    /// </summary>
    public static void Apply(string hero, ref int maxLevel, ref int unlockNextCharacterLevel, ref int[] experienceRequiredPerLevel)
    {
        if (!TryFind(hero, out Rule rule))
        {
            Debug.LogWarning("HeroProgression: '" + hero + "' no está en la lista, se queda con los valores del Inspector.");
            return;
        }

        maxLevel = rule.maxLevel;
        unlockNextCharacterLevel = rule.unlockLevel;

        if (!tables.TryGetValue(hero, out int[] table))
        {
            table = BuildTable(rule.multiplier, rule.maxLevel);
            tables[hero] = table;
        }
        experienceRequiredPerLevel = table;
    }
}
