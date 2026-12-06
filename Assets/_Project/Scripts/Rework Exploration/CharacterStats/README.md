# Character Stats Items System

## Purpose

Implements the two concrete item categories from the combat item design
doc: **status-modifying items** (Health/Defense/Critical potions, charms,
and the five thematic multi-status items) and **skill tree reset items**.

Depends on: **Storage** (`IStorageable`), **Items** (`ItemDefinition`,
`IIITem`).

## What using an item does

Using an item applies it at once and removes one unit (`ItemUseFlowController`).
If `ItemDefinition.TryUse` returns false nothing was applied and the item is kept.

- **Skill tree reset**: removes the unlocked skills of one character or of all of them; the shared level is kept.
- **Health entries**: heal (or hurt, never below 1 HP) the active party immediately.
- **Defense / Critical / LifeSteal entries**: stored in `pending_combat_items.json` (save slot) and
  applied to both party members for the whole next battle by `CombatConsumableItems`, which also
  feeds the item icons shown in the token strips. Items with Health and other entries do both.

`CombatConsumableItems` resolves ids through `Resources/RealItemRegistry`: every item must be listed there.
Items no longer write permanent deltas to `character_stats.json`.

## Files

| File | Responsibility |
|---|---|
| `StatType.cs` | `Health` / `Defense` / `Critical` / `LifeSteal`. |
| `StatModifierType.cs` | `Absolute` (flat delta) / `Relative` (percentage of current value, `n/100`). |
| `StatModifierEntry.cs` | One stat change: `StatType` + `StatModifierType` + `Magnitude`. Individual-status items configure exactly one; thematic items configure several. |
| `CharacterStatsData.cs` | In-memory `StatType → float` view for a single character, unpacked from the shared file. |
| `CharacterStatsFileData.cs` | JSON DTO for the **single shared file** — a flat list of characters, each with a flat list of stats (JsonUtility cannot serialize `Dictionary` directly). |
| `CharacterStatsRepository.cs` | Static service: `LoadAll`, `SaveAll`, `DeleteFile`, `GetStatsForCharacter` (the "unpack by id" operation), and `ApplyModifiers` (the read-modify-write cycle items call). |
| `CharacterIdentityResolver.cs` | Returns a **placeholder character id**. The real lookup is commented out inside the method, ready to swap in later. |
| `SkillTreeResetScope.cs` | `General` / `CharacterSpecific`, matching "Reset Geral" vs. "Reset — BuckWyatt/Wulfric/Matsuda". |
| `StatusModifierItem.cs` | Concrete `ItemDefinition`: instant health + effects for the next battle. |
| `PendingCombatItems.cs` | Used items waiting for the next battle (one file per save slot). |
| `SkillTreeResetItem.cs` | Concrete `ItemDefinition`: resets skill trees through `PlayerProgressionService`. |

## Editor-only additions

| File | Responsibility |
|---|---|
| `ItemEffectTestbed.cs` | Generic **Execute Effect** button for any `IIITem` — works for both `StatusModifierItem` and `SkillTreeResetItem`, since both go through the same interface method. |
| `CharacterStatsTestbed.cs` | **Dump Stats For ID**, **Apply Test Modifier** (single ad-hoc modifier, no item asset needed), and **Delete Stats File** buttons. |

## Intensity values

Items only store symbols (`+`, `++`, `--`...). Numbers live in `IntensityLibrary.asset` and follow
`REWORK_SKILLS_PLAN.md`: negatives are signed, Absolute Defense/Critical are fractions (0.03 = 3%),
Relative Defense/Critical/LifeSteal are percentage points, Relative Health is a percentage of max HP.
