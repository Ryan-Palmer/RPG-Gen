namespace RPGGen.Core

/// Minutes since the story began.
[<Struct>]
type GameTime = GameTime of int

type AbilityScores =
    { Str: int
      Dex: int
      Con: int
      Int: int
      Wis: int
      Cha: int }

type Hp = { Current: int; Max: int; Temp: int }

/// Alive and well, down at 0 HP (unconscious, making death saves until stable), or dead. Characters are never removed.
type Life =
    | Alive
    | Down
    | Dead

/// A downed party member's death saves so far, each 0..3 (§8.1, #26). Three successes is Stable: no more saves (the
/// SRD resets both counts then, so a stable tally is 3/0).
type DeathSaves = { Successes: int; Failures: int }

type CharacterKind =
    | PlayerCharacter
    | NonPlayer

/// An attack line as a stat block gives it (NPCs; PCs' attacks come from their weapons).
type AttackProfile =
    { Name: string
      ToHit: int
      Damage: Dice
      DamageType: DamageType
      Ranged: bool }

/// A character sheet. `Visual` is frozen at creation: it feeds every illustration prompt, so it never drifts. The one
/// exception: what the DM's arc made gets its look written once, in place of its plain public look (#243, LookWritten).
type Character =
    {
        Id: CharacterId
        Name: string
        Kind: CharacterKind
        Concept: string // "a wary halfling rogue who owes the thieves' guild"
        Visual: string
        Description: string // current, may change ("her cloak is torn")
        Class: string option // SRD class key, e.g. "rogue"; None for most NPCs
        Level: int
        Xp: int
        Abilities: AbilityScores
        SkillProficiencies: Set<Skill>
        Expertise: Set<Skill> // double proficiency (rogues; SRD stat blocks such as the wolf's Perception +5)
        SaveProficiencies: Set<Ability>
        Hp: Hp
        HitDie: int // sides: 6, 8, 10 or 12
        HitDice: Resource
        Attacks: AttackProfile list // from a stat block; empty for PCs
        StatBlock: string option // the SRD stat-block key an NPC was made from (fight XP, multiattack), or an animal of the party's (#319); missing = None
        ArmorClass: int // derived from equipment and recomputed by code
        Conditions: Map<Condition, GameTime option> // expiry, if any
        Exhaustion: int // 0..6
        Life: Life
        Attitude: Attitude // toward the party; PCs are Friendly
        Location: LocationId
        Resources: Map<string, Resource>
        Equipped: Set<ItemId>
        Purse: int // in gold, whole pieces
        Tags: Set<string>
        /// The SRD spell keys (Spells.fs) a caster knows or has prepared, cantrips included; None for a non-caster
        /// (and in logs written before #24). Spell slots are `Resources` ("spell-slots-1", "pact-slots").
        Spells: Set<string> option
        /// The spell this character holds by Concentration, if any (SRD 5.2.1: one at a time).
        Concentration: Concentration option
        /// Class features in effect (#27): a Rage, Innate Sorcery, a Bardic Inspiration die held. None or empty: none
        /// (logs written before #27 read as None).
        Active: ActiveFeature list option
        /// A downed party member's death saves (#26). None while up, and for one down with no save yet (0/0; logs
        /// written before #26 read as None). Kept across fights: the downed roll outside fights too (#110).
        DeathSaves: DeathSaves option
        /// The clock when this companion joined the party (#224, Companions.fs). None for the story's own characters, for
        /// everyone outside the party, and in logs written before #224.
        Joined: GameTime option
        /// What a companion had when they joined, their class's kit included: what the party still has of it goes with
        /// them when they leave. Without what they sold to a member or paid as a promised reward (#324). None wherever
        /// `Joined` is.
        Brought: Set<ItemId> option
        /// Chosen when the character was made (#311): by the player for a hero, by the model that made anyone else. None
        /// only in logs written before #311.
        Pronouns: Pronouns option
        /// What a commoner fights with (#442, Arms.fs): settled as they first come into a fight, or as they are made when their
        /// look names it (#467), and kept for life. None for everyone else, and in logs written before #442.
        FightsWith: OwnThing option
        /// The points that this hero's levels added to their scores (#600), one ability for each; None is none yet, as in logs
        /// written before #600.
        Improved: Ability list option
    }

/// Somebody's own thing to fight with, or their bare hands (#442).
and [<RequireQualifiedAccess>] OwnThing =
    | Thing of ItemId
    | BareHands

/// A class feature in effect on a character (#27, SRD 5.2.1). Its numbers are derived from the sheet when used.
and FeatureEffect =
    /// Barbarian Rage: Resistance to Bludgeoning, Piercing and Slashing damage, Rage Damage on Strength attacks,
    /// Advantage on Strength checks and saves, no spells and no Concentration.
    | Raging
    /// Holding a Bardic Inspiration die (its sides) from a bard: rolled and added to a failed D20 Test, then spent.
    | Inspired of sides: int * from: CharacterId
    /// Sorcerer Innate Sorcery: +1 spell save DC and Advantage on spell attack rolls.
    | InnateSorcery
    /// Monk Patient Defense: the Dodge action, from the monk's turn until the start of their next (which is on the
    /// next round page, so it is kept here and not in the round's own state).
    | Dodging
    // Until their next turn too (#610). A hero has one Reaction a round, and code spends it.
    /// Rogue Uncanny Dodge: the Reaction that halved a hit.
    | HalvedBlow
    /// Monk Deflect Attacks: the Reaction that turned a hit aside.
    | TurnedBlow
    /// Barbarian Reckless Attack: attacks on them have Advantage.
    | Reckless
    /// Monk Stunning Strike: this foe is Stunned by it.
    | Stunning of foe: CharacterId
    /// An undead creature that a cleric turned (#610): Frightened and Incapacitated until it is hurt.
    | Turned
    /// A spell that only changes numbers is at work on them (#610): its key, and who cast it.
    | Spelled of spell: string * by: CharacterId

/// A feature in effect and when it runs out (None: until something ends it). Started in a fight, it also ends after
/// round `EndsAfterRound`, since the clock does not move during rounds (None outside a fight).
and ActiveFeature =
    { Feature: FeatureEffect
      Ends: GameTime option
      EndsAfterRound: int option }

/// A condition a Concentration spell holds on someone. Several casters can hold the same one, each with their own
/// spell: it stays until the last of them lets go (`Spellcasting.stands`, #344).
and HeldCondition =
    { Bearer: CharacterId
      Effect: Condition }

/// A spell held by Concentration: its key, when its duration runs out (None: until it is broken) and what it holds.
and Concentration =
    {
        Spell: string
        Until: GameTime option
        /// Cast in a fight: the round after which its duration is up (the clock does not move during rounds).
        EndsAfterRound: int option
        Holds: HeldCondition list
    }

type Holder =
    | InLocation of LocationId
    | HeldBy of CharacterId
    | InContainer of ItemId

type ItemKind =
    | Weapon of key: string // SRD weapon key, e.g. "shortsword"
    | Armor of key: string // SRD armour key, e.g. "chain-mail", "shield"
    | Gear
    | Treasure of worth: int // of the whole stack, however many pieces

type Item =
    { Id: ItemId
      Name: string
      Kind: ItemKind
      Description: string
      Holder: Holder
      Quantity: int
      Tags: Set<string> }

type Exit =
    { To: LocationId
      Label: string // "the narrow stair down", shown and spoken
      Tags: Set<string> } // "locked", "hidden"

type Location =
    { Id: LocationId
      Name: string
      Description: string
      Visual: string // frozen like a character's (and, like one, written once if the arc made it: LookWritten)
      Exits: Exit list
      Tags: Set<string> }

/// What a place is, as the map draws it (#349, docs/design/map.md section 9).
[<RequireQualifiedAccess>]
type PlaceKind =
    | Building
    | Town
    | Wood
    /// A cave, a cellar, a mine, and any stair or room down there.
    | Under
    | Ruin
    | Water
    | Road
    | Camp
    | Height
    | Open
    /// Not a place to draw, or its words do not tell.
    | Other

type QuestStatus =
    | Active
    | Completed of outcome: string
    | Failed of outcome: string

type Quest =
    { Id: QuestId
      Title: string
      Goal: string
      Notes: string list // newest last
      Status: QuestStatus }

/// A reward someone outside the party promised it (#245, docs/design/exploit-hunter.md section 14): coin or an item
/// they hold, for a reason. Paying it closes it.
type Promise =
    {
        Id: PromiseId
        From: CharacterId
        /// Coin owed, in gold (0 when an item is promised).
        Amount: int
        Item: ItemId option
        For: string
        /// The clock when it was made (the page is the one whose events hold `PromiseMade`).
        Made: GameTime
        Open: bool
    }

/// Written at creation and placed in every prompt: genre, tone, how magic works, limits.
type WorldBible =
    { Title: string
      Genre: string
      Tone: string
      Magic: string
      Limits: string // what can't happen in this world
      ArtStyle: string } // fixed for the whole story

