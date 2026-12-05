# Erumperem

Turn-based combat RPG with an overworld exploration layer and a party of playable heroes.

## Heroes

**Matsuda**:
The third playable hero (full name Maria Matsuda), a support/debuffer whose epithet is "The Star".
_Avoid_: Maria, The Star (as a name)

**Wulfric**:
The starting playable hero, epithet "Splintered Knight".

**Buck**:
A playable hero, epithet "The Gunslinger".

**Epithet**:
A hero's title, shown as the name of their skill tree (e.g. "The Star").
_Avoid_: Nickname

## Combat

**Action Shot**:
The camera sequence that presents a combatant using an active skill; nothing else (DoT ticks, passives, turn-start effects) triggers one. Actor Focus: the camera zooms in on the actor, who plays the attack animation. Target Focus: a near-instant snap that frames every affected combatant while they play their reaction. Return: the camera eases back to the battle overview.
_Avoid_: Camera setting, cutscene

**Token**:
A stacking status on a combatant that decays one stack at end of turn; either a buff or a debuff.
_Avoid_: Status effect

**Confusion**:
A debuff token: at turn start each of the holder's skills may swap target side (Ally↔Enemy, Self→None) for the rest of that turn.

**Accuracy**:
A skill's chance to hit; a hit is what deals damage. Rolled separately from the chance to apply a token. Can exceed 100%.
_Avoid_: Hit chance (as a synonym for token application chance)

## Enemies

**Enemy**:
A non-boss opponent. Has Health, Defense and Critical Chance, exactly four skills (Weak, Strong, Weak Special, Strong Special) and one passive.

**Boss**:
An opponent with several actions per turn, four powerful skills plus one Unique, and four passives. Spawns with a fixed escort of other opponents. Its stats grow with the Corruption Tier.

**Unique**:
A boss's fifth skill, with its own usage condition (e.g. only when an ally died), outside the normal skill pick.

**Escort**:
The fixed set of opponents a boss enters battle with. A boss fighting as another boss's escort brings no escort of its own.

**Mutated Steed**:
The first boss.
_Avoid_: Horse Boss

**Chimera**:
The second boss.
_Avoid_: Dog

**Ankoku Matsuda**:
The third boss: a corrupted version of Matsuda; never the playable hero.
_Avoid_: Matsuda (for the boss)

**Beacon**:
An enemy that applies random control tokens.
_Avoid_: Beacon of Hope, Beacon of Desire

**Forged Robot**:
An enemy that applies Burn.
_Avoid_: Forget Robot

**Obsticken**:
An enemy whose hits buff its allies.
_Avoid_: Obisticken

**Defense**:
A combatant stat: the percentage of incoming damage removed (25% Defense takes 75% of the damage).
_Avoid_: Defense token (that is the buff)

**Defense token**:
A buff token that raises damage reduction while it lasts. Not the Defense stat.

**Corruption Tier**:
The level reached by the corruption bar; each tier raises accuracy and critical chance for everyone and makes bosses stronger.

**Weak**:
An enemy's basic skill: low damage, the one the enemy picks most often.
_Avoid_: Weak attack, light attack

**Strong**:
An enemy's heavier skill: more damage than its Weak, picked less often.
_Avoid_: Hard attack (that is the animation), heavy attack

**Weak Special**:
An enemy's first special skill ("Especial 1").

**Strong Special**:
An enemy's second special skill ("Especial 2").

**Hard Attack**:
The heavy attack animation. Enemies that have one play it for their Strong and Strong Special; everything else plays the regular attack animation.
_Avoid_: Strong (that is the skill)

**Variant**:
A recolour of an enemy with tuned numbers or different tokens (Miner: Citrine, Agate, Amethyst, Emerald; Fairy: Burnt, Ghost, Plant, Rotten).

## Game flow

**Intro Cutscene**:
The pre-rendered video that plays once when the player starts a New Game, before the first playable scene; skippable. Never plays on Continue or after a Reset Save.
_Avoid_: Cutscene (alone; ambiguous with Action Shot)

**Reset Save**:
A debug cheat that erases every piece of progress in the active save slot and restarts play from the New Game starting scene, without the Intro Cutscene.
_Avoid_: Reset exploration, F5 reset
