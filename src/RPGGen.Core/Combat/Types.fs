namespace RPGGen.Core


/// Someone entering a fight, before initiative is rolled.
type Entrant =
    { Id: CharacterId
      Side: Side
      Zone: Zone option } // None for party members

/// One thing done in a round (#400): the order played (None for what no order asked for: a death save, a lost turn, a
/// condition's end), the dice it rolled and the events it made.
type RoundAct =
    { Order: PlannedAction option
      Rolls: RollResult list
      Events: Event list }

/// One combatant's turn: what they did, in order.
type RoundTurn =
    { Who: CharacterId
      Acts: RoundAct list }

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
        /// What came before the first turn: who turned hostile and the fight's start, on round 1.
        Opening: Event list
        /// Each combatant's turn in initiative order (#210, #400), so a turn's dice and what they did stay with it even
        /// where a roll names someone else (a spell's saving throw names its target).
        Turns: RoundTurn list
        /// What came after the last turn: opportunity attacks as the party leaves, morale, the end of a fight that the
        /// party fled or yielded.
        Ending: RoundAct
        /// The foes a hero's won act told to give up (#398): they may make a morale save at the round's end.
        Demanded: CharacterId list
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
    }
