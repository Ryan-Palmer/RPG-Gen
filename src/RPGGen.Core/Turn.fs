namespace RPGGen.Core

/// One page = one party turn (or, in Phase 5, one combat round). Sequence:
///   Interpret (model) -> Mechanics (code rolls; attack damage becomes events) -> Resolve (model proposes ops)
///   -> Decide (code validates ops into events) -> commit -> Narrate / Illustrate / Speak -> page appended to the log.

// ---------- Interpreter output (model) ----------

/// Every case carries fields, so every choice is a JSON object. With a bare "NoRoll" string among object cases,
/// Gemma (which likes to write the kind as a string) was forced into NoRoll for every action, even ones it
/// judged risky (Phase 1 interpreter experiment: 0/5 rolls before, 5/5 after).
type ActionKind =
    /// Field order is the model's reasoning order (thinking is off): why, then what, then how hard. `against` is last
    /// (#135): the thing or exit the check is made against. The Interpreter never sees it (its schema offers no ids,
    /// so `Schema.fs` leaves the field out, and it reads None); the target question sets it (Pipeline), and code checks
    /// it and sets the difficulty a stored DC gives (Obstacles.settle) before any roll decision.
    | Check of
        reason: string *
        check: CheckKind *
        difficulty: Difficulty *
        advantage: Advantage *
        against: ObstacleId option
    /// Opposed roll, e.g. Stealth against a guard's Perception, Athletics against Athletics to grapple.
    | Contest of check: CheckKind * opponent: CharacterId * opposing: CheckKind
    | Attack of target: CharacterId * weapon: ItemId option // None = unarmed strike or natural weapon
    /// A class feature the actor has (#27, docs/design/class-features.md), by its key; code checks the uses and rolls
    /// it (`Mechanics.useFeature`). The target is whom it is used on; none for the actor's own. Only in the schema
    /// when the player's words name a feature a member has (an empty enum drops it).
    | UseFeature of feature: FeatureId * target: CharacterId option
    /// A spell the actor knows (#119), at its own level; code checks and rolls it (`CastSpell.cast`). No targets for a
    /// spell on the caster alone. Only in the schema when a party member knows a spell (an empty enum drops it).
    | Cast of spell: SpellId * targets: CharacterId list
    | TakeRest of kind: RestKind
    /// Talking, looking, moving somewhere safe, trivial acts.
    | NoRoll of reason: string
    /// Against the world rules or the sheet (an item nobody holds, a spell nobody knows).
    | Impossible of reason: string
    /// Helps this hero with the act the two share (#440, `Helping.joined`): that hero rolls, with Advantage. Made by code.
    | [<ModelHidden>] Help of whom: CharacterId
    // Round pages only (docs/combat-rounds.md §5). Code makes these from a fight's orders; the exploration
    // Interpreter never sees them, so its schema stays byte-identical.
    /// Attacks against the dodger have Disadvantage and its Dexterity saves Advantage, from its turn to the start of
    /// its next (SRD 5.2.1; carried from the last round page's orders, #123).
    | [<ModelHidden>] Dodge of reason: string
    /// Leave the fight through the exit to this place (the party leaves together; ticket 6 plays it).
    | [<ModelHidden>] Flee of toward: LocationId
    /// Give up the fight (ticket 6 plays it).
    | [<ModelHidden>] Yield of words: string
    /// A creature's breath (#407), by its name: a foe's whole turn. It names no target: whoever stands in it is caught.
    | [<ModelHidden>] Breathe of breath: string

