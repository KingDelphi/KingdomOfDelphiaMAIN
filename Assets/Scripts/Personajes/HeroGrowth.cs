using System;
using System.Text;
using UnityEngine;

/// <summary>Stats que un héroe gana por sus niveles (sin base ni equipo).</summary>
public class HeroStatBonus
{
    public int hp, mana;
    public int physicalAttack, demonAttack, hollyAttack;
    public int physicalDefense, demonDefense, hollyDefense;
    public float movementSpeed, criticalChance, criticalBonus, weight;
}

/// <summary>
/// Crecimiento de los héroes: PARTE FIJA + PARTE VARIABLE decidida por el "ADN".
///
/// ANTI-REROLL: no hay tiradas al azar al subir de nivel.
/// El ADN se calcula siempre a partir de servidor + cuenta + héroe.
/// El punto extra de cada nivel depende solo de (ADN, nivel).
/// Morir, bajar de nivel, volver a subir, reiniciar el juego o borrar el progreso
/// da exactamente el mismo resultado.
///
/// OJO: este código viaja dentro del juego. En la versión con servidor,
/// el ADN y las stats deben decidirse en el servidor.
///
/// AVISO: después de la beta, cambiar DnaVersion o las opciones/pesos de un héroe
/// cambia el reparto de héroes que ya existen.
/// </summary>
public static class HeroGrowth
{
    private const string DnaVersion = "delphia-adn-v1";

    private enum Stat { Hp, Mana, PhysicalAttack, DemonAttack, HollyAttack, PhysicalDefense, DemonDefense, HollyDefense }

    private struct Option
    {
        public Stat stat;
        public int chance; // las opciones de cada héroe suman 100
        public int amount; // cuánto da el punto extra

        public Option(Stat stat, int chance, int amount)
        {
            this.stat = stat;
            this.chance = chance;
            this.amount = amount;
        }
    }

    private class Growth
    {
        // Fijo en cada nivel
        public int hp, mana;
        public float movementSpeed, criticalChance, criticalBonus, weight;

        // Fijo cada 100 niveles (30 = +30 cada 100 niveles)
        public int physicalAttack, demonAttack, hollyAttack, physicalDefense;

        // Un punto extra por nivel: el ADN elige una de estas opciones
        public Option[] extra;
    }

    // ================== VALORES DE BALANCE ==================

    private static Growth GetGrowth(string heroName)
    {
        switch (heroName)
        {
            case "Cerebrito":
                return new Growth
                {
                    hp = 5, mana = 2, demonAttack = 30,
                    movementSpeed = 0.005f, criticalChance = 0.00425f, criticalBonus = 0.004f, weight = -4.5f,
                    extra = new[]
                    {
                        new Option(Stat.DemonAttack, 20, 1),
                        new Option(Stat.DemonDefense, 35, 1),
                        new Option(Stat.PhysicalDefense, 15, 1),
                        new Option(Stat.Mana, 30, 2)
                    }
                };

            case "Esqueletico":
                return new Growth
                {
                    hp = 6, mana = 1, physicalAttack = 30,
                    movementSpeed = 0.005f, criticalChance = 0.004f, criticalBonus = 0.0035f, weight = -6f,
                    extra = new[]
                    {
                        new Option(Stat.PhysicalAttack, 20, 1),
                        new Option(Stat.PhysicalDefense, 20, 1),
                        new Option(Stat.DemonDefense, 35, 1),
                        new Option(Stat.Mana, 25, 2)
                    }
                };

            case "La Momia Verdulera":
                return new Growth
                {
                    hp = 7, mana = 1, physicalAttack = 30,
                    movementSpeed = 0.005f, criticalChance = 0.0045f, criticalBonus = 0.00425f, weight = -7.5f,
                    extra = new[]
                    {
                        new Option(Stat.PhysicalAttack, 20, 1),
                        new Option(Stat.PhysicalDefense, 25, 1),
                        new Option(Stat.DemonDefense, 30, 1),
                        new Option(Stat.Mana, 25, 2)
                    }
                };

            case "Lobin":
                return new Growth
                {
                    hp = 10, mana = 1, physicalAttack = 30, physicalDefense = 20,
                    movementSpeed = 0.005f, criticalChance = 0.0025f, criticalBonus = 0.0025f, weight = -12f,
                    extra = new[]
                    {
                        new Option(Stat.PhysicalAttack, 20, 1),
                        new Option(Stat.PhysicalDefense, 25, 1),
                        new Option(Stat.Hp, 30, 3),
                        new Option(Stat.Mana, 25, 2)
                    }
                };

            case "Tres Deseos":
                return new Growth
                {
                    hp = 5, mana = 2, demonAttack = 30, hollyAttack = 30,
                    movementSpeed = 0.005f, criticalChance = 0.00125f, criticalBonus = 0.00125f, weight = -6f,
                    extra = new[]
                    {
                        new Option(Stat.HollyAttack, 25, 1),
                        new Option(Stat.DemonAttack, 25, 1),
                        new Option(Stat.DemonDefense, 20, 1),
                        new Option(Stat.HollyDefense, 20, 1),
                        new Option(Stat.Mana, 10, 2)
                    }
                };

            // PROVISIONAL: copia de Cerebrito, ajustar al balancear
            case "El Clerigo de la Cruz":
                return new Growth
                {
                    hp = 5, mana = 2, demonAttack = 30,
                    movementSpeed = 0.005f, criticalChance = 0.00425f, criticalBonus = 0.004f, weight = -4.5f,
                    extra = new[]
                    {
                        new Option(Stat.DemonAttack, 20, 1),
                        new Option(Stat.DemonDefense, 35, 1),
                        new Option(Stat.PhysicalDefense, 15, 1),
                        new Option(Stat.Mana, 30, 2)
                    }
                };

            // PROVISIONAL: copia de Esqueletico, ajustar al balancear
            case "El Soldado Bigotes":
                return new Growth
                {
                    hp = 6, mana = 1, physicalAttack = 30,
                    movementSpeed = 0.005f, criticalChance = 0.004f, criticalBonus = 0.0035f, weight = -6f,
                    extra = new[]
                    {
                        new Option(Stat.PhysicalAttack, 20, 1),
                        new Option(Stat.PhysicalDefense, 20, 1),
                        new Option(Stat.DemonDefense, 35, 1),
                        new Option(Stat.Mana, 25, 2)
                    }
                };

            // PROVISIONAL: copia de Lobin, ajustar al balancear
            case "El Guardia de Acero":
                return new Growth
                {
                    hp = 10, mana = 1, physicalAttack = 30, physicalDefense = 20,
                    movementSpeed = 0.005f, criticalChance = 0.0025f, criticalBonus = 0.0025f, weight = -12f,
                    extra = new[]
                    {
                        new Option(Stat.PhysicalAttack, 20, 1),
                        new Option(Stat.PhysicalDefense, 25, 1),
                        new Option(Stat.Hp, 30, 3),
                        new Option(Stat.Mana, 25, 2)
                    }
                };

            // PROVISIONAL: copia de La Momia Verdulera, ajustar al balancear
            case "El Ninja de la Oscuridad":
                return new Growth
                {
                    hp = 7, mana = 1, physicalAttack = 30,
                    movementSpeed = 0.005f, criticalChance = 0.0045f, criticalBonus = 0.00425f, weight = -7.5f,
                    extra = new[]
                    {
                        new Option(Stat.PhysicalAttack, 20, 1),
                        new Option(Stat.PhysicalDefense, 25, 1),
                        new Option(Stat.DemonDefense, 30, 1),
                        new Option(Stat.Mana, 25, 2)
                    }
                };


            default:
                return null;
        }
    }

