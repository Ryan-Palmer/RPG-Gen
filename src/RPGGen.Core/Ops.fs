namespace RPGGen.Core

/// What the Resolver model asks for. Ops are requests: code validates each one (Decide.fs) and turns it into
/// events with any dice already rolled.
///
/// Ids: references use existing ids only (the per-turn JSON schema makes them enums). New things get their id
/// from their name in code (Slug.unique), so the model never invents ids. A new thing can still be used on the
/// page it appears: places and destinations accept "here" (the party's location after the earlier ops), new
/// characters bring their own gear, and the picture's cast is whoever is present after commit.
///
/// One path per mechanic: attack damage and rests are rolled by code from the Interpreter's actions, so the
/// Resolver cannot also apply them (Decide rejects Damage to a character attacked this page).
/// Model-facing unions avoid mixing bare-string cases with object cases (see Place in Ids.fs).

type NewCharacter =
    {
        Name: string
        /// Always asked for (`Schema` offers no null); None in ops stored before #311.
        Pronouns: Pronouns option
        Concept: string
        Visual: string
        Description: string
        /// SRD stat-block key for NPCs ("bandit", "wolf") when one fits; None or "none" (`Srd.noKey`) = a commoner. The
        /// schema offers only `Srd.statBlockKeys` and "none" (#184); stored answers may hold anything.
        StatBlock: string option
        Attitude: Attitude
        Place: Place
        Carrying: string list
    } // names of plain gear they hold

[<RequireQualifiedAccess>]
type ItemCategory =
    | Gear
    | Weapon
    | Armor
    | Treasure

type NewItem =
    { Name: string
      Description: string
      Category: ItemCategory
      SrdKey: string option // for a weapon or armour: its SRD key ("longsword", "chain-mail", "shield")
      ValueCp: int option // for treasure
      Destination: Destination
      Quantity: int }

type NewLocation =
    {
        Name: string
        Description: string
        Visual: string
        /// Exits between it and an existing place ("here" or a location id).
        ConnectTo: Place option
        WayThere: string // from the connected place to the new one
        WayBack: string // back again
        PartyEntersNow: bool
    }

/// What one party member gets of a promised payment (`KeepPromise`), in copper.
type PromiseShare = { Member: CharacterId; Cp: int }

type Op =
    | CreateCharacter of NewCharacter
    | CreateItem of NewItem
    | CreateLocation of NewLocation
    | AddExit of from: LocationId * toward: LocationId * label: string
    /// NPCs only: the party never splits (see docs/rules-cuts.md).
    | MoveCharacter of who: CharacterId * toward: Place
    | MoveParty of toward: LocationId
    | TransferItem of item: ItemId * toward: Destination
    | DestroyItem of item: ItemId * reason: string
    /// Hazards other than falls (traps, fire, poison, freezing water), never attacks. Code rolls by severity and level.
    | Damage of who: CharacterId * reason: string * severity: Severity * damageType: DamageType
    /// Someone falls `feet` (SRD "Falling"): code rolls 1d6 bludgeoning per 10 feet, at most 20d6, none under
    /// 10 feet; a creature hurt by the fall lands Prone. A slip or stumble with no real fall is not an op at all.
    | Fall of who: CharacterId * feet: int * reason: string
    | Heal of who: CharacterId * reason: string * size: HealSize
    /// Someone outside the party tends a member's wound for coin (#250, docs/design/paid-care.md): the payer, a member,
    /// gives the healer the price in copper and code rolls the little it heals (`Srd.careDice`), or neither happens.
    | TendWound of healer: HealerId * patient: CharacterId * payer: CharacterId * priceCp: int
    | AddCondition of who: CharacterId * condition: Condition * minutes: int option
    | RemoveCondition of who: CharacterId * condition: Condition
    | AddExhaustion of who: CharacterId * levels: int // negative removes
    | SetAttitude of who: CharacterId * attitude: Attitude
    | SetTag of target: EntityRef * tag: string
    | RemoveTag of target: EntityRef * tag: string
    | SetFact of key: string * value: string
    | AddLore of text: string
    | StartQuest of title: string * goal: string
    | UpdateQuest of quest: QuestId * note: string
    | CompleteQuest of quest: QuestId * outcome: string
    | FailQuest of quest: QuestId * outcome: string
    /// Kept for stored logs; the Resolver now picks each page's time as `Resolution.Time` (#1).
    | [<ModelHidden>] AdvanceTime of minutes: int
    | SetWeather of weather: string
    | AwardXp of reason: string * size: XpAward
    | Equip of who: CharacterId * item: ItemId
    | Unequip of who: CharacterId * item: ItemId
    | SpendResource of who: CharacterId * resource: string * amount: int
    | ChangeGold of who: CharacterId * cp: int // negative spends
    /// Someone here promises the party a reward now (#245): coin in copper, or an item they hold (cp 0), for a reason.
    /// Paying it later is a KeepPromise.
    | PromiseReward of who: CharacterId * cp: int * item: ItemId option * reason: string
    /// A promise still owed is paid (#270): which one, whether in full, and how the members share it. Code writes the
    /// payment from what Core knows of the promise (`Payments.fill`), as `PayPromise` ops.
    | KeepPromise of promise: PromiseId * inFull: bool * shares: PromiseShare list
    /// The payment itself, as the rules judge it (#251): coin in copper and the items its promiser hands over, to the party
    /// member who receives them. It settles the promise, or the part it pays. Written by code, never by the Resolver (#270).
    | [<ModelHidden>] PayPromise of promise: PromiseId * receiver: CharacterId * cp: int * items: ItemId list
    | UpdateDescription of target: EntityRef * text: string
    /// Foes who strike first, or an ambush (#101, docs/combat-rounds.md §3.1): present, alive, Hostile NPCs. Code
    /// rolls initiative at commit (the surprised party at Disadvantage); round 1 is the next page. Hidden from the
    /// model until its measured prompt change.
    | [<ModelHidden>] StartFight of foes: CharacterId list * surprised: bool * reason: string
    /// One of the arc's people joins the party (#224, Companions.fs), with the SRD class code writes their sheet from.
    /// Written by code, never by the Resolver.
    | [<ModelHidden>] JoinParty of who: CharacterId * classKey: string
    /// A companion leaves the party (#224): how they stand to it now. Written by code, never by the Resolver.
    | [<ModelHidden>] LeaveParty of who: CharacterId * attitude: Attitude
    /// One hero has gone somewhere and the others have not (#391, PartyMove.fs): where to, when known. Written by code.
    | [<ModelHidden>] GoAhead of who: CharacterId * toward: LocationId option
    /// The hero who went on alone is back with the others (#391). Written by code.
    | [<ModelHidden>] Reunite

module Op =
    /// Who pays coin in this op: a charge, or the price of care (#250).
    let payer (op: Op) =
        match op with
        | ChangeGold(who, cp) when cp < 0 -> Some who
        | TendWound(_, _, who, _) -> Some who
        | _ -> None