// ---------- The DM's notebook (#30, docs/design/dm-notebook.md) ----------
// Hidden from the players. Code moves it after each page (Notebook.fs); the plotter writes its words. No log held a
// notebook before 10 Dec, so the Phase 1 placeholder shape was replaced without a migration.

/// Where a clue can be found. Every case has a field: a bare string among object cases is always chosen (7 Dec).
type ClueSite =
    | AtPlace of place: LocationId
    | WithPerson of person: CharacterId
    | OnThing of thing: ItemId
    /// Not tied to one spot: `how` says how it reaches the party (a rumour, a letter, a dream).
    | Anywhere of how: string

/// One way to learn of a secret: what the party would see, hear or be told. It never states the truth outright.
type Clue =
    {
        Text: string
        Site: ClueSite
        /// The page it was found on.
        FoundOn: int option
    }

/// A truth the players do not know yet, with two or three clues to it. Earned once enough clues are found
/// (Notebook.cluesToEarn); until then its truth is in no prompt but the plotter's.
type Secret =
    {
        Truth: string
        Clues: Clue list
        /// The page it was earned on.
        EarnedOn: int option
        /// The page that told it to the player (#507); until then an earned truth waits.
        ToldOn: int option
    }

/// Someone's plan (or a danger), step by step. It waits (#339): nothing moves it on, and it stops when its owner dies.
type ProgressClock =
    {
        Name: string
        /// Whose plan it is; it stops when they die.
        Owner: CharacterId option
        /// In order; the last is the outcome.
        Steps: string list
        /// Steps done: only in stories from before #339, when a count of pages moved it.
        Filled: int
        Stopped: bool
    }

/// What the current scene is about and the ways it can end.
type Scene =
    {
        Question: string
        Endings: string list
        /// The page it was written after.
        Began: int
    }

/// Something for the next turn page's Resolver, made by the step after a page and replaced by the next one.
type DmNote =
    /// A clock's step, off-page: the party sees at most its signs. Only in the logs of older stories (#339).
    | Meanwhile of step: string
    /// This is to happen in front of the party: the beat that the push brings (ArcStep.after). None only in the logs of
    /// older stories, from the stall nudge (#339).
    | Complication of step: string option
    /// The scene's question was answered: move on.
    | SceneOver of question: string

/// How far a danger has come (#286, docs/design/dangers.md): the page shows the threat, the player answers, then code
/// starts the fight.
[<RequireQualifiedAccess>]
type DangerStage =
    /// Page `on` showed the threat: the page after it is the player's to answer.
    | Warned of on: int
    /// The player did not answer the warning of page `on`: the next page ends with the attack. `waits`: pages that
    /// were to and held back (a hero down, or a roll won).
    | Striking of on: int * waits: int
    /// It ends without a fight, as page `on` was judged: the foe gives way as the next page closes, and that page tells it (#570).
    | GivingWay of on: int
    /// It ended after page `on`, in a fight or without one. Kept, so that the next danger waits a while.
    | Over of on: int

/// The one danger on its way to the party (Dangers.fs moves it).
type Danger =
    { Foe: CharacterId; Stage: DangerStage }

type DmNotebook =
    {
        Secrets: Secret list
        /// What a non-player wants; shown to the Resolver while they are with the party.
        Agendas: Map<CharacterId, string>
        Clocks: ProgressClock list
        Scene: Scene option
        Pending: DmNote list
        /// Missing = None (notebooks written before #286).
        Danger: Danger option
    }

    static member Empty =
        { Secrets = []
          Agendas = Map.empty
          Clocks = []
          Scene = None
          Pending = []
          Danger = None }

/// How fast a front would move, in the draft of the story's plan (#211). Asked for still, as the plan's prompt and schema
/// are as they were (#561, the half that is parked), and not kept: no clock moves (#339).
[<RequireQualifiedAccess>]
type ClockPace =
    | Fast
    | Steady
    | Slow

// ---------- The quest builder's brief (#222, docs/design/quest-builder.md) ----------

/// How long a tale the player asked for: it sets the node beats of each act (StoryArc.nodesOf).
[<RequireQualifiedAccess>]
type StoryScale =
    | Short
    | Full
    | Campaign

type BriefPerson =
    {
        Name: string
        /// One line: who they are and what they are like.
        Nature: string
        /// None in a brief written before #311.
        Pronouns: Pronouns option
    }

type BriefPlace =
    {
        Name: string
        /// One line: what it is.
        About: string
        /// The party can rest, talk and trade there without danger.
        Safe: bool
    }

/// What the player asked for before the story began. The arc is written from it.
type QuestBrief =
    { Premise: string
      MainQuest: string
      People: BriefPerson list
      Places: BriefPlace list
      Scale: StoryScale }

/// What a library character's file says for the rules (#582): theirs when they join the party.
type GivenSheet =
    { Class: string
      Abilities: AbilityScores
      Skills: Skill list
      Expertise: Skill list }

/// Someone code puts in the arc's cast before the story is written (#331): so far those the player picked from the
/// character library. The players may know all of it, so nothing secret belongs here.
type GivenPerson =
    {
        Name: string
        Pronouns: Pronouns option
        /// Who they are, in a line.
        Role: string
        /// None: they get a look as anyone else the arc makes.
        Look: string option
        /// How they talk.
        Talk: string option
        /// None for a brief's people, and in logs written before #582.
        Sheet: GivenSheet option
    }

// ---------- The story arc (#211, docs/design/story-arc.md §4) ----------
// Hidden from the players, like the notebook. Written by the arc writer before the opening and at act breaks, moved
// by code after each page (Arc.fs). Every part a page has shown carries the page that showed it, so code can refuse
// an edit that changes the past.

/// Keys are given by code ("a1", "b3", "c2"), never by the model, and never reused in a story.
type BeatKey = BeatKey of string

type CastKey = CastKey of string

/// Not Person and Thing: Obstacle has those cases.
type CastKind =
    /// One of the world's peoples, or several of them under one name.
    | CastPerson
    /// A being that acts and is no person (#258): a character in the world like a person, whose look is its name.
    | CastCreature
    | CastPlace
    | CastThing

/// Someone or something the arc needs. It is only words until a page brings it in.
type CastEntry =
    {
        Key: CastKey
        Kind: CastKind
        /// The exact name the page must use.
        Name: string
        /// One line: who or what they are to the story.
        Role: string
        /// A person's or a creature's aim.
        Wants: string option
        /// The world id and the page it was bound on.
        Bound: (EntityRef * int) option
        /// Places only: the arc writer's choice (§7, safe places).
        Safe: bool
        /// Places only: the arc writer's choice of hub (#272). None for people, things and every older log.
        Hub: bool option
        /// People and creatures only: the arc writer's choice (#311). None for the rest and every older log.
        Pronouns: Pronouns option
    }

/// What somebody of the plan is when it comes to blows (docs/design/real-dangers.md): the owner of an act's front, or a
/// creature.
type Menace =
    {
        /// Their stat blocks, the right one first, then weaker ones for a party that could not bear it. Empty: they keep what
        /// they are made with.
        Blocks: string list
        /// They would attack the heroes of themselves.
        Attacks: bool
        /// The page after which they turned on the heroes.
        Risen: int option
    }

/// A way into a beat: what the party could see, hear or be told that points them there.
type Route =
    {
        Text: string
        /// Where the clue is (None: anywhere).
        Via: CastKey option
    }

/// Something that happens or is learned. A situation, never a deed of the party.
type Beat =
    {
        Key: BeatKey
        Act: int
        /// What happens there: one concrete, page-sized sentence.
        What: string
        /// What the party learns that points them there (the routes' conclusion).
        Lead: string
        /// The act's turning point.
        Turn: bool
        Needs: CastKey list
        /// Of its needs, those that a campaign file has elsewhere (#515): it does not happen until the party has brought
        /// them, however long that takes. None in every other story.
        Waits: CastKey list option
        Routes: Route list
        /// The page on which its lead was earned or it was pushed to the party: from then on its "next turn" line is
        /// offered whenever its cast is present (story-arc.md §7). Not in the design's sketch: code needs to read it.
        Opened: int option
        /// The page on which the push brought it to the party (§7: drift of twice `driftAfter`): from then on its line
        /// no longer waits for its cast to be present. Not in the design's sketch.
        Pushed: int option
        /// The page on which it happened.
        Reached: int option
        /// The page on which it became unreachable (it is replaced, never deleted).
        Lost: int option
    }

type Front =
    {
        Name: string
        Owner: CastKey option
        Wants: string
        /// The last step is the outcome.
        Steps: string list
    }

/// Act 1's strong start: the opening page is written from it.
type Opening =
    {
        /// The start place (in a scenario set: the scenario's own, bound at once).
        Place: CastKey
        /// One or two sentences: what is going on as the book opens.
        Situation: string
        /// Who is there.
        Present: CastKey list
    }

type Act =
    {
        Number: int
        Question: string
        Front: Front
        /// The page it began on.
        Began: int option
        Ended: int option
        /// Its node beats and routes are written.
        Detailed: bool
        /// How many of its smaller events come before its turning point is in reach, in a campaign file's act (#515), which
        /// has as many as the file says. None in every other story: `StoryArc.nodesForTurn`.
        Before: int option
        /// The map it happens on (#365, `Engine/NextLand.fs`), for an act after the first of a story that began in one of our lands.
        Land: string option
    }