/// Names for kinds of action that the rules treat alike.
[<AutoOpen>]
module ActionKinds =
    /// An ability or skill check, not a saving throw (a save resists something that happens to the character):
    /// its reason, check and difficulty.
    [<return: Struct>]
    let (|AbilityOrSkillCheck|_|) (kind: ActionKind) =
        match kind with
        | Check(reason, (SkillCheck _ | AbilityCheck _ as check), difficulty, _, _) ->
            ValueSome(reason, check, difficulty)
        | _ -> ValueNone

    /// The action rolls dice: a check, a contest or an attack.
    let (|Rolls|_|) (kind: ActionKind) =
        match kind with
        | Check _
        | Contest _
        | Attack _ -> true
        | _ -> false

    /// The feature a use asks for (`Features.usable`), if the key is one.
    let usableOf (kind: ActionKind) =
        match kind with
        | UseFeature(feature, _) -> Features.tryUsable (Id.feature feature)
        | _ -> None

    /// A feature used as a Bonus Action (SRD 5.2.1): in a round it is played beside the member's action, not in its
    /// place (docs/design/class-features.md section 3). Action Surge, which takes no action, is one too.
    let isBonusFeature (kind: ActionKind) =
        usableOf kind |> Option.exists (fun entry -> entry.Timing <> Features.FullAction)

    /// A fighter's Action Surge (#600): one more act in the same turn.
    let isSurge (kind: ActionKind) = usableOf kind |> Option.exists (fun entry -> entry.Feature = Features.ActionSurge)

    /// A feature used with a blow (Stunning Strike, #610).
    let isWithBlow (kind: ActionKind) = usableOf kind |> Option.exists Features.isWithBlow

    /// Takes no Bonus Action either, so it is played beside one.
    let isFree (kind: ActionKind) = usableOf kind |> Option.exists (fun entry -> entry.Timing = Features.NoAction)

    /// A spell that takes a Bonus Action, but not one that lands with the blow (#405).
    let isBonusCast (kind: ActionKind) =
        match kind with
        | Cast(spell, _) ->
            Spells.tryFind (Id.spell spell)
            |> Option.exists (fun spell -> spell.CastingTime = Spells.BonusAction && not spell.Effect.IsOnHit)
        | _ -> false

    /// A spell aimed against its targets (`Spells.harms`): Some of its targets. Unknown spells harm
    /// nobody here (`CastSpell.cast` refuses them).
    let harmfulCast (kind: ActionKind) =
        match kind with
        | Cast(spell, targets) when Spells.tryFind (Id.spell spell) |> Option.exists Spells.harms -> Some targets
        | _ -> None

    /// Whom the act strikes at with a weapon: an attack, or a spell that lands with a weapon's hit (#405, #423).
    let blowAt (kind: ActionKind) =
        match kind with
        | Attack(target, _)
        | Cast(SpellId(Spells.Carried _), target :: _) -> Some target
        | _ -> None

/// Party actions come from the Interpreter; in Phase 5 foes' actions (chosen by the model, rolled by code) use the
/// same type, so a combat round is just a longer action list, stored in initiative order. The fight's order of battle
/// (World.Combat) says whose side each actor is on.
type PlannedAction =
    { Actor: CharacterId
      Intent: string // one line, present tense: "Mira climbs the cliff"
      Kind: ActionKind }

/// What a turn's orders are to each other.
[<AutoOpen>]
module OrdersTogether =
    /// Played beside the actor's act in a round, not as it: a Bonus Action feature, and a Bonus Action spell when these orders give
    /// the actor something else to do as well (#610).
    let isBeside (orders: PlannedAction list) (order: PlannedAction) =
        let isAct (kind: ActionKind) =
            not (isBonusFeature kind || isBonusCast kind)
            && match kind with
               | Attack _
               | Cast _
               | Check _
               | Contest _
               | Dodge _
               | UseFeature _ -> true
               | _ -> false

        isBonusFeature order.Kind
        || isBonusCast order.Kind
           && orders |> List.exists (fun other -> other.Actor = order.Actor && isAct other.Kind)

/// One typed message can drive several party members; usually it is one action.
type Interpretation = { Actions: PlannedAction list }

/// What a won contest of strength does to its loser (#181): the SRD's grapple, a shove that knocks it Prone, a shove
/// that pushes it away, or none of these (a race, an escape, a friendly match).
type ContestEffect =
    | Grapple
    | ShoveDown
    | PushAway
    | NoHold

/// What a hero's won act in a fight gives the party (#398, docs/design/clever-acts.md section 2).
type ActEdge =
    /// The party's attacks on the foe have Advantage.
    | Opening
    /// The foe's attacks have Disadvantage.
    | Hinder
    /// The foe may run or yield: a hurt one makes a morale save at the round's end. Its next attack has Disadvantage.
    | GiveUp
    /// The hero gets out of the way: a Dodge (#547, docs/design/dodged-and-hit.md).
    | Clear
    /// The act is about something other than the fight.
    | NoEdge

