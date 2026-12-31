namespace RPGGen.Core


/// Someone entering a fight, before initiative is rolled.
type Entrant =
    { Id: CharacterId
      Side: Side
      Zone: Zone option } // None for party members

/// One combatant's turn as it was: what is told of it must be true then, not at the round's end (#400).
type TurnTaken =
    {
        /// The world as the turn began.
        Began: World
        /// The turn's own events.
        Events: Event list
    }

type RoundOutcome =
    {
        World: World // after the round's events
        Rolls: RollResult list // in initiative order
        Events: Event list
        /// Combatants whose order code changed during the round: a target that had fallen or was not on the other
        /// side was swapped, or a foe with nobody to fight dodged (counted later as `foefallbacks`).
        Fallbacks: CharacterId list
        /// Orders code gave during the round to those who could not act as it began and could at their turn: healed,
        /// or freed (#360).
        Added: PlannedAction list
        /// Each combatant's turn in initiative order and the rolls it added (#210), so a turn's dice stay with it even
        /// where a roll names someone else (a spell's saving throw names its target). The rolls outside every turn
        /// (an opportunity attack as the party leaves, a refusal of someone outside the fight) are in `Rolls` only.
        Turns: (CharacterId * RollResult list) list
        /// Each combatant's turn as it was.
        Taken: Map<CharacterId, TurnTaken>
        /// The foes a hero's won act told to give up (#398): they may make a morale save at the round's end.
        Demanded: CharacterId list
        /// The foes that a hero killed with a melee blow, or with an act that code gave the hero, and the order that did it (#546).
        Felled: (PlannedAction * CharacterId) list
    }

/// One round page as played by code (#99): the fight started first on round 1, the defaults filled in, every turn
/// played. The Engine adds the Resolver's ops and `Combat.close` after it.
type RoundPlay =
    {
        /// The round this page plays.
        Round: int
        /// The fight as the round began (after FightBegan on round 1).
        Fight: Combat
        /// Every order played, the defaults included, in initiative order (the page's Actions).
        Orders: PlannedAction list
        /// Party members whose order came from code (the page's Defaulted).
        Defaulted: CharacterId list
        /// Foe turns whose order code changed (`RoundOutcome.Fallbacks` on the foe side; "foefallbacks").
        FoeFallbacks: int
        /// The round: initiative rolls first on round 1, then the turns; on round 1 the events start with the foes
        /// turning Hostile (if any were not), then FightBegan.
        Outcome: RoundOutcome
        /// Code's own lines for the turns that are a hero's try at something other than a blow (#400), by who took them.
        /// Empty until the Engine has written them (`TryLines`).
        Lines: Map<CharacterId, string>
        /// The foe who says a line on this page (`Aims.speaker`, #399), written by the Resolver, and what it wants.
        Speaks: (CharacterId * FoeAim) option
    }