/// What the heroes did at an act's great moment (docs/design/deed-turns.md).
[<RequireQualifiedAccess>]
type Faced =
    /// One hero's own act, by its own roll. `owner`: whom it was done to, when they own one of the story's dangers.
    | Deed of who: CharacterId * what: string * owner: CharacterId option * cameOff: bool
    /// A fight there has ended.
    | Fought of won: bool * foes: CharacterId list
    /// They went away: what stood there still stands.
    | Left
    /// Whoever and whatever it needed is dead or destroyed.
    | NothingLeft

/// The great moment that has been told while its act goes on: it waits for what the heroes do.
type OpenMoment =
    {
        Act: int
        Beat: BeatKey
        /// The page that told it.
        Page: int
        /// Where the party stood then: some events have no place of their own.
        Place: LocationId
    }

type Arc =
    {
        Throughline: string
        /// The ending question.
        Ending: string
        Opening: Opening
        Acts: Act list
        Beats: Beat list
        Cast: CastEntry list
        /// The page after which the book closed (§6): it takes no more turns.
        Closed: int option
        /// What is really so behind it all, from a campaign file (#515). Only the Resolver is sent it.
        Truth: string option
    }

/// A small typed change to the arc's future (§8). Core refuses any that touches what a page has shown (Arc.fs).
type ArcEdit =
    /// The beat leans on someone else.
    | RecastBeat of beat: BeatKey * from: CastKey * toward: CastKey
    /// Unbound entries only.
    | ReplaceCast of cast: CastKey * name: string * role: string * wants: string option
    /// The owner died: someone takes the plan on.
    | NewFrontOwner of act: int * owner: CastKey option
    | AddRoute of beat: BeatKey * route: Route
    | RewordBeat of beat: BeatKey * what: string
    /// To the current act or a later one.
    | MoveBeat of beat: BeatKey * act: int
    /// Only at an act break.
    | AddBeat of Beat
    /// Only at an act break.
    | RewordThroughline of throughline: string * ending: string
    /// A node beat becomes the act's turning point (a lost turning point's replacement, §8: "the revision must
    /// MoveBeat a node beat into the turn"). Not in the design's sketch.
    | MakeTurn of beat: BeatKey
    /// A cast entry added with an edit that needs it (an AddRoute or RecastBeat toward someone new). Not in the
    /// design's sketch.
    | AddCast of CastEntry
    /// `RecastBeat` as code does it (`NewTurn.takenOver`): the reviser was asked nothing, so it holds back no revision.
    | HandBeat of beat: BeatKey * from: CastKey * toward: CastKey

/// Why the arc was revised; code decides when (§8), never the model.
type Revision =
    /// A needed cast entry is dead or destroyed.
    | BeatLost of beat: BeatKey
    /// The front's bound owner died.
    | FrontStopped of act: int
    /// The front's outcome happened: the turning point must fit the new situation.
    | FrontFilled of act: int
    /// The party has ignored the arc. Only in older stories: such an event waits, and nothing in it is wrong (#592).
    | Drift of pages: int
    | ActBreak of act: int

// ---------- Events in the night (#338, docs/design/night-events.md) ----------
// Hidden from the players until the long rest that tells one. Written once for each act.

/// "n1", "n2": given by code, never reused in a story.
type NightKey = NightKey of string

type NightKind =
    /// A person of the arc's cast comes to the party, or speaks if they are in it.
    | Comes of CastKey
    /// Shows; tells no fact as certain, and nothing in it is real.
    | Dream
    /// Something seen or heard at the camp, or news.
    | Sign

/// What the party must have done first. Code reads it from the log.
type NightAfter =
    | Met of CastKey
    | Been of CastKey
    /// This person is in the party.
    | Joined of CastKey

type NightMoment =
    | InTheNight
    | OnWaking

type NightEvent =
    {
        Key: NightKey
        Kind: NightKind
        After: NightAfter
        Moment: NightMoment
        What: string
        /// The page that made it ready.
        Ready: int option
        /// The end of the rest that told it; None again when its page left it out (#437, `Night.missed`).
        Told: GameTime option
    }

// ---------- Side quests (#227, docs/design/side-quests-in-play.md) ----------
// Hidden from the players, like the arc. Made of the main arc's own beats, routes and cast; code's rules for them read
// whichever story the page serves (StoryArc.serving).

/// Keys are given by code ("h1", "s1"), never by the model, and never reused in a story.
type HookKey = HookKey of string

type SideKey = SideKey of string

/// Whom or where a job comes from, and whom or where the party returns to for its reward.
type Contact =
    | ContactPerson of CharacterId
    | ContactPlace of LocationId

/// The writer's choice of pay for a job, from an enum (docs/design/side-quests-in-play.md section 6). Code makes it coin.
type JobPay =
    /// Thanks, or a favour.
    | Unpaid
    | Small
    | Fair
    | Rich

/// The party's part of a job is to bring something to the one who asked (#334).
type JobFetch =
    /// Once they have the thing, the job is done.
    | JustBring
    /// Something more must be so.
    | BringMore

/// What is going on at the place of a job that code rolled (#334, docs/design/jobs-in-play.md), in words of its own: the
/// table of troubles may change, a story may not. Hidden from the players but for `Why`.
type JobPlace =
    {
        At: LocationId
        /// The asker's own reason, told with the offer.
        Why: string
        /// The party's own part, done, as what comes after "that". What others do afterwards is no part of it.
        Done: string
        /// What each of the two people there wants.
        Wants: (CharacterId * string) list
        /// What is so, and nobody in town knows.
        Really: string
        /// Which of them stands in the way of the goal until the party has heard them.
        Against: CharacterId
        /// They have stopped the party from meeting the goal once (`GoalRefused`), and do it no more.
        Stood: bool
        /// The party has been here, and what they told the asker was not taken for the job done (`JobDoubted`). It is the next time.
        Doubted: bool
        /// The one who has it has told the party of it (`JobTold`).
        Told: bool
        /// The thing the job is about, if somebody or something at the place has it.
        Thing: ItemId option
        /// The thing that the one who asked gives the party to carry, when it takes the job.
        Carried: ItemId option
        /// None: the job is done at its place, or by what the asker is told.
        Fetch: JobFetch option
        /// What gives it away.
        Shown: string
        /// Anybody who walks in can see it; if not, somebody has to look.
        InView: bool
    }

/// A job someone or somewhere holds. Only words until the party takes it.
type Hook =
    {
        Key: HookKey
        Title: string
        /// What is asked, and when it is done.
        Goal: string
        Holder: Contact
        Pay: JobPay
        /// The quest it became, and the page the party took it on.
        Taken: (QuestId * int) option
        /// None: a job that a model wrote.
        Place: JobPlace option
    }

/// The drafter's choice, from an enum without the shapes used last.
type SideShape =
    | Rescue
    | Hunt
    | Mystery
    | Heist
    /// Hold a place or a person.
    | Defence
    | Escort
    /// Settle a quarrel.
    | Feud
    /// Beat a rival to it.
    | Race
    | Fetch

/// Whom the job matters to, and what they lose if it fails.
type Stakes = { Who: CastKey; Loses: string }

type SideEnd =
    /// The reward beat happened.
    | Rewarded
    /// A page ended its quest.
    | QuestOver
    /// The reward can no longer happen: whom the party was to return to, or whom or what the reward needs, is gone.
    | Broken

type SideStage =
    | SideRunning
    /// The job was settled on this page, and only the reward is left.
    | SideReturning of page: int
    | SideEnded of page: int * how: SideEnd

type SideQuest =
    {
        Key: SideKey
        Hook: HookKey
        Quest: QuestId
        Shape: SideShape
        Stakes: Stakes
        /// Whom or where the party returns to for the reward.
        HandIn: Contact option
        /// Its own cast, the hook's holder first; the keys carry the side quest's ("s1k1").
        Cast: CastEntry list
        /// Obstacle, setback, climax (its `Turn`) and reward, in the order they open; keys "s1b1" to "s1b4". The hook,
        /// the first beat of five, has happened: the job is taken.
        Beats: Beat list
        /// The page it was drafted after.
        Drafted: int
        Stage: SideStage
    }

// ---------- Combat (Phase 5, docs/combat-rounds.md §4) ----------
// All combat state lives in events (Events.fs: FightBegan .. FightEnded), so tearing out a page or forking a story
// mid-fight replays it exactly. One fight at a time, in the party's place; one page is one round.

/// Whose side a combatant fights on. NPC allies are Party (they arrive in a later ticket).
type Side =
    | PartySide
    | FoeSide

/// Distance from the party (a non-party combatant only; the party is one group). docs/combat-rounds.md §8.4.
type Zone =
    | Close // within reach: melee works; ranged attacks have Disadvantage
    | Near // a move away: a melee attack first closes the distance
    | Far // ranged only, at Disadvantage (long range)