/// The answer to a ruling's focused question (#181, docs/design/rulings-questions.md). The Engine asks before the
/// dice, from the action's Intent; code's rulings read it. No answer (not asked, or odds not clear): the ruling's
/// word check decides, as before.
type RulingAnswer =
    /// What a won contest of strength does to its loser (`Rulings.contestWonWith`).
    | ContestAnswer of ContestEffect
    /// Whether a no-roll act drinks the actor's healing potion (`Rulings.drinkWith`).
    | DrinkAnswer of bool
    /// Which dying ally a won Medicine check stabilises; None for no single one (`Harm.stabiliseWith`).
    | TendAnswer of CharacterId option
    /// What a hero's act gives in a fight if its roll is won (`Edges.won`), and the foe it was asked about.
    | EdgeAnswer of foe: CharacterId * edge: ActEdge
    /// The foes that the player wants left alive if this blow would kill them (#546, `Spare`).
    | SpareAnswer of CharacterId list

/// The rulings' answers for a page's actions, by actor and Intent.
type RulingAnswers = Map<CharacterId * string, RulingAnswer>

module RulingAnswers =
    let none: RulingAnswers = Map.empty

    let tryFind (answers: RulingAnswers) (action: PlannedAction) = answers.TryFind(action.Actor, action.Intent)

/// Model-facing types for a fight's round (docs/combat-rounds.md §5, §6). A module of their own, not opened, with
/// qualified cases: their case and field names repeat ActionKind's and PlannedAction's, and must not capture them.
/// Every case has a field (a bare string among objects is always chosen) and every id is a role id, so each list is
/// the one the fight allows (Engine `Schema.Ids.forFight`).
module Orders =
    /// One party member's act this round. No movement field: code infers it from zones (§8.4).
    [<RequireQualifiedAccess>]
    type OrderKind =
        | Attack of target: TargetId * weapon: ItemId option
        /// A class feature the actor has (#27), on anyone in the fight (an ally to heal, a foe), or nobody for the
        /// actor's own. Most features are Bonus Actions, and the member still has an action: `attack` is the foe they
        /// also strike this round with `weapon`, so one order per member stays (docs/design/class-features.md section 3).
        | UseFeature of feature: FeatureId * target: FighterId option * attack: TargetId option * weapon: ItemId option
        /// A spell the actor knows (#119; §8.2), on anyone in the fight (an ally to heal, a foe), or nobody for a
        /// spell on the caster alone.
        | Cast of spell: SpellId * targets: FighterId list
        /// No advantage field (#116): the orders call set Disadvantage on all 37 round-page checks of the 9 Dec combat
        /// runs; code rolls them Normal, and conditions add their own (Checks).
        | Check of reason: string * check: CheckKind * difficulty: Difficulty
        | Contest of check: CheckKind * opponent: TargetId * opposing: CheckKind
        | Dodge of reason: string
        | Flee of toward: ExitId
        | Yield of words: string
        /// Parley: no roll unless it is a check.
        | Talk of words: string
        | Impossible of reason: string

    type Order =
        { Actor: MemberId
          Intent: string
          Kind: OrderKind }

    /// The combat Interpreter's output: one order per party member the player gives one to (code refuses a second), and
    /// the exit the party leaves by at the round's end, if it does (#397: leaving is beside each member's own act).
    type RoundOrders =
        { Orders: Order list
          Leave: ExitId option }

    /// The stored action for a party order: role ids back to world ids; a talk is an act with no roll.
    let toAction (order: Order) : PlannedAction =
        let kind =
            match order.Kind with
            | OrderKind.Attack(target, weapon) -> Attack(Id.ofTarget target, weapon)
            | OrderKind.UseFeature(feature, target, _, _) -> UseFeature(feature, target |> Option.map Id.ofFighter)
            | OrderKind.Cast(spell, targets) -> Cast(spell, targets |> List.map Id.ofFighter)
            | OrderKind.Check(reason, check, difficulty) -> Check(reason, check, difficulty, Normal, None)
            | OrderKind.Contest(check, opponent, opposing) -> Contest(check, Id.ofTarget opponent, opposing)
            | OrderKind.Dodge reason -> Dodge reason
            | OrderKind.Flee toward -> Flee(Id.ofExit toward)
            | OrderKind.Yield words -> Yield words
            | OrderKind.Talk words -> NoRoll words
            | OrderKind.Impossible reason -> Impossible reason

        { Actor = Id.ofMember order.Actor
          Intent = order.Intent
          Kind = kind }

    /// The stored actions for a party order: `toAction`, and for a feature order that names a foe to strike as well,
    /// that attack as a second action (the round plays a Bonus Action feature beside the member's action).
    let toActions (order: Order) : PlannedAction list =
        let first = toAction order

        match order.Kind with
        | OrderKind.UseFeature(_, _, Some attack, weapon) ->
            [ first
              { first with
                  Kind = Attack(Id.ofTarget attack, weapon) } ]
        | _ -> [ first ]

