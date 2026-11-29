using Game.Core.Domain;

namespace Game.Core.Engine;

/// <summary>Random token pools from the enemy spec (one stack per draw).</summary>
public static class TokenPoolRules
{
    private static readonly TokenType[] GenericBuff =
        [TokenType.Strength, TokenType.Defense, TokenType.Dexterity, TokenType.Stealth];

    private static readonly TokenType[] GenericDebuff =
        [TokenType.Weaken, TokenType.Vulnerability, TokenType.Clumsy, TokenType.Exposition];

    private static readonly TokenType[] Control =
        [TokenType.Hypnosis, TokenType.Dizzy, TokenType.Confusion];

    private static readonly TokenType[] FullBuff = [.. GenericBuff, TokenType.Regeneration];

    private static readonly TokenType[] FullDebuff =
        [.. GenericDebuff, .. Control, TokenType.Burn, TokenType.Bleeding, TokenType.Corrosion];

    public static IReadOnlyList<TokenType> Resolve(RandomTokenPool pool) => pool switch
    {
        RandomTokenPool.GenericBuff => GenericBuff,
        RandomTokenPool.Control => Control,
        RandomTokenPool.FullBuff => FullBuff,
        RandomTokenPool.FullDebuff => FullDebuff,
        _ => GenericDebuff,
    };
}