module Gold =
    /// A sum as every page, prompt and refusal says it. There is no smaller coin (#329).
    let words (gold: int) = if gold = 0 then "no gold" else $"{gold} gold"

module Zone =
    /// A zone in the words the table uses: the round page's order of battle (#198).
    let words =
        function
        | Close -> "close"
        | Near -> "a move away"
        | Far -> "far off"

type Combatant =
    { Id: CharacterId
      Side: Side
      Initiative: int // the total; the page keeps the roll
      Zone: Zone option } // None for party members

/// A condition that ends at the end of a round, not at a minute of game time (§8.3).
type RoundTimer =
    { Who: CharacterId
      Condition: Condition
      EndsAfterRound: int }

/// What a hero's won act gave (#398, docs/design/clever-acts.md): something the dice of the next attacks use.
[<RequireQualifiedAccess>]
type EdgeKind =
    /// On a foe, one pushed away too: the party's attacks on it have Advantage.
    | Open
    /// On a foe: its attacks have Disadvantage.
    | Hindered
    /// On a foe told to give up: its next attack has Disadvantage.
    | Unbalanced
    /// On a hero who hid (the SRD's Hide): attacks on them have Disadvantage and their next attack has Advantage.
    | Hidden
    /// On a foe that held its nerve when told to give up: it is not asked again this fight.
    | Steeled

/// An edge, whom it is on and whose act won it. It is gone after `EndsAfterRound`; Unbalanced and Hidden end sooner,
/// with the attack that uses them.
type Edge =
    { On: CharacterId
      Kind: EdgeKind
      By: CharacterId
      EndsAfterRound: int }

/// What a foe wants in a fight (#399). Set by a `FoeAimed` event; a foe without one fights to the end.
[<RequireQualifiedAccess>]
type FoeAim =
    /// To have the party's money: they ask for half of it, and go once it is paid (`Ransom`, #531).
    | Rob
    /// To have the party gone, kept out or stopped.
    | DriveOff
    /// To eat, or to have at the living.
    | Feed

/// Several people or creatures under one name who are several once they fight (docs/design/gangs.md). They act as one.
type Band =
    {
        /// The name they had together ("The Toll-Takers").
        Called: string
        /// Who was there under that name, with the id and the part in the story.
        Leader: CharacterId
        /// The leader's own name from now on.
        LeaderCalled: string
        Others: CharacterId list
        /// Fewer stand than the page told of.
        HungBack: bool
    }

/// What the robbers of the fight ask for (#531).
type RansomDemand =
    {
        /// The robber who asked.
        By: CharacterId
        /// In gold. Not named so: old logs have copper under that name (`CopperLogs`).
        Sum: int
        /// The party pays it in the round that runs.
        IsMet: bool
        /// The hero whom the player's words have pay it.
        Named: CharacterId option
    }

/// A hero's weapon that lies on the ground since they let go of it in this fight (#535).
type LeftWeapon =
    {
        Owner: CharacterId
        /// It was equipped as it left the hand.
        WasReady: bool
        /// Thrown (`WeaponThrown`): in hand again as the next round or page begins. Else laid down.
        IsThrown: bool
    }

/// What has left a pack, and when the last of it did.
type UsedUp = { Count: int; At: GameTime }

/// A fight in progress.
type Combat =
    {
        Round: int // the round the next page plays
        Order: Combatant list // initiative order, highest first
        Timers: RoundTimer list
        StartedOnPage: int
        /// The foes that fled this fight (`CombatantLeft Fled`, #136): out of the order, but they count for its XP.
        /// None: nobody yet (and logs from before #136).
        Fled: CharacterId list option
        /// The edges won by the heroes' acts that still count (#398), one of each kind on anyone. None: none (and logs
        /// from before #398).
        Edges: Edge list option
    }

/// How a combatant leaves a fight that goes on without them.
[<RequireQualifiedAccess>]
type LeftHow =
    | Fled
    | Yielded
    /// A robber whom the party has paid (#531). No XP: nobody has beaten them.
    | Paid

/// How a fight ends. Won: every foe is down, dead or no longer hostile. Fled: the party left by a Flee order.
/// Routed: no foe stands here, but one is still alive and hostile somewhere else (XP only for foes that fled, #136). PartyFell: D3, Ryan's call.
[<RequireQualifiedAccess>]
type FightEnd =
    | Won
    | Fled
    | Surrendered
    | PartyFell
    | Routed
    /// The robbers have their gold, and no other foe stands (#531).
    | BoughtOff

// ---------- Sticky DCs (#135, docs/design/sticky-dcs.md) ----------

/// What a check is made against: something where the party is. Things, exits and the place keep a DC; a person or a
/// creature never does (Ryan, 11 Dec: their DC is fresh every time), but a tie to one is recorded.
type Obstacle =
    | Person of who: CharacterId
    | Thing of item: ItemId
    /// The party's place itself (the shingle, the steps): a check on the place in general.
    | Scene of place: LocationId
    /// An exit, by the two places it joins in id order: the same door from both sides.
    | Way of one: LocationId * other: LocationId

/// The difficulty a kind of check against an obstacle was first rolled at. Later checks of that kind against it reuse
/// it until the obstacle changes (Obstacles.forgotten).
type SetDc =
    { Against: Obstacle
      Check: CheckKind
      Difficulty: Difficulty }

// ---------- The web of links (#226, docs/design/story-arc.md section 14) ----------
// How people, places, factions and secrets are tied to each other, and who takes each tie as true. Links.fs decides
// every change; Graph.fs answers questions.

type Faction = { Id: FactionId; Name: string }

/// Something a link can join.
[<RequireQualifiedAccess>]
type Node =
    | Entity of EntityRef
    | Faction of FactionId
    /// An arc beat's lead: what the party would learn there.
    | Secret of BeatKey

/// What a link says, read From, kind, To: "Hilde is hostile to the mayor". A closed list, every case without a field
/// (a schema never mixes bare and object cases, 7 Dec). How someone feels about the party is `Character.Attitude`.
[<RequireQualifiedAccess>]
type LinkKind =
    | FriendlyTo
    | HostileTo
    | ParentOf
    | SiblingOf
    | SpouseOf
    | RelativeOf
    | Serves
    | MemberOf
    | Leads
    /// A person's home or a faction's seat; where someone is now is `Character.Location`.
    | BasedAt
    /// A secret is about someone or something.
    | Concerns

/// A claim: true or not. It is its own key.
type Link =
    { From: Node; Kind: LinkKind; To: Node }

/// `Holder` thinks `Other` takes the link as true. Two levels, never deeper.
type Supposed =
    { Holder: CharacterId
      Other: CharacterId }

/// A link and what everyone makes of it. Minds are kept for each person, the party's members too, so no record changes
/// when a companion joins or leaves; "the party" is worked out when reading (Graph.fs). Falsehood is derived: a link that does not hold but is in someone's `KnownBy`
/// is a lie they were told or old news; a missing `Supposed` pair means "thinks they do not know", which may be wrong.
type LinkRecord =
    {
        Link: Link
        /// True in the world now.
        Holds: bool
        /// Who takes it as true.
        KnownBy: Set<CharacterId>
        Supposed: Set<Supposed>
    }

/// Why a link's record changed.
[<RequireQualifiedAccess>]
type LinkCause =
    | Made
    | Ended
    /// `by` said it to `hearers` (true or not); `overheard` listened unseen.
    | Told of by: CharacterId * hearers: Set<CharacterId> * overheard: Set<CharacterId>
    /// `who` learned whether it holds.
    | FoundOut of who: CharacterId
    /// `by`, which cannot hold beside it (Links.rivals), came to hold or to be believed: this one gave way.
    | Displaced of by: Link

/// Somebody whose name the players do not know as a book ends (docs/design/three-books.md).
type UnnamedPerson =
    {
        Who: CharacterId
        /// The party has been with them.
        Met: bool
        /// The players have read the name ("Find Silas"), but not whose it is.
        Heard: bool
    }

/// A no that holds (#224, docs/design/companions.md section 11): how someone stood when they refused to join the party,
/// or left it. They can be asked again once their attitude is better than this, or the story has turned (`World.turnsOfStory`).
type Refusal = { Attitude: Attitude; ActsEnded: int }

/// How a trader feels about the party's trade (#328). It moves their prices and nothing else: never their `Attitude`.
type TradeMood =
    /// Marked prices and no bargaining, on the day it began; Plain again the day after.
    | Cool of day: int
    | Plain
    /// A tenth off gear.
    | Warm

/// What somebody sells as their trade (#328, docs/design/trade-1b.md).
type Wares =
    /// Everyday goods and travellers' supplies.
    | General
    /// Weapons and armour.
    | Smith
    | Apothecary
    /// Food and drink.
    | Inn

/// What a trader has at the counter (#328, docs/design/trade-screen.md). A person without one keeps no shop.
type Shop =
    {
        /// Plain goods by their name in `Srd.goldPrices`, with how many lots are left. They become items when bought.
        Stock: Map<string, int>
        /// The things they hold that are for sale. The rest of what they hold is private.
        Goods: ItemId list
        /// The gold they trade with. It is not their own purse (`Character.Purse`), which a companion keeps.
        Till: int
        Mood: TradeMood
        /// The day of the last bargaining roll: one a day for the whole party.
        Haggled: int option
    }