// ---------- Mechanics (code) ----------

type D20 =
    { Faces: int list // one die, or two with advantage/disadvantage
      Kept: int
      Modifier: int
      Total: int
      Advantage: Advantage }

type RollResult =
    | Checked of actor: CharacterId * check: CheckKind * dc: int * roll: D20 * success: bool
    | Contested of actor: CharacterId * roll: D20 * opponent: CharacterId * opposing: D20 * actorWins: bool
    | Attacked of
        attacker: CharacterId *
        target: CharacterId *
        weapon: string *
        roll: D20 *
        targetAc: int *
        hit: bool *
        critical: bool *
        damage: int
    | Unrolled of actor: CharacterId
    /// Helped with another hero's check (#440): its success is theirs too.
    | Helped of actor: CharacterId * whom: CharacterId * success: bool
    | Refused of actor: CharacterId * reason: string
    // Round pages (docs/combat-rounds.md §7). A lost or spent turn is Skipped or Closed, never Refused, so it is not
    // counted as a refusal.
    /// One initiative roll; a roll shared by the foes of one stat block lists every one of them.
    | Initiative of who: CharacterId list * roll: D20 * total: int
    /// A downed party member's turn; the tally after the roll.
    | DeathSave of who: CharacterId * roll: D20 * tally: DeathSaves
    /// A turn that could not be taken (Down, Dead, Stunned, stable).
    | Skipped of who: CharacterId * reason: string
    /// A turn spent closing the distance on a target (§8.4).
    | Closed of who: CharacterId * toward: CharacterId * zone: Zone

// ---------- Resolver output (model) ----------

/// The cast of the picture is whoever is present after commit (code picks up to 4, favouring names in the shot).
type Shot =
    { Shot: string // one line for the illustrator: who does what, where, from what angle
      Mood: string }

/// The words of the person the party speaks to (#379, `Replies`), one or two sentences.
type Reply = { Who: ReplierId; Says: string }

/// Field order is the reasoning order: decide what happened, then the state changes that follow from it.
type Resolution =
    {
        Beat: string // what happened, plainly, for the narrator
        /// Asked for only when somebody here can answer (`Schema.Ids.Repliers`).
        Reply: Reply option
        /// How long the page takes, picked every page like a tabletop DM (#1); code works out the clock
        /// (`Clock.pageTime`), and ignores it on a rest page or in a fight.
        Time: TimePassed
        Ops: Op list
        Illustration: Shot
        Summary: string
    } // one sentence for the page margin and the chronicle

/// One line of a round page's beat (#210): code names the turn, the Resolver writes what its dice show.
type TurnLine = { Turn: TurnId; Line: string }

/// The Resolver's answer on a round page (#210): one line per turn that code names, in place of the beat, which code
/// joins from them (`RoundTurns.beat`). No Time: code ignores it in a fight.
type RoundResolution =
    {
        Turns: TurnLine list
        /// What one foe says (#399): only on a page where one speaks.
        Reply: Reply option
        Ops: Op list
        Illustration: Shot
        Summary: string
    }

// ---------- The log ----------

type Rejection = { Op: Op; Errors: string list }

/// A question asked at the table between pages (#120) and the DM's answer, attached to the page it was asked on. An
/// answer may set new world facts: `Requested` holds them as ops (SetFact, AddLore, UpdateDescription only), and the
/// accepted ones' `Events` are folded after the page's own events (Evolve.ofPages), so later pages stay consistent
/// with what the players were told. No time passes. Stored beside the page log (Store: asides.jsonl), so a torn-out
/// page takes its asides with it and a fork keeps those up to its page.
type Aside =
    { Question: string
      Answer: string
      Requested: Op list
      Rejected: Rejection list
      Events: Event list }

