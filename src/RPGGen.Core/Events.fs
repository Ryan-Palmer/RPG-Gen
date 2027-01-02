namespace RPGGen.Core

/// Whose damage dice these are.
type DamageSource =
    /// Of an attack roll that hit.
    | OfAttack of roller: CharacterId * target: CharacterId
    /// Of a spell that lands with that hit: more dice for the same blow.
    | OfSpellOnHit of roller: CharacterId * target: CharacterId
    /// Of a spell's darts at one target: no attack roll.
    | OfDarts of roller: CharacterId * target: CharacterId
    /// One roll for all who save against it: a spell, a breath, a holy light.
    | OfArea of roller: CharacterId * name: string
    /// A trap, a fire, a fall.
    | OfHazard of who: CharacterId

/// Facts, with every number and every rule already applied. The world is a pure, rule-free fold over events
/// (Evolve.fs): Evolve only copies values in. Decide works out who moves, resulting HP, level-ups, expiries.
/// Replay, paging back and undo therefore never re-roll or re-judge anything. Events are what the log stores.
type Event =
    | StoryBegan of bible: WorldBible * start: LocationId
    | CharacterCreated of Character
    | ItemCreated of Item
    | LocationCreated of Location
    | ExitAdded of from: LocationId * exit: Exit
    | CharacterMoved of who: CharacterId * toward: LocationId
    /// Someone joined the party as a full member (#224, Companions.fs): their finished sheet, which replaces the old one.
    | CompanionJoined of Character
    /// A companion left the party and is a non-player again (#224), with this attitude and the attack lines they fight
    /// by as one.
    | CompanionLeft of who: CharacterId * attitude: Attitude * attacks: AttackProfile list
    /// What a companion brought is the party's for good (#324): paid as a promised reward, or sold to a member. It no
    /// longer goes with them when they leave (`Character.Brought`).
    | BroughtGiven of who: CharacterId * items: ItemId list
    /// What stays of a companion's pile when a part of it goes (#582) is theirs as well.
    | BroughtToo of who: CharacterId * item: ItemId
    /// The player told somebody to wait at this place (#604, `Escorted`), or fetched them again.
    | WaitSet of who: CharacterId * place: LocationId option
    /// The party has tied somebody up, or they are so no more (docs/design/bound.md): freed, handed over or gone.
    | BoundSet of who: CharacterId * isBound: bool
    /// Someone asked to join the party would not (#224); a companion who leaves has said no as well.
    | JoinRefused of who: CharacterId * refusal: Refusal
    | PartyMoved of toward: LocationId * members: CharacterId list // everyone who goes (the fallen are carried)
    | ItemTransferred of item: ItemId * toward: Holder
    | ItemDestroyed of item: ItemId * reason: string // kept, tagged "destroyed", hidden from queries
    | Damaged of who: CharacterId * amount: int * damageType: DamageType * reason: string * hp: Hp // hp after
    | Healed of who: CharacterId * amount: int * hp: Hp // hp after
    /// The dice of the `Healed` before it, for the page's dice; it changes nothing. A heal with no dice has none.
    | HealingRolled of who: CharacterId * sides: int * faces: int list * modifier: int
    /// The damage dice of one roll, after all that its wounds did, for the page's dice; it changes nothing.
    | DamageRolled of source: DamageSource * dice: RolledDice list
    | LifeChanged of who: CharacterId * life: Life
    | ConditionAdded of who: CharacterId * condition: Condition * until: GameTime option
    | ConditionRemoved of who: CharacterId * condition: Condition
    /// A condition the character already has gets a minute expiry (#142): a fight's round timer, carried to the clock
    /// when the fight ends. Not a new condition, so no page fact says "is now ..." again.
    | ConditionTimed of who: CharacterId * condition: Condition * until: GameTime
    | ExhaustionSet of who: CharacterId * level: int
    | AttitudeChanged of who: CharacterId * attitude: Attitude
    | TagSet of target: EntityRef * tag: string
    | TagRemoved of target: EntityRef * tag: string
    | FactSet of key: string * value: string
    | LoreAdded of text: string
    | QuestStarted of Quest
    | QuestNoted of quest: QuestId * note: string
    | QuestEnded of quest: QuestId * status: QuestStatus
    /// Someone outside the party promised it a reward (#245).
    | PromiseMade of Promise
    /// A promise was paid in full (#245).
    | PromiseKept of promise: PromiseId
    /// Part of a promise of coin was paid (#245): it owes that much less.
    | PromisePaid of promise: PromiseId * gold: int
    /// A promise can no longer be kept (#251): its promiser died or the promised item left them. It stays closed.
    | PromiseLapsed of promise: PromiseId
    | TimeAdvanced of minutes: int
    /// Under a minute of game time (#1): added to `World.Seconds`, carrying whole minutes into the clock.
    | SecondsPassed of seconds: int
    /// The party's long rest ended with the clock at `at` (#158).
    | LongRestEnded of at: GameTime
    | WeatherSet of weather: string
    // The road between places (#348). Road.fs decides each.
    /// The length of a way, once: it never changes.
    | WayMeasured of Way
    /// On page 0 of a campaign file's story (#567): nobody gets through this way until it opens.
    | WayShut of ShutWay
    /// The heroes stand at one end of it, and what they see there now (`seen`) shows it open. For good.
    | WayOpened of one: LocationId * other: LocationId * seen: string
    /// The party marched: past these places without a halt, before the move that ends it, with so many minutes of march
    /// in the day by then.
    | RoadTaken of through: LocationId list * marched: int
    | RoadStopped of RoadStop
    | RideOffered of Ride
    | XpGained of who: CharacterId * amount: int
    /// Code has paid the party XP for these foes (#360): none of them is paid for again.
    | FoesPaid of foes: CharacterId list
    | LevelGained of who: CharacterId * level: int * hp: Hp // hp after (a downed character gains only maximum)
    /// An Ability Score Improvement (#600): the points added, one ability for each, and the scores and hit points after.
    | AbilitiesImproved of who: CharacterId * points: Ability list * abilities: AbilityScores * hp: Hp
    | Equipped of who: CharacterId * item: ItemId
    /// What a commoner fights with from now on (#442).
    | TookUp of who: CharacterId * thing: OwnThing
    | Unequipped of who: CharacterId * item: ItemId
    | ArmorClassSet of who: CharacterId * ac: int
    | ResourceSet of who: CharacterId * resource: string * current: int
    | HitDiceSet of who: CharacterId * remaining: int
    | GoldChanged of who: CharacterId * gold: int
    /// Part of a stack changed hands (#328): how many are left in it, or are in it now.
    | QuantitySet of item: ItemId * count: int
    /// So many of a thing in a pack from a class's kit are used up (`Packs`): "torches", 1.
    | PackUsed of pack: ItemId * thing: string * count: int
    /// So many of a thing are taken out of a pack from a kit, to be things of their own: `ItemCreated` or `QuantitySet` goes with it.
    | PackTaken of pack: ItemId * thing: string * count: int
    /// A trader's shop as it is now (#328).
    | ShopSet of trader: CharacterId * shop: Shop
    /// This person sells nothing as their trade (#328).
    | SellsNothing of CharacterId
    | DescriptionUpdated of target: EntityRef * text: string
    /// The look written for something the DM's arc made (#243, docs/design/revealed-look.md): it replaces the plain
    /// public look it was made with (PlayersView.plain). Sets a person's or a place's `Visual` and `Description`, a
    /// thing's `Description` (a thing has no `Visual`). Only in a page's `Arced`, made by Core (PlayersView.lookWritten).
    | LookWritten of target: EntityRef * visual: string * description: string
    /// The look writer's answer for it was refused or failed (#243): counted, so after PlayersView.lookAttempts it is
    /// not asked again and keeps its plain look. Changes nothing in the world. Only in a page's `Arced`.
    | LookRefused of target: EntityRef * reason: string
    | NotebookUpdated of DmNotebook
    // Combat (docs/combat-rounds.md §4). Every number (initiative, tallies, rounds) is decided by Decide or the round
    // runner; Evolve only copies it in. CombatSet (never emitted, in no stored log) was replaced by these on 9 Dec.
    | FightBegan of Combat // order and initiative already rolled
    | RoundBegan of round: int
    | CombatantJoined of Combatant // reinforcements; initiative rolled by code
    | CombatantLeft of who: CharacterId * how: LeftHow
    | ZoneChanged of who: CharacterId * zone: Zone
    | RoundTimerSet of RoundTimer
    | RoundTimerCleared of who: CharacterId * condition: Condition
    /// A hero's won act gave an edge (#398); it replaces one of the same kind on the same combatant.
    | EdgeWon of Edge
    | EdgeEnded of who: CharacterId * kind: EdgeKind
    | DeathSaveRolled of who: CharacterId * tally: DeathSaves // tally after
    | FightEnded of ending: FightEnd // Combat -> None
    /// A fight began at Gentle (#402): its first blow that would fell a party member will not.
    | MercyBegan
    /// The weapon that this page has just moved to the ground was thrown there by its hero (#535).
    | WeaponThrown of item: ItemId
    /// That blow came, and left them at 1 hit point (the `Damaged` before this): the next one fells as usual.
    | HeroSpared of who: CharacterId
    /// What this foe wants in the fight (#399). It holds until the fight ends.
    | FoeAimed of who: CharacterId * aim: FoeAim
    /// Those who were one under a band's name are several, for a fight begins (docs/design/gangs.md): its leader has a name of
    /// their own now, and the others were made just before.
    | BandGathered of Band
    /// A robber asks for this sum, and the robbers go once it is paid (#531).
    | RansomAsked of by: CharacterId * gold: int
    /// The party pays in the round that begins: nobody strikes at a robber, nor they at anybody. `named`: the hero whom
    /// the player's words have pay.
    | RansomMet of named: CharacterId option
    /// The gold went to the robber, from each who paid. `gang`: all who go for it.
    | RansomPaid of robber: CharacterId * gang: CharacterId list * shares: (CharacterId * int) list
    /// The robber was beaten later, and these heroes have the gold again.
    | RansomReturned of robber: CharacterId * shares: (CharacterId * int) list
    // Spellcasting (#24). Slots are Resources: ResourceSet spends and refills them; ResourceGranted sets a whole pool
    // (new slots at a level-up).
    | ResourceGranted of who: CharacterId * resource: string * pool: Resource
    | SpellsSet of who: CharacterId * spells: Set<string> // the spells known or prepared, after
    | ConcentrationStarted of who: CharacterId * concentration: Concentration
    /// The attack that this one now rolls is rolled with two dice, for this reason.
    | TwoDice of who: CharacterId * why: string
    /// Damage tried a caster's hold on this spell: the Constitution save. When it fails, `ConcentrationEnded` follows.
    | ConcentrationTried of who: CharacterId * spell: string * dc: int * roll: D20 * held: bool
    | ConcentrationEnded of who: CharacterId * spell: string * reason: string
    // Class features (#27). Uses are Resources (ResourceSet); a feature in effect starts and ends with these.
    /// A feature takes effect; it replaces one of the same kind (a new Bardic die replaces a held one: "only one at a
    /// time").
    | FeatureStarted of who: CharacterId * feature: ActiveFeature
    | FeatureEnded of who: CharacterId * effect: FeatureEffect * reason: string
    /// Temporary Hit Points (Wild Shape, #27): the new total replaces a lower one; they never stack.
    | TemporaryHpGained of who: CharacterId * amount: int * hp: Hp // hp after
    // Sticky DCs (#135, docs/design/sticky-dcs.md).
    /// A check was rolled against an obstacle that had no DC for this kind of check: this one now stands.
    | DcSet of SetDc
    /// The obstacle changed (Obstacles.forgotten decides when): every DC set on it is dropped.
    | DcsForgotten of against: Obstacle
    // The story arc (#211, docs/design/story-arc.md §4). Small typed edits, each checked by Arc.fs before it is made.
    /// Once, among the opening page's own events (or after the first turn page of a story begun without one).
    | ArcDrafted of Arc
    | ActDetailed of act: int * beats: Beat list * cast: CastEntry list
    | ActBegan of act: int * page: int
    /// Only when its turning point is reached.
    | ActEnded of act: int * page: int
    /// What the plan's danger, or a creature of the plan, is in a fight (docs/design/real-dangers.md): its blocks, the right
    /// one first, and whether it would attack.
    | MenaceJudged of who: CastKey * blocks: string list * attacks: bool
    /// Its sheet with the block that the party can bear, as somebody who was made before.
    | MenaceFitted of Character
    /// It turns on the heroes, once: the events that need it are over.
    | MenaceRisen of who: CastKey * page: int
    /// The safe-place question's answer for a place, or the arc writer's choice for its own (§7).
    | PlaceJudged of place: LocationId * safe: bool
    /// Whether a place has work on offer (#272): the hub question's answer, or the arc writer's choice for its own.
    | HubJudged of place: LocationId * hub: bool
    /// What a place is, for the map (#349). Written by code that knows it, never asked of the model.
    | KindJudged of place: LocationId * kind: PlaceKind
    /// Whether a place that a page made is a part of another, where an event waits (#560).
    | PartJudged of place: LocationId * whole: LocationId * isPart: bool
    /// An act's own map is ready, and the road to it known (#365). Its places are made before
    /// this, on the same page: else they are drawn on the old map.
    | RegionOpened of Region
    /// Who lives in a region of a known world (#516). The players know none of them until a page tells of them.
    | ResidentsKnown of Resident list
    /// What the book's map gained (#340): each new place's sheet and spot, and the new roads with how far each leans. Only of
    /// what the players know. Kept so that nothing on a map ever moves (Chart.drawn). It changes nothing in the world.
    | MapDrawn of spots: (LocationId * int * Layout.Spot) list * roads: (LocationId * LocationId * float) list
    /// After the last act's turning point and the closing page (§6).
    | BookClosed of page: int
    /// A beat's lead was earned, or it was pushed to the party: its "next turn" line may now be offered.
    | BeatOpened of beat: BeatKey * page: int
    /// The push brought the aim to the party (§7): its line no longer waits for its cast.
    | BeatPushed of beat: BeatKey * page: int
    | BeatReached of beat: BeatKey * page: int
    /// A needed cast entry died or was destroyed: the beat stays as history.
    | BeatGone of beat: BeatKey * page: int
    | CastBound of cast: CastKey * entity: EntityRef * page: int
    | ArcEdited of edit: ArcEdit * cause: Revision
    /// The reviser was asked for this cause after this page, whatever Core kept of its draft: the trigger counts as
    /// answered and the gap between revisions starts.
    | ArcRevised of cause: Revision * page: int
    /// What the player asked for in the quest builder (#222), among the opening page's setup events.
    | BriefGiven of QuestBrief
    /// Who is given to the arc (#331), among the opening page's setup events.
    | PeopleGiven of GivenPerson list
    /// On a sequel's page 0 (#343): those given to the arc of an earlier book whom the party met. The new arc need not have them.
    | PeopleKept of GivenPerson list
    /// On a sequel's page 0: the length the earlier book was asked to be (#222), all that goes on of its brief.
    | ScaleKept of StoryScale
    /// On a sequel's page 0 (#223): of what its events make, what the earlier book's arc made and no page named. A secret
    /// until a page of this book names it (PlayersView).
    | SecretsCarried of secrets: EntityRef list
    /// On a sequel's page 0: the people whose name no page of the earlier books told. They go by their look (Strangers) until a
    /// page of this book tells it.
    | StrangersCarried of people: UnnamedPerson list
    /// On a sequel's page 0 (#223): the kind of threat code picked and the kinds the books before it had, newest first, so
    /// that no later book repeats them; and the words about the last book that code wrote at the top of the page, which
    /// are never read as naming anything of this one (PlayersView).
    | SequelBegan of threat: string * earlier: string list * recall: string
    /// On a sequel's page 0: who or which quest of the earlier books came back so far, this book's first. Each comes back once, while
    /// there is another.
    | CameBack of matters: EntityRef list
    /// On page 0 of a later story begun in a world (#482): the kind of trouble code picked for it, and the kinds the stories
    /// told there before had, newest first, so that nobody is asked about those stories again.
    | TroublePicked of trouble: string * earlier: string list
    // Side quests (#227, docs/design/side-quests-in-play.md). SideQuests.fs decides each before it is made.
    /// The hooks kept from the writer's draft for this place, after this page. None is an answer too: the place is not
    /// asked about again in this act.
    | HooksSeeded of place: LocationId * page: int * hooks: Hook list
    /// The party took a job on: the quest it is.
    | HookTaken of hook: HookKey * quest: QuestId * page: int
    /// Somebody at the job's place stopped the party from meeting its goal (#334, `JobVisit`): they do so once.
    | GoalRefused of HookKey
    /// The party has been at the job's place, and their report was not taken for the job done (#334, `JobStory`): once.
    | JobDoubted of HookKey
    /// Whoever has the job has told the party of it (#334, `JobOffer`): once.
    | JobTold of HookKey
    | SideQuestDrafted of SideQuest
    /// The story this page served, when it is another than the page before's: a side quest, or None for the main arc.
    /// A side quest's beats and cast move by the arc's own events (BeatOpened, CastBound and the like).
    | QuestServed of side: SideKey option * page: int
    /// The job is settled, and only the reward is left.
    | SideQuestReturning of side: SideKey * page: int
    | SideQuestEnded of side: SideKey * how: SideEnd * page: int
    // Events in the night (#338, docs/design/night-events.md). Night.fs decides each before it is made.
    /// Those written for this act, once; none is an answer too.
    | NightsWritten of act: int * nights: NightEvent list
    /// The party has done what it waits for: a long rest may tell it. Again after `NightTold` when the page left it out (#437).
    | NightReady of night: NightKey * page: int
    // A planned event told at its place (#469, docs/design/event-next-page.md).
    /// After this page the party stands where the beat waits, and the page does not tell it: the next page may.
    | BeatDue of beat: BeatKey * page: int
    /// The party found, on this page, the clue at an earlier place that sends them on to where the beat waits.
    | WayFound of beat: BeatKey * clue: string * page: int
    /// This page's writer was given the beat to tell.
    | BeatGiven of beat: BeatKey * page: int
    /// What the heroes did on this page at the act's great moment (docs/design/deed-turns.md). An `ActEnded` beside it: that ended it.
    | MomentFaced of act: int * page: int * how: Faced
    /// The last act's moment was read for whether the story's question can still go either way in it; `what`: its new words, when it could not.
    | MomentWeighed of beat: BeatKey * what: string option * page: int
    /// Told on this page, by the long rest that ends (or would) at `morning`.
    | NightTold of night: NightKey * morning: GameTime
    /// Foes came upon the camp in the night (`Raid`): once in an act.
    | CampRaided of act: int
    // The web of links (#226, docs/design/story-arc.md section 14). Made by Links.change.
    | FactionFounded of Faction
    /// A link's record after a change, and why it changed.
    | LinkChanged of record: LinkRecord * cause: LinkCause