// ---------- The road between places (#348, docs/design/travel.md) ----------

/// The length of the way between two places, once somebody has walked it (or the map was made with it).
type Way =
    { One: LocationId
      Other: LocationId
      Miles: int
      Terrain: Terrain }

    member way.Joins (first: LocationId) (second: LocationId) =
        (way.One = first && way.Other = second) || (way.One = second && way.Other = first)

/// What opens a shut way: a fact of the log.
[<RequireQualifiedAccess>]
type Opener =
    | Happened of BeatKey
    /// A member of the party has it.
    | Held of ItemId

/// A way of a campaign file that nobody gets through yet (#567, docs/design/shut-until.md). Its exits have the tag "locked"
/// while it is in `World.Shut`.
type ShutWay =
    {
        One: LocationId
        Other: LocationId
        /// What anybody sees who stands at either end.
        Seen: string
        /// What they see once it is open.
        Open: string
        /// Secret: no model and no player is told.
        Until: Opener
    }

    member way.Has(place: LocationId) = way.One = place || way.Other = place

// ---------- A map for each act (#365, docs/design/map-acts.md) ----------

/// Somebody of a known world whom the party may meet (#516, docs/design/lore-in-play.md), from the player's own region file.
/// Only what anybody there sees or hears of them: what they want and hide stays in the file.
type Resident =
    {
        Name: string
        /// What anybody sees of their people: "half-elf".
        People: string option
        Pronouns: Pronouns option
        /// Their trade, and what they are like: "innkeeper".
        Trade: string
        /// Where they are found. None: anywhere in the region.
        At: string option
        /// The region's name, as a `Region` has it.
        Land: string
    }

/// A part of the world with a map of its own. A place made later belongs to the region of the place it is joined to.
type Region =
    {
        Name: string
        Places: Set<LocationId>
        /// The known world that it is a land of (#516), from the player's own region file. None: a land of ours.
        World: string option
        /// The land's own weather (#592), there when the party comes from another land. None: a story from before, or a land
        /// with none.
        Weather: string option
    }

/// What stops a journey.
[<RequireQualifiedAccess>]
type RoadKind =
    | Traveller
    /// `about`: a place on the map that the party has not been to, if there is one.
    | News of about: LocationId option
    | Need
    | Sight
    | Find
    | Weather
    /// Foes, seen in time: Hostile and at the stop, for #286's steps (Dangers.fs).
    | Threat

/// A journey stopped on the way.
type RoadStop =
    {
        /// The roadside place where it stopped.
        Place: LocationId
        /// The road it lies on, by the places the road joins, the one they came from first.
        From: LocationId
        Next: LocationId
        Kind: RoadKind
        /// The row of the road table that was told (`Tables.OnTheRoad`); None for weather and threats, which have none.
        Row: string option
        /// Where the party was going.
        Goal: LocationId
        At: GameTime
    }

/// How far the party has marched since it last lay still for eight hours or had a long rest, and when it last marched.
type March = { Minutes: int; Until: GameTime }

/// Somebody at the party's place would take them there, for this much gold or a hand with the load.
type Ride = { Toward: LocationId; Fare: int }

type World =
    {
        Bible: WorldBible
        Characters: Map<CharacterId, Character>
        Items: Map<ItemId, Item>
        Locations: Map<LocationId, Location>
        Quests: Map<QuestId, Quest>
        Party: CharacterId list // the player characters, in sheet order, then the companions as they joined (#224)
        PartyLocation: LocationId
        Facts: Map<string, string> // generic escape hatch: "bridge-state" -> "burned"
        Lore: string list // canon notes, newest last
        Clock: GameTime
        /// Seconds past the clock's minute (0-59): pages shorter than a minute add up here (#1).
        Seconds: int
        /// The clock when the eight hours of the party's last long rest were over (#158: the SRD asks 16 hours between
        /// long rests), or will be, when the party was woken in the night (#338, `World.nightLeft`). None: none yet, and logs written before
        /// #158.
        LastLongRest: GameTime option
        Weather: string
        Notebook: DmNotebook
        Combat: Combat option
        /// The next blow of this fight that would fell a party member leaves them at 1 hit point (#402): set as a fight
        /// begins at Gentle, gone once used or when the fight ends.
        Mercy: bool
        /// What each foe of the fight wants (#399). Empty outside a fight.
        FoeAims: Map<CharacterId, FoeAim>
        /// The bands who have come to a fight as several, the newest last (docs/design/gangs.md). Empty in every older log.
        Bands: Band list
        /// What the robbers of this fight ask for (#531), until it is paid or the fight ends.
        Ransom: RansomDemand option
        /// Each robber whom the party has paid (#531), and who paid how much to them; the others of their gang with nothing.
        /// They never ask again.
        Bribed: Map<CharacterId, (CharacterId * int) list>
        /// The heroes' weapons that lie on the ground since somebody let go of them in this fight (#535), each with who held
        /// it. Folded from `ItemTransferred` and `WeaponThrown`. Outside a fight only what was thrown on the last page (#554).
        Lying: Map<ItemId, LeftWeapon>
        /// What the heroes have used up of the packs from their kits, by the thing (`Packs`). Empty in every older log.
        PackUsed: Map<ItemId * string, UsedUp>
        /// The DCs set so far (#135): at most one for an obstacle and a kind of check.
        Dcs: SetDc list
        /// The story arc (#211). None: no arc yet, and every log written before it.
        Arc: Arc option
        /// What the plan's dangers and creatures are in a fight. Empty in every older log.
        Menaces: Map<CastKey, Menace>
        /// The acts in which foes have come upon the camp at night (`Raid`).
        Raided: Set<int>
        /// Places judged safe (true) or not (#211 §7, `PlaceJudged`), with or without an arc. A place not here is
        /// not safe.
        Judged: Map<LocationId, bool>
        /// Places judged a hub (true) or not (#272, `HubJudged`). A place not here has no jobs on offer.
        Hubs: Map<LocationId, bool>
        /// What each place is (#349, `KindJudged`). A place not here has the plain mark.
        Kinds: Map<LocationId, PlaceKind>
        /// Is the first place a part of the second, its inside or its edge (#560, `PartJudged`)? Asked only where an event waits.
        Parts: Map<LocationId * LocationId, bool>
        /// The regions opened so far, in order (#365). None: the whole world is on one map.
        Regions: Region list
        /// The name of the region that the party is in, or was in last before a roadside: whose weather it is (#592).
        Land: string option
        /// Who lives in the known world that the story is set in (#516). Empty in every other story.
        Residents: Resident list
        /// Rewards promised to the party (#245), oldest first, open or kept.
        Promises: Promise list
        /// Coin paid on each promise (0 for an item) since the party last moved or slept, that day, or on one still open
        /// (#332): the same reward is not promised again at once.
        PaidHere: Map<PromiseId, int>
        /// The foes the party has had XP for (#360, `FoesPaid`): each pays once, however often it is beaten.
        PaidFoes: Set<CharacterId>
        /// The latest no of each person who would not join the party, or left it (#224).
        Refusals: Map<CharacterId, Refusal>
        /// When each companion who left did so: who comes back after a night has rested (#582).
        Parted: Map<CharacterId, GameTime>
        /// Who was told to wait, and where: until the party is back there (#604).
        Waiting: Map<CharacterId, LocationId>
        /// Whom the party has tied up, and when it was last with them (docs/design/bound.md).
        Bound: Map<CharacterId, GameTime>
        /// What the player asked for in the quest builder (#222). None: the story was begun without it.
        Brief: QuestBrief option
        /// The kind of trouble code picked for a later story in the same world (#482), for the arc's writer. None: the
        /// writer's own.
        Trouble: string option
        /// The people given to the arc as the story began (#331).
        Given: GivenPerson list
        /// Those given to an earlier book's arc whom the party met (#343): how they talk goes on with them.
        KeptPeople: GivenPerson list
        /// The length asked for: the brief's, or the earlier book's in a sequel (#223). None: as `Full`.
        Scale: StoryScale option
        /// Jobs on offer or taken (#227), oldest first.
        Hooks: Hook list
        /// The page after which hooks were last written for each place (#227), even when none was kept.
        Seeded: Map<LocationId, int>
        /// Side quests (#227), oldest first, over or not.
        Sides: SideQuest list
        /// The side quest the last turn page served; None for the main arc.
        Serving: SideKey option
        /// The events in the night written for each act, by its number (#338); an empty list is an answer too.
        Nights: Map<int, NightEvent list>
        /// The events that code has told the party the way to (#469): no other way is told to them.
        WaysFound: Set<BeatKey>
        /// The beat that may be told on the page after the one named (#469).
        Due: (BeatKey * int) option
        /// Each time a beat was given to a page's writer to tell (#469), the newest first.
        Tellings: (BeatKey * int) list
        /// The act's great moment that waits for a deed (docs/design/deed-turns.md).
        Moment: OpenMoment option
        /// The last act's moments that have been read for whether they leave the story's question open.
        Weighed: Set<BeatKey>
        /// What the heroes did at each act's great moment, and on which page, the oldest first.
        Faced: (int * int * Faced) list
        /// Factions by id (#226).
        Factions: Map<FactionId, Faction>
        /// The web of links (#226), oldest first, one record for each link ever made or told of.
        Links: LinkRecord list
        /// The shops people keep (#328).
        Shops: Map<CharacterId, Shop>
        /// The people known to sell nothing (#328): nobody asks again.
        Shopless: Set<CharacterId>
        /// The ways whose length is known (#348). Any other is a short walk.
        Ways: Way list
        /// The ways that are shut now (#567). They open, and never shut again.
        Shut: ShutWay list
        /// Every journey that was stopped, oldest first (#348).
        Stops: RoadStop list
        /// The ride on offer (#348), until the party moves.
        Ride: Ride option
        /// Where the party was going when it was stopped (#348): what "we go on" means, until it moves.
        Going: LocationId option
        /// Places a journey went past without a halt (#348). One the party has not been to is only seen from the road.
        Passed: Set<LocationId>
        /// The day's march so far (#348).
        March: March option
    }

