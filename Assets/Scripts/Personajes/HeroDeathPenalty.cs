using UnityEngine;

/// <summary>
/// Penalización de XP al morir. Es el único lugar donde se cambia el porcentaje.
/// Se pierde un % de la XP que CUESTA el nivel actual y, si no alcanza, se baja de nivel.
/// Nunca se baja del nivel 1 ni queda XP negativa.
/// No es un componente: no hay que agregarlo a ningún prefab.
/// </summary>
public static class HeroDeathPenalty
{
    public const int PenaltyPercent = 20;

    /// <summary>
    /// costs[0] = XP para pasar del nivel 1 al 2, costs[1] = del 2 al 3, etc.
    /// Modifica nivel y XP del nivel. Devuelve la XP que realmente se perdió.
    /// </summary>
    public static int Apply(int[] costs, int maxLevel, ref int level, ref int levelExperience)
    {
        if (costs == null || costs.Length == 0) return 0;

        // En el nivel máximo no hay "siguiente nivel": se usa el costo del último escalón
        int lastStep = Mathf.Clamp(maxLevel - 2, 0, costs.Length - 1);
        int step = Mathf.Clamp(level - 1, 0, lastStep);

        int penalty = Mathf.Max(1, (int)((long)costs[step] * PenaltyPercent / 100));
        int lost = penalty;
        levelExperience -= penalty;

        // Bajar de nivel: se recupera la XP que costó el nivel anterior
        while (levelExperience < 0 && level > 1)
        {
            level--;
            levelExperience += costs[Mathf.Clamp(level - 1, 0, costs.Length - 1)];
        }

        // En el nivel 1 solo se pierde lo que haya
        if (levelExperience < 0)
        {
            lost += levelExperience;
            levelExperience = 0;
        }

        return Mathf.Max(0, lost);
    }
}
