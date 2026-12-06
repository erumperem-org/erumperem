using System;

namespace Game.Core.Domain;

/// <summary>
/// Regras de HP dos heróis que atravessam a fronteira overworld ↔ combate.
/// Puro (sem Unity) para poder ser testado; a Unity só chama estes métodos.
/// </summary>
public static class CombatHitPointCarryover
{
    /// <summary>HP com que um herói caído numa vitória volta ao overworld.</summary>
    public const int DownedVictoryHitPoints = 1;

    /// <summary>HP inicial no combate: o HP salvo, limitado ao máximo de combate.</summary>
    public static int ResolveStartHitPoints(float savedCurrentHp, int combatMaxHp)
    {
        return Math.Clamp((int)Math.Round(savedCurrentHp), 0, Math.Max(0, combatMaxHp));
    }

    /// <summary>
    /// HP gravado no overworld ao terminar a luta. Herói caído numa vitória volta com
    /// <see cref="DownedVictoryHitPoints"/>; numa derrota a party volta à vila curada, para nunca
    /// entrar morta no combate seguinte. O resultado é limitado ao máximo do overworld.
    /// </summary>
    public static float ResolvePostCombatHitPoints(int combatCurrentHp, int overworldMaxHp, bool alliesWon)
    {
        int maxHitPoints = Math.Max(0, overworldMaxHp);
        if (!alliesWon)
        {
            return maxHitPoints;
        }

        int hitPoints = combatCurrentHp <= 0 ? DownedVictoryHitPoints : combatCurrentHp;
        return Math.Clamp(hitPoints, 0, maxHitPoints);
    }
}