/// The part of the day, for the almanac on the page and for the rules alike.
[<RequireQualifiedAccess>]
type DayPart =
    | DeepNight
    | EarlyMorning
    | Morning
    | Midday
    | Afternoon
    | Evening
    | Night

module World =
    let minutes (GameTime elapsed) = elapsed

    /// The hour at which the evening begins, and with it the time for bed.
    let private eveningHour = 17

    let dayPart (GameTime elapsed) =
        let hour = elapsed % 1440 / 60

        if hour < 5 then DayPart.DeepNight
        elif hour < 8 then DayPart.EarlyMorning
        elif hour < 12 then DayPart.Morning
        elif hour < 14 then DayPart.Midday
        elif hour < eveningHour then DayPart.Afternoon
        elif hour < 20 then DayPart.Evening
        else DayPart.Night

    /// Minutes until a party that lies down does so for the night: 0 from the evening until the morning.
    let untilEvening (time: GameTime) =
        match dayPart time with
        | DayPart.Evening
        | DayPart.Night
        | DayPart.DeepNight -> 0
        | _ -> eveningHour * 60 - minutes time % 1440

    /// How often the story has turned: the acts of its arc that are over, or without an arc the quests completed.
    let turnsOfStory (world: World) =
        world.Arc
        |> Option.map (fun arc -> arc.Acts |> List.filter _.Ended.IsSome |> List.length)
        |> Option.defaultWith (fun () -> world.Quests.Values |> Seq.filter _.Status.IsCompleted |> Seq.length)

    /// When a party wakes whose long rest has its eight hours at `rested`: then, or at 06:00 if that is in the dark (from
    /// 20:00), so that a night ends in the morning (#338).
    let morningAfter (GameTime rested) =
        let hour = rested % 1440
        let dawn, dusk = 6 * 60, 20 * 60

        if hour < dawn then GameTime(rested + dawn - hour)
        elif hour >= dusk then GameTime(rested + dawn + 1440 - hour)
        else GameTime rested

    /// Minutes until the morning of the last long rest: the party was woken in the night (#338). 0 at any other time.
    let nightLeft (world: World) =
        match world.LastLongRest with
        | Some rested -> max 0 (minutes (morningAfter rested) - minutes world.Clock)
        | None -> 0

    /// A round of a fight in seconds (SRD 5.2.1: "A round represents about 6 seconds in the game world").
    let secondsPerRound = 6

    /// The minute a duration that starts now counts from. Part way through a minute it rounds up, so nothing ends
    /// early (#1). In a fight the rounds already played count too: they reach the clock only when the fight ends
    /// (#142, docs/design/conditions.md §3).
    let startMinute (world: World) =
        let played =
            world.Combat
            |> Option.map (fun combat -> secondsPerRound * (combat.Round - 1))
            |> Option.defaultValue 0

        minutes world.Clock + (world.Seconds + played + 59) / 60

    let tryCharacter id (world: World) = world.Characters |> Map.tryFind id
    let tryItem id (world: World) = world.Items |> Map.tryFind id

    /// A character's pronouns; None for a place, a thing or someone from a log before #311.
    let pronounsOf (world: World) (entity: EntityRef) =
        match entity with
        | EntityRef.Character id -> tryCharacter id world |> Option.bind _.Pronouns
        | _ -> None

    let tryLocation id (world: World) = world.Locations |> Map.tryFind id
    /// The region a place is in.
    let regionOf (place: LocationId) (world: World) = world.Regions |> List.tryFind _.Places.Contains(place)

    /// How code's words for the road to another land begin (`WayClue.tell`): `WayFound` knows it by them.
    let farRoad = "the long road from"

    /// Are both places in one land (#365)? In a story with no lands every place is.
    let isSameLand (world: World) (one: LocationId) (other: LocationId) =
        (regionOf one world |> Option.map _.Name) = (regionOf other world |> Option.map _.Name)

    /// Where a thing of the story is now, in whatever hands or box.
    [<TailCall>]
    let rec whereIs (world: World) (entity: EntityRef) =
        match entity with
        | Location place -> Some place
        | Character who -> world.Characters.TryFind who |> Option.map _.Location
        | Item id ->
            match world.Items.TryFind id |> Option.map _.Holder with
            | Some(InLocation place) -> Some place
            | Some(HeldBy who) -> whereIs world (Character who)
            | Some(InContainer container) -> whereIs world (Item container)
            | None -> None
        | Quest _ -> None

    /// Every place joined to this one, whichever way the ways lead: over all of them, or only over those that are not shut.
    let private joined (openOnly: bool) (world: World) (place: LocationId) : Set<LocationId> =
        let pairs =
            [ for location in world.Locations.Values do
                  for exit in location.Exits do
                      if not (openOnly && exit.Tags.Contains "locked") then
                          location.Id, exit.To
                          exit.To, location.Id ]
            |> List.groupBy fst
            |> List.map (fun (from, ways) -> from, List.map snd ways)
            |> Map.ofList

        let rec reach (found: Set<LocationId>) (edge: LocationId list) =
            match
                edge
                |> List.collect (fun from -> pairs.TryFind from |> Option.defaultValue [])
                |> List.distinct
                |> List.filter (found.Contains >> not)
            with
            | [] -> found
            | next -> reach (Set.union found (Set.ofList next)) next

        reach (Set.singleton place) [ place ]

    /// The shut way that keeps these two places apart (#567): some way joins them, and every one leads through a shut one.
    /// The one with `toward` right behind it before any other.
    let shutBetween (world: World) (from: LocationId) (toward: LocationId) : ShutWay option =
        if world.Shut.IsEmpty then
            None
        else
            let near = joined true world from

            if near.Contains toward || not ((joined false world from).Contains toward) then
                None
            else
                let beyond = joined true world toward

                world.Shut
                |> List.filter (fun way -> near.Contains way.One <> near.Contains way.Other)
                |> List.sortBy (fun way ->
                    not (beyond.Contains way.One || beyond.Contains way.Other), not (way.Has from))
                |> List.tryHead

    /// Is the story told in a land of a known world (#516)?
    let isKnownLand (world: World) = world.Regions |> List.exists _.World.IsSome

    let tryQuest id (world: World) = world.Quests |> Map.tryFind id

    /// Everyone at the party's location (party members first).
    let present (world: World) =
        let here =
            world.Characters
            |> Map.values
            |> Seq.filter (fun character -> character.Location = world.PartyLocation)

        let party, others =
            here |> Seq.toList |> List.partition (fun character -> character.Kind = PlayerCharacter)

        party @ others

    /// The stat blocks of ordinary animals (#319, docs/design/animals.md); each is in Srd.
    let animals =
        set
            [ "wolf"
              "brown-bear"
              "giant-rat"
              "cat"
              "mastiff"
              "mule"
              "riding-horse"
              "raven"
              "hawk"
              "goat" ]

    /// An animal, by its stat block alone. In the party it has no class.
    let isAnimal (character: Character) = character.StatBlock |> Option.exists animals.Contains

    /// Who keeps no shop, whatever they are asked about (docs/design/who-pays.md): what is called "it", an animal, and the danger behind
    /// any act of the plan, or a creature of its cast.
    let isNoKeeper (world: World) (person: Character) =
        let isDanger (arc: Arc) =
            let owners = arc.Acts |> List.choose _.Front.Owner

            arc.Cast
            |> List.exists (fun entry ->
                (entry.Kind = CastCreature || List.contains entry.Key owners)
                && entry.Bound |> Option.exists (fst >> (=) (EntityRef.Character person.Id)))

        person.Pronouns = Some Pronouns.It || isAnimal person || world.Arc |> Option.exists isDanger

    /// The party without its animals: they earn no experience and have no say in what the party does.
    let heroes (world: World) = world.Party |> List.choose world.Characters.TryFind |> List.filter (isAnimal >> not)

    /// A companion told to wait, whom the party has gone away from (#582): of the party still, but not with it.
    let isAway (world: World) (person: Character) = person.Joined.IsSome && not (List.contains person.Id world.Party)

    let bandMembers (band: Band) = band.Leader :: band.Others

    /// The band that somebody belongs to.
    let bandOf (world: World) (id: CharacterId) =
        world.Bands |> List.tryFindBack (fun band -> List.contains id (bandMembers band))

    let leadsBand (world: World) (id: CharacterId) = world.Bands |> List.exists (fun band -> band.Leader = id)

    /// The rest of somebody's band who stand where they do and think of the party as they do: what one does, they do.
    let bandMates (world: World) (person: Character) =
        let isWith (mate: Character) =
            mate.Id <> person.Id
            && mate.Life = Alive
            && mate.Location = person.Location
            && mate.Attitude = person.Attitude
            && not (world.Bound.ContainsKey mate.Id)

        bandOf world person.Id
        |> Option.map (bandMembers >> List.choose world.Characters.TryFind >> List.filter isWith)
        |> Option.defaultValue []

    /// Those who go where this leader of a band goes; nobody for anybody else. Not one who lies helpless or is held.
    let followers (world: World) (person: Character) =
        let isHeld (one: Character) =
            [ Unconscious; Incapacitated; Paralyzed; Petrified; Stunned; Grappled; Restrained ]
            |> List.exists one.Conditions.ContainsKey

        match bandOf world person.Id with
        | Some band when band.Leader = person.Id -> bandMates world person |> List.filter (isHeld >> not)
        | _ -> []

    /// Tied up by the party (docs/design/bound.md): Restrained until somebody frees them.
    let isBound (world: World) (person: Character) =
        world.Bound.ContainsKey person.Id && person.Life = Alive && person.Conditions.ContainsKey Restrained

    /// Whether every hero is dead: the story is over (#126). Down is not dead (a stable one wakes, and
    /// healing reaches the dying). A world with no party is not over.
    let partyDead (world: World) = not world.Party.IsEmpty && heroes world |> List.forall (fun hero -> hero.Life = Dead)

    /// Whether somebody of the party lives, and every living hero is Down. An animal still up cannot help them (#319).
    let allDown (world: World) =
        let living = heroes world |> List.filter (fun hero -> hero.Life <> Dead)
        not living.IsEmpty && living |> List.forall (fun hero -> hero.Life = Down)

    /// The things that the story's plan or a job speaks of. Another of the same name opens nothing.
    let plannedThings (world: World) : Item list =
        let ofCast =
            (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)
            |> List.choose (fun entry ->
                match entry.Bound with
                | Some(EntityRef.Item id, _) -> Some id
                | _ -> None)

        let ofJobs =
            world.Hooks
            |> List.choose _.Place
            |> List.collect (fun place -> Option.toList place.Thing @ Option.toList place.Carried)

        ofCast @ ofJobs |> List.distinct |> List.choose world.Items.TryFind

    /// The party took this job, and its quest is not over.
    let isOpenJob (world: World) (hook: Hook) =
        hook.Taken
        |> Option.bind (fun (quest, _) -> tryQuest quest world)
        |> Option.exists (fun quest -> quest.Status = Active)

    /// This quest is a job with a place of its own (#334).
    let isJob (world: World) (quest: QuestId) =
        world.Hooks
        |> List.exists (fun hook -> hook.Place.IsSome && hook.Taken |> Option.exists (fst >> (=) quest))

    /// The party is at this job: at its place, or, without the one who asked, at a spot that leads off it or with one of its
    /// people. The sands have a pickers' patch, and the page that makes it may leave the pickers behind. The town where the
    /// jobs were dealt is no such spot, though the way home leads there: the asker may have joined the party, or died.
    let isAtJob (world: World) (hook: Hook) =
        let isHere who =
            tryCharacter who world
            |> Option.exists (fun person ->
                person.Location = world.PartyLocation && person.Life <> Dead && not (List.contains who world.Party))

        match hook.Place, hook.Holder with
        | Some place, _ when place.At = world.PartyLocation -> true
        | Some place, ContactPerson asker ->
            let leadsOff =
                not (world.Seeded.ContainsKey world.PartyLocation)
                && world.Locations.TryFind place.At
                   |> Option.exists (_.Exits >> List.exists (fun exit -> exit.To = world.PartyLocation))

            not (isHere asker) && (leadsOff || place.Wants |> List.exists (fst >> isHere))
        | _ -> false

    /// The party stands at this place, or in a part of it (#560): what waits at the place can come to them.
    let isAt (world: World) (place: LocationId) =
        place = world.PartyLocation || world.Parts.TryFind(world.PartyLocation, place) = Some true

    let incapacitating = [ Unconscious; Petrified; Paralyzed; Stunned; Incapacitated ]

    /// Words in a tag that say its bearer can do nothing. Tags are the Resolver's own words ("trapped-in-rubble"), so this
    /// is only a net behind the conditions.
    let private helpless =
        set
            [ "captured"
              "captive"
              "prisoner"
              "bound"
              "tied"
              "trapped"
              "asleep"
              "sleeping"
              "unconscious"
              "dead"
              "fled" ]

    let isTaggedHelpless (character: Character) =
        character.Tags |> Seq.collect (_.Split('-', ' ')) |> Seq.exists helpless.Contains

    /// Tied up or shut in, by a tag. Whoever sleeps is not: a fight wakes them.
    let isCaptive (character: Character) =
        isTaggedHelpless
            { character with
                Tags =
                    character.Tags
                    |> Set.filter (
                        _.Split('-', ' ') >> Array.exists (fun word -> word = "asleep" || word = "sleeping") >> not
                    ) }

    /// Alive, able to act, and held by nothing.
    let canWalk (character: Character) =
        character.Life = Alive
        && not (Grappled :: Restrained :: incapacitating |> List.exists character.Conditions.ContainsKey)
        && not (isTaggedHelpless character)

    /// The party is at an open job (#334).
    let isAtOpenJob (world: World) = world.Hooks |> List.exists (fun hook -> isOpenJob world hook && isAtJob world hook)

    /// Nothing presses the party here (#211 §7, #334): the place is judged safe, or an open job is about it. The
    /// main story does not push.
    let isCalm (world: World) = world.Judged.TryFind world.PartyLocation = Some true || isAtOpenJob world

    /// The job places that the next page may be about: the party is there, or has one of its people with them; or the job
    /// is open and its place is one way from here, for the page on which they walk in.
    let jobPlacesNear (world: World) : JobPlace list =
        let ways =
            world.Locations.TryFind world.PartyLocation
            |> Option.map (_.Exits >> List.map _.To)
            |> Option.defaultValue []

        world.Hooks
        |> List.choose (fun hook ->
            hook.Place
            |> Option.filter (fun place ->
                place.At = world.PartyLocation
                || place.Wants
                   |> List.exists (fun (who, _) ->
                       tryCharacter who world
                       |> Option.exists (fun person -> person.Location = world.PartyLocation && person.Life <> Dead))
                || (isOpenJob world hook && List.contains place.At ways)))

    /// The side quest the story serves now (#272), if it is not the main arc. While it does, the main arc waits
    /// (docs/design/side-quests-in-play.md §3).
    let servedSide (world: World) =
        world.Serving
        |> Option.bind (fun key ->
            world.Sides |> List.tryFind (fun side -> side.Key = key && not side.Stage.IsSideEnded))

    /// The one beat of a side quest that can happen next: the first that has not; once the job is settled, the reward.
    /// None when it is over.
    let sideAim (side: SideQuest) : Beat option =
        match side.Stage with
        | SideEnded _ -> None
        | SideReturning _ -> List.tryLast side.Beats
        | SideRunning -> side.Beats |> List.tryFind _.Reached.IsNone

    /// Whose secret this truth is, by its beat's lead: the main arc's (Some None) or a side quest's; None: the plotter's
    /// own, which belongs to no story.
    let storyOf (world: World) (truth: string) : SideKey option option =
        let leads (beats: Beat list) = beats |> List.exists (fun beat -> beat.Lead = truth)

        match world.Sides |> List.tryFind (fun side -> leads side.Beats) with
        | Some side -> Some(Some side.Key)
        | None when world.Arc |> Option.exists (fun arc -> leads arc.Beats) -> Some None
        | None -> None

    /// The act that is on happens in another land than the party is in (#365): nothing of it is seen or heard here, days
    /// off, but news of the road.
    let isAbroad (world: World) =
        world.Arc
        |> Option.bind (_.Acts >> List.tryFind (fun act -> act.Began.IsSome && act.Ended.IsNone))
        |> Option.bind _.Land
        |> Option.bind (fun land -> world.Regions |> List.tryFind (fun region -> region.Name = land))
        |> Option.exists (fun region -> not (region.Places.Contains world.PartyLocation))

    /// The act's great moment, told and still waiting for a deed (docs/design/deed-turns.md): the story goes on leading to it. An earlier
    /// act's is open only while the party is there.
    let isOpenMoment (world: World) (beat: Beat) = world.Moment |> Option.exists (fun moment -> moment.Beat = beat.Key)

    /// The leads that point nowhere any more: their beat was reached or lost, or their book is closed.
    let spentLeads (world: World) =
        let isClosed = world.Arc |> Option.exists _.Closed.IsSome
        let ofArc = world.Arc |> Option.map _.Beats |> Option.defaultValue []

        [ for beat in ofArc do
              if isClosed || (beat.Reached.IsSome && not (isOpenMoment world beat)) || beat.Lost.IsSome then
                  beat.Lead
          for beat in world.Sides |> List.collect _.Beats do
              if beat.Reached.IsSome || beat.Lost.IsSome then
                  beat.Lead ]
        |> Set.ofList

    /// The leads of the main story's ended acts: with the spent ones, those that will never be offered again.
    let private endedLeads (world: World) =
        match world.Arc with
        | Some arc ->
            let ended = arc.Acts |> List.filter _.Ended.IsSome |> List.map _.Number |> Set.ofList

            arc.Beats |> List.filter (_.Act >> ended.Contains) |> List.map _.Lead |> Set.ofList
        | None -> Set.empty

    /// The leads that will never be offered again.
    let overLeads (world: World) = spentLeads world + endedLeads world

    /// The plotter's own secrets of a land that the party has left: each clue still to be found that has a place is with
    /// somebody or something there. They keep until the party comes back. One whose clues can all turn up anywhere comes along.
    let private leftBehind (world: World) =
        let isThere (site: ClueSite) =
            match site with
            | Anywhere _ -> None
            | AtPlace place -> whereIs world (Location place)
            | WithPerson who ->
                tryCharacter who world |> Option.filter (fun person -> person.Life <> Dead) |> Option.map _.Location
            | OnThing thing ->
                tryItem thing world
                |> Option.filter (fun item -> not (item.Tags.Contains "destroyed"))
                |> Option.bind (fun item -> whereIs world (Item item.Id))
            |> Option.exists (isSameLand world world.PartyLocation >> not)

        [ for secret in world.Notebook.Secrets do
              let toFind = secret.Clues |> List.filter (fun clue -> clue.FoundOn.IsNone && not clue.Site.IsAnywhere)

              if
                  secret.EarnedOn.IsNone
                  && not toFind.IsEmpty
                  && toFind |> List.forall (_.Site >> isThere)
                  && (storyOf world secret.Truth).IsNone
              then
                  secret.Truth ]

    /// The truths of notebook secrets that wait (#272 §3): those of every story the last page did not serve, and the main
    /// one's while its act is in another land (#365), and those `leftBehind`. Also, for good, those that lead to an event that is over, or to one of
    /// an act that is: the party often walks in on an event before it has found the clues to it. A parked secret keeps its
    /// found clues, but offers none and takes none of the notebook's places.
    let parked (world: World) : Set<string> =
        let served = servedSide world
        let aim = served |> Option.bind sideAim |> Option.map _.Key

        let ofMain =
            match world.Arc with
            | Some arc when served.IsSome || isAbroad world -> arc.Beats |> List.map _.Lead
            | _ -> []

        let ofSides =
            world.Sides
            |> List.collect _.Beats
            |> List.filter (fun beat -> Some beat.Key <> aim)
            |> List.map _.Lead

        Set.ofList (ofMain @ ofSides @ leftBehind world) + overLeads world

    /// The tag of a place made by a stop (#348): a spot beside a road, not a place on the map.
    let roadside = "roadside"

    let isRoadside (world: World) (place: LocationId) =
        world.Locations.TryFind place |> Option.exists _.Tags.Contains(roadside)

    /// Is the way between these two a piece of a road that a stop cut in two? Another way may leave a roadside too (#479).
    let isCutRoad (world: World) (one: LocationId, other: LocationId) =
        world.Stops
        |> List.exists (fun stop ->
            let isEnd place = place = stop.From || place = stop.Next
            stop.Place = one && isEnd other || stop.Place = other && isEnd one)

    /// What a reader calls a place: a stop's own name is ours, and not for them.
    let placeName (world: World) (place: LocationId) =
        if isRoadside world place then
            "the roadside"
        else
            world.Locations.TryFind place |> Option.map _.Name |> Option.defaultValue (Id.location place)

    /// A character's name, or the id where the world holds none.
    let characterName (world: World) (id: CharacterId) =
        world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let itemsHeldBy id (world: World) =
        world.Items |> Map.values |> Seq.filter (fun item -> item.Holder = HeldBy id) |> Seq.toList

    /// Whose hands an item is in, also inside something they hold; None when it lies at a place.
    [<TailCall>]
    let rec keeperOf (world: World) (item: Item) : CharacterId option =
        match item.Holder with
        | HeldBy who -> Some who
        | InLocation _ -> None
        | InContainer container ->
            match world.Items.TryFind container with
            | Some outer -> keeperOf world outer
            | None -> None

    let itemsAt id (world: World) =
        world.Items |> Map.values |> Seq.filter (fun item -> item.Holder = InLocation id) |> Seq.toList

    let idTaken (world: World) (slug: string) =
        world.Characters.ContainsKey(CharacterId slug)
        || world.Items.ContainsKey(ItemId slug)
        || world.Locations.ContainsKey(LocationId slug)
        || world.Quests.ContainsKey(QuestId slug)
        || world.Factions.ContainsKey(FactionId slug)