/// What came of one offer at a trader's counter (#328, docs/design/trade-screen.md), attached to the latest page and
/// stored beside the page log (Store: counter.jsonl), so a torn-out page takes it along and a fork keeps it. No time
/// passes.
type CounterEntry =
    {
        Trader: CharacterId
        /// The deal in the ledger's words; None when nothing changed hands.
        Line: string option
        Roll: RollResult option
        /// True: the deal before it is taken back, and `Events` are what stays of it (a roll made stays made).
        TakesBack: bool
        Events: Event list
    }

/// The deal that can be taken back.
type LastDeal =
    {
        Deal: CounterEntry
        /// The entries that count before it, oldest first.
        Before: CounterEntry list
        /// What stays of the later deals that were taken back.
        Remains: CounterEntry list
    }

module CounterEntry =
    /// The entries that count, newest first, each with whether it is only what stays of a deal taken back. The next one taken
    /// back is the deal before that (#582), and what stays of both is on its entry.
    let private counting (entries: CounterEntry list) =
        entries
        |> List.fold
            (fun kept entry ->
                if entry.TakesBack then
                    let earlier =
                        match kept |> List.skipWhile snd with
                        | _ :: earlier -> earlier
                        | [] -> []

                    if entry.Events.IsEmpty then
                        earlier
                    else
                        // An entry like any other, so the list can be read again.
                        ({ entry with TakesBack = false }, true) :: earlier
                else
                    (entry, false) :: kept)
            []

    /// The entries that count, oldest first: without the deals taken back.
    let standing (entries: CounterEntry list) = counting entries |> List.map fst |> List.rev

    /// The last deal, if nothing else has happened at a counter since.
    let lastDeal (entries: CounterEntry list) =
        let counted = counting entries

        match counted |> List.skipWhile snd with
        | (deal, _) :: earlier when deal.Line.IsSome ->
            Some
                { Deal = deal
                  Before = earlier |> List.map fst |> List.rev
                  Remains = counted |> List.takeWhile snd |> List.map fst }
        | _ -> None

/// The rolling chronicle (#29): every few pages the chronicler re-tells the story so far from what the players have
/// read, after the page it is written on. The slice then carries the whole story in short and one line per page since
/// (Slice.storySoFar); the Journal shows each entry's account of its pages. Stored beside the page log (Store:
/// chronicle.jsonl), so a torn-out page takes its entry with it and a fork keeps those up to its page.
type Chronicle =
    {
        /// The first page `ThesePages` tells of; it ends with the page the entry is on.
        From: int
        /// What happened on pages From to this one, in a few plain sentences.
        ThesePages: string
        /// The whole story up to this page, in short: the earlier entry's with these pages folded in.
        WholeStory: string
    }

/// One code check on the Interpreter's answer (#259, a "net"): its name (a string, so a check cut later still reads in
/// old logs), how many actions it looked at, and how many it changed (refused, dropped or settled).
type GuardVerdict =
    { Guard: string
      Asked: int
      Fired: int }

/// The Interpreter's answer as the model gave it, before code's checks, and each check's verdict in the order they ran
/// (#259), so a check can be switched off offline and the page replayed without it.
type InterpreterTrace =
    { Answer: PlannedAction list
      Guards: GuardVerdict list }

/// Where a page's picture is set, from two closed questions (#373, #374; docs/design/picture-match.md): are the people in
/// the shot under the open sky, and does the place's look (Location.Visual) agree with that?
type PictureSetting = { UnderSky: bool; LookFits: bool }