    // =========================================================

    /// <summary>Calcula y aplica las stats por nivel al héroe del jugador local.</summary>
    public static void ApplyTo(Player player, int level)
    {
        if (player == null || player.Object == null || !player.HasStateAuthority) return;
        if (GameManager.Instance == null) return;

        string server = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
        string account = GameManager.Instance.GetPlayerName();
        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(account)) return;

        string heroName = SaveLoadSystem.GetHeroNameFromObject(player.gameObject);
        player.SetLevelBonus(Calculate(server, account, heroName, level));
    }

    /// <summary>Mismo servidor, cuenta, héroe y nivel = mismo resultado, siempre.</summary>
    public static HeroStatBonus Calculate(string server, string account, string heroName, int level)
    {
        var bonus = new HeroStatBonus();

        Growth growth = GetGrowth(heroName);
        if (growth == null)
        {
            Debug.LogWarning("HeroGrowth: no hay crecimiento definido para '" + heroName + "'.");
            return bonus;
        }

        int levelsGained = Mathf.Max(0, level - 1);

        bonus.hp = growth.hp * levelsGained;
        bonus.mana = growth.mana * levelsGained;
        bonus.physicalAttack = growth.physicalAttack * levelsGained / 100;
        bonus.demonAttack = growth.demonAttack * levelsGained / 100;
        bonus.hollyAttack = growth.hollyAttack * levelsGained / 100;
        bonus.physicalDefense = growth.physicalDefense * levelsGained / 100;

        bonus.movementSpeed = Scale(growth.movementSpeed, levelsGained);
        bonus.criticalChance = Scale(growth.criticalChance, levelsGained);
        bonus.criticalBonus = Scale(growth.criticalBonus, levelsGained);
        bonus.weight = Scale(growth.weight, levelsGained);

        ulong dna = CreateDna(server, account, heroName);
        for (int lvl = 2; lvl <= level; lvl++)
        {
            AddExtra(bonus, Pick(growth.extra, dna, lvl));
        }

        return bonus;
    }

    private static float Scale(float perLevel, int levels)
    {
        return (float)Math.Round((double)perLevel * levels, 4);
    }

    // Hash FNV-1a: estable entre sesiones y equipos (string.GetHashCode no lo garantiza)
    private static ulong CreateDna(string server, string account, string heroName)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(DnaVersion + "|" + server + "|" + account + "|" + heroName);

        unchecked
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in bytes)
            {
                hash ^= b;
                hash *= 1099511628211UL;
            }
            return hash;
        }
    }

    // Mezcla SplitMix64: convierte (ADN, nivel) en un número del 0 al 99
    private static Option Pick(Option[] options, ulong dna, int level)
    {
        int roll;
        unchecked
        {
            ulong x = dna + (ulong)level * 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            x ^= x >> 31;
            roll = (int)(x % 100UL);
        }

        foreach (Option option in options)
        {
            if (roll < option.chance) return option;
            roll -= option.chance;
        }
        return options[options.Length - 1];
    }

    private static void AddExtra(HeroStatBonus bonus, Option option)
    {
        switch (option.stat)
        {
            case Stat.Hp: bonus.hp += option.amount; break;
            case Stat.Mana: bonus.mana += option.amount; break;
            case Stat.PhysicalAttack: bonus.physicalAttack += option.amount; break;
            case Stat.DemonAttack: bonus.demonAttack += option.amount; break;
            case Stat.HollyAttack: bonus.hollyAttack += option.amount; break;
            case Stat.PhysicalDefense: bonus.physicalDefense += option.amount; break;
            case Stat.DemonDefense: bonus.demonDefense += option.amount; break;
            case Stat.HollyDefense: bonus.hollyDefense += option.amount; break;
        }
    }
}