/// Class features in effect on a character (#27).
module Active =
    /// Two effects of the same kind (a character has at most one of each: one Rage, one Bardic die).
    let sameKind (first: FeatureEffect) (second: FeatureEffect) =
        match first, second with
        | Raging, Raging
        | InnateSorcery, InnateSorcery
        | Dodging, Dodging
        | HalvedBlow, HalvedBlow
        | TurnedBlow, TurnedBlow
        | Reckless, Reckless
        | Stunning _, Stunning _
        | Turned, Turned
        | Inspired _, Inspired _ -> true
        | Spelled _, Spelled _ -> first = second
        | _ -> false

    let all (character: Character) = character.Active |> Option.defaultValue []

    /// The character's features in effect, without any of this kind.
    let without (effect: FeatureEffect) (character: Character) =
        all character |> List.filter (fun held -> not (sameKind held.Feature effect))

    /// The feature of this kind in effect, if any.
    let tryFind (effect: FeatureEffect) (character: Character) =
        all character |> List.tryFind (fun held -> sameKind held.Feature effect)

    let has (effect: FeatureEffect) (character: Character) = (tryFind effect character).IsSome

    /// Whether this spell is at work on them, whoever cast it (#610).
    let isUnder (spell: string) (character: Character) =
        all character
        |> List.exists (fun held ->
            match held.Feature with
            | Spelled(key, _) -> key = spell
            | _ -> false)