type Page =
    {
        Number: int // 0 is the opening page (story setup)
        Input: string // what the player typed ("" on the opening page)
        Actions: PlannedAction list // party actions; on a round page, every combatant's, in initiative order
        Rolls: RollResult list // in the order rolled (initiative order on a round page)
        /// The fight's round on this page; None outside a fight. Missing = None (older logs).
        Round: int option
        /// Party members whose order this round came from code, not the player. Missing = None.
        Defaulted: CharacterId list option
        Requested: Op list // as finally asked for (after any repair)
        Rejected: Rejection list
        Repaired: bool
        /// When a repair ran: the first attempt's ops and what the rules rejected of them (evals need both, or a
        /// model that simply emits fewer ops would look better).
        FirstOps: Op list option
        FirstRejected: Rejection list option
        Events: Event list // everything committed on this page, in order
        Beat: string
        Summary: string
        Narration: string
        Shot: Shot option
        ImagePrompt: string option
        Image: string option // path relative to the story folder
        Audio: string option
        Timings: Map<string, float> // stage -> seconds
        /// Questions asked at the table while this was the latest page (#120), oldest first; their events fold last of the
        /// page's (Evolve.pageEvents). Never written in pages.jsonl (Store merges asides.jsonl on load). Missing = None.
        Asides: Aside list option
        /// A model-written title for the chapter this page begins (#113), set by the Server when the page is written, if
        /// it begins one and the model answered; None otherwise (and in older logs): the chapter keeps its code-made name.
        /// Kept on the log so a title never changes. Missing = None.
        ChapterTitle: string option
        /// The chronicle entry written after this page (#29), if one was. Never written in pages.jsonl (Store merges
        /// chronicle.jsonl on load). Missing = None.
        Chronicle: Chronicle option
        /// The DM's notebook as the plot step left it after this page (#30), if the step ran; it is folded after the
        /// page's events and `Arced` (Evolve.pageEvents). Never written in pages.jsonl (Store merges notebook.jsonl on
        /// load), and never shown to the players. Missing = None.
        Plotted: DmNotebook option
        /// The story arc's events of the plot step after this page (#211, docs/design/story-arc.md §9): binds, beats,
        /// acts, judged places, revisions. Folded after the page's events, before `Plotted`
        /// (Evolve.pageEvents). Never written in pages.jsonl (Store merges notebook.jsonl on load), never shown to the
        /// players. Missing = None.
        Arced: Event list option
        /// Who the picture's shot shows among the people present outside the standing party, chosen by the cast rule
        /// (#183, docs/design/picture-cast.md: the cast question with the name match, SideQuestions.castChoice), in sheet
        /// order. None: not asked (older logs, the question off, or no answer); then the picture's cast comes from the
        /// names in the shot (Illustrate.cast). Missing = None.
        Cast: CharacterId list option
        /// Whether the picture is set under the open sky (#373, #374; SideQuestions.askSetting). Missing or unanswered = None.
        Setting: PictureSetting option
        /// The Interpreter's raw answer and its code checks' verdicts (#259); None on a command, the opening, a page
        /// with no Interpreter call, and in older logs. Missing = None.
        Interpreted: InterpreterTrace option
        /// What happened at traders' counters while this was the latest page (#328), oldest first; its events fold last
        /// (Evolve.pageEvents). Never written in pages.jsonl (Store merges counter.jsonl on load). Missing = None.
        Counter: CounterEntry list option
    }

/// Where a forked story came from: the parent story and the page the fork was taken at (its pages 0..Page are the parent's).
type ParentLink = { Story: string; Page: int }

/// The closed book a story goes on from (#223), and which book this one is (the first is 1, so 2 or more).
type FollowsLink = { Story: string; Book: int }

/// story.json; pages are appended to pages.jsonl.
/// Log evolution: new fields are added as options (missing = None on load); anything else bumps
/// LogVersion and gets a load-time migration with a test over a frozen sample log.
type StoryHeader =
    {
        LogVersion: int
        Id: string
        Title: string
        Seed: uint64
        Created: System.DateTimeOffset
        /// Set only on a fork (Store.fork); missing reads as None.
        Parent: ParentLink option
        /// The art style preset every picture is drawn in (#10, `Illustrate.styles` key), chosen in the wizard; a fork
        /// keeps its parent's. None (missing in a story begun before presets, or a tale): the world bible's ArtStyle.
        Style: string option
        /// The difficulty chosen in the wizard (#154); a fork keeps its parent's. None (missing in a story begun before
        /// it, a tale, or a request without one): the rules before #154, Hard's budget (`Encounter.tierFor`) and nothing else of Hard's.
        Difficulty: StoryDifficulty option
        /// Set only on a sequel (#223, Sequel.fs) and its forks; missing reads as None.
        Follows: FollowsLink option
    }
