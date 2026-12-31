# Each class from level 1 to 5, as a player meets it (#582)

31 December 2026. `spikes/classes-1-to-5/play.fsx` (no model) makes one hero of each of the twelve classes by the form's rules, raises them to level 5, and at each level prints the line of the page, the Party page, `/ask`, the plain blow and each power the class can ask for (three rounds each, against a creature that outlasts them), what the storyteller is told of it, and both rests with everything spent. Read by eye against the SRD. `heroes-read.md` did the sheets alone, `growth-read.md` the levels.

## What is right

No number differs from the SRD beyond the cuts already in `rules-cuts.md`:

- hit points, proficiency, slots, the increase at level 4, the uses and dice of each feature at each level;
- blows: Extra Attack at 5 for the five classes that have it, four blows with an Action Surge, a monk's extra blow, Flurry's two, one Sneak Attack a turn;
- a Rage's damage and half harm in the round after too; Reckless Attack open to blows for one round; Patient Defense and Step of the Wind take the place of the extra blow;
- rests: one use back or all of them, as each feature says; pact slots on a short rest; a bard's dice on a short rest from level 5.

Not played here, because other tests do: spells (`what-spells-do.md`), Turn Undead with undead there, a poisoned friend.

## Mended

**`/ask` did not know the hero's powers.** "What does Rage do?" was answered with the uses that are left. "What does Extra Attack do?", "what powers do I have?" and "do I have a Fighting Style?" went to the DM, who is sent the class and the level and no feature, and could only guess from the D&D it knows, with powers that this game has not. Now code answers all three in the words of the Party page (`Ask.powersOf`, `powerAsked`), says at which level a feature comes, and says of those below that the game has no rules for them. The whole question must be of the power, so "what put the king in such a rage?" is still the DM's. A hero who is named, or who asks, is answered for first ("Wren does not have Extra Attack. Bram has ..."). Left: a hero who is called Rage.

## Not in the game

In `rules-cuts.md`, but the player is told of none before they ask (Wild Shape alone is on the Party page: "This game has no rules for it"). In brackets: the class and level where a D&D player would look for it.

| Class | Not in the game |
|---|---|
| All | a subclass and its features (3), feats other than the increase (4; code picks the two abilities), species, a background's skills and feat |
| Barbarian | Weapon Mastery (1), Primal Knowledge (3), Fast Movement (5) |
| Bard | Expertise (2) |
| Cleric | Divine Order (1) |
| Druid | Primal Order, Druidic (1), Wild Shape and Wild Companion (2), Wild Resurgence (5) |
| Fighter | Fighting Style, Weapon Mastery (1), Tactical Shift (5) |
| Monk | Unarmored Movement (2), Slow Fall (4) |
| Paladin | Weapon Mastery (1), Fighting Style (2), Faithful Steed's free cast (5; the spell itself is there) |
| Ranger | Weapon Mastery (1), Deft Explorer, Fighting Style (2) |
| Rogue | Weapon Mastery, Thieves' Cant (1), Cunning Action's Hide and Dash beside a blow (2), Cunning Strike (5) |
| Sorcerer | Font of Magic, Metamagic (2), Sorcerous Restoration (5) |
| Warlock | Eldritch Invocations (1) |
| Wizard | the spellbook, Ritual Adept (1), Scholar (2), Memorize Spell (5) |

`/ask` now says so of most of them by name (`Features.notInGame`). It does not for those whose words are the story's too (Expertise, Scholar, Druidic, Thieves' Cant, Faithful Steed, Wild Companion, Divine Order, Primal Order), for Ritual Adept (ritual spells are cast without a slot outside a fight), nor for the species: these questions go to the DM.

**What a player notices:** level 3 brings a fighter, a barbarian, a monk or a rogue no choice, and a fighter only hit points; a warlock has no invocations; a druid cannot take a beast's shape, though the storyteller is told "Druid 5" and may write as if they can. Whether the Party page should say this before anybody asks is a question of taste.