/// Death saving throws (SRD 5.2.1, #26): the tally rules, shared by the round runner, damage and the page's save.
[<RequireQualifiedAccess; CompilationRepresentation(CompilationRepresentationFlags.ModuleSuffix)>]
module DeathSaves =
    let none = { Successes = 0; Failures = 0 }

    /// Stable: three successes, the failures reset (SRD: both counts reset when a creature becomes Stable).
    let stable = { Successes = 3; Failures = 0 }

    let isStable (tally: DeathSaves) = tally.Successes >= 3

    let isDead (tally: DeathSaves) = tally.Failures >= 3

    /// The character's tally; none rolled yet reads 0/0.
    let ofCharacter (character: Character) = character.DeathSaves |> Option.defaultValue none

    /// Whether the character makes death saves: a downed party member who is not stable.
    let rolling (character: Character) =
        character.Kind = PlayerCharacter && character.Life = Down && not (isStable (ofCharacter character))

    /// Whether a save succeeds: its total (the die less any Exhaustion penalty, #150) is 10 or more, or the die is a
    /// 20 (which wakes the character whatever the total).
    let succeeds (natural: int) (total: int) = natural >= 20 || (natural > 1 && total >= 10)

    /// The tally after a save whose die shows `natural` and whose total is `total` (a death save is a D20 Test, so
    /// the Exhaustion penalty is in the total, #150): a total of 10 or more is a success, under 10 a failure, a 1 on
    /// the die two failures. Three successes is `stable`; failures stop at 3 (dead). None on a 20 on the die: the
    /// character wakes with 1 HP.
    let afterRoll (natural: int) (total: int) (tally: DeathSaves) =
        if natural >= 20 then
            None
        elif succeeds natural total then
            Some(
                if tally.Successes + 1 >= 3 then
                    stable
                else
                    { tally with
                        Successes = tally.Successes + 1 }
            )
        else
            Some
                { tally with
                    Failures = min 3 (tally.Failures + (if natural <= 1 then 2 else 1)) }

    /// The tally after damage while down: one failure, two from a Critical Hit. A stable character stops being
    /// stable and starts again from 0/0 (SRD 5.2.1).
    let afterDamage (critical: bool) (tally: DeathSaves) =
        let from = if isStable tally then none else tally

        { from with
            Failures = min 3 (from.Failures + (if critical then 2 else 1)) }
